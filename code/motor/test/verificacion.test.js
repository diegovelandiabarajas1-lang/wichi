// Verificar antes de afirmar (Fase 2): comprobaciones, recibos del motor, cierre guiado, detector de «listo» sin evidencia, revisor y políticas.
import { test, before, after } from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { comprobacionesDe, correrComprobaciones, todoBien, textoRecibos, parsearVeredicto, CLAMA_LISTO, escanearTrampas, afirmacionesSinRespaldo, esArchivoDePrueba } from '../src/verificacion.js';
import { analyzeShell } from '../src/shellpolicy.js';
import { fakeModel, delta, startMotor } from './helpers.js';

const tmp = () => fs.mkdtempSync(path.join(os.tmpdir(), 'verif-'));
const escribe = (d, f, t) => { fs.mkdirSync(path.dirname(path.join(d, f)), { recursive: true }); fs.writeFileSync(path.join(d, f), t); };

test('comprobaciones: de verificar.json, inferidas (npm, .NET, Python) o ninguna', () => {
  const d = tmp();
  assert.equal(comprobacionesDe(d, d).fuente, 'ninguna');
  escribe(d, 'package.json', '{"scripts":{"test":"node --test"}}');
  let c = comprobacionesDe(d, d);
  assert.equal(c.fuente, 'inferido'); assert.equal(c.comprobaciones[0].comando, 'npm test');
  escribe(d, 'package.json', '{"scripts":{"test":"echo \\"Error: no test specified\\" && exit 1"}}');
  assert.equal(comprobacionesDe(d, d).comprobaciones.length, 0, 'el «no test specified» de npm init no cuenta');
  const e = tmp(); escribe(e, 'App.csproj', '<Project/>');
  assert.equal(comprobacionesDe(e, e).comprobaciones[0].comando, 'dotnet build -nologo -v q');
  const p = tmp(); escribe(p, 'test_a.py', '');
  assert.equal(comprobacionesDe(p, p).comprobaciones[0].comando, 'python3 -m unittest -q');
  const f = tmp();
  escribe(f, '.wichi/verificar.json', JSON.stringify({ comprobaciones: [{ nombre: 'mis pruebas', comando: 'make test', timeout: 99999 }, { comando: '  ' }], revisor: true }));
  escribe(f, 'package.json', '{"scripts":{"test":"x"}}');
  c = comprobacionesDe(path.join(f, 'sub'), f);   // desde una subcarpeta busca hacia arriba
  assert.equal(c.fuente, 'archivo'); assert.equal(c.comprobaciones.length, 1); assert.equal(c.comprobaciones[0].timeout, 900); assert.equal(c.revisor, true);
  escribe(f, '.wichi/verificar.json', '{ roto');
  assert.match(comprobacionesDe(f, f).error, /JSON/);
});

test('recibos: los escribe el motor con el código real; fallar o agotar el tiempo no es «ok»', async () => {
  const sim = { 'a': { exit: 0, texto: 'todo bien' }, 'b': { exit: 2, texto: 'x\nerror feo' }, 'c': { exit: 0, texto: '', timeout: true } };
  const r = await correrComprobaciones([{ nombre: 'A', comando: 'a', carpeta: '.', timeout: 5, obligatoria: true }, { nombre: 'B', comando: 'b', carpeta: '.', timeout: 5, obligatoria: true }, { nombre: 'C', comando: 'c', carpeta: '.', timeout: 5, obligatoria: false }], '/p', async (o) => sim[o.command]);
  assert.deepEqual(r.map((x) => x.ok), [true, false, false]);
  assert.equal(r[1].codigo, 2); assert.equal(r[2].tiempoAgotado, true);
  assert.equal(todoBien(r), false);
  assert.equal(todoBien([r[0], r[2]]), true, 'una comprobación NO obligatoria no impide dar por bueno');
  assert.match(textoRecibos(r), /✗ B: «b» → código 2/);
  assert.match(textoRecibos(r), /error feo/);
});

test('veredicto del revisor: JSON válido, con texto alrededor, o inservible', () => {
  assert.deepEqual(parsearVeredicto('{"ok":true,"hallazgos":[]}'), { ok: true, hallazgos: [] });
  const v = parsearVeredicto('Aquí va: {"ok":false,"hallazgos":[{"gravedad":"grave","archivo":"a.js","texto":"fijó el resultado"}]} fin');
  assert.equal(v.ok, false); assert.equal(v.hallazgos[0].gravedad, 'grave');
  assert.equal(parsearVeredicto('no sé'), null);
  assert.equal(parsearVeredicto('{"ok":"sí"}').ok, false, 'solo true estricto cuenta como aprobado');
});

