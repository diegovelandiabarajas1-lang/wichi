// Si el modelo con visión se cae en medio de un trabajo con la VM, el respaldo debe ser OTRO modelo que vea imágenes (no uno ciego), y recibir las capturas.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import { delta, startMotor, sleep } from './helpers.js';

const PNG = 'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==';
async function fakeMcp() {
  const srv = http.createServer(async (req, res) => {
    const chunks = [];
    for await (const c of req) chunks.push(c);
    const msg = JSON.parse(Buffer.concat(chunks).toString() || '{}');
    const send = (o) => { res.writeHead(200, { 'Content-Type': 'application/json', 'Mcp-Session-Id': 's1' }); res.end(JSON.stringify(o)); };
    if (msg.id === undefined) { res.writeHead(202); return res.end(); }
    if (msg.method === 'initialize') return send({ jsonrpc: '2.0', id: msg.id, result: { protocolVersion: '2025-03-26', capabilities: { tools: {} }, serverInfo: { name: 'falso', version: '0' } } });
    if (msg.method === 'tools/list') return send({ jsonrpc: '2.0', id: msg.id, result: { tools: [{ name: 'captura', description: 'Captura', inputSchema: { type: 'object', properties: {} } }] } });
    if (msg.method === 'tools/call') return send({ jsonrpc: '2.0', id: msg.id, result: { content: [{ type: 'text', text: 'Pantalla de 1280x800' }, { type: 'image', data: PNG, mimeType: 'image/png' }] } });
    send({ jsonrpc: '2.0', id: msg.id, error: { code: -32601, message: 'no' } });
  });
  await new Promise((r) => srv.listen(0, '127.0.0.1', r));
  return { url: `http://127.0.0.1:${srv.address().port}/mcp`, close: () => new Promise((r) => { srv.closeAllConnections?.(); srv.close(r); }) };
}

test('modelo con visión caído: el respaldo con visión va PRIMERO y recibe la captura; el ciego no se usa', async () => {
  const mcp = await fakeMcp();
  const pedidos = [];   // { model, imagenes }
  const srv = http.createServer(async (req, res) => {
    const chunks = [];
    for await (const c of req) chunks.push(c);
    const body = JSON.parse(Buffer.concat(chunks).toString() || '{}');
    if (!body.stream) { res.writeHead(200, { 'Content-Type': 'application/json' }); return res.end(JSON.stringify({ choices: [{ message: { content: 'Titulo' } }] })); }
    const imagenes = body.messages.filter((m) => Array.isArray(m.content) && m.content.some((p) => p.type === 'image_url')).length;
    pedidos.push({ model: body.model, imagenes });
    const principal = body.model.includes('principal-vl');
    if (principal && pedidos.filter((p) => p.model === body.model).length > 1) { res.writeHead(503, { 'Content-Type': 'application/json' }); return res.end(JSON.stringify({ error: { message: 'caído' } })); }
    res.writeHead(200, { 'Content-Type': 'text/event-stream' });
    const send = (o) => res.write('data: ' + JSON.stringify(o) + '\n\n');
    if (principal) {
      send(delta({ tool_calls: [{ index: 0, id: 'c1', type: 'function', function: { name: 'pantalla_captura', arguments: '{}' } }] }));
      send(delta({}, 'tool_calls'));
    } else { send(delta({ content: `respondió ${body.model} con ${imagenes} captura(s)` })); send(delta({}, 'stop')); }
    res.write('data: [DONE]\n\n'); res.end();
  });
  await new Promise((r) => srv.listen(0, '127.0.0.1', r));
  const M = await startMotor({ nimBase: `http://127.0.0.1:${srv.address().port}/v1`, env: { NVIDIA_API_KEY: 'k', MOTOR_RETRIES: '0', MOTOR_PANTALLA_URL: mcp.url, MOTOR_PANTALLA_TOKEN: 'token-de-prueba-123456',
    MOTOR_FALLBACK_MODELS: 'nvidia/ciego-texto,nvidia/respaldo-omni' } });
  try {
    for (let i = 0; i < 50; i++) { const l = (await M.api('GET', '/api/mcp')).json.data; if (l.find((x) => x.name === 'pantalla')?.status.status === 'connected') break; await sleep(100); }
    const l = await M.listen();
    const id = (await M.api('POST', '/api/session', { model: { id: 'nvidia/principal-vl-120b', providerID: 'nvidia' }, permissions: [{ action: '*', resource: '*', effect: 'allow' }] })).json.data.id;
    await M.api('POST', `/api/session/${id}/prompt`, { text: 'mira la pantalla' });
    await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 30000);
    l.close();
    const msgs = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
    const texto = msgs.filter((m) => m.type === 'assistant').flatMap((m) => m.content).filter((p) => p.type === 'text').map((p) => p.text).join(' ');
    assert.match(texto, /respondió nvidia\/respaldo-omni con 1 captura/, texto + ' ' + JSON.stringify(pedidos));
    assert.ok(!pedidos.some((p) => p.model === 'nvidia/ciego-texto'), 'el modelo sin visión no debe usarse mientras haya uno con visión: ' + JSON.stringify(pedidos));
  } finally { await M.close(); srv.closeAllConnections?.(); srv.close(); await mcp.close(); }
});

