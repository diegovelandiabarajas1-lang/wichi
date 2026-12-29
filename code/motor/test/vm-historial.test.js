// Un historial donde el agente dijo «no tengo herramientas pantalla_*» (VM apagada entonces) no debe impedirle usar la VM cuando ya está encendida.
import { test, before, after } from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import { fakeModel, delta, startMotor, sleep } from './helpers.js';

async function fakeMcp() {
  const srv = http.createServer(async (req, res) => {
    const chunks = [];
    for await (const c of req) chunks.push(c);
    const msg = JSON.parse(Buffer.concat(chunks).toString() || '{}');
    const send = (o) => { res.writeHead(200, { 'Content-Type': 'application/json', 'Mcp-Session-Id': 's1' }); res.end(JSON.stringify(o)); };
    if (msg.id === undefined) { res.writeHead(202); return res.end(); }
    if (msg.method === 'initialize') return send({ jsonrpc: '2.0', id: msg.id, result: { protocolVersion: '2025-03-26', capabilities: { tools: {} }, serverInfo: { name: 'falso', version: '0' } } });
    if (msg.method === 'tools/list') return send({ jsonrpc: '2.0', id: msg.id, result: { tools: [{ name: 'captura', description: 'Captura', inputSchema: { type: 'object', properties: {} } }] } });
    if (msg.method === 'tools/call') return send({ jsonrpc: '2.0', id: msg.id, result: { content: [{ type: 'text', text: 'Pantalla de 1280x800' }] } });
    send({ jsonrpc: '2.0', id: msg.id, error: { code: -32601, message: 'no' } });
  });
  await new Promise((r) => srv.listen(0, '127.0.0.1', r));
  return { url: `http://127.0.0.1:${srv.address().port}/mcp`, close: () => new Promise((r) => { srv.closeAllConnections?.(); srv.close(r); }) };
}

let mcp, fm, M;
const ultimos = [];   // último mensaje de usuario que vio el modelo en cada petición
before(async () => {
  mcp = await fakeMcp();
  fm = await fakeModel(async ({ body, send }) => {
    const u = [...body.messages].reverse().find((m) => m.role === 'user');
    const txt = typeof u?.content === 'string' ? u.content : JSON.stringify(u?.content);
    ultimos.push(txt);
    const hayTool = body.messages.at(-1).role === 'tool';
    if (hayTool) { send(delta({ content: 'listo, usé la VM' })); send(delta({}, 'stop')); return; }
    if (/Usa la VM/.test(txt) && /Nota del sistema/.test(txt)) {
      send(delta({ tool_calls: [{ index: 0, id: 'c1', type: 'function', function: { name: 'pantalla_captura', arguments: '{}' } }] })); send(delta({}, 'tool_calls')); return;
    }
    send(delta({ content: 'No tengo herramientas pantalla_* disponibles.' })); send(delta({}, 'stop'));
  });
  M = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: 'k', MOTOR_PANTALLA_URL: mcp.url, MOTOR_PANTALLA_TOKEN: 'token-de-prueba-123456' } });
  for (let i = 0; i < 50; i++) { const l = (await M.api('GET', '/api/mcp')).json.data; if (l.find((x) => x.name === 'pantalla')?.status.status === 'connected') break; await sleep(100); }
});
after(async () => { await M.close(); await fm.close(); await mcp.close(); });

async function turno(id, text) {
  const l = await M.listen();
  await M.api('POST', `/api/session/${id}/prompt`, { text });
  await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 30000);
  l.close();
  const msgs = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
  return msgs.filter((m) => m.type === 'assistant').flatMap((m) => m.content);
}

test('aunque el historial diga «no tengo pantalla_*», con la VM disponible el agente recibe la nota y la usa', async () => {
  const id = (await M.api('POST', '/api/session', { location: { directory: M.work }, permissions: [{ action: '*', resource: '*', effect: 'allow' }] })).json.data.id;
  const p1 = await turno(id, 'Mira todas tus tools');
  assert.match(p1.filter((p) => p.type === 'text').map((p) => p.text).join(''), /No tengo herramientas pantalla/);
  const p2 = await turno(id, 'Usa la VM');
  assert.ok(p2.some((p) => p.type === 'tool' && p.name === 'pantalla_captura' && p.state.status === 'completed'), 'debe usar la VM: ' + JSON.stringify(ultimos.slice(-2)));
  // la nota no se guarda en la conversación (solo la ve el modelo)
  const guardados = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data.filter((m) => m.type === 'user').map((m) => m.text).join('|');
  assert.ok(!/Nota del sistema/.test(guardados));
});

test('si la conversación ya usó la VM, no se repite la nota', async () => {
  const antes = ultimos.length;
  const id = (await M.api('POST', '/api/session', { location: { directory: M.work }, permissions: [{ action: '*', resource: '*', effect: 'allow' }] })).json.data.id;
  await turno(id, 'Usa la VM');                       // la usa (con nota)
  const n1 = ultimos.length;
  await turno(id, 'Gracias, ahora di algo');          // ya hay llamadas pantalla_* en el historial
  const ultimoVisto = ultimos.slice(n1).at(-1);
  assert.ok(!/Nota del sistema/.test(ultimoVisto), ultimoVisto);
  assert.ok(ultimos.length > antes);
});
