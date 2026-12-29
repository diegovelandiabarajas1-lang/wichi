// Etapas 2 y 3: herramientas, permisos, seguridad, AGENTS.md, skills, comandos, MCP, export/import.
import { test, before, after } from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { spawnSync } from 'node:child_process';
import { fakeModel, delta, startMotor, sleep } from './helpers.js';

const ALLOW = [{ action: '*', resource: '*', effect: 'allow' }];
const toolCall = (send, id, name, args) => {
  send(delta({ tool_calls: [{ index: 0, id, type: 'function', function: { name, arguments: JSON.stringify(args).slice(0, 8) } }] }));
  send(delta({ tool_calls: [{ index: 0, function: { arguments: JSON.stringify(args).slice(8) } }] }));
  send(delta({}, 'tool_calls'));
};
const lastUser = (b) => [...b.messages].reverse().find((m) => m.role === 'user')?.content ?? '';
const lastTool = (b) => (b.messages.at(-1).role === 'tool' ? b.messages.at(-1).content : null);

let fm, M;
before(async () => {
  fm = await fakeModel(async ({ body, send }) => {
    const u = lastUser(body);
    const res = lastTool(body);
    if (res !== null) { send(delta({ content: 'RESULTADO: ' + res.slice(0, 300) })); send(delta({}, 'stop')); return; }
    const m = u.match(/^PLAN (\w+) (.*)$/s);
    if (m) return toolCall(send, 'call-' + Math.random().toString(36).slice(2), m[1], JSON.parse(m[2]));
    send(delta({ content: 'sin plan: ' + u.slice(0, 40) })); send(delta({}, 'stop'));
  });
  M = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: 'clave-falsa' } });
});
after(async () => { await M.close(); await fm.close(); });

async function ask(text, { permissions, reply } = {}) {
  const l = await M.listen();
  const id = (await M.api('POST', '/api/session', { location: { directory: M.work }, ...(permissions ? { permissions } : {}) })).json.data.id;
  const asked = [];
  const stop = (async () => {
    // contesta permisos según `reply` (función o texto)
    for (;;) {
      const ev = await l.waitFor((e) => e.type === 'permission.asked' && e.data.sessionID === id && !asked.includes(e.data.id), 60000).catch(() => null);
      if (!ev) return;
      asked.push(ev.data.id);
      if (reply) await M.api('POST', `/api/session/${id}/permission/${ev.data.id}/reply`, { decision: typeof reply === 'function' ? reply(ev.data) : reply });
    }
  })();
  await M.api('POST', `/api/session/${id}/prompt`, { text });
  const fin = await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 60000);
  const msgs = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
  const parts = msgs.filter((m) => m.type === 'assistant').flatMap((m) => m.content);
  l.close();
  void stop;
  return { id, fin, msgs, parts, tool: parts.find((p) => p.type === 'tool'), text: parts.filter((p) => p.type === 'text').map((p) => p.text).join(''), asked, events: l.events };
}

test('write: pide permiso (permission.asked), once → crea el archivo y el agente continúa', async () => {
  const r = await ask('PLAN write {"path":"hola.txt","content":"mundo"}', { reply: 'once' });
  assert.equal(r.fin.type, 'session.execution.succeeded');
  assert.equal(fs.readFileSync(path.join(M.work, 'hola.txt'), 'utf8'), 'mundo');
  assert.equal(r.tool.name, 'write');
  assert.equal(r.tool.state.status, 'completed');
  assert.deepEqual(r.tool.state.input, { path: 'hola.txt', content: 'mundo' });
  assert.match(r.tool.state.content[0].text, /Creado hola\.txt/);
  assert.ok(r.tool.time.created <= r.tool.time.ran && r.tool.time.ran <= r.tool.time.completed);
  assert.match(r.text, /^RESULTADO: Creado hola\.txt/);
  assert.equal(r.asked.length, 1);
  const ask1 = r.events.find((e) => e.type === 'permission.asked');
  assert.equal(ask1.data.action, 'edit');
  assert.deepEqual(ask1.data.resources, ['hola.txt']);
  assert.equal(ask1.data.source.type, 'tool');
  const rep = r.events.find((e) => e.type === 'permission.replied');
  assert.deepEqual([rep.data.requestID, rep.data.reply], [ask1.data.id, 'once']);
  const types = r.events.filter((e) => e.data?.sessionID === r.id).map((e) => e.type);
  for (const t of ['session.tool.input.started', 'session.tool.input.ended', 'session.tool.called', 'session.tool.success']) assert.ok(types.includes(t), 'falta ' + t);
  const asst = r.msgs.filter((m) => m.type === 'assistant');
  assert.equal(asst.length, 2, 'un mensaje por paso');
  assert.equal(asst[0].finish, 'tool-calls');
  assert.equal(asst[1].finish, 'stop');
  const ts = r.events.find((e) => e.type === 'session.tool.success');
  assert.equal(ts.data.id, r.tool.id);
});

