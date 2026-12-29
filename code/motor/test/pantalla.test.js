// Escritorio virtual (servidor MCP «pantalla»): capturas como imagen para el modelo, límite de capturas, permisos y guía en el prompt.
import { test, before, after } from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import { fakeModel, delta, startMotor } from './helpers.js';

const PNG = 'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==';
const TOKEN = 'token-de-prueba-123456';

/** Servidor MCP falso con el formato del escritorio virtual: captura devuelve texto + imagen. */
async function fakeMcp() {
  const seen = [];
  const srv = http.createServer(async (req, res) => {
    const chunks = [];
    for await (const c of req) chunks.push(c);
    const msg = JSON.parse(Buffer.concat(chunks).toString() || '{}');
    seen.push({ auth: req.headers.authorization, method: msg.method, params: msg.params, sesion: req.headers['x-wichi-sesion'] });
    const send = (o) => { res.writeHead(200, { 'Content-Type': 'application/json', 'Mcp-Session-Id': 's1' }); res.end(JSON.stringify(o)); };
    if (msg.id === undefined) { res.writeHead(202); return res.end(); }
    if (msg.method === 'initialize') return send({ jsonrpc: '2.0', id: msg.id, result: { protocolVersion: '2025-03-26', capabilities: { tools: {} }, serverInfo: { name: 'falso', version: '0' } } });
    if (msg.method === 'tools/list') return send({ jsonrpc: '2.0', id: msg.id, result: { tools: [{ name: 'captura', description: 'Captura', inputSchema: { type: 'object', properties: {} } }, { name: 'clic', description: 'Clic', inputSchema: { type: 'object', properties: { x: { type: 'integer' }, y: { type: 'integer' } }, required: ['x', 'y'] } }] } });
    if (msg.method === 'tools/call') return send({ jsonrpc: '2.0', id: msg.id, result: { content: [{ type: 'text', text: 'Pantalla de 1280x800' }, { type: 'image', data: PNG, mimeType: 'image/png' }] } });
    send({ jsonrpc: '2.0', id: msg.id, error: { code: -32601, message: 'no' } });
  });
  await new Promise((r) => srv.listen(0, '127.0.0.1', r));
  return { url: `http://127.0.0.1:${srv.address().port}/mcp`, seen, close: () => new Promise((r) => { srv.closeAllConnections?.(); srv.close(r); }) };
}

const toolCall = (send, id, name, args) => {
  send(delta({ tool_calls: [{ index: 0, id, type: 'function', function: { name, arguments: JSON.stringify(args).slice(0, 2) } }] }));
  send(delta({ tool_calls: [{ index: 0, function: { arguments: JSON.stringify(args).slice(2) } }] }));
  send(delta({}, 'tool_calls'));
};

let mcpSrv, fm, M, Mno;
before(async () => {
  mcpSrv = await fakeMcp();
  // el modelo falso hace N capturas (el número va en el primer mensaje: «CAPTURAS n») y luego responde
  fm = await fakeModel(async ({ body, send }) => {
    const first = body.messages.find((m) => m.role === 'user' && typeof m.content === 'string')?.content ?? '';
    const n = Number(first.match(/^CAPTURAS (\d+)/)?.[1] ?? 0);
    const hechas = body.messages.filter((m) => m.role === 'tool').length;
    if (n && hechas < n) return toolCall(send, 'call-' + hechas + Math.random().toString(36).slice(2, 6), 'pantalla_captura', {});
    send(delta({ content: 'listo' })); send(delta({}, 'stop'));
  });
  const env = { NVIDIA_API_KEY: 'clave-falsa', MOTOR_PANTALLA_URL: mcpSrv.url, MOTOR_PANTALLA_TOKEN: TOKEN, MOTOR_VISION: '1' };
  M = await startMotor({ nimBase: fm.url, env });
  Mno = await startMotor({ nimBase: fm.url, env: { ...env, MOTOR_VISION: '0' } });
  // esperar a que el servidor MCP esté conectado
  for (const m of [M, Mno]) for (let i = 0; i < 50; i++) { const l = (await m.api('GET', '/api/mcp')).json.data; if (l.find((x) => x.name === 'pantalla')?.status.status === 'connected') break; await new Promise((r) => setTimeout(r, 100)); }
});
after(async () => { await M.close(); await Mno.close(); await fm.close(); await mcpSrv.close(); });

const ALLOW = [{ action: '*', resource: '*', effect: 'allow' }];
async function correr(motor, texto, permisos = ALLOW) {
  const l = await motor.listen();
  const id = (await motor.api('POST', '/api/session', { location: { directory: motor.work }, permissions: permisos })).json.data.id;
  const n0 = fm.seen.length;
  await motor.api('POST', `/api/session/${id}/prompt`, { text: texto });
  const fin = await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 30000);
  const msgs = (await motor.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
  l.close();
  return { id, fin, msgs, peticiones: fm.seen.slice(n0).filter((r) => r.body.stream), events: l.events };
}

