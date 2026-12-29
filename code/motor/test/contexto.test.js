// Reducción de contexto: esquemas compactos, MCP a demanda y recorte del historial.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { compactSchema, compactTool, exposedServers, trimHistory, catalogoMcp } from '../src/contexto.js';
import { fakeModel, delta, startMotor } from './helpers.js';

test('compactSchema: quita ruido y recorta descripciones pero conserva la estructura', () => {
  const s = { $schema: 'x', type: 'object', additionalProperties: false, title: 'T', properties: { a: { type: 'string', description: 'x'.repeat(300), default: 'z', examples: ['q'] }, b: { type: 'array', items: { type: 'object', properties: { c: { type: 'number', description: 'corta' } }, required: ['c'] } } }, required: ['a'] };
  const c = compactSchema(s);
  assert.equal(c.$schema, undefined);
  assert.equal(c.additionalProperties, undefined);
  assert.equal(c.title, undefined);
  assert.equal(c.properties.a.default, undefined);
  assert.equal(c.properties.a.examples, undefined);
  assert.ok(c.properties.a.description.length <= 70);
  assert.equal(c.properties.b.items.properties.c.description, 'corta');
  assert.deepEqual(c.required, ['a']);
  assert.ok(JSON.stringify(c).length < JSON.stringify(s).length / 2);
  assert.ok(compactTool({ name: 'n', description: 'd'.repeat(500), parameters: s }).description.length <= 160);
});

test('exposedServers: por nombre en el mensaje del usuario, por uso previo o por mcp_activar', () => {
  const servers = ['alu', 'navegador'];
  const u = (t) => ({ type: 'user', text: t });
  assert.deepEqual([...exposedServers([u('hola')], servers)], []);
  assert.deepEqual([...exposedServers([u('usa la ALU para sumar')], servers)], ['alu']);
  assert.deepEqual([...exposedServers([u('abre el navegador, por favor')], servers)], ['navegador']);
  assert.deepEqual([...exposedServers([u('el alumno estudia')], servers)], [], 'no coincide por subcadena');
  const a = (name, input) => ({ type: 'assistant', content: [{ type: 'tool', name, state: { input } }] });
  assert.deepEqual([...exposedServers([u('x'), a('navegador_browser_tabs', {})], servers)], ['navegador']);
  assert.deepEqual([...exposedServers([u('x'), a('mcp_activar', { server: 'alu' })], servers)], ['alu']);
  assert.deepEqual([...exposedServers([u('x')], servers, new Set(['alu']))], ['alu']);
  assert.match(catalogoMcp([{ server: 'navegador', tools: [{ tool: 'browser_goto' }, { tool: 'browser_tabs' }] }]), /mcp_activar[\s\S]*navegador: browser_goto, browser_tabs/);
  assert.equal(catalogoMcp([]), '');
});

test('trimHistory: recorta argumentos y resultados VIEJOS; lo reciente queda intacto; el JSON sigue siendo válido', () => {
  const grande = 'X'.repeat(5000);
  const msgs = [{ role: 'system', content: 's' }];
  for (let i = 0; i < 6; i++) {
    msgs.push({ role: 'assistant', content: null, tool_calls: [{ id: 'c' + i, type: 'function', function: { name: 'write', arguments: JSON.stringify({ path: 'a.js', content: grande }) } }] });
    msgs.push({ role: 'tool', tool_call_id: 'c' + i, content: grande });
  }
  const antes = JSON.stringify(msgs).length;
  trimHistory(msgs, { recent: 4 });
  const despues = JSON.stringify(msgs).length;
  assert.ok(despues < antes / 2, `${antes} → ${despues}`);
  const viejo = JSON.parse(msgs[1].tool_calls[0].function.arguments);
  assert.equal(viejo.path, 'a.js');
  assert.match(viejo.content, /caracteres omitidos/);
  assert.match(msgs[2].content, /recortado/);
  assert.ok(msgs[2].content.startsWith('XXXX') && msgs[2].content.endsWith('XXXX'));
  // los 4 últimos no se tocan
  assert.equal(JSON.parse(msgs.at(-2).tool_calls[0].function.arguments).content, grande);
  assert.equal(msgs.at(-1).content, grande);
  // pares assistant/tool intactos
  assert.equal(msgs.filter((m) => m.role === 'tool').length, 6);
});