test('write: reject → no se escribe, el error vuelve al modelo y la ejecución sigue', async () => {
  const r = await ask('PLAN write {"path":"no.txt","content":"x"}', { reply: 'reject' });
  assert.equal(fs.existsSync(path.join(M.work, 'no.txt')), false);
  assert.equal(r.tool.state.status, 'error');
  assert.equal(r.tool.state.error.type, 'PermissionRejected');
  assert.match(r.text, /^RESULTADO: Error:/);
  assert.equal(r.fin.type, 'session.execution.succeeded');
});

test('permiso «always»: se guarda, no vuelve a preguntar y se puede listar y borrar', async () => {
  const r1 = await ask('PLAN write {"path":"a1.txt","content":"1"}', { reply: 'always' });
  assert.equal(r1.asked.length, 1);
  const saved = (await M.api('GET', '/api/permission/saved')).json.data;
  assert.ok(saved.some((s) => s.action === 'edit' && s.resource === 'a1.txt'));
  const r2 = await ask('PLAN write {"path":"a1.txt","content":"2"}');
  assert.equal(r2.asked.length, 0, 'ya no pregunta');
  assert.equal(fs.readFileSync(path.join(M.work, 'a1.txt'), 'utf8'), '2');
  const sv = saved.find((s) => s.resource === 'a1.txt');
  assert.equal((await M.api('DELETE', `/api/permission/saved/${sv.id}`)).status, 204);
  assert.equal((await M.api('DELETE', `/api/permission/saved/${sv.id}`)).status, 404);
});

test('permisos pendientes: se listan y interrumpir los rechaza', async () => {
  const l = await M.listen();
  const id = (await M.api('POST', '/api/session', { location: { directory: M.work } })).json.data.id;
  await M.api('POST', `/api/session/${id}/prompt`, { text: 'PLAN shell {"command":"echo hola"}' });
  const ev = await l.waitFor((e) => e.type === 'permission.asked' && e.data.sessionID === id);
  assert.equal(ev.data.action, 'shell');
  const pend = (await M.api('GET', `/api/session/${id}/permission`)).json.data;
  assert.equal(pend.length, 1);
  assert.equal((await M.api('GET', '/api/permission/request')).json.data.some((p) => p.id === ev.data.id), true);
  assert.equal((await M.api('GET', `/api/session/${id}/permission/${ev.data.id}`)).json.data.id, ev.data.id);
  assert.equal((await M.api('POST', `/api/session/${id}/permission/${ev.data.id}/reply`, { decision: 'quizá' })).status, 400);
  assert.equal((await M.api('POST', `/api/session/${id}/permission/per_noexiste/reply`, { decision: 'once' })).status, 404);
  await M.api('POST', `/api/session/${id}/interrupt`);
  await l.waitFor((e) => e.type === 'session.execution.interrupted' && e.data.sessionID === id);
  assert.equal((await M.api('GET', `/api/session/${id}/permission`)).json.data.length, 0);
  l.close();
});

