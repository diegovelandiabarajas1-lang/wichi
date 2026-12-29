// Pruebas enlazadas del CLI: ALU → configuración → conector → núcleo con un modelo simulado → delegación a un nodo remoto.
import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import http from 'node:http';
import os from 'node:os';
import path from 'node:path';
import { execFile } from 'node:child_process';
import { promisify } from 'node:util';
import { fileURLToPath } from 'node:url';
import { calcular } from '../src/alu.js';
import { cargar, guardar, secretoLocal } from '../src/config.js';
import { Conector, direccionSegura } from '../src/conector.js';

const bin = fileURLToPath(new URL('../bin/wichi.js', import.meta.url));
const temporal = () => fs.mkdtempSync(path.join(os.tmpdir(), 'wichi-cli-'));

/** Modelo simulado con la API de OpenAI. responder(mensajes, herramientas) -> texto o { herramienta, argumentos } */
async function modelo(responder) {
  const visto = [];
  const s = http.createServer(async (req, res) => {
    const trozos = [];
    for await (const c of req) trozos.push(c);
    const cuerpo = JSON.parse(Buffer.concat(trozos).toString() || '{}');
    if (!cuerpo.stream) { res.writeHead(200, { 'content-type': 'application/json' }); return res.end(JSON.stringify({ choices: [{ message: { content: 'Título' } }] })); }
    visto.push(cuerpo);
    const r = responder(cuerpo.messages, (cuerpo.tools ?? []).map((t) => t.function.name));
    res.writeHead(200, { 'content-type': 'text/event-stream' });
    if (r.razonamiento) res.write('data: ' + JSON.stringify({ choices: [{ index: 0, delta: { reasoning_content: r.razonamiento }, finish_reason: null }] }) + '\n\n');
    const delta = typeof r === 'string' ? { content: r } : { tool_calls: [{ index: 0, id: 'call_' + visto.length, type: 'function', function: { name: r.herramienta, arguments: JSON.stringify(r.argumentos) } }] };
    res.write('data: ' + JSON.stringify({ choices: [{ index: 0, delta, finish_reason: null }] }) + '\n\n');
    res.write('data: ' + JSON.stringify({ choices: [{ index: 0, delta: {}, finish_reason: typeof r === 'string' ? 'stop' : 'tool_calls' }] }) + '\n\n');
    res.end('data: [DONE]\n\n');
  });
  await new Promise((ok) => s.listen(0, '127.0.0.1', ok));
  return { url: `http://127.0.0.1:${s.address().port}/v1`, visto, cerrar: () => new Promise((ok) => { s.closeAllConnections(); s.close(ok); }) };
}

const ejecutar = async (args, env) => {
  try {
    const r = await promisify(execFile)(process.execPath, [bin, ...args], { env: { ...process.env, NVIDIA_API_KEY: '', WICHI_REMOTO_URL: '', ...env }, timeout: 60000 });
    return { codigo: 0, ...r };
  } catch (e) { return { codigo: e.code, stdout: e.stdout, stderr: e.stderr }; }
};

test('1. ALU exacta', () => {
  assert.equal(calcular('suma', ['0.1', '0.2']), '0.3');
  assert.equal(calcular('multiplicacion', ['99999999999999999999', '99999999999999999999']), '9999999999999999999800000000000000000001');
  assert.equal(calcular('division', ['1', '3'], 5), '0.33333');
  assert.equal(calcular('division', ['-2', '3'], 2), '-0.67');
  assert.equal(calcular('potencia', ['2', '-3']), '0.125');
  assert.equal(calcular('raiz', ['2'], 10), '1.4142135624');
  assert.equal(calcular('modulo', ['-7', '3']), '2');
  assert.equal(calcular('comparar', ['1.50', '1.5']), '1.5 = 1.5');
  assert.throws(() => calcular('division', ['1', '0']), /cero/);
  assert.throws(() => calcular('suma', ['1', 'abc']), /no es un número/);
  assert.throws(() => calcular('potencia', ['9', '10000000']), /exponente/);
});

