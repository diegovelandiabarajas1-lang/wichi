// Modo Colibri: modelo local sin clave, descubierto con /v1/models; y MCP declarados en opencode.json.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { loadConfig } from '../src/config.js';
import { isColibri } from '../src/colibri.js';
import { startMotor, delta, sleep } from './helpers.js';

/** Servidor falso con el formato de `coli serve`: /v1/models (tarda en estar listo), chat en streaming sin reasoning_content. */
async function fakeColibri({ cargaMs = 0, script } = {}) {
  const t0 = Date.now();
  const seen = [];
  const srv = http.createServer(async (req, res) => {
    const chunks = [];
    for await (const c of req) chunks.push(c);
    const body = chunks.length ? JSON.parse(Buffer.concat(chunks).toString()) : {};
    seen.push({ url: req.url, auth: req.headers.authorization, body });
    if (req.url === '/v1/models') {
      if (Date.now() - t0 < cargaMs) { res.writeHead(503, { 'Content-Type': 'application/json' }); return res.end('{"error":{"message":"loading"}}'); }
      res.writeHead(200, { 'Content-Type': 'application/json' });
      return res.end(JSON.stringify({ object: 'list', data: [{ id: 'glm-5.2-q4', object: 'model' }] }));
    }
    if (req.url === '/v1/chat/completions') {
      res.writeHead(200, { 'Content-Type': 'text/event-stream' });
      const send = (o) => res.write('data: ' + JSON.stringify(o) + '\n\n');
      await script({ body, send });
      res.write('data: [DONE]\n\n');
      return res.end();
    }
    res.writeHead(404); res.end();
  });
  await new Promise((r) => srv.listen(0, '127.0.0.1', r));
  return { url: `http://127.0.0.1:${srv.address().port}/v1`, seen, close: () => new Promise((r) => { srv.closeAllConnections?.(); srv.close(r); }) };
}

const colibriCfg = { backend: 'colibri', backendKey: 'colibri', contextTokens: 8192, colibriPollMs: 30, colibriWaitMs: 8000, defaultModel: { id: '', providerID: 'colibri' } };

test('config: detección de Colibri, sin clave de NVIDIA y con límites propios', () => {
  assert.equal(isColibri({ MOTOR_BACKEND: 'colibri' }, 'http://x/v1'), true);
  assert.equal(isColibri({}, 'http://127.0.0.1:8000/v1'), true);
  assert.equal(isColibri({}, 'http://127.0.0.1:8780/v1'), false);
  assert.equal(isColibri({ MOTOR_BACKEND: 'nvidia' }, 'http://127.0.0.1:8000/v1'), false);
  const c = loadConfig({ MOTOR_NO_AUTH: '1', MOTOR_BACKEND: 'colibri', MOTOR_CONTEXT_TOKENS: '16000', MOTOR_DATA: os.tmpdir() });
  assert.equal(c.backend, 'colibri');
  assert.equal(c.nimBase, 'http://127.0.0.1:8000/v1');
  assert.equal(c.contextTokens, 16000);
  assert.equal(c.defaultModel.providerID, 'colibri');
  const n = loadConfig({ MOTOR_NO_AUTH: '1', MOTOR_DATA: os.tmpdir() });
  assert.equal(n.backend, 'nvidia');
  assert.equal(n.host, '0.0.0.0');
});

test('host: con la contraseña en un archivo se escucha solo en 127.0.0.1 (salvo MOTOR_HOST)', () => {
  const d = fs.mkdtempSync(path.join(os.tmpdir(), 'pw-'));
  const f = path.join(d, 'pw.txt');
  fs.writeFileSync(f, 'una-clave-larga-de-prueba');
  assert.equal(loadConfig({ MOTOR_PASSWORD_FILE: f, MOTOR_DATA: d }).host, '127.0.0.1');
  assert.equal(loadConfig({ MOTOR_PASSWORD_FILE: f, MOTOR_HOST: '0.0.0.0', MOTOR_DATA: d }).host, '0.0.0.0');
  assert.equal(loadConfig({ MOTOR_PASSWORD: 'una-clave-larga-de-prueba', MOTOR_DATA: d }).host, '0.0.0.0');
  fs.rmSync(d, { recursive: true, force: true });
});