test('read/glob/grep: sin preguntar dentro de la carpeta; fuera o en secretos, no', async () => {
  fs.mkdirSync(path.join(M.work, 'src'), { recursive: true });
  fs.writeFileSync(path.join(M.work, 'src', 'a.js'), 'const uno = 1;\nconst dos = 2;\n');
  fs.writeFileSync(path.join(M.work, 'src', 'b.txt'), 'nada\n');
  fs.writeFileSync(path.join(M.work, '.env'), 'SECRETO=123\n');
  const rd = await ask('PLAN read {"path":"src/a.js"}');
  assert.equal(rd.asked.length, 0);
  assert.match(rd.tool.state.content[0].text, /1: const uno = 1;/);
  const gl = await ask('PLAN glob {"pattern":"**/*.js"}');
  assert.match(gl.tool.state.content[0].text, /src\/a\.js/);
  assert.doesNotMatch(gl.tool.state.content[0].text, /b\.txt/);
  const gr = await ask('PLAN grep {"pattern":"dos","include":"*.js"}');
  assert.match(gr.tool.state.content[0].text, /src\/a\.js:2: const dos/);
  for (const bad of ['../fuera.txt', '/etc/passwd', 'C:\\Windows\\win.ini', '.env', 'src/../../x']) {
    const r = await ask('PLAN read ' + JSON.stringify({ path: bad }));
    assert.equal(r.tool.state.status, 'error', 'debía fallar: ' + bad);
    assert.doesNotMatch(JSON.stringify(r.tool.state), /SECRETO=123/);
  }
});

test('enlaces simbólicos que salen de la carpeta se bloquean', async (t) => {
  const outside = fs.mkdtempSync(path.join(path.dirname(M.work), 'fuera-'));
  fs.writeFileSync(path.join(outside, 'secreto.txt'), 'DENTRO-DEL-OTRO-LADO');
  try { fs.symlinkSync(outside, path.join(M.work, 'enlace'), 'junction'); } catch { return t.skip('no se pueden crear enlaces aquí'); }
  const r = await ask('PLAN read {"path":"enlace/secreto.txt"}');
  assert.equal(r.tool.state.status, 'error');
  assert.doesNotMatch(JSON.stringify(r.tool.state), /DENTRO-DEL-OTRO-LADO/);
  const g = await ask('PLAN grep {"pattern":"DENTRO"}');
  assert.doesNotMatch(g.tool.state.content[0].text, /DENTRO-DEL/);
});

test('edit: reemplazo exacto, ambigüedad y no encontrado', async () => {
  fs.writeFileSync(path.join(M.work, 'e.txt'), 'uno dos uno\n');
  const bad = await ask('PLAN edit {"path":"e.txt","oldString":"uno","newString":"X"}', { reply: 'once' });
  assert.match(bad.tool.state.error.message, /aparece 2 veces/);
  const none = await ask('PLAN edit {"path":"e.txt","oldString":"zzz","newString":"X"}', { reply: 'once' });
  assert.match(none.tool.state.error.message, /no aparece/);
  const ok = await ask('PLAN edit {"path":"e.txt","oldString":"dos","newString":"2"}', { reply: 'once' });
  assert.equal(ok.tool.state.status, 'completed');
  assert.equal(fs.readFileSync(path.join(M.work, 'e.txt'), 'utf8'), 'uno 2 uno\n');
  const all = await ask('PLAN edit {"path":"e.txt","oldString":"uno","newString":"1","replaceAll":true}', { reply: 'once' });
  assert.equal(fs.readFileSync(path.join(M.work, 'e.txt'), 'utf8'), '1 2 1\n');
  assert.equal(all.tool.state.metadata.replacements, 2);
});

const hayShell = spawnSync(process.platform === 'win32' ? 'bash' : 'sh', ['-c', 'echo ok']).stdout?.toString().trim() === 'ok';

