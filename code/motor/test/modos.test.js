// Modos de la conversación: Plan (solo lectura), Build (el normal: pregunta lo que no esté permitido) y Auto (ejecuta todo sin preguntar).
import { test, before, after } from 'node:test';
import assert from 'node:assert/strict';
import { fakeModel, delta, startMotor } from './helpers.js';

const toolCall = (send, id, name, args) => {
  send(delta({ tool_calls: [{ index: 0, id, type: 'function', function: { name, arguments: JSON.stringify(args).slice(0, 8) } }] }));
  send(delta({ tool_calls: [{ index: 0, function: { arguments: JSON.stringify(args).slice(8) } }] }));
  send(delta({}, 'tool_calls'));
};
const lastUser = (b) => [...b.messages].reverse().find((m) => m.role === 'user')?.content ?? '';
const lastTool = (b) => (b.messages.at(-1).role === 'tool' ? b.messages.at(-1).content : null);

let fm, M, ofrecidas = [], sistemas = [];
before(async () => {
  fm = await fakeModel(async ({ body, send }) => {
    ofrecidas.push((body.tools ?? []).map((t) => t.function.name));
    sistemas.push(String(body.messages[0]?.content ?? ''));
    const res = lastTool(body);
    if (res !== null) { send(delta({ content: 'RESULTADO: ' + res.slice(0, 300) })); send(delta({}, 'stop')); return; }
    const u = lastUser(body);
    if (u.startsWith('SHELL')) return toolCall(send, 'call-sh', 'shell', { command: 'echo hola-modo', description: 'prueba' });
    if (u.startsWith('ESCRIBE')) return toolCall(send, 'call-wr', 'write', { path: 'nota.txt', content: 'x' });
    if (u.startsWith('PROTEGIDO')) return toolCall(send, 'call-pr', 'write', { path: 'AGENTS.md', content: 'x' });
    send(delta({ content: 'hola' })); send(delta({}, 'stop'));
  });
  M = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: 'clave-falsa' } });
});
after(async () => { await M.close(); await fm.close(); });

async function crear(modo) {
  const id = (await M.api('POST', '/api/session', { location: { directory: M.work }, ...(modo ? { modo } : {}) })).json.data.id;
  return id;
}

/** Envía un mensaje; `reply` contesta los permisos que lleguen (o null: no contesta). Devuelve texto del agente, herramienta y permisos pedidos. */
async function pedir(id, text, reply = 'once') {
  const l = await M.listen();
  const pedidos = [];
  (async () => {
    for (;;) {
      const ev = await l.waitFor((e) => e.type === 'permission.asked' && e.data.sessionID === id && !pedidos.includes(e.data.id), 40000).catch(() => null);
      if (!ev) return;
      pedidos.push(ev.data.id);
      if (reply) await M.api('POST', `/api/session/${id}/permission/${ev.data.id}/reply`, { decision: reply });
    }
  })();
  await M.api('POST', `/api/session/${id}/prompt`, { text });
  await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 40000);
  const msgs = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
  const parts = msgs.filter((m) => m.type === 'assistant').flatMap((m) => m.content);
  l.close();
  return { pedidos, tool: parts.filter((p) => p.type === 'tool').at(-1), text: parts.filter((p) => p.type === 'text').map((p) => p.text).join('') };
}

test('Build (el normal): un comando sin permiso guardado PREGUNTA; si dices que sí, se ejecuta', async () => {
  const id = await crear();
  assert.equal((await M.api('GET', `/api/session/${id}`)).json.data.modo, undefined);
  const r = await pedir(id, 'SHELL', 'once');
  assert.equal(r.pedidos.length, 1, 'debe haber preguntado');
  assert.match(r.text, /hola-modo/);
});

test('Auto: ejecuta el comando SIN preguntar', async () => {
  const id = await crear('auto');
  assert.equal((await M.api('GET', `/api/session/${id}`)).json.data.modo, 'auto');
  const r = await pedir(id, 'SHELL', null);
  assert.equal(r.pedidos.length, 0, 'en Auto no debe preguntar');
  assert.match(r.text, /hola-modo/);
});

test('Auto: escribir archivos tampoco pregunta, pero un archivo PROTEGIDO (AGENTS.md) sigue preguntando', async () => {
  const id = await crear('auto');
  let r = await pedir(id, 'ESCRIBE', null);
  assert.equal(r.pedidos.length, 0);
  r = await pedir(id, 'PROTEGIDO', 'reject');
  assert.equal(r.pedidos.length, 1, 'las escrituras a archivos de configuración del agente siguen pidiendo permiso');
});

test('Plan: no se ofrecen write, edit ni shell; y si el modelo los pide igual, se rechaza sin preguntar', async () => {
  const id = await crear('plan');
  ofrecidas = []; sistemas = [];
  const r = await pedir(id, 'SHELL', null);
  assert.equal(r.pedidos.length, 0, 'no debe ni preguntar');
  assert.match(r.text, /MODO PLAN/);
  assert.ok(ofrecidas.length > 0);
  for (const lista of ofrecidas) for (const t of ['write', 'edit', 'shell', 'memoria', 'tareas']) assert.ok(!lista.includes(t), `«${t}» no debe ofrecerse en Plan`);
  assert.ok(ofrecidas[0].includes('read') && ofrecidas[0].includes('grep'), 'la lectura sí');
  assert.match(sistemas[0], /MODO PLAN ACTIVO/);
  const w = await pedir(id, 'ESCRIBE', null);
  assert.match(w.text, /MODO PLAN/);
});

test('cambiar de modo con PATCH: plan → build → auto (y se valida)', async () => {
  const id = await crear();
  assert.equal((await M.api('PATCH', `/api/session/${id}`, { modo: 'plan' })).status, 204);
  assert.equal((await M.api('GET', `/api/session/${id}`)).json.data.modo, 'plan');
  assert.equal((await M.api('PATCH', `/api/session/${id}`, { modo: 'auto' })).status, 204);
  assert.equal((await M.api('GET', `/api/session/${id}`)).json.data.modo, 'auto');
  assert.equal((await M.api('PATCH', `/api/session/${id}`, { modo: 'build' })).status, 204);
  assert.equal((await M.api('GET', `/api/session/${id}`)).json.data.modo, undefined);
  assert.equal((await M.api('PATCH', `/api/session/${id}`, { modo: 'loquesea' })).status, 400);
});

test('al pasar a Auto, lo que esperaba permiso se aprueba y sigue', async () => {
  const id = await crear();
  const l = await M.listen();
  await M.api('POST', `/api/session/${id}/prompt`, { text: 'SHELL' });
  await l.waitFor((e) => e.type === 'permission.asked' && e.data.sessionID === id, 30000);
  assert.equal((await M.api('PATCH', `/api/session/${id}`, { modo: 'auto' })).status, 204);
  await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 30000);
  const msgs = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
  const texto = msgs.filter((m) => m.type === 'assistant').flatMap((m) => m.content).filter((p) => p.type === 'text').map((p) => p.text).join('');
  l.close();
  assert.match(texto, /hola-modo/);
});
