// Reintentos, modelos de respaldo, poda de contexto y tiempos de espera del modelo.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import { fakeModel, delta, startMotor, sleep } from './helpers.js';
import { newMessageId } from '../src/ids.js';

async function servidor(handler) {
  const seen = [];
  const srv = http.createServer(async (req, res) => {
    const chunks = [];
    for await (const c of req) chunks.push(c);
    const body = JSON.parse(Buffer.concat(chunks).toString() || '{}');
    seen.push(body);
    if (!body.stream) { res.writeHead(200, { 'Content-Type': 'application/json' }); return res.end(JSON.stringify({ choices: [{ message: { content: 'Titulo' } }] })); }
    await handler({ body, res, n: seen.filter((x) => x.stream).length });
  });
  await new Promise((r) => srv.listen(0, '127.0.0.1', r));
  return { url: `http://127.0.0.1:${srv.address().port}/v1`, seen, close: () => new Promise((r) => { srv.closeAllConnections?.(); srv.close(r); }) };
}
const ok = (res, text = 'bien') => { res.writeHead(200, { 'Content-Type': 'text/event-stream' }); res.write('data: ' + JSON.stringify(delta({ content: text })) + '\n\n'); res.write('data: ' + JSON.stringify(delta({}, 'stop')) + '\n\n'); res.end('data: [DONE]\n\n'); };
const err = (res, code, msg = 'fallo') => { res.writeHead(code, { 'Content-Type': 'application/json' }); res.end(JSON.stringify({ error: { message: msg } })); };

async function correr(M, text, model) {
  const l = await M.listen();
  const id = (await M.api('POST', '/api/session', model ? { model } : {})).json.data.id;
  await M.api('POST', `/api/session/${id}/prompt`, { text });
  const fin = await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 30000);
  const msgs = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
  l.close();
  return { id, fin, msgs };
}

test('reintenta ante 503/429 transitorios si aún no salió nada', async () => {
  const s = await servidor(({ res, n }) => (n <= 2 ? err(res, n === 1 ? 503 : 429) : ok(res)));
  const M = await startMotor({ nimBase: s.url, env: { NVIDIA_API_KEY: 'k', MOTOR_RETRIES: '3' } });
  try {
    const r = await correr(M, 'hola');
    assert.equal(r.fin.type, 'session.execution.succeeded');
    assert.equal(s.seen.filter((x) => x.stream).length, 3);
    assert.equal(r.msgs.find((m) => m.type === 'assistant').content[0].text, 'bien');
  } finally { await M.close(); await s.close(); }
});

test('no reintenta errores del cliente (400/401) y los muestra', async () => {
  const s = await servidor(({ res }) => err(res, 401, 'clave inválida'));
  const M = await startMotor({ nimBase: s.url, env: { NVIDIA_API_KEY: 'k' } });
  try {
    const r = await correr(M, 'hola');
    assert.equal(r.fin.type, 'session.execution.failed');
    assert.equal(s.seen.filter((x) => x.stream).length, 1);
    assert.match(r.fin.data.error.message, /401.*clave inválida/);
  } finally { await M.close(); await s.close(); }
});

test('si todo falla tras los reintentos, termina con error (y sin colgarse)', async () => {
  const s = await servidor(({ res }) => err(res, 503, 'caído'));
  const M = await startMotor({ nimBase: s.url, env: { NVIDIA_API_KEY: 'k', MOTOR_RETRIES: '1' } });
  try {
    const r = await correr(M, 'hola');
    assert.equal(r.fin.type, 'session.execution.failed');
    assert.equal(s.seen.filter((x) => x.stream).length, 2);
  } finally { await M.close(); await s.close(); }
});

test('modelo de respaldo: si el principal no existe (404) usa el siguiente y lo anota en el mensaje', async () => {
  const s = await servidor(({ body, res }) => (body.model === 'malo/principal' ? err(res, 404, 'no existe') : ok(res, 'respuesta de ' + body.model)));
  const M = await startMotor({ nimBase: s.url, env: { NVIDIA_API_KEY: 'k', MOTOR_FALLBACK_MODELS: 'bueno/respaldo' } });
  try {
    const r = await correr(M, 'hola', { id: 'malo/principal', providerID: 'nvidia' });
    assert.equal(r.fin.type, 'session.execution.succeeded');
    const a = r.msgs.find((m) => m.type === 'assistant');
    assert.equal(a.content[0].text, 'respuesta de bueno/respaldo');
    assert.equal(a.model.id, 'bueno/respaldo');
  } finally { await M.close(); await s.close(); }
});

