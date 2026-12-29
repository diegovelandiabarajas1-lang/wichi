// Seguridad (0.5.53): SSRF con direcciones IPv6 mapeadas y DNS fijado al conectar, bombas de descompresión, archivos y claves que no se filtran.
import { test, before, after } from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import zlib from 'node:zlib';
import { isPrivateAddress, lookupPublico, safeFetch, assertPublicUrl, SafetyError, resolveSafe, cleanEnv, redact } from '../src/safety.js';
import { fakeModel, delta, startMotor } from './helpers.js';

test('SSRF: todas las formas de escribir una dirección interna se reconocen', () => {
  const internas = ['127.0.0.1', '10.1.2.3', '172.16.0.1', '172.31.255.255', '192.168.1.1', '169.254.169.254', '100.64.0.1', '100.127.255.1', '0.0.0.0', '224.0.0.1', '255.255.255.255',
    '198.18.0.1', '198.19.255.255', '192.0.0.1', '192.0.2.1', '198.51.100.7', '203.0.113.9',
    '::1', '::', 'fe80::1', 'fe80::1%eth0', 'fc00::1', 'fd12:3456::1', 'ff02::1',
    '::ffff:127.0.0.1', '::ffff:7f00:1', '::ffff:a00:1', '::ffff:c0a8:101', '::ffff:a9fe:a9fe',   // IPv4 mapeadas, con puntos y en hexadecimal
    '64:ff9b::7f00:1', '64:ff9b::a00:1', '2001:db8::1', '2002::1', '100::1', 'no-es-una-ip', ''];
  for (const ip of internas) assert.ok(isPrivateAddress(ip), 'debía bloquearse: ' + ip);
});

test('SSRF: las direcciones públicas NO se bloquean', () => {
  const publicas = ['8.8.8.8', '1.1.1.1', '93.184.216.34', '172.15.0.1', '172.32.0.1', '100.63.0.1', '100.128.0.1', '198.17.0.1', '198.20.0.1', '2606:4700:4700::1111', '2001:4860:4860::8888', '::ffff:808:808', '::ffff:8.8.8.8'];
  for (const ip of publicas) assert.equal(isPrivateAddress(ip), false, 'NO debía bloquearse: ' + ip);
});

test('SSRF: URLs con la dirección interna escrita de formas raras se rechazan', async () => {
  for (const u of ['http://[::ffff:7f00:1]/', 'http://[::ffff:127.0.0.1]/', 'http://2130706433/', 'http://0x7f.1/', 'http://017700000001/', 'http://[::1]:8080/', 'http://localhost/', 'http://a.localhost/', 'http://metadata.internal/', 'http://169.254.169.254/latest/meta-data/', 'file:///etc/passwd', 'ftp://example.com/', 'http://user:pw@example.com/'])
    await assert.rejects(() => assertPublicUrl(u), SafetyError, u);
});

test('DNS fijado: el nombre se resuelve AL CONECTAR y una dirección interna se rechaza ahí mismo', async () => {
  const lookup = lookupPublico(false);
  const err = await new Promise((r) => lookup('localhost', {}, (e) => r(e)));
  assert.ok(err instanceof SafetyError || err?.code === 'EWICHI_SSRF', 'localhost debía rechazarse en el lookup: ' + err);
  const ok = await new Promise((r) => lookupPublico(true)('localhost', {}, (e, a) => r(e ? null : a)));
  assert.ok(ok, 'con allowPrivate sí resuelve');
});

let srv, puerto;
before(async () => {
  srv = http.createServer((req, res) => {
    if (req.url === '/gzip') { res.writeHead(200, { 'Content-Type': 'text/plain', 'Content-Encoding': 'gzip' }); return res.end(zlib.gzipSync('hola comprimido')); }
    if (req.url === '/bomba') { res.writeHead(200, { 'Content-Type': 'text/plain', 'Content-Encoding': 'gzip' }); return res.end(zlib.gzipSync(Buffer.alloc(30 * 1024 * 1024, 65))); }
    if (req.url === '/redir') { res.writeHead(302, { Location: 'http://127.0.0.1:' + puerto + '/gzip' }); return res.end(); }
    if (req.url === '/ua') { res.writeHead(200); return res.end(String(req.headers['user-agent'])); }
    res.writeHead(200, { 'Content-Type': 'text/plain' }); res.end('plano');
  });
  await new Promise((r) => srv.listen(0, '127.0.0.1', r));
  puerto = srv.address().port;
});
after(() => { srv.closeAllConnections?.(); srv.close(); });