test('bash: ejecuta, devuelve código de salida, corta por tiempo y no ve las claves del Motor', { skip: !hayShell && 'sin shell' }, async () => {
  process.env.NVIDIA_API_KEY = 'nvapi-esta-clave-no-debe-verse-0123456789';
  process.env.MOTOR_PASSWORD = 'contraseña-del-motor-secreta';
  try {
    const ok = await ask('PLAN shell {"command":"echo hola; exit 3"}', { permissions: ALLOW });
    assert.match(ok.tool.state.content[0].text, /hola/);
    assert.match(ok.tool.state.content[0].text, /código de salida 3/);
    const env = await ask('PLAN shell {"command":"echo \\"[$NVIDIA_API_KEY][$MOTOR_PASSWORD]\\""}', { permissions: ALLOW, reply: 'once' }); // lleva variables: estricto, pregunta aunque haya allow-all
    assert.match(env.tool.state.content[0].text, /\[\]\[\]/);
    assert.doesNotMatch(JSON.stringify(env.msgs), /esta-clave-no-debe-verse|contraseña-del-motor/);
    const blocked = await ask('PLAN shell {"command":"printenv"}', { permissions: ALLOW });
    assert.equal(blocked.tool.state.status, 'error');
    const cred = await ask('PLAN shell {"command":"cat data/credentials.json"}', { permissions: ALLOW });
    assert.equal(cred.tool.state.status, 'error');
    const slow = await ask('PLAN shell {"command":"sleep 5","timeout":1000}', { permissions: ALLOW });
    assert.match(slow.tool.state.content[0].text, /Se cortó por superar 1000 ms/);
  } finally { delete process.env.NVIDIA_API_KEY; delete process.env.MOTOR_PASSWORD; }
});

test('regla deny en la sesión gana a todo', async () => {
  const r = await ask('PLAN shell {"command":"echo no"}', { permissions: [...ALLOW, { action: 'shell', resource: 'echo*', effect: 'deny' }] });
  assert.equal(r.tool.state.error.type, 'PermissionRejected');
  assert.equal(r.asked.length, 0);
});

test('webfetch: bloquea localhost, IP privadas, metadatos de la nube, file:// y credenciales en la URL', async () => {
  for (const u of ['http://127.0.0.1:1/', 'http://localhost/', 'http://169.254.169.254/latest/meta-data/', 'http://[::1]/', 'http://10.0.0.5/', 'http://192.168.1.1/', 'file:///etc/passwd', 'http://usuario:clave@example.com/', 'http://0.0.0.0/', 'http://2130706433/', 'http://foo.internal/']) {
    const r = await ask('PLAN webfetch ' + JSON.stringify({ url: u }), { permissions: ALLOW });
    assert.equal(r.tool.state.status, 'error', 'debía bloquear ' + u);
    assert.match(r.tool.state.error.message, /bloquead|no permitido|Solo http|inválida|No se pudo/i, u + ' → ' + r.tool.state.error.message);
  }
});

test('herramienta desconocida y argumentos rotos: error claro, no se cae', async () => {
  const r = await ask('PLAN rmrf {"x":1}');
  assert.equal(r.tool.state.error.type, 'UnknownTool');
  assert.equal(r.fin.type, 'session.execution.succeeded');
});