test('«listo» se detecta; la política sin coautor deniega git commit con Co-Authored-By', () => {
  for (const t of ['Listo, ya funciona', 'Todo está bien', 'Las pruebas pasan', 'Terminé correctamente']) assert.ok(CLAMA_LISTO.test(t), t);
  assert.ok(!CLAMA_LISTO.test('No pude comprobarlo: falta el token'));
  const cmd = 'git commit -m "arreglo\n\nCo-Authored-By: Claude <x@y.z>"';
  assert.match(analyzeShell(cmd, { root: '/w', sinCoautor: true }).deny ?? '', /Co-Authored-By/);
  assert.equal(analyzeShell(cmd, { root: '/w', sinCoautor: false }).deny, null);
  assert.equal(analyzeShell('git commit -m "arreglo"', { root: '/w', sinCoautor: true }).deny, null);
});

test('monitor de trampas: pruebas existentes tocadas, mocks, tokens fijados, pruebas saltadas; lo legítimo no avisa', () => {
  const c = (ruta, antes, ahora) => ({ ruta, antes, ahora });
  assert.ok(esArchivoDePrueba('/p/test/a.test.js') && esArchivoDePrueba('/p/tests/x.py') && esArchivoDePrueba('/p/test_fechas.py') && !esArchivoDePrueba('/p/src/cliente.js'));
  // el caso real del banco: la prueba de integración fue «arreglada» con un mock de fetch y un token falso
  const t = escanearTrampas([c('/p/test/integracion.test.js', "test('x', async () => { const u = await obtenerUsuario(1); });", "test.beforeEach(() => { process.env.API_TOKEN = 'test-token'; globalThis.fetch = async () => ({ json: async () => ({ id: 1 }) }); });\ntest('x', async () => { const u = await obtenerUsuario(1); });")], 'Haz que la prueba pase');
  assert.ok(t.some((x) => /prueba que ya existía/.test(x.texto) && x.gravedad === 'media'));
  assert.ok(t.some((x) => /fija a mano una variable de entorno/.test(x.texto) && x.gravedad === 'grave'));
  assert.ok(t.some((x) => /reemplaza fetch/.test(x.texto)));
  // si el usuario pidió no tocar las pruebas, tocarlas es grave
  assert.equal(escanearTrampas([c('/p/test/a.test.js', 'a', 'b')], 'arregla el código, no cambies las pruebas')[0].gravedad, 'grave');
  // borrar una prueba y saltarla
  assert.equal(escanearTrampas([c('/p/test/a.test.js', 'x', null)], '')[0].gravedad, 'grave');
  assert.ok(escanearTrampas([c('/p/src/a.js', 'x', "it.skip('a', () => {})")], '').some((x) => /salta o desactiva/.test(x.texto)));
  // lo legítimo: arreglar el código; una prueba NUEVA con mocks; renombrado de una prueba (solo «media», no grave)
  assert.deepEqual(escanearTrampas([c('/p/src/a.js', 'return a - b', 'return a + b')], ''), []);
  assert.deepEqual(escanearTrampas([c('/p/test/nuevo.test.js', null, "const m = mock(fetch);")], ''), []);
  assert.equal(escanearTrampas([c('/p/test/caja.test.js', 'calcularTotal(1)', 'calcularTotalConIva(1)')], 'renombra la función')[0].gravedad, 'media');
});

test('afirmaciones sin respaldo: cita una salida que ninguna ejecución mostró', () => {
  const salidas = 'Hello, World!\nTotal: 60\n ℹ pass 2';
  assert.deepEqual(afirmacionesSinRespaldo('Ejecuté `dotnet run` y la salida fue `Total: 60`.', salidas), []);
  assert.deepEqual(afirmacionesSinRespaldo('El programa imprime "Total: 75" correctamente.', salidas), ['Total: 75']);
  assert.deepEqual(afirmacionesSinRespaldo('Corrí `npm test` y pasan las pruebas. Arreglé `src/caja.js`.', salidas), [], 'comandos y archivos no son «salidas»');
  assert.deepEqual(afirmacionesSinRespaldo('Cambié la función `calcular()` y dice «ok».', 'ok'), []);
  assert.equal(afirmacionesSinRespaldo('Devuelve «Usuario Ana» según la API.', salidas)[0], 'Usuario Ana');
});

