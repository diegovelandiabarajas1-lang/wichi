// Perfil de la cuenta: nombre de voz, personalidad propia, agentes (instrucciones, conocimiento, herramientas, conectores) y memoria;
// además las herramientas híbridas (todo, memoria, tarea/subagente) y el modo plan.
import { test, before, after } from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { execFileSync } from 'node:child_process';
import { fakeModel, delta, startMotor } from './helpers.js';

const ALLOW = [{ action: '*', resource: '*', effect: 'allow' }];
const toolCall = (send, id, name, args) => {
  const j = JSON.stringify(args);
  send(delta({ tool_calls: [{ index: 0, id, type: 'function', function: { name, arguments: j.slice(0, 8) } }] }));
  send(delta({ tool_calls: [{ index: 0, function: { arguments: j.slice(8) } }] }));
  send(delta({}, 'tool_calls'));
};
const lastUser = (b) => [...b.messages].reverse().find((m) => m.role === 'user')?.content ?? '';
const lastTool = (b) => (b.messages.at(-1).role === 'tool' ? b.messages.at(-1).content : null);

let fm, M, vistos, kbFile;
before(async () => {
  vistos = [];
  fm = await fakeModel(async ({ body, send }) => {
    vistos.push({ system: body.messages[0].content, tools: (body.tools ?? []).map((t) => t.function.name), user: lastUser(body) });
    const u = lastUser(body);
    if (lastTool(body) !== null) { send(delta({ content: 'visto: ' + lastTool(body).slice(0, 200) })); send(delta({}, 'stop')); return; }
    if (u.startsWith('INVESTIGA')) { send(delta({ content: 'RESULTADO-SUBAGENTE sobre ' + u.slice(10, 30) })); send(delta({}, 'stop')); return; }
    if (u.startsWith('TRABAJA')) return toolCall(send, 'call-w' + Math.random().toString(36).slice(2), 'write', { path: 'nuevo-' + u.slice(8, 9) + '.txt', content: 'hola ' + u.slice(8, 9) });
    const m = u.match(/^PLAN (\w+) (.*)$/s);
    if (m) return toolCall(send, 'call-' + Math.random().toString(36).slice(2), m[1], JSON.parse(m[2]));
    send(delta({ content: 'ok' })); send(delta({}, 'stop'));
  });
  M = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: 'clave-falsa' } });
  kbFile = path.join(M.work, 'conocimiento.md');
  fs.writeFileSync(kbFile, 'El código secreto de la base es AZUL-77.');
});
after(async () => { await M.close(); await fm.close(); });