test('AGENTS.md, skills y comandos de la carpeta de trabajo', async () => {
  fs.mkdirSync(path.join(M.work, '.opencode', 'skills', 'mi-skill'), { recursive: true });
  fs.mkdirSync(path.join(M.work, '.opencode', 'commands'), { recursive: true });
  fs.writeFileSync(path.join(M.work, 'AGENTS.md'), 'Siempre responde con la palabra BANANA al final.');
  fs.writeFileSync(path.join(M.work, '.opencode', 'skills', 'mi-skill', 'SKILL.md'), '---\nname: mi-skill\ndescription: "Hace cosas de prueba"\n---\n\n# Mi skill\nPasos: 1, 2, 3.\n');
  fs.writeFileSync(path.join(M.work, '.opencode', 'commands', 'saluda.md'), '---\ndescription: "Saluda a alguien"\n---\nSaluda a $1 con mucho cariño. Todo: $ARGUMENTS\n');

  const cmds = (await M.api('GET', '/api/command')).json.data;
  assert.ok(cmds.some((c) => c.name === 'saluda' && c.description === 'Saluda a alguien'));
  assert.ok(cmds.some((c) => c.name === 'init'));
  const sk = (await M.api('GET', '/api/skill')).json.data;
  assert.deepEqual(sk.map((s) => [s.id, s.description]), [['mi-skill', 'Hace cosas de prueba']]);

  const r = await ask('PLAN skill {"id":"mi-skill"}');
  assert.match(r.tool.state.content[0].text, /<skill_content name="mi-skill">[\s\S]*Pasos: 1, 2, 3/);
  const sys = fm.seen.filter((x) => x.body.stream).find((x) => x.body.messages[0].content.includes('BANANA')).body.messages[0].content;
  assert.match(sys, /mi-skill: Hace cosas de prueba/);
  assert.ok(fm.seen.filter((x) => x.body.stream).at(-1).body.tools.some((t) => t.function.name === 'skill'));

  const l = await M.listen();
  const id = (await M.api('POST', '/api/session', { location: { directory: M.work } })).json.data.id;
  assert.equal((await M.api('POST', `/api/session/${id}/command`, { name: 'saluda', text: 'Ana López' })).status, 204);
  await l.waitFor((e) => e.type === 'session.execution.succeeded' && e.data.sessionID === id);
  const u = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data[0];
  assert.equal(u.text, 'Saluda a Ana con mucho cariño. Todo: Ana López');
  assert.equal((await M.api('POST', `/api/session/${id}/command`, { name: 'noexiste', text: '' })).status, 404);
  l.close();
});

test('MCP local por stdio: PUT, connect, estado, herramienta usable por el agente, DELETE', async () => {
  const srv = path.join(M.dir, 'fake-mcp.mjs');
  fs.writeFileSync(srv, `
import readline from 'node:readline';
const rl = readline.createInterface({ input: process.stdin });
const send = (o) => process.stdout.write(JSON.stringify(o) + '\\n');
rl.on('line', (l) => {
  const m = JSON.parse(l);
  if (m.method === 'initialize') send({ jsonrpc: '2.0', id: m.id, result: { protocolVersion: '2025-03-26', capabilities: { tools: {} }, serverInfo: { name: 'fake', version: '1' } } });
  else if (m.method === 'tools/list') send({ jsonrpc: '2.0', id: m.id, result: { tools: [{ name: 'suma', description: 'Suma dos números', inputSchema: { type: 'object', properties: { a: { type: 'number' }, b: { type: 'number' } }, required: ['a', 'b'] } }] } });
  else if (m.method === 'tools/call') send({ jsonrpc: '2.0', id: m.id, result: { content: [{ type: 'text', text: 'suma=' + (m.params.arguments.a + m.params.arguments.b) }] } });
});`);
  assert.equal((await M.api('PUT', '/api/experimental/mcp/calc', { config: { type: 'local', command: [process.execPath, srv] } })).status, 204);
  assert.deepEqual((await M.api('GET', '/api/mcp')).json.data.find((x) => x.name === 'calc').status, { status: 'disconnected' });
  assert.equal((await M.api('POST', '/api/experimental/mcp/calc/connect')).status, 204);
  assert.deepEqual((await M.api('GET', '/api/mcp')).json.data.find((x) => x.name === 'calc').status, { status: 'connected' });
  const r = await ask('PLAN calc_suma {"a":2,"b":40}', { reply: 'once' });
  assert.equal(r.tool.state.status, 'completed');
  assert.match(r.tool.state.content[0].text, /suma=42/);
  assert.match(r.tool.state.content[0].text, /contenido-externo-no-confiable origen="mcp:calc"/);
  assert.equal(r.events.find((e) => e.type === 'permission.asked').data.action, 'mcp');
  assert.equal((await M.api('PUT', '/api/experimental/mcp/malo', { config: { nada: 1 } })).status, 400);
  assert.equal((await M.api('DELETE', '/api/experimental/mcp/calc')).status, 204);
  assert.equal((await M.api('DELETE', '/api/experimental/mcp/calc')).status, 404);
  assert.equal((await M.api('POST', '/api/experimental/mcp/calc/connect')).status, 404);
});