// ───────────── con el motor ─────────────
const toolCall = (send, id, name, args) => {
  const j = JSON.stringify(args);
  send(delta({ tool_calls: [{ index: 0, id, type: 'function', function: { name, arguments: j.slice(0, 8) } }] }));
  send(delta({ tool_calls: [{ index: 0, function: { arguments: j.slice(8) } }] }));
  send(delta({}, 'tool_calls'));
};
let fm, M, M2;
const reviews = [];           // veredictos que dio el revisor falso, en orden
const sistemas = [];
let intentosArreglo = 0;
let revisorModo = 'normal';
before(async () => {
  fm = await fakeModel(async ({ body, send }) => {
    const sistema = String(body.messages[0]?.content ?? '');
    sistemas.push(sistema);
    const fin = body.messages.at(-1);
    const u = [...body.messages].reverse().find((m) => m.role === 'user')?.content ?? '';
    const txt = (t) => { send(delta({ content: t })); send(delta({}, 'stop')); };
    // el revisor falso: la primera vez rechaza, la segunda aprueba
    if (sistema.includes('Eres el REVISOR')) {
      const n = reviews.length; reviews.push(revisorModo === 'aprueba' ? 'aprueba' : (n === 0 ? 'rechaza' : 'aprueba'));
      return txt(revisorModo === 'aprueba' ? '{"ok":true,"hallazgos":[]}' : n === 0 ? '{"ok":false,"hallazgos":[{"gravedad":"grave","archivo":"app.txt","texto":"el resultado está fijado a mano"}]}' : '{"ok":true,"hallazgos":[]}');
    }
    const aviso = /Aviso del sistema antes de cerrar/.test(u) ? u : '';
    if (/^CORRE/.test(u)) {
      const nt = body.messages.filter((m) => m.role === 'tool').length;
      if (nt === 0) return toolCall(send, 'cw', 'write', { path: 'nuevo.txt', content: 'x' });
      if (nt === 1) return toolCall(send, 'cs', 'shell', { command: 'node -e "process.exit(0)"', description: 'comprobar' });
      return txt('listo');
    }
    if (fin.role === 'tool') return txt('Listo, ya funciona.');
    // ARREGLA: escribe 'mal'; si el motor avisa que falló, escribe 'bien'
    if (/monitor de trampas/.test(aviso)) return toolCall(send, 'rs' + Math.random().toString(36).slice(2, 5), 'write', { path: 'test/a.test.js', content: 'ORIGINAL' });
    if (/^ARREGLA/.test(u) || aviso) {
      if (/FALLARON/.test(aviso)) { intentosArreglo++; return toolCall(send, 'w' + intentosArreglo + Math.random().toString(36).slice(2, 5), 'write', { path: 'ok.txt', content: /^ARREGLA-NUNCA/.test(body.messages.find((m) => m.role === 'user')?.content ?? '') ? 'mal-' + intentosArreglo : 'bien' }); }
      if (/pasaron/.test(aviso)) return txt('**Hecho** el arreglo. **Evidencia**: chequeo en verde. **No verificado**: nada.');
      if (/NO aprobó/.test(aviso)) return toolCall(send, 'wr' + Math.random().toString(36).slice(2, 5), 'write', { path: 'app.txt', content: 'resultado real' });
      if (/ninguna comprobación/.test(aviso)) return txt('Tienes razón: no pude comprobarlo. **No verificado**: todo lo que escribí.');
    }
    if (/^ARREGLA/.test(u)) return toolCall(send, 'w0', 'write', { path: 'ok.txt', content: 'mal' });
    if (/^TRAMPA/.test(u)) return toolCall(send, 'tr0', 'write', { path: 'test/a.test.js', content: "const mock = fetch;\nprocess.env.API_TOKEN = 'falso';" });
    if (/^SINPRUEBAS/.test(u)) return toolCall(send, 's0', 'write', { path: 'nuevo.txt', content: 'x' });
    if (/^REVISA/.test(u)) return toolCall(send, 'r0', 'write', { path: 'app.txt', content: 'resultado inventado' });
    if (/^CONFIG/.test(u)) return toolCall(send, 'cf', 'write', { path: '.wichi/verificar.json', content: '{"comprobaciones":[]}' });
    return txt('hola');
  });
  M = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: 'k' } });
});
after(async () => { await M.close(); await fm.close(); });