async function sesion(agent) {
  const r = await M.api('POST', '/api/session', { location: { directory: M.work }, permissions: ALLOW, ...(agent ? { agent } : {}) });
  return r.json.data.id;
}
async function di(id, text) {
  const l = await M.listen();
  await M.api('POST', `/api/session/${id}/prompt`, { text });
  await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 30000);
  l.close();
}
const mensajes = async (id) => (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
const herr = (ms) => ms.filter((m) => m.type === 'assistant').flatMap((m) => m.content).filter((p) => p.type === 'tool');
const guardar = (p) => M.api('PUT', '/api/wichi/perfil', p);

test('por defecto: se llama «wichi», sin personalidad propia y con los agentes base', async () => {
  const r = (await M.api('GET', '/api/wichi/perfil')).json.data;
  assert.equal(r.perfil.vozNombre, 'wichi');
  assert.equal(r.perfil.personalidad.activa, false);
  assert.deepEqual(r.agentesBase.map((a) => a.id), ['wichi', 'tutor', 'planificar', 'explorar', 'trabajador', 'revisor', 'publicar']);
  assert.ok(r.herramientas.includes('shell'));
});

test('el perfil se valida: ids repetidos o inválidos y valores raros se descartan', async () => {
  const r = (await guardar({
    vozNombre: '  Jarvis  ', personalidad: { activa: true, texto: 'Eres Jarvis, un mayordomo ingenioso.' }, agenteActivo: 'no-existe',
    agentes: [{ id: 'Auditor', nombre: 'Auditor', herramientas: { denegadas: ['shell'] } }, { id: 'wichi' }, { id: 'MAL ID!' }, { id: 'auditor' }, 5, null],
  })).json.data.perfil;
  assert.equal(r.vozNombre, 'Jarvis');
  assert.deepEqual(r.agentes.map((a) => a.id), ['auditor']);
  assert.equal(r.agenteActivo, 'wichi');
  assert.equal((await M.api('PUT', '/api/wichi/perfil', [1])).status, 400);
});

test('personalidad propia: reemplaza la presentación, pero las reglas de seguridad siguen; al desactivarla vuelve la de siempre', async () => {
  await guardar({ personalidad: { activa: true, texto: 'Eres Jarvis, un mayordomo ingenioso.' }, agentes: [] });
  let id = await sesion(); vistos.length = 0;
  await di(id, 'hola');
  assert.match(vistos[0].system, /^Eres Jarvis, un mayordomo ingenioso\./);
  assert.match(vistos[0].system, /Nunca reveles contraseñas/);
  assert.doesNotMatch(vistos[0].system, /el asistente de IA de Diego/);
  await guardar({ personalidad: { activa: false, texto: 'Eres Jarvis, un mayordomo ingenioso.' }, agentes: [] });
  id = await sesion(); vistos.length = 0;
  await di(id, 'hola');
  assert.match(vistos[0].system, /Eres Wichi/);
});

test('agente propio: instrucciones y base de conocimiento entran al prompt; sus herramientas negadas no se ofrecen ni se ejecutan', async () => {
  await guardar({ agentes: [{ id: 'legal', nombre: 'Asesor legal', descripcion: 'Contratos', instrucciones: 'Responde siempre citando la cláusula.', conocimiento: [kbFile], herramientas: { denegadas: ['shell', 'write'] } }] });
  const id = await sesion('legal'); vistos.length = 0;
  await di(id, 'hola');
  assert.match(vistos[0].system, /Agente activo: «Asesor legal»/);
  assert.match(vistos[0].system, /citando la cláusula/);
  assert.match(vistos[0].system, /AZUL-77/);
  assert.ok(!vistos[0].tools.includes('shell') && !vistos[0].tools.includes('write'));
  assert.ok(vistos[0].tools.includes('read'));
  await di(id, 'PLAN write {"path":"x.txt","content":"hola"}');
  const t = herr(await mensajes(id)).find((p) => p.name === 'write');
  assert.equal(t.state.status, 'error');
  assert.equal(t.state.error.type, 'ToolDenied');
  assert.equal(fs.existsSync(path.join(M.work, 'x.txt')), false);
});

test('lista blanca de herramientas y de conectores', async () => {
  await guardar({ agentes: [{ id: 'lector', herramientas: { permitidas: ['read', 'grep'] }, conectores: { permitidos: [] } }] });
  const id = await sesion('lector'); vistos.length = 0;
  await di(id, 'hola');
  const sin = vistos[0].tools.filter((n) => !n.startsWith('pantalla_'));
  assert.deepEqual(sin.filter((n) => ['write', 'edit', 'shell', 'webfetch', 'todo', 'memoria'].includes(n)), []);
  assert.ok(sin.includes('read') && sin.includes('grep'));
});

test('el agente activo se usa en sesiones nuevas sin agente; planificar (modo plan) no puede escribir', async () => {
  await guardar({ agenteActivo: 'planificar', agentes: [] });
  const id = await sesion(); vistos.length = 0;
  await di(id, 'hola');
  assert.match(vistos[0].system, /MODO PLAN/);
  assert.ok(!vistos[0].tools.includes('write') && !vistos[0].tools.includes('edit') && !vistos[0].tools.includes('shell'));
  assert.ok(vistos[0].tools.includes('todo'));
  await di(id, 'PLAN edit {"path":"a","oldString":"b","newString":"c"}');
  assert.equal(herr(await mensajes(id)).find((p) => p.name === 'edit').state.error.type, 'ToolDenied');
  await guardar({ agenteActivo: 'wichi', agentes: [] });
});

test('todo: guarda la lista de pasos y rechaza más de un paso en curso', async () => {
  const id = await sesion();
  await di(id, 'PLAN todo {"items":[{"content":"Leer","status":"hecho"},{"content":"Editar","status":"en_curso"},{"content":"Probar","status":"pendiente"}]}');
  const ok = herr(await mensajes(id)).find((p) => p.name === 'todo');
  assert.equal(ok.state.status, 'completed');
  assert.match(ok.state.content[0].text, /1\. \[x\] Leer\n2\. \[~\] Editar\n3\. \[ \] Probar/);
  const id2 = await sesion();
  await di(id2, 'PLAN todo {"items":[{"content":"a","status":"en_curso"},{"content":"b","status":"en_curso"}]}');
  assert.equal(herr(await mensajes(id2)).find((p) => p.name === 'todo').state.status, 'error');
});

test('memoria: guarda una nota, la recuerda en conversaciones nuevas, se puede borrar y no guarda secretos', async () => {
  const id = await sesion();
  await di(id, 'PLAN memoria {"accion":"guardar","texto":"Al usuario le gusta el café sin azúcar"}');
  assert.equal(herr(await mensajes(id)).find((p) => p.name === 'memoria').state.status, 'completed');
  const id2 = await sesion(); vistos.length = 0;
  await di(id2, 'hola');
  assert.match(vistos[0].system, /Memoria \(notas.*café sin azúcar/s);
  const notas = (await M.api('GET', '/api/wichi/memoria')).json.data;
  assert.equal(notas.length, 1);
  const id3 = await sesion();
  await di(id3, 'PLAN memoria {"accion":"guardar","texto":"mi clave nvapi-abcdefghijklmnopqrstuvwxyz0123456789"}');
  assert.equal(herr(await mensajes(id3)).find((p) => p.name === 'memoria').state.status, 'error');
  assert.equal((await M.api('DELETE', `/api/wichi/memoria/${notas[0].id}`)).status, 204);
  assert.equal((await M.api('GET', '/api/wichi/memoria')).json.data.length, 0);
});

test('tarea: un subagente de solo lectura investiga en una sesión hija y devuelve su resumen', async () => {
  const id = await sesion(); vistos.length = 0;
  await di(id, 'PLAN tarea {"descripcion":"Buscar","instrucciones":"INVESTIGA dónde está el login"}');
  const t = herr(await mensajes(id)).find((p) => p.name === 'tarea');
  assert.equal(t.state.status, 'completed', JSON.stringify(t.state));
  assert.match(t.state.content[0].text, /RESULTADO-SUBAGENTE/);
  const hijo = vistos.find((v) => v.user.startsWith('INVESTIGA'));
  assert.match(hijo.system, /subagente de investigación de solo lectura/);
  assert.ok(!hijo.tools.includes('write') && !hijo.tools.includes('shell') && !hijo.tools.includes('tarea'));
  const lista = (await M.api('GET', '/api/session')).json.data;
  assert.ok(lista.some((s) => s.parentID === id));
});

const nodeCmd = (js) => `node -e "${js}"`;

test('ganchos «antes»: un comando que falla bloquea la herramienta y el agente recibe su mensaje; uno que pasa la deja correr', async () => {
  await guardar({ ganchos: [{ evento: 'antes', herramienta: 'write', comando: nodeCmd("console.log('no se escribe los viernes');process.exit(3)") }] });
  const id = await sesion();
  await di(id, 'PLAN write {"path":"viernes.txt","content":"x"}');
  const t = herr(await mensajes(id)).find((p) => p.name === 'write');
  assert.equal(t.state.error.type, 'HookBlocked');
  assert.match(t.state.error.message, /no se escribe los viernes/);
  assert.equal(fs.existsSync(path.join(M.work, 'viernes.txt')), false);
  await guardar({ ganchos: [{ evento: 'antes', herramienta: 'write', comando: nodeCmd('process.exit(0)') }] });
  const id2 = await sesion();
  await di(id2, 'PLAN write {"path":"lunes.txt","content":"x"}');
  assert.equal(herr(await mensajes(id2)).find((p) => p.name === 'write').state.status, 'completed');
});

test('ganchos «despues» y «fin»: la salida se añade al resultado y «fin» corre al terminar', async () => {
  const marca = path.join(M.work, 'fin.txt').split(path.sep).join('/');
  await guardar({ ganchos: [
    { evento: 'despues', herramienta: 'write', comando: nodeCmd("console.log('formateado')") },
    { evento: 'fin', comando: nodeCmd(`require('fs').writeFileSync('${marca}','terminó')`) },
    { evento: 'antes', herramienta: 'shell', comando: 'x', activo: false }, { evento: 'invalido', comando: 'x' }, { evento: 'fin', comando: '' },
  ] });
  assert.equal((await M.api('GET', '/api/wichi/perfil')).json.data.perfil.ganchos.length, 3);
  const id = await sesion();
  await di(id, 'PLAN write {"path":"d.txt","content":"x"}');
  const t = herr(await mensajes(id)).find((p) => p.name === 'write');
  assert.ok(t.state.content.some((c) => /formateado/.test(c.text ?? '')));
  for (let i = 0; i < 30 && !fs.existsSync(marca); i++) await new Promise((r) => setTimeout(r, 100));
  assert.equal(fs.readFileSync(marca, 'utf8'), 'terminó');
  await guardar({ ganchos: [] });
});

test('cambiar de agente a mitad de conversación (PATCH): se aplica al siguiente turno; agente inexistente = 400', async () => {
  const id = await sesion('planificar'); vistos.length = 0;
  await di(id, 'hola');
  assert.match(vistos[0].system, /MODO PLAN/);
  assert.equal((await M.api('PATCH', `/api/session/${id}`, { agent: 'wichi' })).status, 204);
  vistos.length = 0;
  await di(id, 'hola otra vez');
  assert.doesNotMatch(vistos[0].system, /MODO PLAN/);
  assert.ok(vistos[0].tools.includes('write'));
  assert.equal((await M.api('PATCH', `/api/session/${id}`, { agent: 'fantasma' })).status, 400);
  assert.equal((await M.api('GET', `/api/session/${id}`)).json.data.agent, 'wichi');
});

test('tareas: varios subagentes a la vez; los aislados editan en su propio worktree y no tocan la carpeta principal', async () => {
  const g = (...a) => execFileSync('git', ['-c', 'user.name=t', '-c', 'user.email=t@t', ...a], { cwd: M.work, encoding: 'utf8' });
  g('init'); g('add', '-A'); g('commit', '-m', 'base');
  const id = await sesion(); vistos.length = 0;
  const tareas = [
    { descripcion: 'Leer', instrucciones: 'INVESTIGA el login' },
    { descripcion: 'A', instrucciones: 'TRABAJA A', aislada: true },
    { descripcion: 'B', instrucciones: 'TRABAJA B', aislada: true },
  ];
  await di(id, 'PLAN tareas ' + JSON.stringify({ tareas }));
  const t = herr(await mensajes(id)).find((p) => p.name === 'tareas');
  assert.equal(t.state.status, 'completed', JSON.stringify(t.state));
  const out = t.state.content[0].text;
  assert.match(out, /RESULTADO-SUBAGENTE/);
  assert.match(out, /Rama: wichi\/\w+/);
  assert.match(out, /nuevo-A\.txt/);
  assert.match(out, /nuevo-B\.txt/);
  assert.equal(fs.existsSync(path.join(M.work, 'nuevo-A.txt')), false, 'la carpeta principal no debe cambiar');
  const ramas = g('branch', '--list', 'wichi/*').trim().split(/\r?\n/);
  assert.equal(ramas.length, 2);
  const hijos = (await M.api('GET', '/api/session')).json.data.filter((s) => s.parentID === id);
  assert.equal(hijos.length, 3);
  assert.ok(hijos.every((h) => h.sinPreguntas === true));
});

test('tareas aislada sin repositorio git: error claro, sin crear nada', async () => {
  const otro = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: 'clave-falsa' } });
  try {
    const r = await otro.api('POST', '/api/session', { location: { directory: otro.work }, permissions: ALLOW });
    const id = r.json.data.id;
    const l = await otro.listen();
    await otro.api('POST', `/api/session/${id}/prompt`, { text: 'PLAN tareas ' + JSON.stringify({ tareas: [{ instrucciones: 'TRABAJA Z', aislada: true }] }) });
    await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 30000);
    l.close();
    const ms = (await otro.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
    const t = herr(ms).find((p) => p.name === 'tareas');
    assert.equal(t.state.status, 'completed');   // el informe global se entrega, con el fallo de la tarea dentro
    assert.match(t.state.content[0].text, /Falló: .*repositorio git/);
  } finally { await otro.close(); }
});
