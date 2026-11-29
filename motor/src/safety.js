// Barreras de seguridad: confinamiento de rutas, entorno limpio para procesos hijos,
// protección contra SSRF y redacción de secretos.
import fs from 'node:fs';
import path from 'node:path';
import dns from 'node:dns/promises';
import dnsCb from 'node:dns';
import http from 'node:http';
import https from 'node:https';
import zlib from 'node:zlib';
import net from 'node:net';

export class SafetyError extends Error {}

const realpathDeep = (p) => {
  // realpath del ancestro existente más cercano + el resto (para rutas que aún no existen)
  let cur = path.resolve(p);
  const rest = [];
  for (;;) {
    try {
      return path.join(fs.realpathSync.native(cur), ...rest.reverse());
    } catch {
      const up = path.dirname(cur);
      if (up === cur) return path.resolve(p);
      rest.push(path.basename(cur));
      cur = up;
    }
  }
};

const norm = (p) => (process.platform === 'win32' ? p.toLowerCase() : p);
export const isInside = (root, p) => {
  const r = path.relative(norm(root), norm(p));
  return r === '' || (!r.startsWith('..') && !path.isAbsolute(r));
};

/** Nombres de archivo que nunca se leen ni escriben aunque estén dentro de la carpeta de trabajo. */
const SECRET_NAMES = /(^|[\\/])(\.env(\..*)?|credentials\.json|permissions\.json|mcp\.json|id_rsa|id_ed25519|id_ecdsa|id_dsa|\.npmrc|\.netrc|\.git-credentials|\.pgpass|\.pypirc|\.htpasswd|[^\\/]+\.(pem|key|p12|pfx|kdbx|jks|keystore))$|[\\/]\.(aws|ssh|gnupg|kube)[\\/][^\\/]+$/i;

/**
 * Resuelve `p` (relativa a `cwd`) y comprueba que, siguiendo enlaces simbólicos, cae dentro de
 * `root` y fuera de las rutas protegidas. Devuelve la ruta absoluta.
 */
export function resolveSafe({ root, cwd, protectedDirs = [] }, p, { allowSecrets = false } = {}) {
  if (typeof p !== 'string' || !p || p.includes('\0')) throw new SafetyError('Ruta inválida');
  const abs = path.resolve(cwd || root, p);
  const realRoot = realpathDeep(root);
  const real = realpathDeep(abs);
  if (!isInside(realRoot, real)) throw new SafetyError(`Ruta fuera de la carpeta de trabajo (${root}): ${p}. Usa rutas relativas a esa carpeta.`);
  for (const d of protectedDirs) if (isInside(realpathDeep(d), real)) throw new SafetyError('Ruta protegida del Motor');
  if (!allowSecrets && SECRET_NAMES.test(real)) throw new SafetyError('Archivo de secretos: acceso denegado');
  return abs;
}

/** Entorno para procesos hijos (bash, MCP local): sin claves, tokens ni variables del Motor. */
export function cleanEnv(env = process.env) {
  const out = {};
  for (const [k, v] of Object.entries(env)) {
    if (/KEY|TOKEN|SECRET|PASSWORD|PASSWD|CREDENTIAL|^MOTOR_|^OPENCODE_|^NVIDIA|AUTH|(^|_)PASS($|_)|COOKIE|PRIVATE|DATABASE_URL|(^|_)DSN$|SESSION_ID/i.test(k)) continue;
    out[k] = v;
  }
  return out;
}