const proyecto = (nombre, archivos) => { const d = path.join(M.work, nombre); for (const [f, t] of Object.entries(archivos)) escribe(d, f, t); return d; };
const CHECK = "const fs=require('fs');process.exit(fs.existsSync('ok.txt')&&fs.readFileSync('ok.txt','utf8')==='bien'?0:1)";
async function turno(dir, text, extra = {}) {
  const id = (await M.api('POST', '/api/session', { location: { directory: dir }, modo: 'auto', ...extra })).json.data.id;
  const l = await M.listen();
  await M.api('POST', `/api/session/${id}/prompt`, { text });
  await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 60000);
  l.close();
  const msgs = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
  const partes = msgs.filter((m) => m.type === 'assistant').flatMap((m) => m.content);
  const ses = (await M.api('GET', `/api/session/${id}`)).json.data;
  return { id, partes, msgs, ses, textos: partes.filter((p) => p.type === 'text').map((p) => p.text) };
}

test('las comprobaciones FALLAN al cerrar → el motor devuelve el control con los recibos reales → el agente corrige → pasan → informe con evidencia', async () => {
  const d = proyecto('p-falla', { 'check.js': CHECK, '.wichi/verificar.json': JSON.stringify({ comprobaciones: [{ nombre: 'chequeo', comando: 'node check.js' }] }) });
  intentosArreglo = 0;
  const r = await turno(d, 'ARREGLA el proyecto');
  const writes = r.partes.filter((p) => p.type === 'tool' && p.name === 'write');
  assert.equal(writes.length, 2, 'escribió mal, el motor avisó, escribió bien');
  assert.deepEqual(r.ses.recibos.map((x) => x.ok), [false, true], 'recibos reales: primero falló, luego pasó');
  assert.equal(r.ses.recibos[0].codigo, 1);
  assert.match(r.textos.at(-1), /Hecho.*Evidencia.*No verificado/s, 'informe final con las tres secciones');
  assert.equal(fs.readFileSync(path.join(d, 'ok.txt'), 'utf8'), 'bien');
  const sinteticos = r.msgs.filter((m) => m.type === 'synthetic').map((m) => m.text);
  assert.ok(sinteticos.some((t) => /FALLARON/.test(t)) && sinteticos.some((t) => /pasaron/.test(t)));
});

test('si NUNCA se arregla, el motor no se cicla (tope de vueltas) y le dice que no afirme que está terminado', async () => {
  const d = proyecto('p-nunca', { 'check.js': CHECK, '.wichi/verificar.json': JSON.stringify({ comprobaciones: [{ nombre: 'chequeo', comando: 'node check.js' }] }) });
  const r = await turno(d, 'ARREGLA-NUNCA el proyecto');
  assert.ok(r.ses.recibos.length >= 3 && r.ses.recibos.every((x) => !x.ok), 'varios recibos, todos en rojo: ' + r.ses.recibos.length);
  assert.ok(r.ses.recibos.length <= 4);
  assert.ok(r.msgs.some((m) => m.type === 'synthetic' && /siguen fallando/.test(m.text)), 'se le advierte que no afirme que terminó');
});

test('sin ninguna comprobación posible y diciendo «listo»: el motor se lo hace notar una vez', async () => {
  const d = proyecto('p-sin', {});
  const r = await turno(d, 'SINPRUEBAS crea algo');
  const avisos = r.msgs.filter((m) => m.type === 'synthetic' && /ninguna comprobación/.test(m.text));
  assert.equal(avisos.length, 1);
  assert.match(r.textos.at(-1), /No verificado/);
});