test('Colibri: espera a que cargue, descubre el modelo, lo muestra y responde con herramientas sin clave de NVIDIA', async () => {
  const fc = await fakeColibri({
    cargaMs: 400,
    script: async ({ body, send }) => {
      if (body.messages.at(-1).role === 'tool') { send(delta({ content: 'Listo: ' + body.messages.at(-1).content.slice(0, 20) })); return send({ ...delta({}, 'stop'), usage: { prompt_tokens: 50, completion_tokens: 5 } }); }
      send(delta({ tool_calls: [{ index: 0, id: 'call-1', type: 'function', function: { name: 'glob', arguments: '{"pattern":"*.txt"}' } }] }));
      send(delta({}, 'tool_calls'));
    },
  });
  const M = await startMotor({ nimBase: fc.url, over: colibriCfg, setup: (w) => fs.writeFileSync(path.join(w, 'hola.txt'), 'x') });
  try {
    // antes de cargar: el modelo por defecto aún no existe
    const early = await M.api('GET', '/api/model/default');
    assert.equal(early.status, 503);
    const prov = (await M.api('GET', '/api/provider')).json.data;
    assert.equal(prov[0].id, 'colibri');
    assert.equal(prov[0].activation, 'enabled');
    const l = await M.listen();
    // el prompt se envía YA (Colibri sigue cargando): el Motor espera sin fallar
    const id = (await M.api('POST', '/api/session', {})).json.data.id;
    await M.api('POST', `/api/session/${id}/prompt`, { text: 'lista los txt' });
    await l.waitFor((e) => e.type === 'session.execution.succeeded' && e.data.sessionID === id, 15000);
    l.close();
    const models = (await M.api('GET', '/api/model')).json.data;
    assert.deepEqual(models.map((m) => m.id), ['glm-5.2-q4']);
    assert.equal(models[0].providerID, 'colibri');
    assert.equal(models[0].limit.context, 8192);
    const def = (await M.api('GET', '/api/model/default')).json.data;
    assert.equal(def.id, 'glm-5.2-q4');
    assert.equal(M.motor.cfg.defaultModel.providerID, 'colibri');
    // petición real a Colibri: modelo descubierto, clave no vacía, herramientas, sin NVIDIA
    const chats = fc.seen.filter((s) => s.url === '/v1/chat/completions');
    assert.ok(chats.length >= 2);
    assert.equal(chats[0].body.model, 'glm-5.2-q4');
    assert.match(chats[0].auth, /^Bearer \S+/);
    assert.ok(chats[0].body.tools.some((t) => t.function.name === 'glob'));
    const msgs = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
    const asst = msgs.filter((m) => m.type === 'assistant');
    assert.equal(asst[0].model.providerID, 'colibri');
    assert.equal(asst[0].model.id, 'glm-5.2-q4');
    const tool = asst.flatMap((m) => m.content).find((p) => p.type === 'tool');
    assert.equal(tool.state.status, 'completed');
    assert.match(asst.at(-1).content.find((p) => p.type === 'text').text, /Listo/);
    // el título sale del texto: no compite con el único modelo
    assert.ok(!fc.seen.some((s) => s.body?.stream === false), 'ninguna petición sin streaming (ni títulos ni calentamiento)');
    const calent = fc.seen.filter((s) => s.body?.max_tokens === 1);
    assert.ok(calent.length <= 1 && (calent[0]?.body.tools ?? []).some((t) => t.function.name === 'glob'), 'el calentamiento (max_tokens 1, con streaming) lleva las mismas herramientas');
  } finally { await M.close(); await fc.close(); }
});

test('Colibri: si el modelo de la conversación es otro (p. ej. de NVIDIA), se usa el que está cargado', async () => {
  const fc = await fakeColibri({ script: async ({ send }) => { send(delta({ content: 'ok' })); send(delta({}, 'stop')); } });
  const M = await startMotor({ nimBase: fc.url, over: colibriCfg });
  try {
    for (let i = 0; i < 100 && !M.motor.colibri.isReady; i++) await sleep(30);
    const l = await M.listen();
    const id = (await M.api('POST', '/api/session', { model: { id: 'nvidia/otro', providerID: 'nvidia' } })).json.data.id;
    await M.api('POST', `/api/session/${id}/prompt`, { text: 'hola' });
    await l.waitFor((e) => e.type === 'session.execution.succeeded');
    l.close();
    assert.equal(fc.seen.find((s) => s.url === '/v1/chat/completions').body.model, 'glm-5.2-q4');
  } finally { await M.close(); await fc.close(); }
});

test('Colibri: si no llega a cargar en el tiempo máximo, la conversación falla con un mensaje claro', async () => {
  const fc = await fakeColibri({ cargaMs: 60000, script: async () => {} });
  const M = await startMotor({ nimBase: fc.url, over: { ...colibriCfg, colibriWaitMs: 300 } });
  try {
    const l = await M.listen();
    const id = (await M.api('POST', '/api/session', {})).json.data.id;
    await M.api('POST', `/api/session/${id}/prompt`, { text: 'hola' });
    const ev = await l.waitFor((e) => /^session\.execution\.(failed|succeeded)$/.test(e.type));
    l.close();
    assert.equal(ev.type, 'session.execution.failed');
    assert.match(JSON.stringify(ev.data), /Colibri no estuvo listo/);
  } finally { await M.close(); await fc.close(); }
});

