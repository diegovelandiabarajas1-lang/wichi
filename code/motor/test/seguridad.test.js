// Batería de seguridad sin modelo: autenticación, entradas hostiles, rutas, secretos, límites de recursos.
import { test, before, after } from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import net from 'node:net';
import { fakeModel, delta, startMotor, sleep, PASSWORD } from './helpers.js';

const KEY = 'nvapi-CLAVE-QUE-NUNCA-DEBE-SALIR-0123456789abcdef';
let fm, M;
before(async () => {
  fm = await fakeModel(async ({ send }) => { send(delta({ content: 'ok' })); send(delta({}, 'stop')); });
  M = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: KEY, MOTOR_MAX_SSE: '5', MOTOR_MAX_RUNS: '2', MOTOR_MAX_AUTH_FAILS: '100000' } });
  await M.api('POST', '/api/integration/nvidia/connect/key', { key: KEY, label: 'prueba' });
});
after(async () => { await M.close(); await fm.close(); });

const raw = (method, p, { headers = {}, body } = {}) => fetch(M.base + p, { method, headers: { Authorization: M.auth, ...headers }, body });

test('autenticación: variantes raras de cabecera Authorization', async () => {
  const b64 = (s) => 'Basic ' + Buffer.from(s).toString('base64');
  const casos = [
    [undefined, 401], ['', 401], ['Basic', 401], ['Basic ', 401], ['Bearer ' + PASSWORD, 401], ['Basic !!!no-base64!!!', 401],
    [b64('opencode'), 401], [b64(':' + PASSWORD), 401], [b64('opencode:'), 401], [b64('OPENCODE:' + PASSWORD), 401],
    [b64('opencode:' + PASSWORD + 'x'), 401], [b64('opencode:' + PASSWORD.slice(0, -1)), 401], [b64('opencode:' + PASSWORD + '\0'), 401],
    [b64('opencode:' + PASSWORD), 200],
  ];
  for (const [h, st] of casos) {
    const r = await fetch(M.base + '/api/info', { headers: h === undefined ? {} : { Authorization: h } });
    assert.equal(r.status, st, 'cabecera: ' + String(h).slice(0, 30));
  }
});

test('toda ruta exige autenticación (incluida la de eventos y las que no existen)', async () => {
  for (const [m, p] of [['GET', '/api/event'], ['POST', '/api/session'], ['GET', '/api/fs/read/x'], ['POST', '/api/experimental/fs/write?path=x'], ['PUT', '/api/experimental/mcp/x'], ['POST', '/api/experimental/session/import'], ['GET', '/'], ['GET', '/api/nada']]) {
    const r = await fetch(M.base + p, { method: m });
    assert.equal(r.status, 401, `${m} ${p}`);
  }
});

test('la clave de NVIDIA nunca aparece en ninguna respuesta de la API', async () => {
  const id = (await M.api('POST', '/api/session', {})).json.data.id;
  const l = await M.listen();
  await M.api('POST', `/api/session/${id}/prompt`, { text: 'hola' });
  await l.waitFor((e) => e.type === 'session.execution.succeeded' && e.data.sessionID === id);
  const todo = [];
  for (const p of ['/api/info', '/api/provider', '/api/provider/nvidia', '/api/integration', '/api/integration/nvidia', '/api/model', '/api/model/default', '/api/command', '/api/skill', '/api/mcp', '/api/permission/saved', '/api/permission/request', `/api/session/${id}`, `/api/session/${id}/message`, `/api/experimental/session/${id}/export`, '/api/experimental/session/stats', '/api/session']) {
    todo.push((await M.api('GET', p)).text);
  }
  todo.push(JSON.stringify(l.events));
  l.close();
  assert.ok(!todo.join('\n').includes('CLAVE-QUE-NUNCA'), 'la clave se coló en una respuesta o en un evento');
  assert.ok(!todo.join('\n').includes(PASSWORD), 'la contraseña se coló');
});