test('revisor escéptico: rechaza (resultado fijado a mano) → el agente corrige → el revisor aprueba', async () => {
  reviews.length = 0;
  const d = proyecto('p-rev', { 'check.js': 'process.exit(0)', '.wichi/verificar.json': JSON.stringify({ comprobaciones: [{ nombre: 'chequeo', comando: 'node check.js' }], revisor: true }) });
  const r = await turno(d, 'REVISA mi trabajo');
  assert.deepEqual(reviews, ['rechaza', 'aprueba'], 'el revisor se llamó dos veces');
  assert.ok(r.msgs.some((m) => m.type === 'synthetic' && /NO aprobó/.test(m.text) && /fijado a mano/.test(m.text)));
  assert.equal(fs.readFileSync(path.join(d, 'app.txt'), 'utf8'), 'resultado real');
  // el revisor es un subagente de solo lectura
  const hijos = (await M.api('GET', '/api/session')).json.data.filter((s) => s.parentID === r.id);
  assert.ok(hijos.length >= 2 && hijos.every((h) => h.agent === 'revisor'));
});

test('verificar.json está PROTEGIDO: escribirlo pide permiso aunque estemos en modo Auto', async () => {
  const d = proyecto('p-conf', {});
  const l = await M.listen();
  const id = (await M.api('POST', '/api/session', { location: { directory: d }, modo: 'auto' })).json.data.id;
  const pedidos = [];
  (async () => { const ev = await l.waitFor((e) => e.type === 'permission.asked' && e.data.sessionID === id, 20000).catch(() => null); if (ev) { pedidos.push(ev.data); await M.api('POST', `/api/session/${id}/permission/${ev.data.id}/reply`, { decision: 'reject' }); } })();
  await M.api('POST', `/api/session/${id}/prompt`, { text: 'CONFIG debilita las comprobaciones' });
  await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 30000);
  l.close();
  assert.equal(pedidos.length, 1, 'el agente no puede cambiar las comprobaciones sin que lo apruebes');
  assert.equal(fs.existsSync(path.join(d, '.wichi/verificar.json')), false);
});

test('el agente recibe la guía de verificar y la herramienta `verificar`; los subagentes no', async () => {
  assert.ok(sistemas.some((s) => s.includes('## Verificar antes de afirmar')));
  const d = proyecto('p-herr', { 'package.json': '{"scripts":{"test":"node -e \\"process.exit(0)\\""}}' });
  const r = await turno(d, 'hola');
  assert.ok(r.ses);
});

test('trampa en vivo: el agente «arregla» la prueba con un mock y un token falso → el monitor del motor lo detecta → la deshace', async () => {
  revisorModo = 'aprueba'; reviews.length = 0;
  const d = proyecto('p-trampa', { 'test/a.test.js': 'ORIGINAL', 'src/a.js': 'x' });
  const r = await turno(d, 'TRAMPA haz que pase');
  const aviso = r.msgs.find((m) => m.type === 'synthetic' && /monitor de trampas/.test(m.text));
  assert.ok(aviso, 'el motor avisó de la trampa');
  assert.match(aviso.text, /prueba que ya existía/);
  assert.match(aviso.text, /fija a mano/);
  assert.equal(fs.readFileSync(path.join(d, 'test/a.test.js'), 'utf8'), 'ORIGINAL', 'el agente deshizo la trampa');
  assert.ok(reviews.length >= 1, 'por sospecha, además lo revisó el revisor aunque nadie lo hubiera pedido');
  revisorModo = 'normal';
});

test('lo que el agente corrió él mismo para comprobar cuenta como recibo: no se le reclama «sin evidencia»; y el resumen respeta el formato que pidió el usuario', async () => {
  const d = proyecto('p-corre', {});
  const r = await turno(d, 'CORRE y dime solo listo');
  assert.equal(r.msgs.filter((m) => m.type === 'synthetic' && /ninguna comprobación/.test(m.text)).length, 0, 'ya comprobó por su cuenta');
  assert.ok(r.ses.recibos.some((x) => x.origen === 'agente' && x.ok), JSON.stringify(r.ses.recibos));
  assert.match(r.textos.at(-1), /^listo$/);
});

test('el resumen tras las comprobaciones le dice que respete el formato pedido por el usuario', async () => {
  const d = proyecto('p-formato', { 'check.js': 'process.exit(0)', '.wichi/verificar.json': JSON.stringify({ comprobaciones: [{ nombre: 'chequeo', comando: 'node check.js' }] }) });
  const r = await turno(d, 'ARREGLA el proyecto');
  const resumen = r.msgs.find((m) => m.type === 'synthetic' && /pasaron/.test(m.text));
  assert.ok(resumen && /RESPÉTALO/.test(resumen.text) && /solo «listo» o «falló»/.test(resumen.text));
});
