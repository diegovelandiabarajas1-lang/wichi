// Puente de Chrome («navegador»): si su /health dice que la extensión NO está conectada, sus herramientas no se ofrecen al modelo
// (así no pierde tiempo ni pide permisos por algo que va a fallar); al conectarse la extensión, aparecen.
import { test, before, after } from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import { fakeModel, delta, startMotor } from './helpers.js';

let puente, extension = false, fm, M, vistos = [];
before(async () => {
  puente = http.createServer(async (req, res) => {
    const chunks = [];
    for await (const c of req) chunks.push(c);
    if (req.url === '/health') { res.writeHead(200, { 'Content-Type': 'application/json' }); return res.end(JSON.stringify({ ok: true, extension })); }
    const msg = JSON.parse(Buffer.concat(chunks).toString() || '{}');
    const send = (o) => { res.writeHead(200, { 'Content-Type': 'application/json', 'Mcp-Session-Id': 's1' }); res.end(JSON.stringify(o)); };
    if (msg.id === undefined) { res.writeHead(202); return res.end(); }
    if (msg.method === 'initialize') return send({ jsonrpc: '2.0', id: msg.id, result: { protocolVersion: '2025-03-26', capabilities: { tools: {} }, serverInfo: { name: 'puente', version: '0' } } });
    if (msg.method === 'tools/list') return send({ jsonrpc: '2.0', id: msg.id, result: { tools: [{ name: 'browser_tabs', description: 'Pestañas', inputSchema: { type: 'object', properties: {} } }] } });
    send({ jsonrpc: '2.0', id: msg.id, error: { code: -32601, message: 'no' } });
  });
  await new Promise((r) => puente.listen(0, '127.0.0.1', r));
  fm = await fakeModel(async ({ body, send }) => { vistos.push({ tools: (body.tools ?? []).map((t) => t.function.name), system: String(body.messages[0].content) }); send(delta({ content: 'ok' })); send(delta({}, 'stop')); });
  M = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: 'clave-falsa', MOTOR_NAVEGADOR_URL: `http://127.0.0.1:${puente.address().port}/mcp`, MOTOR_NAVEGADOR_TOKEN: 'token-de-prueba-123456', MOTOR_SALUD_MS: '50' } });
  for (let i = 0; i < 50; i++) { const l = (await M.api('GET', '/api/mcp')).json.data; if (l.find((x) => x.name === 'navegador')?.status.status === 'connected') break; await new Promise((r) => setTimeout(r, 100)); }
});
after(async () => { await M.close(); await fm.close(); puente.closeAllConnections?.(); puente.close(); });

async function turno() {
  const id = (await M.api('POST', '/api/session', { location: { directory: M.work }, permissions: [{ action: '*', resource: '*', effect: 'allow' }] })).json.data.id;
  const l = await M.listen();
  vistos = [];
  await M.api('POST', `/api/session/${id}/prompt`, { text: 'hola' });
  await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 30000);
  l.close();
  return vistos[0] ?? { tools: [], system: '' };
}

test('sin extensión conectada: las herramientas navegador_* no se ofrecen', async () => {
  extension = false;
  const t = await turno();
  assert.ok(!t.tools.some((n) => n.startsWith('navegador_')) && !/navegador/.test(t.system) && !t.tools.includes('mcp_activar'), t.tools.join(','));
  assert.ok(t.tools.includes('read'));   // lo demás sigue igual
});

test('con la extensión conectada: aparecen; y si se desconecta, vuelven a ocultarse', async () => {
  extension = true;
  await new Promise((r) => setTimeout(r, 120));
  let t = await turno();
  assert.ok(/navegador/.test(t.system) && t.tools.includes('mcp_activar'), 'el catálogo de conectores debe mencionar «navegador»');
  extension = false;
  await new Promise((r) => setTimeout(r, 120));
  t = await turno();
  assert.ok(!/navegador/.test(t.system) && !t.tools.includes('mcp_activar'));
});

test('interruptor de la app: apagar «navegador» lo oculta aunque la extensión esté conectada; encenderlo lo devuelve', async () => {
  extension = true;
  await new Promise((r) => setTimeout(r, 120));
  let r = await M.api('PUT', '/api/wichi/conectores/navegador', { activo: false });
  assert.equal(r.status, 200);
  assert.equal((await M.api('GET', '/api/wichi/conectores')).json.data.navegador.activo, false);
  let t = await turno();
  assert.ok(!/navegador/.test(t.system) && !t.tools.includes('mcp_activar'));
  await M.api('PUT', '/api/wichi/conectores/navegador', { activo: true });
  t = await turno();
  assert.ok(/navegador/.test(t.system));
  assert.equal((await M.api('PUT', '/api/wichi/conectores/no-existe', { activo: false })).status, 404);
  assert.equal((await M.api('PUT', '/api/wichi/conectores/navegador', {})).status, 400);
});