test('los archivos de credenciales quedan con permisos restringidos y no son legibles por la API de archivos', async () => {
  const cred = path.join(M.motor.cfg.dataDir, 'credentials.json');
  assert.ok(fs.existsSync(cred));
  if (process.platform !== 'win32') assert.equal(fs.statSync(cred).mode & 0o077, 0, 'permisos 0600');
  // Con la carpeta de datos DENTRO de la de trabajo (el caso más peligroso), la API de archivos debe negarla.
  const inside = await startMotor({ nimBase: fm.url, env: {} });
  try {
    const dataIn = path.join(inside.work, 'datos-motor');
    // se simula moviendo cfg.dataDir dentro de work
    inside.motor.cfg.dataDir = dataIn;
    fs.mkdirSync(dataIn, { recursive: true });
    fs.writeFileSync(path.join(dataIn, 'credentials.json'), JSON.stringify({ nvidia: [{ key: 'SECRETO-EN-DISCO' }] }));
    for (const p of ['datos-motor/credentials.json', 'credentials.json']) {
      const r = await inside.api('GET', '/api/fs/read/' + p);
      assert.ok(r.status >= 400, p);
      assert.ok(!r.text.includes('SECRETO-EN-DISCO'));
    }
    fs.writeFileSync(path.join(inside.work, '.env'), 'X=SECRETO-ENV');
    const e = await inside.api('GET', '/api/fs/read/.env');
    assert.ok(e.status >= 400 && !e.text.includes('SECRETO-ENV'));
    const w = await inside.api('POST', '/api/experimental/fs/write?path=.env', undefined, 'x');
    assert.ok(w.status >= 400, 'no se escribe en .env');
  } finally { await inside.close(); }
});

test('rutas hostiles en la API de archivos', async () => {
  fs.writeFileSync(path.join(path.dirname(M.work), 'fuera.txt'), 'FUERA');
  const malos = ['../fuera.txt', '..%2Ffuera.txt', '%2e%2e/fuera.txt', '..%5Cfuera.txt', '....//fuera.txt', '%252e%252e/fuera.txt', 'a/../../fuera.txt', '/etc/passwd', 'C:%5CWindows%5Cwin.ini', '%00', 'x%00.txt', '..;/fuera.txt', '.%2e/fuera.txt'];
  for (const p of malos) {
    const r = await M.api('GET', '/api/fs/read/' + p);
    assert.ok(![200].includes(r.status) || !r.text.includes('FUERA'), 'leyó fuera con ' + p);
    assert.ok(!r.text.includes('FUERA'), 'filtró contenido con ' + p);
    const w = await M.api('POST', `/api/experimental/fs/write?path=${p}`, undefined, 'x');
    assert.ok(!fs.existsSync(path.join(path.dirname(M.work), 'x')), 'escribió fuera con ' + p);
    void w;
  }
  const l = await M.api('GET', '/api/fs/list?path=' + encodeURIComponent('../'));
  assert.ok(!JSON.stringify(l.json).includes('fuera.txt'));
});

test('entradas malformadas: JSON roto, tipos equivocados, cuerpos enormes, métodos raros', async () => {
  const j = { 'Content-Type': 'application/json' };
  assert.equal((await raw('POST', '/api/session', { headers: j, body: '{' })).status, 400);
  assert.equal((await raw('POST', '/api/session', { headers: j, body: '[]' })).status, 200); // se ignora: no es objeto útil
  const id = (await M.api('POST', '/api/session', {})).json.data.id;
  assert.equal((await raw('POST', `/api/session/${id}/prompt`, { headers: j, body: '{"text":123}' })).status, 400);
  assert.equal((await raw('POST', `/api/session/${id}/prompt`, { headers: j, body: 'null' })).status, 400);
  assert.equal((await raw('POST', `/api/session/${id}/model`, { headers: j, body: '{"model":"x"}' })).status, 400);
  assert.equal((await raw('POST', '/api/session', { headers: j, body: '{"permissions":"todo"}' })).status, 400);
  assert.equal((await raw('PATCH', `/api/session/${id}`, { headers: j, body: '{"title":{"a":1}}' })).status, 204);
  assert.equal((await raw('POST', '/api/integration/nvidia/connect/key', { headers: j, body: '{"key":42}' })).status, 400);
  assert.equal((await raw('PROPFIND', '/api/info')).status === 200, false);
  const grande = Buffer.alloc(17 * 1024 * 1024, 'a');
  let st; try { st = (await raw('POST', '/api/session', { headers: j, body: grande })).status; } catch { st = 'cortado'; }
  assert.ok(st === 413 || st === 'cortado', 'cuerpo de 17 MB: ' + st);
  const largo = await raw('GET', '/api/session?x=' + 'a'.repeat(20000)).catch(() => ({ status: 431 })); // Node corta cabeceras de más de 16 KB
  assert.ok([200, 414, 431].includes(largo.status));
  // el servidor sigue vivo (el primer intento puede topar con la conexión que cerró el 413)
  let vivo = 0;
  for (let i = 0; i < 3 && vivo !== 200; i++) vivo = await M.api('GET', '/api/info').then((r) => r.status, () => 0);
  assert.equal(vivo, 200);
});