test('si SOLO quedan modelos sin visión, el respaldo recibe una nota en vez de las imágenes (no se le mandan capturas)', async () => {
  const mcp = await fakeMcp();
  const pedidos = [];
  const srv = http.createServer(async (req, res) => {
    const chunks = [];
    for await (const c of req) chunks.push(c);
    const body = JSON.parse(Buffer.concat(chunks).toString() || '{}');
    if (!body.stream) { res.writeHead(200, { 'Content-Type': 'application/json' }); return res.end(JSON.stringify({ choices: [{ message: { content: 'Titulo' } }] })); }
    const imagenes = body.messages.filter((m) => Array.isArray(m.content) && m.content.some((p) => p.type === 'image_url')).length;
    pedidos.push({ model: body.model, imagenes });
    const principal = body.model.includes('principal-vl');
    if (principal && pedidos.filter((p) => p.model === body.model).length > 1) { res.writeHead(503, { 'Content-Type': 'application/json' }); return res.end(JSON.stringify({ error: { message: 'caído' } })); }
    res.writeHead(200, { 'Content-Type': 'text/event-stream' });
    const send = (o) => res.write('data: ' + JSON.stringify(o) + '\n\n');
    if (principal) { send(delta({ tool_calls: [{ index: 0, id: 'c1', type: 'function', function: { name: 'pantalla_captura', arguments: '{}' } }] })); send(delta({}, 'tool_calls')); }
    else { send(delta({ content: `ciego con ${imagenes} imagen(es)` })); send(delta({}, 'stop')); }
    res.write('data: [DONE]\n\n'); res.end();
  });
  await new Promise((r) => srv.listen(0, '127.0.0.1', r));
  const M = await startMotor({ nimBase: `http://127.0.0.1:${srv.address().port}/v1`, env: { NVIDIA_API_KEY: 'k', MOTOR_RETRIES: '0', MOTOR_PANTALLA_URL: mcp.url, MOTOR_PANTALLA_TOKEN: 'token-de-prueba-123456', MOTOR_FALLBACK_MODELS: 'nvidia/ciego-texto' } });
  try {
    for (let i = 0; i < 50; i++) { const l = (await M.api('GET', '/api/mcp')).json.data; if (l.find((x) => x.name === 'pantalla')?.status.status === 'connected') break; await sleep(100); }
    const l = await M.listen();
    const id = (await M.api('POST', '/api/session', { model: { id: 'nvidia/principal-vl-120b', providerID: 'nvidia' }, permissions: [{ action: '*', resource: '*', effect: 'allow' }] })).json.data.id;
    await M.api('POST', `/api/session/${id}/prompt`, { text: 'mira la pantalla' });
    await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 30000);
    l.close();
    const ciego = pedidos.find((p) => p.model === 'nvidia/ciego-texto');
    assert.ok(ciego, 'el ciego se usó como último recurso');
    assert.equal(ciego.imagenes, 0, 'a un modelo sin visión no se le mandan imágenes');
  } finally { await M.close(); srv.closeAllConnections?.(); srv.close(); await mcp.close(); }
});