const mcpFalso = (dir, nombre, herramientas) => {
  const f = path.join(dir, `mcp-${nombre}.mjs`);
  const lista = JSON.stringify(herramientas.map((n) => ({ name: n, description: 'D '.repeat(200), inputSchema: { type: 'object', properties: { x: { type: 'string', description: 'p '.repeat(200) } } } })));
  fs.writeFileSync(f, `import readline from 'node:readline';
const rl = readline.createInterface({ input: process.stdin });
const send = (o) => process.stdout.write(JSON.stringify(o) + '\\n');
rl.on('line', (l) => { const m = JSON.parse(l);
  if (m.method === 'initialize') send({ jsonrpc: '2.0', id: m.id, result: { protocolVersion: '2025-03-26', capabilities: { tools: {} }, serverInfo: { name: 'f', version: '1' } } });
  else if (m.method === 'tools/list') send({ jsonrpc: '2.0', id: m.id, result: { tools: ${lista} } });
  else if (m.method === 'tools/call') send({ jsonrpc: '2.0', id: m.id, result: { content: [{ type: 'text', text: 'ok ${nombre}' }] } });
});`);
  return f;
};

test('integración: el MCP no nombrado no manda esquemas hasta que se activa; el nombrado sí, y compactos', async () => {
  const vistos = [];
  const fm = await fakeModel(async ({ body, send }) => {
    vistos.push({ tools: (body.tools ?? []).map((t) => t.function.name), sistema: body.messages[0].content, bytes: JSON.stringify(body.tools ?? []).length });
    const u = [...body.messages].reverse().find((m) => m.role === 'user')?.content ?? '';
    if (body.messages.at(-1).role === 'tool') { send(delta({ content: 'fin' })); return send(delta({}, 'stop')); }
    if (u.startsWith('ACTIVA')) { send(delta({ tool_calls: [{ index: 0, id: 'call-1', type: 'function', function: { name: 'mcp_activar', arguments: '{"server":"pesado"}' } }] })); return send(delta({}, 'tool_calls')); }
    send(delta({ content: 'ok' })); send(delta({}, 'stop'));
  });
  const M = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: 'k' } });
  try {
    const ligero = mcpFalso(M.dir, 'ligero', ['uno']);
    const pesado = mcpFalso(M.dir, 'pesado', ['p1', 'p2', 'p3']);
    for (const [n, f] of [['ligero', ligero], ['pesado', pesado]]) { await M.api('PUT', `/api/experimental/mcp/${n}`, { config: { type: 'local', command: [process.execPath, f] } }); await M.api('POST', `/api/experimental/mcp/${n}/connect`); }
    const correr = async (texto, id) => {
      const l = await M.listen();
      id ??= (await M.api('POST', '/api/session', {})).json.data.id;
      const n = l.events.length;
      await M.api('POST', `/api/session/${id}/prompt`, { text: texto });
      await l.waitFor((e) => e.type === 'session.execution.succeeded' && e.data.sessionID === id);
      l.close();
      return id;
    };
    await correr('hola sin nombrar nada');
    let v = vistos.at(-1);
    assert.ok(!v.tools.some((t) => t.startsWith('ligero_') || t.startsWith('pesado_')), 'sin nombrar: ninguno');
    assert.ok(v.tools.includes('mcp_activar'));
    assert.match(v.sistema, /NO activados[\s\S]*ligero: uno[\s\S]*pesado: p1, p2, p3/);
    const base = v.bytes;
    await correr('usa el servidor ligero');
    v = vistos.at(-1);
    assert.ok(v.tools.includes('ligero_uno') && !v.tools.includes('pesado_p1'), 'nombrado: solo ese');
    assert.match(v.sistema, /pesado: p1/);
    assert.ok(v.bytes - base < 700, 'el esquema compacto de una herramienta con 400 caracteres de descripciones pesa poco: ' + (v.bytes - base));
    // activar por llamada
    const id = await correr('ACTIVA el otro');
    const ultimos = vistos.slice(-2);
    assert.ok(!ultimos[0].tools.includes('pesado_p1'), 'antes de activar');
    assert.ok(ultimos[1].tools.includes('pesado_p1') && ultimos[1].tools.includes('pesado_p3'), 'tras mcp_activar ya están');
    const msgs = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
    const tool = msgs.filter((m) => m.type === 'assistant').flatMap((m) => m.content).find((p) => p.type === 'tool');
    assert.equal(tool.state.status, 'completed');
    assert.match(tool.state.content[0].text, /pesado_p1, pesado_p2, pesado_p3/);
    // con MOTOR_CONTEXT_TRIM=0 se manda todo
  } finally { await M.close(); await fm.close(); }
});