test('contaminación de prototipos: __proto__ y constructor en cuerpos JSON', async () => {
  const j = { 'Content-Type': 'application/json' };
  await raw('POST', '/api/session', { headers: j, body: '{"__proto__":{"polluted":"si"},"constructor":{"prototype":{"polluted2":"si"}},"location":{"directory":"x","__proto__":{"polluted3":1}}}' });
  await raw('PUT', '/api/experimental/mcp/proto', { headers: j, body: '{"config":{"type":"remote","url":"http://x","__proto__":{"polluted4":1}}}' });
  await raw('POST', '/api/experimental/session/import', { headers: j, body: '{"info":{"id":"ses_abcdefgh12345","__proto__":{"polluted5":1},"time":{"__proto__":{"polluted6":1}}},"messages":[]}' });
  for (const k of ['polluted', 'polluted2', 'polluted3', 'polluted4', 'polluted5', 'polluted6']) assert.equal({}[k], undefined, k);
  await M.api('DELETE', '/api/experimental/mcp/proto');
});

test('identificadores de sesión peligrosos no tocan el disco', async () => {
  const antes = fs.readdirSync(path.join(M.motor.cfg.dataDir, 'sessions')).length;
  for (const id of ['../../x', '..%2F..%2Fx', 'ses_../x', 'ses_a/b', 'ses_' + 'a'.repeat(200), 'ses_%00', 'ses_a\\b', 'CON', 'ses_']) {
    for (const [m, p] of [['GET', `/api/session/${encodeURIComponent(id)}`], ['DELETE', `/api/session/${encodeURIComponent(id)}`], ['GET', `/api/session/${encodeURIComponent(id)}/message`]]) {
      const r = await M.api(m, p);
      assert.ok([404, 400].includes(r.status), `${m} ${id}: ${r.status}`);
    }
    const c = await M.api('POST', '/api/session', { id });
    assert.equal(c.status, 400, 'crear con id ' + id);
  }
  assert.equal(fs.readdirSync(path.join(M.motor.cfg.dataDir, 'sessions')).length, antes);
});

test('MCP: configuraciones inválidas se rechazan y los nombres no escapan', async () => {
  for (const [name, cfg] of [['a b', { type: 'local', command: ['x'] }], ['../x', { type: 'local', command: ['x'] }], ['ok', {}], ['ok', { type: 'local' }], ['ok', { type: 'local', command: [] }], ['ok', { url: 5 }]]) {
    const r = await M.api('PUT', `/api/experimental/mcp/${encodeURIComponent(name)}`, { config: cfg });
    assert.ok(r.status === 400 || r.status === 404, `${name} ${JSON.stringify(cfg)} → ${r.status}`);
  }
});

test('límite de conexiones SSE (503) y de ejecuciones simultáneas (429)', async () => {
  const ls = [];
  for (let i = 0; i < 5; i++) ls.push(await M.listen());
  const extra = await fetch(M.base + '/api/event', { headers: { Authorization: M.auth } });
  assert.equal(extra.status, 503);
  ls.forEach((l) => l.close());
  await sleep(100);
  // ejecuciones: el modelo falso responde al instante, así que bloqueamos con uno lento
  const slow = await fakeModel(async ({ send }) => { send(delta({ content: 'x' })); await sleep(1500); });
  const M2 = await startMotor({ nimBase: slow.url, env: { NVIDIA_API_KEY: 'k', MOTOR_MAX_RUNS: '2' } });
  try {
    const ids = [];
    for (let i = 0; i < 3; i++) ids.push((await M2.api('POST', '/api/session', {})).json.data.id);
    const rs = [];
    for (const id of ids) rs.push((await M2.api('POST', `/api/session/${id}/prompt`, { text: 'hola' })).status);
    assert.deepEqual(rs, [200, 200, 429]);
  } finally { await M2.close(); await slow.close(); }
});

test('petición a medias (slowloris) no bloquea al servidor', async () => {
  const port = new URL(M.base).port;
  const socks = [];
  for (let i = 0; i < 20; i++) {
    const s = net.connect(Number(port), '127.0.0.1');
    s.on('error', () => {});
    s.write(`POST /api/session HTTP/1.1\r\nHost: x\r\nAuthorization: ${M.auth}\r\nContent-Type: application/json\r\nContent-Length: 1000\r\n\r\n{"a":`);
    socks.push(s);
  }
  await sleep(200);
  const t0 = Date.now();
  assert.equal((await M.api('GET', '/api/info')).status, 200);
  assert.ok(Date.now() - t0 < 2000);
  socks.forEach((s) => s.destroy());
});

test('el servidor no se cae con cierres bruscos en mitad de un stream', async () => {
  const id = (await M.api('POST', '/api/session', {})).json.data.id;
  for (let i = 0; i < 10; i++) {
    const ab = new AbortController();
    fetch(M.base + '/api/event', { headers: { Authorization: M.auth }, signal: ab.signal }).catch(() => {});
    await sleep(5);
    M.api('POST', `/api/session/${id}/prompt`, { text: 'rápido ' + i });
    ab.abort();
  }
  await sleep(500);
  assert.equal((await M.api('GET', '/api/info')).status, 200);
});