test('el servidor «pantalla» se declara con variables de entorno, manda su token y expone sus herramientas', async () => {
  const lista = (await M.api('GET', '/api/mcp')).json.data;
  assert.equal(lista.find((x) => x.name === 'pantalla').status.status, 'connected');
  assert.ok(mcpSrv.seen.every((x) => x.auth === 'Bearer ' + TOKEN), 'todas las peticiones llevan el token');
  const r = await correr(M, 'CAPTURAS 0');
  const nombres = r.peticiones[0].body.tools.map((t) => t.function.name);
  assert.ok(nombres.includes('pantalla_captura') && nombres.includes('pantalla_clic'), nombres.join(','));
  assert.match(r.peticiones[0].body.messages[0].content, /Escritorio virtual/, 'la guía de uso va en el prompt');
});

test('la captura llega al modelo como imagen y se guarda en el mensaje, sin el base64 en el evento', async () => {
  const r = await correr(M, 'CAPTURAS 1');
  assert.equal(r.fin.type, 'session.execution.succeeded');
  const parte = r.msgs.filter((m) => m.type === 'assistant').flatMap((m) => m.content).find((p) => p.type === 'tool');
  assert.equal(parte.state.status, 'completed');
  assert.deepEqual(parte.state.content.map((c) => c.type), ['text', 'image']);
  assert.equal(parte.state.content[1].data, PNG);
  const ev = r.events.find((e) => e.type === 'session.tool.success' && e.data.sessionID === r.id);
  assert.deepEqual(ev.data.content[1], { type: 'image', mimeType: 'image/png', bytes: PNG.length });
  const ultima = r.peticiones.at(-1).body.messages;
  const img = ultima.filter((m) => Array.isArray(m.content) && m.content.some((p) => p.type === 'image_url'));
  assert.equal(img.length, 1);
  assert.equal(img[0].content[1].image_url.url, 'data:image/png;base64,' + PNG);
  // el mensaje de imagen va DESPUÉS del resultado de la herramienta, no entre él y su llamada
  const i = ultima.findIndex((m) => m.role === 'tool');
  assert.equal(ultima[i + 1], img[0]);
});

test('solo las 2 últimas capturas viajan como imagen; las anteriores quedan como nota', async () => {
  const r = await correr(M, 'CAPTURAS 4');
  const ultima = r.peticiones.at(-1).body.messages;
  assert.equal(ultima.filter((m) => Array.isArray(m.content) && m.content.some((p) => p.type === 'image_url')).length, 2);
  assert.equal(ultima.filter((m) => typeof m.content === 'string' && m.content.includes('captura de pantalla anterior omitida')).length, 2);
});

test('con un modelo que no ve imágenes no se manda ninguna y el modelo lo sabe', async () => {
  const r = await correr(Mno, 'CAPTURAS 1');
  const ultima = r.peticiones.at(-1).body.messages;
  assert.equal(ultima.filter((m) => Array.isArray(m.content)).length, 0);
  assert.ok(ultima.some((m) => m.role === 'tool' && m.content.includes('no recibe imágenes')));
});

test('permiso de un servidor aislado: se pregunta una vez y «siempre» cubre todas sus herramientas (pantalla/*)', async () => {
  const l = await M.listen();
  const id = (await M.api('POST', '/api/session', { location: { directory: M.work } })).json.data.id;
  await M.api('POST', `/api/session/${id}/prompt`, { text: 'CAPTURAS 1' });
  const ask = await l.waitFor((e) => e.type === 'permission.asked' && e.data.sessionID === id, 15000);
  assert.equal(ask.data.action, 'mcp');
  assert.deepEqual(ask.data.resources, ['pantalla/captura']);
  assert.deepEqual(ask.data.save, ['pantalla/*']);
  await M.api('POST', `/api/session/${id}/permission/${ask.data.id}/reply`, { decision: 'always' });
  await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 30000);
  l.close();
  // otra herramienta del mismo servidor ya no pregunta
  const guardados = (await M.api('GET', '/api/permission/saved')).json;
  assert.ok(JSON.stringify(guardados).includes('pantalla/*'));
});

test('cada conversación manda su propio id a la VM (cabecera X-Wichi-Sesion): así tiene su propia pantalla', async () => {
  const a = await correr(M, 'CAPTURAS 1');
  const b = await correr(M, 'CAPTURAS 1');
  const llamadas = mcpSrv.seen.filter((x) => x.method === 'tools/call');
  assert.ok(llamadas.some((x) => x.sesion === a.id), 'la conversación A debe mandar su id');
  assert.ok(llamadas.some((x) => x.sesion === b.id), 'la conversación B debe mandar su id');
  assert.notEqual(a.id, b.id);
  assert.ok(mcpSrv.seen.filter((x) => x.method === 'initialize' || x.method === 'tools/list').every((x) => !x.sesion), 'el id no viaja en el saludo ni en la lista de herramientas');
});