test('MOTOR_CONTEXT_TRIM=0 desactiva la reducción (para comparar)', async () => {
  const vistos = [];
  const fm = await fakeModel(async ({ body, send }) => { vistos.push((body.tools ?? []).map((t) => t.function.name)); send(delta({ content: 'ok' })); send(delta({}, 'stop')); });
  const M = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: 'k', MOTOR_CONTEXT_TRIM: '0' } });
  try {
    const f = mcpFalso(M.dir, 'otro', ['t1']);
    await M.api('PUT', '/api/experimental/mcp/otro', { config: { type: 'local', command: [process.execPath, f] } });
    await M.api('POST', '/api/experimental/mcp/otro/connect');
    const l = await M.listen();
    const id = (await M.api('POST', '/api/session', {})).json.data.id;
    await M.api('POST', `/api/session/${id}/prompt`, { text: 'hola' });
    await l.waitFor((e) => e.type === 'session.execution.succeeded');
    l.close();
    assert.ok(vistos.at(-1).includes('otro_t1') && !vistos.at(-1).includes('mcp_activar'));
  } finally { await M.close(); await fm.close(); }
});

test('MOTOR_DISABLE_TOOLS: las herramientas apagadas ni se ofrecen ni se ejecutan', async () => {
  const vistos = [];
  const fm = await fakeModel(async ({ body, send }) => {
    vistos.push((body.tools ?? []).map((t) => t.function.name));
    if (body.messages.at(-1).role === 'tool') { send(delta({ content: 'fin' })); return send(delta({}, 'stop')); }
    send(delta({ tool_calls: [{ index: 0, id: 'call-1', type: 'function', function: { name: 'shell', arguments: '{"command":"echo hola"}' } }] }));
    send(delta({}, 'tool_calls'));
  });
  const M = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: 'k', MOTOR_DISABLE_TOOLS: 'shell, write' } });
  try {
    const l = await M.listen();
    const id = (await M.api('POST', '/api/session', {})).json.data.id;
    await M.api('POST', `/api/session/${id}/prompt`, { text: 'ejecuta algo' });
    await l.waitFor((e) => e.type === 'session.execution.succeeded' && e.data.sessionID === id);
    l.close();
    assert.ok(vistos[0].includes('read') && !vistos[0].includes('shell') && !vistos[0].includes('write'));
    const msgs = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
    const tool = msgs.filter((m) => m.type === 'assistant').flatMap((m) => m.content).find((p) => p.type === 'tool');
    assert.equal(tool.state.status, 'error');
    assert.match(tool.state.error.message, /desactivada/);
  } finally { await M.close(); await fm.close(); }
});

test('MOTOR_FORCE_FIRST_TOOL=1: el primer paso de la ejecución pide tool_choice=required y los siguientes no', async () => {
  const vistos = [];
  const fm = await fakeModel(async ({ body, send }) => {
    vistos.push(body.tool_choice ?? null);
    if (body.messages.at(-1).role === 'tool') { send(delta({ content: 'fin' })); return send(delta({}, 'stop')); }
    send(delta({ tool_calls: [{ index: 0, id: 'call-1', type: 'function', function: { name: 'glob', arguments: '{"pattern":"*"}' } }] }));
    send(delta({}, 'tool_calls'));
  });
  const M = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: 'k', MOTOR_FORCE_FIRST_TOOL: '1' } });
  try {
    const l = await M.listen();
    const id = (await M.api('POST', '/api/session', {})).json.data.id;
    await M.api('POST', `/api/session/${id}/prompt`, { text: 'lista' });
    await l.waitFor((e) => e.type === 'session.execution.succeeded' && e.data.sessionID === id);
    l.close();
    assert.equal(vistos[0], 'required');
    assert.equal(vistos[1], null);
  } finally { await M.close(); await fm.close(); }
});