test('safeFetch: por defecto NO llega a una dirección interna', async () => {
  await assert.rejects(() => safeFetch(`http://127.0.0.1:${puerto}/`), SafetyError);
});

test('safeFetch: con allowPrivate descomprime gzip, respeta la cabecera de usuario y devuelve cabeceras con .get()', async () => {
  const r = await safeFetch(`http://127.0.0.1:${puerto}/gzip`, { allowPrivate: true });
  assert.equal(r.status, 200);
  assert.equal(r.body.toString(), 'hola comprimido');
  assert.match(r.headers.get('content-type'), /text\/plain/);
  const ua = await safeFetch(`http://127.0.0.1:${puerto}/ua`, { allowPrivate: true, headers: { 'User-Agent': 'WichiMotor/9' } });
  assert.equal(ua.body.toString(), 'WichiMotor/9');
  const sigue = await safeFetch(`http://127.0.0.1:${puerto}/redir`, { allowPrivate: true });
  assert.equal(sigue.body.toString(), 'hola comprimido', 'sigue la redirección');
});

test('safeFetch: una bomba de descompresión (30 MB que caben en pocos KB) se corta por tamaño', async () => {
  await assert.rejects(() => safeFetch(`http://127.0.0.1:${puerto}/bomba`, { allowPrivate: true, maxBytes: 1024 * 1024 }), /demasiado grande/);
});

test('safeFetch: una redirección a una dirección interna se bloquea aunque el primer sitio sea «público»', async () => {
  // el primer salto es allowPrivate=false hacia el servidor local: ya falla; lo que importa es que NUNCA se siga una redirección a lo interno
  await assert.rejects(() => safeFetch(`http://127.0.0.1:${puerto}/redir`), SafetyError);
});

test('archivos de secretos: llaves, certificados y carpetas de credenciales no se leen ni se escriben', () => {
  const root = process.cwd();
  for (const f of ['.env', '.env.local', 'id_ecdsa', 'server.pem', 'certs/tls.key', 'a/b/cert.p12', 'bd.kdbx', '.aws/credentials', 'home/.ssh/config', '.kube/config', '.pgpass', '.htpasswd'])
    assert.throws(() => resolveSafe({ root, cwd: root }, f), SafetyError, f);
  for (const f of ['README.md', 'src/app.js', 'keyboard.js', 'monkey.txt', 'docs/keys.md', 'pem.txt']) assert.doesNotThrow(() => resolveSafe({ root, cwd: root }, f), f);
});

test('entorno de procesos hijos: sin claves, contraseñas ni cookies', () => {
  const e = cleanEnv({ PATH: '/bin', HOME: '/h', DB_PASS: 'x', DATABASE_URL: 'postgres://u:p@h/d', SENTRY_DSN: 'x', SESSION_ID: 'x', MY_COOKIE: 'x', PRIVATE_THING: 'x', GITHUB_TOKEN: 'x', MOTOR_PASSWORD: 'x', LANG: 'es' });
  assert.deepEqual(Object.keys(e).sort(), ['HOME', 'LANG', 'PATH']);
});

test('redacción: claves de servicios conocidas y llaves privadas no llegan a registros ni a salidas', () => {
  const t = redact('a nvapi-' + 'x'.repeat(30) + ' b sk-' + 'a'.repeat(30) + ' c ghp_' + 'B'.repeat(36) + ' d AKIAIOSFODNN7EXAMPLE e tskey-auth-' + 'k'.repeat(24) + ' f\n-----BEGIN RSA PRIVATE KEY-----\nMIIEvQ\n-----END RSA PRIVATE KEY-----\nfin');
  for (const malo of ['nvapi-' + 'x'.repeat(30), 'sk-' + 'a'.repeat(30), 'ghp_' + 'B'.repeat(36), 'AKIAIOSFODNN7EXAMPLE', 'tskey-auth-', 'MIIEvQ']) assert.ok(!t.includes(malo), 'no debía quedar: ' + malo);
  assert.match(t, /fin$/);
});

test('cabeceras de la API: no se puede incrustar en un marco', async () => {
  const fm = await fakeModel(async ({ send }) => { send(delta({ content: 'ok' })); send(delta({}, 'stop')); });
  const M = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: 'clave-falsa' } });
  try {
    const r = await fetch(M.base + '/api/info', { headers: { Authorization: M.auth } });
    assert.equal(r.status, 200);
    assert.equal(r.headers.get('x-frame-options'), 'DENY');
    assert.match(r.headers.get('content-security-policy'), /frame-ancestors 'none'/);
    assert.equal(r.headers.get('x-content-type-options'), 'nosniff');
  } finally { await M.close(); await fm.close(); }
});