test('2. configuración: el entorno manda y el secreto se conserva', () => {
  const env = { WICHI_HOME: temporal() };
  assert.equal(cargar(env).remoto, null);
  guardar({ remoto: { url: 'https://a.ejemplo', claveEnv: 'MI_CLAVE' }, modelo: { id: 'x/y' } }, env);
  const c = cargar({ ...env, MI_CLAVE: 'secreta' });
  assert.deepEqual([c.remoto.url, c.remoto.clave, c.remoto.usuario, c.modelo.id], ['https://a.ejemplo', 'secreta', 'opencode', 'x/y']);
  assert.equal(cargar({ ...env, WICHI_MODELO: 'z' }).modelo.id, 'z');
  assert.equal(secretoLocal(env), secretoLocal(env));
});

test('3. conector: no manda la contraseña sin cifrar y explica los fallos', async () => {
  for (const si of ['https://x.com', 'http://127.0.0.1:1', 'http://192.168.1.2', 'http://100.101.1.1', 'http://pc.cola.ts.net']) assert.ok(direccionSegura(si), si);
  for (const no of ['http://x.com', 'http://8.8.8.8', 'ftp://a']) assert.ok(!direccionSegura(no), no);
  assert.throws(() => new Conector({ url: 'http://8.8.8.8', clave: 'x' }), /HTTPS/);
  const caido = await new Conector({ url: 'http://127.0.0.1:1', clave: 'x', pausaMs: 1 }).estado();
  assert.equal(caido.estado, 'sin-red');
  const rechaza = http.createServer((_q, r) => { r.writeHead(401); r.end(); });
  await new Promise((ok) => rechaza.listen(0, '127.0.0.1', ok));
  assert.equal((await new Conector({ url: `http://127.0.0.1:${rechaza.address().port}`, clave: 'mala' }).estado()).estado, 'no-autorizado');
  rechaza.close();
});

test('4. de extremo a extremo: la orden usa la ALU con solo las herramientas mínimas', async () => {
  const m = await modelo((mensajes) => (mensajes.at(-1).role === 'tool' ? `Resultado: ${mensajes.at(-1).content}` : { herramienta: 'alu', argumentos: { operacion: 'suma', numeros: ['2', '3'] } }));
  const env = { WICHI_HOME: temporal(), WICHI_MODELO_URL: m.url };
  const r = await ejecutar(['cuánto es 2+3'], env);
  await m.cerrar();
  assert.equal(r.codigo, 0, r.stderr);
  assert.match(r.stdout, /Resultado: 5/);
  assert.deepEqual(m.visto[0].tools.map((t) => t.function.name).sort(), ['alu', 'edit', 'glob', 'grep', 'mover', 'read', 'shell', 'todo', 'webfetch', 'websearch', 'write']);
  assert.doesNotMatch(m.visto[0].messages[0].content, /AGENTS|Skills disponibles|Base de conocimiento de este agente/);
});

test('5. delegación: responde con el nodo remoto y sigue si está caído', async () => {
  const { loadConfig } = await import('../nucleo/config.js');
  const { createMotor } = await import('../nucleo/server.js');
  const remotoModelo = await modelo(() => 'Dato de la base remota: 42');
  const dir = temporal();
  const nodo = createMotor(loadConfig({ MOTOR_PASSWORD: 'contrasena-de-prueba', MOTOR_HOST: '127.0.0.1', MOTOR_PORT: '0', MOTOR_DATA: path.join(dir, 'datos'), MOTOR_WORKDIR: path.join(dir, 't'), MOTOR_NIM_BASE: remotoModelo.url, MOTOR_MCP_AUTOCONNECT: '0', NVIDIA_API_KEY: 'falsa' }));
  const url = `http://127.0.0.1:${await nodo.listen()}`;
  const local = await modelo((mensajes) => (mensajes.at(-1).role === 'tool' ? `Visto: ${mensajes.at(-1).content}` : { herramienta: 'remoto', argumentos: { tarea: 'mira mi base' } }));
  const env = { WICHI_HOME: temporal(), WICHI_MODELO_URL: local.url, WICHI_REMOTO_URL: url, WICHI_REMOTO_CLAVE: 'contrasena-de-prueba' };

  const bien = await ejecutar(['consulta mi base'], env);
  assert.equal(bien.codigo, 0, bien.stderr);
  assert.match(bien.stdout, /Dato de la base remota: 42/);

  const directo = await ejecutar(['--remoto', 'mira mi base'], env);
  assert.match(directo.stdout, /base remota: 42/);

  await nodo.close();
  const caido = await ejecutar(['consulta mi base'], env);
  assert.equal(caido.codigo, 0, caido.stderr);
  assert.match(caido.stdout, /Nodo remoto no disponible/);
  assert.equal((await ejecutar(['remoto', 'estado'], env)).codigo, 1);
  await local.cerrar();
  await remotoModelo.cerrar();
});