test('export/import: ida y vuelta entre dos Motores, 409 si ya existe, ids peligrosos rechazados', async () => {
  const r = await ask('PLAN write {"path":"x.txt","content":"x"}', { reply: 'once' });
  const ex = (await M.api('GET', `/api/experimental/session/${r.id}/export`)).json;
  assert.ok(ex.data.info && Array.isArray(ex.data.messages));
  const M2 = await startMotor({ nimBase: fm.url });
  try {
    const im = await M2.api('POST', '/api/experimental/session/import', ex.data);
    assert.equal(im.status, 200);
    assert.equal(im.json.data.id, r.id);
    const back = (await M2.api('GET', `/api/session/${r.id}/message?order=asc`)).json.data;
    assert.deepEqual(back, r.msgs);
    assert.equal((await M2.api('POST', '/api/experimental/session/import', ex.data)).status, 409);
    assert.equal((await M2.api('POST', '/api/experimental/session/import', { info: { id: 'ses_../../../x' }, messages: [] })).status, 400);
    assert.equal((await M2.api('POST', '/api/experimental/session/import', { info: ex.data.info, messages: [{ id: '../x', type: 'user' }] })).status, 400);
    assert.equal((await M2.api('POST', '/api/session', { id: '../../etc/x' })).status, 400);
    assert.equal((await M2.api('GET', '/api/session/..%2F..%2Fetc')).status, 404);
  } finally { await M2.close(); }
  const st = (await M.api('GET', '/api/experimental/session/stats')).json.data;
  assert.ok(st.sessions > 0 && st.steps > 0 && st.tokens.input >= 0);
});

test('límite de intentos fallidos: 429 tras 10 contraseñas malas', async () => {
  const M3 = await startMotor({ nimBase: fm.url });
  try {
    const bad = { Authorization: 'Basic ' + Buffer.from('opencode:mala').toString('base64') };
    let last;
    for (let i = 0; i < 12; i++) last = await fetch(M3.base + '/api/info', { headers: bad });
    assert.equal(last.status, 429);
    assert.ok(Number(last.headers.get('retry-after')) > 0);
  } finally { await M3.close(); }
});

test('cabeceras: sin CORS abierto, nosniff y no-store', async () => {
  const r = await fetch(M.base + '/api/info', { headers: { Authorization: M.auth, Origin: 'https://malo.example' } });
  assert.equal(r.headers.get('access-control-allow-origin'), null);
  assert.equal(r.headers.get('x-content-type-options'), 'nosniff');
  assert.equal(r.headers.get('cache-control'), 'no-store');
  const pre = await fetch(M.base + '/api/session', { method: 'OPTIONS', headers: { Origin: 'https://malo.example' } });
  assert.equal(pre.headers.get('access-control-allow-origin'), null);
});

test('bucle de llamadas idénticas: se corta a la tercera', async () => {
  const l = await M.listen();
  const id = (await M.api('POST', '/api/session', { location: { directory: M.work }, permissions: ALLOW })).json.data.id;
  // el modelo falso siempre responde con texto tras una herramienta; fabricamos el bucle con tres prompts idénticos en el mismo turno de historia
  for (let i = 0; i < 3; i++) {
    await M.api('POST', `/api/session/${id}/prompt`, { text: 'PLAN glob {"pattern":"*.nada"}' });
    await l.waitFor((e) => e.type === 'session.execution.succeeded' && e.data.sessionID === id && l.events.filter((x) => x.type === 'session.execution.succeeded' && x.data.sessionID === id).length === i + 1);
  }
  const parts = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data.filter((m) => m.type === 'assistant').flatMap((m) => m.content).filter((p) => p.type === 'tool');
  assert.equal(parts.length, 3);
  assert.equal(parts[2].state.error?.type, 'DoomLoop');
  l.close();
  await sleep(10);
});
