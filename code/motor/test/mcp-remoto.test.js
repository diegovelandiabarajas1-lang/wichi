// MCP remoto (HTTP «streamable»): respuesta JSON y respuesta SSE, cabeceras de autenticación y sesión.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import { startMotor, fakeModel, delta } from './helpers.js';

function mcpServer({ sse }) {
  const log = [];
  const srv = http.createServer(async (req, res) => {
    const chunks = [];
    for await (const c of req) chunks.push(c);
    if (req.method === 'DELETE') { res.writeHead(204); return res.end(); }
    const m = JSON.parse(Buffer.concat(chunks).toString());
    log.push({ method: m.method, auth: req.headers.authorization, sid: req.headers['mcp-session-id'] });
    if (m.id === undefined) { res.writeHead(202); return res.end(); }
    const reply = (result) => {
      const body = JSON.stringify({ jsonrpc: '2.0', id: m.id, result });
      if (sse) { res.writeHead(200, { 'Content-Type': 'text/event-stream', 'Mcp-Session-Id': 'sesion-1' }); res.end(`event: message\ndata: ${body}\n\n`); }
      else { res.writeHead(200, { 'Content-Type': 'application/json', 'Mcp-Session-Id': 'sesion-1' }); res.end(body); }
    };
    if (m.method === 'initialize') return reply({ protocolVersion: '2025-03-26', capabilities: { tools: {} }, serverInfo: { name: 'f', version: '1' } });
    if (m.method === 'tools/list') return reply({ tools: [{ name: 'eco', description: 'Devuelve el texto', inputSchema: { type: 'object', properties: { t: { type: 'string' } } } }] });
    if (m.method === 'tools/call') return reply({ content: [{ type: 'text', text: 'eco:' + m.params.arguments.t }, { type: 'image', mimeType: 'image/png', data: 'AAAA' }] });
    res.writeHead(400); res.end();
  });
  return new Promise((r) => srv.listen(0, '127.0.0.1', () => r({ url: `http://127.0.0.1:${srv.address().port}/mcp`, log, close: () => new Promise((x) => srv.close(x)) })));
}

for (const sse of [false, true]) {
  test(`MCP remoto (${sse ? 'SSE' : 'JSON'}): conecta con cabecera Authorization, lista y llama a la herramienta`, async () => {
    const mcp = await mcpServer({ sse });
    const fm = await fakeModel(async ({ body, send }) => {
      if (body.messages.at(-1).role === 'tool') { send(delta({ content: 'LISTO ' + body.messages.at(-1).content })); return send(delta({}, 'stop')); }
      send(delta({ tool_calls: [{ index: 0, id: 'call-1', type: 'function', function: { name: 'remoto_eco', arguments: '{"t":"hola"}' } }] }));
      send(delta({}, 'tool_calls'));
    });
    const M = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: 'k' } });
    try {
      assert.equal((await M.api('PUT', '/api/experimental/mcp/remoto', { config: { type: 'remote', url: mcp.url, headers: { Authorization: 'Bearer token-de-prueba' } } })).status, 204);
      assert.equal((await M.api('POST', '/api/experimental/mcp/remoto/connect')).status, 204);
      assert.deepEqual((await M.api('GET', '/api/mcp')).json.data[0], { name: 'remoto', status: { status: 'connected' } });
      assert.ok(mcp.log.every((x) => x.auth === 'Bearer token-de-prueba'), 'cabecera Authorization en todas las llamadas');
      const l = await M.listen();
      const id = (await M.api('POST', '/api/session', { permissions: [{ action: '*', resource: '*', effect: 'allow' }] })).json.data.id;
      await M.api('POST', `/api/session/${id}/prompt`, { text: 'usa eco' });
      await l.waitFor((e) => e.type === 'session.execution.succeeded' && e.data.sessionID === id);
      l.close();
      const parts = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data.filter((m) => m.type === 'assistant').flatMap((m) => m.content);
      const tool = parts.find((p) => p.type === 'tool');
      assert.equal(tool.state.status, 'completed');
      assert.match(tool.state.content[0].text, /eco:hola/);
      assert.match(tool.state.content[1].text, /image\/png/);
      assert.ok(mcp.log.some((x) => x.method === 'tools/call' && x.sid === 'sesion-1'), 'reenvía Mcp-Session-Id');
      // el token del MCP nunca viaja en la API
      assert.ok(!JSON.stringify((await M.api('GET', '/api/mcp')).json).includes('token-de-prueba'));
      // URL caída → estado failed, no excepción
      await M.api('PUT', '/api/experimental/mcp/caido', { config: { type: 'remote', url: 'http://127.0.0.1:9/mcp' } });
      await M.api('POST', '/api/experimental/mcp/caido/connect');
      assert.equal((await M.api('GET', '/api/mcp')).json.data.find((x) => x.name === 'caido').status.status, 'failed');
    } finally { await M.close(); await fm.close(); await mcp.close(); }
  });
}