test('6. la orden explica qué falta y no acepta opciones desconocidas', async () => {
  const env = { WICHI_HOME: temporal(), WICHI_MODELO_URL: '' };
  assert.match((await ejecutar(['--version'], env)).stdout, /^1\.\d+\.\d+/);
  const sinClave = await ejecutar(['hola'], env);
  assert.equal(sinClave.codigo, 1);
  assert.match(sinClave.stderr, /Falta tu clave/);
  assert.equal((await ejecutar(['--nada'], env)).codigo, 2);
});

test('7. archivos: enseña el razonamiento, pregunta antes de cambiar y no sale de su carpeta', async () => {
  const { arrancar } = await import('../src/nucleo.js');
  const trabajo = temporal();
  const home = temporal();
  fs.writeFileSync(path.join(trabajo, '.env'), 'CLAVE=no-debe-verse\n');
  fs.writeFileSync(path.join(trabajo, 'notas.txt'), 'CLAVE pendiente\n');
  let pasos = [];
  const salidas = [];
  const m = await modelo((mensajes) => {
    if (mensajes.at(-1).role === 'tool') salidas.push(mensajes.at(-1).content);
    const paso = pasos.shift();
    return paso ? { razonamiento: 'voy a usar ' + paso[0], herramienta: paso[0], argumentos: paso[1] } : 'listo';
  });
  const env = { WICHI_HOME: home, WICHI_MODELO_URL: m.url };
  const nucleo = await arrancar({ config: cargar(env), env, claveNvidia: 'falsa', carpetaTrabajo: trabajo });
  const pedir = async (lista, decision) => {
    pasos = [...lista];
    const permisos = [];
    let razonado = '';
    await nucleo.conector.enviar('hazlo', {
      intervaloMs: 20,
      alRazonamiento: (t) => { razonado += t; },
      alPermiso: (p, parte) => { permisos.push([p.action, parte?.name, !!parte?.state?.input]); return decision; },
    });
    return { permisos, razonado };
  };
  try {
    const no = await pedir([['write', { path: 'a.json', content: '{}' }]], 'reject');
    assert.deepEqual(no.permisos, [['edit', 'write', true]]);
    assert.ok(!fs.existsSync(path.join(trabajo, 'a.json')), 'rechazado: no se crea');
    assert.match(no.razonado, /voy a usar write/);

    const si = await pedir([
      ['write', { path: 'a.json', content: '{"v":1}' }],
      ['edit', { path: 'a.json', oldString: '1', newString: '2' }],
      ['mover', { from: 'a.json', to: 'sub/b.json' }],
      ['shell', { command: 'echo desde-el-shell' }],
    ], 'once');
    assert.deepEqual(si.permisos.map((p) => p[0]), ['edit', 'edit', 'edit', 'shell']);
    assert.equal(fs.readFileSync(path.join(trabajo, 'sub', 'b.json'), 'utf8'), '{"v":2}');
    assert.ok(!fs.existsSync(path.join(trabajo, 'a.json')));
    assert.match(salidas.at(-1), /desde-el-shell/);

    salidas.length = 0;
    fs.writeFileSync(path.join(trabajo, 'c.txt'), 'x');
    const bloqueado = await pedir([
      ['read', { path: path.join(home, 'datos') }],
      ['read', { path: '.env' }],
      ['write', { path: '../fuera.txt', content: 'x' }],
      ['mover', { from: 'c.txt', to: 'sub/b.json' }],
      ['grep', { pattern: 'CLAVE' }],
    ], 'once');
    assert.equal(bloqueado.permisos.length, 1, 'solo el mover llega a preguntar');
    assert.match(salidas[0], /fuera de la carpeta|protegida/i);
    assert.match(salidas[1], /secretos/i);
    assert.match(salidas[2], /fuera de la carpeta/i);
    assert.match(salidas[3], /Ya existe/);
    assert.match(salidas[4], /notas\.txt/);
    assert.doesNotMatch(salidas[4], /no-debe-verse/);
  } finally {
    await nucleo.cerrar();
    await m.cerrar();
  }
});