// ── SSRF ──
// Rangos que NO son internet público. Se usa net.BlockList: entiende todas las formas de escribir una dirección IPv6 y trata las IPv4 «mapeadas»
// (::ffff:7f00:1 es 127.0.0.1) con las reglas de IPv4; el código anterior solo veía la forma con puntos (::ffff:127.0.0.1) y dejaba pasar la otra.
const NO_PUBLICAS = new net.BlockList();
for (const [red, bits] of [
  ['0.0.0.0', 8], ['10.0.0.0', 8], ['100.64.0.0', 10], ['127.0.0.0', 8], ['169.254.0.0', 16], ['172.16.0.0', 12], ['192.0.0.0', 24], ['192.0.2.0', 24],
  ['192.168.0.0', 16], ['198.18.0.0', 15], ['198.51.100.0', 24], ['203.0.113.0', 24], ['224.0.0.0', 4], ['240.0.0.0', 4],
]) NO_PUBLICAS.addSubnet(red, bits, 'ipv4');
for (const [red, bits] of [
  ['::', 128], ['::1', 128], ['64:ff9b::', 96], ['64:ff9b:1::', 48], ['100::', 64], ['2001::', 32], ['2001:db8::', 32], ['2002::', 16], ['fc00::', 7], ['fe80::', 10], ['ff00::', 8],
]) NO_PUBLICAS.addSubnet(red, bits, 'ipv6');

export function isPrivateAddress(ip) {
  const familia = net.isIPv4(ip) ? 'ipv4' : net.isIPv6(ip) ? 'ipv6' : null;
  if (!familia) return true;   // lo que no es una dirección se trata como no seguro
  const limpia = familia === 'ipv6' ? ip.replace(/%.*$/, '') : ip;   // sin el «%zona» de las fe80::
  if (NO_PUBLICAS.check(limpia, familia)) return true;
  // IPv4 mapeada o embebida en IPv6 (::ffff:a.b.c.d, ::a.b.c.d, 64:ff9b::a.b.c.d): se mira también como IPv4
  if (familia === 'ipv6') {
    const m = limpia.toLowerCase().match(/^(?:::ffff:|::|64:ff9b::)([0-9a-f]{1,4}):([0-9a-f]{1,4})$/);
    if (m) { const v = (parseInt(m[1], 16) << 16) | parseInt(m[2], 16); return NO_PUBLICAS.check(`${(v >>> 24) & 255}.${(v >>> 16) & 255}.${(v >>> 8) & 255}.${v & 255}`, 'ipv4'); }
  }
  return false;
}

export async function assertPublicUrl(u, { allowPrivate = false } = {}) {
  let url;
  try { url = new URL(u); } catch { throw new SafetyError('URL inválida'); }
  if (!/^https?:$/.test(url.protocol)) throw new SafetyError('Solo http(s)');
  if (url.username || url.password) throw new SafetyError('URL con credenciales: no permitido');
  if (allowPrivate) return url;
  const host = url.hostname.replace(/^\[|\]$/g, '');
  if (/^(localhost|.*\.localhost|.*\.internal|.*\.local)$/i.test(host)) throw new SafetyError('Dirección interna: bloqueada');
  const addrs = net.isIP(host) ? [{ address: host }] : await dns.lookup(host, { all: true }).catch(() => { throw new SafetyError('No se pudo resolver el nombre'); });
  for (const a of addrs) if (isPrivateAddress(a.address)) throw new SafetyError('Dirección privada o interna: bloqueada (SSRF)');
  return url;
}

/**
 * `lookup` que el socket usa AL CONECTAR: resuelve el nombre y rechaza las direcciones no públicas. Así la dirección que se comprueba es la MISMA a la que se
 * conecta (antes se resolvía una vez para comprobar y otra para conectar: un DNS malicioso podía contestar «pública» la primera y «127.0.0.1» la segunda).
 */
export function lookupPublico(allowPrivate = false) {
  return (hostname, opciones, cb) => {
    if (typeof opciones === 'function') { cb = opciones; opciones = {}; }
    dnsCb.lookup(hostname, { all: true, family: opciones?.family || 0 }, (err, addrs) => {
      if (err) return cb(err);
      const buenas = allowPrivate ? addrs : addrs.filter((a) => !isPrivateAddress(a.address));
      if (!buenas.length) return cb(Object.assign(new SafetyError('Dirección privada o interna: bloqueada (SSRF)'), { code: 'EWICHI_SSRF' }));
      if (opciones?.all) return cb(null, buenas);
      cb(null, buenas[0].address, buenas[0].family);
    });
  };
}