test('no reintenta si ya salió texto al cliente (evita duplicar)', async () => {
  const s = await servidor(({ res }) => { res.writeHead(200, { 'Content-Type': 'text/event-stream' }); res.write('data: ' + JSON.stringify(delta({ content: 'a medias' })) + '\n\n'); setTimeout(() => res.destroy(), 30); });
  const M = await startMotor({ nimBase: s.url, env: { NVIDIA_API_KEY: 'k', MOTOR_RETRIES: '3' } });
  try {
    const r = await correr(M, 'hola');
    assert.equal(r.fin.type, 'session.execution.failed');
    assert.equal(s.seen.filter((x) => x.stream).length, 1);
    const a = r.msgs.find((m) => m.type === 'assistant');
    assert.equal(a.content[0].text, 'a medias');
    assert.equal(a.finish, 'error');
  } finally { await M.close(); await s.close(); }
});

test('poda de contexto: resultados viejos enormes se recortan y lo último se conserva', async () => {
  const s = await servidor(({ res }) => ok(res));
  const M = await startMotor({ nimBase: s.url, env: { NVIDIA_API_KEY: 'k' } });
  try {
    const id = 'ses_' + 'abcdefgh12345678';
    const now = Date.now();
    const msgs = [];
    for (let i = 0; i < 8; i++) {
      msgs.push({ id: newMessageId(), time: { created: now + i * 10 }, type: 'user', text: 'pregunta ' + i });
      msgs.push({ id: newMessageId(), time: { created: now + i * 10 + 1, completed: now + i * 10 + 2 }, type: 'assistant', agent: 'build', model: { id: 'x/sin-catalogo', providerID: 'nvidia', variant: 'default' }, content: [{ type: 'tool', id: 'call-' + i, name: 'read', executed: false, state: { status: 'completed', input: { path: 'a' }, content: [{ type: 'text', text: 'X'.repeat(120000) }], metadata: {} }, time: { created: now, completed: now } }], finish: 'tool-calls', cost: 0, tokens: { input: 1, output: 1, reasoning: 0, cache: { read: 0, write: 0 } } });
    }
    const imp = await M.api('POST', '/api/experimental/session/import', { info: { id, model: { id: 'x/sin-catalogo', providerID: 'nvidia', variant: 'default' }, time: { created: now, updated: now }, location: { directory: M.work } }, messages: msgs });
    assert.equal(imp.status, 200);
    const l = await M.listen();
    await M.api('POST', `/api/session/${id}/prompt`, { text: 'ULTIMA PREGUNTA' });
    await l.waitFor((e) => e.type === 'session.execution.succeeded' && e.data.sessionID === id);
    l.close();
    const enviado = s.seen.filter((x) => x.stream).at(-1).messages;
    const total = enviado.reduce((n, m) => n + (m.content?.length ?? 0), 0);
    assert.ok(total < 230000, 'se envió demasiado: ' + total);
    assert.equal(enviado.at(-1).content, 'ULTIMA PREGUNTA');
    assert.equal(enviado[0].role, 'system');
    // coherencia: cada mensaje `tool` sigue a un assistant con tool_calls que lo declara
    for (let i = 0; i < enviado.length; i++) {
      if (enviado[i].role === 'tool') {
        const prev = enviado.slice(0, i).reverse().find((m) => m.role === 'assistant');
        assert.ok(prev?.tool_calls?.some((c) => c.id === enviado[i].tool_call_id), 'tool huérfano en ' + i);
      }
    }
  } finally { await M.close(); await s.close(); }
});

test('un modelo que se queda mudo no cuelga la ejecución para siempre (tiempo máximo)', async () => {
  const s = await servidor(async ({ res }) => { res.writeHead(200, { 'Content-Type': 'text/event-stream' }); res.write(': hola\n\n'); await sleep(20000); });
  const M = await startMotor({ nimBase: s.url, env: { NVIDIA_API_KEY: 'k', MOTOR_FIRST_BYTE_MS: '800', MOTOR_IDLE_MS: '800', MOTOR_RETRIES: '0' } });
  try {
    const t0 = Date.now();
    const r = await correr(M, 'hola');
    assert.equal(r.fin.type, 'session.execution.failed');
    assert.ok(Date.now() - t0 < 6000, 'tardó ' + (Date.now() - t0));
    assert.match(r.fin.data.error.message, /no respondi|dej[óo] de responder/);
  } finally { await M.close(); await s.close(); }
});