test('8. guía: aparece con «help» y al abrir sin clave; diferencias marca solo lo que cambia', async () => {
  const { diferencias, limpiar } = await import('../src/pantalla.js');
  assert.deepEqual(diferencias('a\nb\nc', 'a\nB\nc'), { desde: 2, quitadas: ['b'], puestas: ['B'] });
  assert.equal(limpiar('a\u202eb\x1b[2Jc'), 'abc');
  const env = { WICHI_HOME: temporal(), WICHI_MODELO_URL: '' };
  for (const args of [['help'], ['--help'], []]) {
    const r = await ejecutar(args, env);
    assert.equal(r.codigo, 0, r.stderr);
    for (const orden of ['wichi clave', 'wichi estado', 'wichi remoto conectar URL', '/razonamiento']) assert.ok(r.stdout.includes(orden), `${args}: ${orden}`);
  }
  assert.match((await ejecutar([], env)).stdout, /Para empezar/);
});

test('9. actualizar: instala desde la última release y avisa si falla', async () => {
  const { actualizar, URL_PAQUETE } = await import('../src/actualizar.js');
  const correr = (status, versiones) => {
    const llamadas = [];
    const dicho = [];
    const codigo = actualizar({ ejecutar: (a) => { llamadas.push(a); return { status }; }, decir: (t) => dicho.push(t), leer: () => versiones.shift() });
    return { codigo, llamadas, dicho: dicho.join('\n') };
  };
  const nueva = correr(0, ['1.0.0', '1.1.0']);
  assert.deepEqual(nueva.llamadas, [['install', '-g', URL_PAQUETE]]);
  assert.equal(nueva.codigo, 0);
  assert.match(nueva.dicho, /ahora tienes la 1\.1\.0 \(antes 1\.0\.0\)/);
  assert.match(correr(0, ['1.1.0', '1.1.0']).dicho, /Ya tienes la última/);
  const fallo = correr(1, ['1.0.0']);
  assert.equal(fallo.codigo, 1);
  assert.match(fallo.dicho, /No se pudo actualizar/);
});

test('10. la barra: edita, reparte en filas y envía lo escrito', async () => {
  const { maquetar, pulsar, barra } = await import('../src/entrada.js');
  const e = { letras: [], cursor: 0, historial: ['anterior'], indice: 1 };
  for (const c of 'hola') pulsar(e, c, { name: c });
  pulsar(e, '', { name: 'left' });
  pulsar(e, '', { name: 'backspace' });
  assert.equal(e.letras.join(''), 'hoa');
  pulsar(e, '', { name: 'up' });
  assert.equal(e.letras.join(''), 'anterior');
  assert.equal(pulsar(e, '\r', { name: 'return' }), 'enviar');
  pulsar(e, '', { name: 'escape' });
  assert.equal(pulsar(e, '', { name: 'c', ctrl: true }), 'salir');
  assert.deepEqual(maquetar([...'abcdef'], 6, 3), { filas: ['abc', 'def', ''], pos: { fila: 2, col: 0 } });
  assert.deepEqual(maquetar([...'ab\ncd'], 3, 10), { filas: ['ab', 'cd'], pos: { fila: 1, col: 0 } });

  const { PassThrough } = await import('node:stream');
  const teclas = async (texto) => {
    const entrada = new PassThrough();
    const salida = new PassThrough();
    salida.resume();
    const escrito = barra({ entrada, salida });
    entrada.write(texto);
    return escrito;
  };
  assert.equal(await teclas('hola mundo\r'), 'hola mundo');
  assert.equal(await teclas('línea 1\rlínea 2\r'), 'línea 1\nlínea 2', 'lo pegado con varias líneas va entero');
});

