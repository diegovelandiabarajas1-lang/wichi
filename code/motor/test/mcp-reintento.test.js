// Un servidor MCP (puente de Chrome, VM) que se enciende DESPUÉS que el motor se conecta solo antes del siguiente paso del agente.
import { test, before, after } from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import net from 'node:net';
import { fakeModel, delta, startMotor } from './helpers.js';

const puertoLibre = () => new Promise((res) => { const s = net.createServer(); s.listen(0, '127.0.0.1', () => { const p = s.address().port; s.close(() => res(p)); }); });

let puente, puerto, fm, M, vistos = [];
before(async () => {
  puerto = await puertoLibre();   // nadie escucha todavía: el motor arranca con el puente «apagado»
  fm = await fakeModel(async ({ body, send }) => { vistos.push((body.tools ?? []).map((t) => t.function.name)); send(delta({ content: 'ok' })); send(delta({}, 'stop')); });
  M = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: 'clave-falsa', MOTOR_NAVEGADOR_URL: `http://127.0.0.1:${puerto}/mcp`, MOTOR_NAVEGADOR_TOKEN: 'token-de-prueba-123456' } });
});
after(async () => { await M.close(); await fm.close(); puente?.closeAllConnections?.(); puente?.close(); });

const estado = async () => (await M.api('GET', '/api/mcp')).json.data.find((x) => x.name === 'navegador')?.status.status;
async function turno() {
  const id = (await M.api('POST', '/api/session', { location: { directory: M.work } })).json.data.id;
  const l = await M.listen();
  vistos = [];
  await M.api('POST', `/api/session/${id}/prompt`, { text: 'hola' });
  await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 40000);
  l.close();
  return vistos.flat();
}

test('con el puente apagado al arrancar, el servidor queda «failed» y el agente NO ve sus herramientas', async () => {
  assert.equal(await estado(), 'failed');
  // las herramientas MCP van «a demanda»: el agente ve `mcp_activar` solo si hay algún servidor conectado
  assert.ok(!(await turno()).includes('mcp_activar'));
});

test('al encenderse el puente después, el siguiente turno lo reconecta solo y el agente ya ve browser_*', async () => {
  puente = http.createServer(async (req, res) => {
    const chunks = [];
    for await (const c of req) chunks.push(c);
    if (req.url === '/health') { res.writeHead(200, { 'Content-Type': 'application/json' }); return res.end(JSON.stringify({ ok: true, extension: true })); }
    const msg = JSON.parse(Buffer.concat(chunks).toString() || '{}');
    const send = (o) => { res.writeHead(200, { 'Content-Type': 'application/json', 'Mcp-Session-Id': 's1' }); res.end(JSON.stringify(o)); };
    if (msg.id === undefined) { res.writeHead(202); return res.end(); }
    if (msg.method === 'initialize') return send({ jsonrpc: '2.0', id: msg.id, result: { protocolVersion: '2025-03-26', capabilities: { tools: {} }, serverInfo: { name: 'puente', version: '0' } } });
    if (msg.method === 'tools/list') return send({ jsonrpc: '2.0', id: msg.id, result: { tools: [{ name: 'browser_tabs', description: 'Pestañas', inputSchema: { type: 'object', properties: {} } }] } });
    send({ jsonrpc: '2.0', id: msg.id, error: { code: -32601, message: 'no' } });
  });
  await new Promise((r) => puente.listen(puerto, '127.0.0.1', r));
  await new Promise((r) => setTimeout(r, 16000));   // el reintento se espacia 15 s por servidor
  const herramientas = await turno();
  assert.ok(herramientas.includes('mcp_activar'), 'tools: ' + herramientas.join(','));
  assert.equal(await estado(), 'connected');
});