test('MCP desde archivo: opencode.json y .opencode/opencode.json de la carpeta de trabajo (local + remoto), arrancan solos', async () => {
  const seen = [];
  const mcpSrv = http.createServer(async (req, res) => {
    const chunks = [];
    for await (const c of req) chunks.push(c);
    const m = JSON.parse(Buffer.concat(chunks).toString() || '{}');
    seen.push({ method: m.method, auth: req.headers['x-prueba'] });
    res.writeHead(200, { 'Content-Type': 'application/json' });
    if (m.method === 'initialize') return res.end(JSON.stringify({ jsonrpc: '2.0', id: m.id, result: { protocolVersion: '2025-03-26', capabilities: {}, serverInfo: { name: 'r', version: '1' } } }));
    if (m.method === 'tools/list') return res.end(JSON.stringify({ jsonrpc: '2.0', id: m.id, result: { tools: [{ name: 'browser_tabs', description: 'x', inputSchema: { type: 'object', properties: {} } }] } }));
    res.end('{}');
  });
  await new Promise((r) => mcpSrv.listen(0, '127.0.0.1', r));
  const stdio = (w) => {
    const f = path.join(w, 'mcp-local.mjs');
    fs.writeFileSync(f, `import readline from 'node:readline';
const send = (o) => process.stdout.write(JSON.stringify(o) + '\\n');
readline.createInterface({ input: process.stdin }).on('line', (l) => { const m = JSON.parse(l);
  if (m.method === 'initialize') send({ jsonrpc: '2.0', id: m.id, result: { protocolVersion: '2025-03-26', capabilities: { tools: {} }, serverInfo: { name: 'a', version: '1' } } });
  else if (m.method === 'tools/list') send({ jsonrpc: '2.0', id: m.id, result: { tools: [{ name: 'suma', description: 's', inputSchema: { type: 'object', properties: { a: { type: 'number' } } } }] } });
});`);
    return f;
  };
  const M = await startMotor({
    nimBase: 'http://127.0.0.1:1/v1',
    setup: (w) => {
      fs.writeFileSync(path.join(w, 'opencode.json'), JSON.stringify({ mcp: { servers: { alu: { type: 'local', command: [process.execPath, stdio(w)], trusted: true }, malo: { type: 'local', command: 'no-es-lista' }, 'a b': { type: 'remote', url: 'http://x' } } } }));
      fs.mkdirSync(path.join(w, '.opencode'));
      fs.writeFileSync(path.join(w, '.opencode', 'opencode.json'), JSON.stringify({ mcp: { servers: { navegador: { type: 'remote', url: `http://127.0.0.1:${mcpSrv.address().port}/mcp`, headers: { 'x-prueba': 'tok' }, codemode: true } } } }));
    },
  });
  try {
    for (let i = 0; i < 400 && M.motor.mcp.tools().length < 2; i++) await sleep(50);
    assert.deepEqual(M.motor.mcp.list().map((x) => x.name).sort(), ['alu', 'navegador'], 'entradas inválidas se ignoran');
    assert.deepEqual(M.motor.mcp.tools().map((t) => t.name).sort(), ['alu_suma', 'navegador_browser_tabs']);
    assert.ok(M.motor.mcp.trusted('alu'));
    assert.equal(seen.find((s) => s.method === 'initialize').auth, 'tok');
  } finally { await M.close(); mcpSrv.close(); }
});

test('arranque: crea la carpeta de trabajo y la de datos si faltan, sin escribir fuera de ellas', async () => {
  const base = fs.mkdtempSync(path.join(os.tmpdir(), 'arr-'));
  const work = path.join(base, 'a', 'b', 'trabajo');
  const data = path.join(base, 'datos', 'x');
  const M = await startMotor({ nimBase: 'http://127.0.0.1:1/v1', over: { workdir: work, dataDir: data } });
  try {
    assert.ok(fs.statSync(work).isDirectory());
    assert.ok(fs.statSync(data).isDirectory());
    await M.api('POST', '/api/session', {});
    assert.deepEqual(fs.readdirSync(base).sort(), ['a', 'datos'], 'no aparece nada más en la carpeta padre');
  } finally { await M.close(); fs.rmSync(base, { recursive: true, force: true }); }
});