/** Una petición GET sin redirecciones, con la dirección fijada por `lookupPublico`, descompresión con tope de tamaño. */
function pedirFijando(url, { signal, headers, maxBytes, allowPrivate }) {
  return new Promise((resolve, reject) => {
    const mod = url.protocol === 'https:' ? https : http;
    const cab = { 'accept-encoding': 'gzip, deflate, br', 'user-agent': 'node', ...Object.fromEntries(Object.entries(headers ?? {}).map(([k, v]) => [k.toLowerCase(), v])) };
    const req = mod.request(url, { method: 'GET', headers: cab, lookup: lookupPublico(allowPrivate), signal }, (res) => {
      const enc = String(res.headers['content-encoding'] || '').toLowerCase();
      let flujo = res;
      if (enc === 'gzip' || enc === 'x-gzip') flujo = res.pipe(zlib.createGunzip());
      else if (enc === 'deflate') flujo = res.pipe(zlib.createInflate());
      else if (enc === 'br') flujo = res.pipe(zlib.createBrotliDecompress());
      const trozos = []; let n = 0;
      flujo.on('data', (c) => { n += c.length; if (n > maxBytes) { req.destroy(); flujo.destroy(); reject(new SafetyError('Respuesta demasiado grande')); } else trozos.push(c); });
      flujo.on('end', () => {
        const h = new Headers();
        for (const [k, v] of Object.entries(res.headers)) { if (Array.isArray(v)) v.forEach((x) => h.append(k, x)); else if (v != null) h.set(k, String(v)); }
        resolve({ status: res.statusCode, headers: h, body: Buffer.concat(trozos) });
      });
      flujo.on('error', reject); res.on('error', reject);
    });
    req.on('error', (e) => reject(e?.code === 'EWICHI_SSRF' || e instanceof SafetyError ? new SafetyError(e.message) : e));
    req.end();
  });
}

/** GET que revalida cada redirección, FIJA la dirección a la que se conecta (sin carreras de DNS) y limita el tamaño. */
export async function safeFetch(u, { signal, maxBytes = 5 * 1024 * 1024, headers, allowPrivate = false, maxRedirects = 5 } = {}) {
  let cur = u;
  for (let i = 0; i <= maxRedirects; i++) {
    const url = await assertPublicUrl(cur, { allowPrivate });
    const res = await pedirFijando(url, { signal, headers, maxBytes, allowPrivate });
    if (res.status >= 300 && res.status < 400 && res.headers.get('location')) {
      cur = new URL(res.headers.get('location'), url).href;
      continue;
    }
    return { status: res.status, headers: res.headers, body: res.body, url: url.href };
  }
  throw new SafetyError('Demasiadas redirecciones');
}

/** Oculta claves conocidas en un texto (para registros y salidas de herramientas). */
export function redact(text, secrets = []) {
  let t = String(text);
  for (const s of secrets) if (s && s.length >= 8) t = t.split(s).join('«secreto»');
  return t.replace(/nvapi-[A-Za-z0-9_-]{20,}/g, 'nvapi-«secreto»').replace(/(Bearer\s+)[A-Za-z0-9._~+/=-]{20,}/g, '$1«secreto»')
    .replace(/\b(sk-[A-Za-z0-9_-]{20,}|gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{30,}|AKIA[0-9A-Z]{16}|xox[baprs]-[A-Za-z0-9-]{20,}|tskey-[A-Za-z0-9-]{20,})\b/g, '«secreto»')
    .replace(/-----BEGIN [A-Z ]*PRIVATE KEY-----[\s\S]*?(-----END [A-Z ]*PRIVATE KEY-----|$)/g, '«clave privada»');
}