test('11. adjuntos: texto e imágenes llegan al modelo y las claves no', async () => {
  const { leerAdjunto, menciones, soloRuta, paraEnviar } = await import('../src/adjuntos.js');
  const dir = temporal();
  fs.writeFileSync(path.join(dir, 'mis notas.txt'), 'el dato es 42');
  fs.writeFileSync(path.join(dir, 'foto.png'), Buffer.from('89504e470d0a1a0a', 'hex'));
  fs.writeFileSync(path.join(dir, '.env'), 'CLAVE=1');
  fs.writeFileSync(path.join(dir, 'x.bin'), Buffer.from([1, 0, 2]));
  const base = { base: dir, env: { WICHI_HOME: temporal() } };
  assert.equal(soloRuta(`"${path.join(dir, 'mis notas.txt')}"`, dir), path.join(dir, 'mis notas.txt'));
  assert.equal(soloRuta('hola', dir), null);
  assert.deepEqual(menciones('mira @foto.png y escribe a a@b.com', dir), [path.join(dir, 'foto.png')]);
  assert.throws(() => leerAdjunto('.env', base), /claves/);
  assert.throws(() => leerAdjunto('x.bin', base), /no es texto/);
  assert.throws(() => leerAdjunto('nada.txt', base), /No existe/);

  const envio = paraEnviar('resume', [leerAdjunto('mis notas.txt', base), leerAdjunto('foto.png', base)]);
  assert.match(envio.texto, /<archivo-adjunto nombre="mis notas.txt">\nel dato es 42/);
  assert.equal(envio.archivos.length, 1);

  const m = await modelo(() => 'visto');
  const env = { WICHI_HOME: temporal(), WICHI_MODELO_URL: m.url };
  const r = await ejecutar(['-a', path.join(dir, 'mis notas.txt'), 'resume el adjunto'], env);
  await m.cerrar();
  assert.equal(r.codigo, 0, r.stderr);
  assert.match(JSON.stringify(m.visto[0].messages), /el dato es 42/);
});

test('12. detener: corta la tarea y la conversación sigue sirviendo', async () => {
  const { arrancar } = await import('../src/nucleo.js');
  const trabajo = temporal();
  const home = temporal();
  let primera = true;
  const m = await modelo((mensajes) => {
    if (mensajes.at(-1).role === 'tool') return 'fin';
    if (!primera) return 'sigo aquí';
    primera = false;
    return { herramienta: 'shell', argumentos: { command: process.platform === 'win32' ? 'Start-Sleep -Seconds 30' : 'sleep 30' } };
  });
  const env = { WICHI_HOME: home, WICHI_MODELO_URL: m.url };
  const nucleo = await arrancar({ config: cargar(env), env, claveNvidia: 'falsa', carpetaTrabajo: trabajo });
  try {
    const corte = new AbortController();
    const sesion = await nucleo.conector.crearSesion();
    const t = Date.now();
    await assert.rejects(nucleo.conector.enviar('espera', { sesion, senal: corte.signal, intervaloMs: 20, alPermiso: () => { setTimeout(() => corte.abort(), 700); return 'once'; } }), /Cancelado/);
    assert.ok(Date.now() - t < 15000, 'no esperó a que el comando terminara');
    const despues = await nucleo.conector.enviar('¿sigues?', { sesion, intervaloMs: 20 });
    assert.match(despues.texto, /sigo aquí/);
  } finally {
    await nucleo.cerrar();
    await m.cerrar();
  }
});
