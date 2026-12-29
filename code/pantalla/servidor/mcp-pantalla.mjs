// Servidor MCP del escritorio virtual de Wichi (HTTP «streamable», sin dependencias).
// Herramientas: captura, esperar_pagina, leer_pagina, pestana, zoom, clic, mover, arrastrar, escribir, tecla, mantener_tecla, scroll, esperar, abrir_aplicacion, lote.
// Cada acción devuelve un texto breve + una captura nueva de la pantalla (JPEG), con las coordenadas de la imagen = las de la pantalla.
import http from 'node:http';
import { execFile, spawn } from 'node:child_process';
import fs from 'node:fs';
import { randomBytes, timingSafeEqual } from 'node:crypto';
import { AsyncLocalStorage } from 'node:async_hooks';

const W = Number(process.env.PANTALLA_ANCHO) || 1280;
const H = Number(process.env.PANTALLA_ALTO) || 800;
const PORT = Number(process.env.PANTALLA_PUERTO) || 8931;
const TOKEN = process.env.PANTALLA_TOKEN || '';
const CALIDAD = Number(process.env.PANTALLA_CALIDAD) || 55;
const VNC_PUERTO_BASE = Number(process.env.PANTALLA_VNC_BASE) || 8933;
// Conexión de la app Wichi dentro de la VM (la pone quien enciende la VM, no el modelo). Se guarda aparte y NO se pasa a las demás aplicaciones.
const APP_CONEXION = { url: process.env.VM_WICHI_URL || '', password: process.env.VM_WICHI_PASSWORD || '', nombre: process.env.VM_WICHI_NOMBRE || 'Wichinion' };
const SIN_TERMINAL = process.env.PANTALLA_SIN_TERMINAL === '1' || (APP_CONEXION.password !== '' && process.env.PANTALLA_SIN_TERMINAL !== '0');
for (const k of ['VM_WICHI_URL', 'VM_WICHI_PASSWORD', 'VM_WICHI_NOMBRE', 'PANTALLA_TOKEN']) delete process.env[k];
const ENV = { PATH: process.env.PATH, LANG: process.env.LANG || 'C.UTF-8', HOME: '/home/wichi', DISPLAY: process.env.DISPLAY || ':99', PANTALLA_ANCHO: process.env.PANTALLA_ANCHO, PANTALLA_ALTO: process.env.PANTALLA_ALTO };
const PROTOCOL = '2025-03-26';

if (!TOKEN || TOKEN.length < 16) { console.error('[pantalla] Falta PANTALLA_TOKEN (mínimo 16 caracteres). No arranco sin contraseña.'); process.exit(1); }

// El servidor corre como root SOLO para poder lanzar cada aplicación con otro usuario sin privilegios:
//  · 1000 «wichi»: Firefox, terminal y juego (lo que maneja el modelo);
//  · 1001 «wichiapp»: la app Wichi, con su carpeta de datos y su conexión, que el usuario 1000 no puede leer ni en disco ni en /proc.
const UID_ESCRITORIO = 1000, UID_APP = 1001;
const comoUsuario = (uid, cmd, args) => (process.getuid?.() === 0
  ? ['setpriv', ['--reuid=' + uid, '--regid=' + uid, '--clear-groups', '--inh-caps=-all', '--bounding-set=-all', '--no-new-privs', cmd, ...args]]
  : [cmd, args]);
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const run = (cmd, args, { input, timeout = 15000, buffer = false } = {}) => new Promise((res, rej) => {
  const p = execFile(cmd, args, { env: P().env, timeout, maxBuffer: 32 * 1024 * 1024, encoding: buffer ? 'buffer' : 'utf8' }, (e, out, err) => (e ? rej(new Error(`${cmd}: ${String(err || e.message).slice(0, 200)}`)) : res(out)));
  if (input) p.stdin.end(input);
});

/**
 * xdotool con reintento: «mousemove --sync» falla a veces (p. ej. al llegar a la última fila de la pantalla, y=799). Si falla, se repite una vez
 * sin --sync (el puntero se mueve igual) en vez de dejar al modelo con un error que no puede resolver.
 */
const xdo = async (args, opts) => {
  try { return await run('xdotool', args, opts); }
  catch (e) {
    if (!args.includes('--sync')) throw e;
    await sleep(150);
    return run('xdotool', args.filter((a) => a !== '--sync'), opts);
  }
};


/** Captura de la pantalla completa en JPEG, con un círculo rojo donde fue la última acción del ratón. */
async function captura(zona, cuadricula = false) {
  const png = await run('import', ['-window', 'root', 'png:-'], { buffer: true, timeout: 15000 });
  const args = ['png:-'];
  if (zona) args.push('-crop', `${zona.w}x${zona.h}+${zona.x}+${zona.y}`, '+repage', '-filter', 'Lanczos', '-resize', `${Math.min(1600, Math.max(zona.w * 3, 640))}x`);
  else {
    if (cuadricula) {
      // cuadrícula cada 100 px con su número en los bordes: ayuda a elegir bien (x, y)
      args.push('-stroke', 'rgba(255,0,255,0.45)', '-strokewidth', '1', '-fill', 'rgba(255,0,255,0.95)', '-pointsize', '13');
      for (let x = 100; x < W; x += 100) args.push('-draw', `line ${x},0 ${x},${H - 1}`);
      for (let y = 100; y < H; y += 100) args.push('-draw', `line 0,${y} ${W - 1},${y}`);
      args.push('-stroke', 'none');
      for (let x = 100; x < W; x += 100) args.push('-annotate', `+${x + 2}+12`, String(x), '-annotate', `+${x + 2}+${H - 4}`, String(x));
      for (let y = 100; y < H; y += 100) args.push('-annotate', `+2+${y - 2}`, String(y), '-annotate', `+${W - 34}+${y - 2}`, String(y));
    }
    const u = P().ultimo; // {x,y} del último clic de ESTA pantalla: se marca en la captura para que el modelo vea dónde actuó
    if (u) args.push('-fill', 'none', '-stroke', 'red', '-strokewidth', '2', '-draw', `circle ${u.x},${u.y} ${u.x + 10},${u.y}`);
  }
  args.push('-quality', String(CALIDAD), 'jpeg:-');
  return (await run('convert', args, { input: png, buffer: true, timeout: 15000 })).toString('base64');
}

/** Miniatura en grises de la pantalla (para saber si algo sigue cambiando). */
const miniatura = () => run('import', ['-window', 'root', '-resize', '160x100!', '-colorspace', 'Gray', '-depth', '8', 'gray:-'], { buffer: true, timeout: 10000 });
const diferencia = (a, b) => { let d = 0; const n = Math.min(a.length, b.length); for (let i = 0; i < n; i++) d += Math.abs(a[i] - b[i]); return d / Math.max(1, n); };

/**
 * Espera a que la pantalla deje de cambiar (dos miniaturas seguidas casi iguales) o a que pase el máximo.
 * Una página que carga o un aviso que aparece cambian la pantalla: así el modelo no actúa sobre una imagen que ya cambió.
 * Los anuncios animados nunca se estabilizan del todo: por eso hay un máximo.
 */
async function esperarEstable(maxMs = 6000, minMs = 500) {
  const t0 = Date.now();
  await sleep(minMs);
  let prev = await miniatura().catch(() => null);
  while (prev && Date.now() - t0 < maxMs) {
    await sleep(450);
    const cur = await miniatura().catch(() => null);
    if (!cur) break;
    if (diferencia(prev, cur) < 0.6) return { estable: true, ms: Date.now() - t0 };
    prev = cur;
  }
  return { estable: false, ms: Date.now() - t0 };
}

/** Título de la ventana activa (en Firefox es el de la pestaña actual). */
const tituloVentana = async () => (await run('xdotool', ['getactivewindow', 'getwindowname']).catch(() => '')).trim();

/** Avisos de la llamada en curso (p. ej. coordenadas ajustadas): se añaden al texto que recibe el modelo. */
/**
 * Un número entero entre lo y hi. Si el modelo pide una coordenada fuera de la pantalla (le pasa a menudo: calcula sobre un marco más grande)
 * NO se rechaza: se ajusta al borde y se le avisa, para que no pierda el turno ni se atasque.
 */
const num = (v, n, lo, hi) => {
  const x = Math.round(Number(v));
  if (!Number.isFinite(x)) throw new Error(`«${n}» debe ser un número entre ${lo} y ${hi}`);
  if (x < lo || x > hi) {
    const aj = x < lo ? lo : hi;
    P().avisos.push(`Ajusté «${n}» de ${x} a ${aj}: la pantalla va de ${lo} a ${hi}. Mira bien la captura: las coordenadas son de la imagen completa (${W}×${H}).`);
    return aj;
  }
  return x;
};
const X = (v) => num(v, 'x', 0, W - 1);
const Y = (v) => num(v, 'y', 0, H - 1);
const BOTON = { izquierdo: '1', medio: '2', derecho: '3' };
const PROCESOS = { firefox: 'firefox-esr', terminal: 'xterm', juego: 'Carro.x86_64', wichi: 'Wichi' };
const REGISTROS = { juego: '/tmp/juego.log' };
const APPS = {
  firefox: (a) => ['firefox-esr', ['--no-remote', '--no-sandbox', '--new-window', a.url && /^https?:\/\//i.test(a.url) ? a.url : 'about:blank']],
  juego: () => ['/opt/juego/Carro.x86_64', ['--rendering-method', 'gl_compatibility', '--rendering-driver', 'opengl3', '--resolution', '1280x720', '--position', '0,0', '--print-fps']],
  wichi: () => ['/opt/wichi-app/Wichi', []],
  terminal: () => ['xterm', ['-geometry', '110x32', '-bg', 'black', '-fg', 'white', '-fa', 'DejaVu Sans Mono', '-fs', '12']],
};

// ── Catálogo cerrado de aplicaciones instalables ──────────────────────────────────────────────────────────────────────────────────────
// El modelo NO elige de dónde se descarga nada: solo puede pedir el «id» de una entrada de este catálogo, que escribe quien arma la VM
// (catalogo.json dentro de la imagen y, opcional, /opt/pantalla/catalogo-usuario.json montado de solo lectura desde tu equipo).
// Cada entrada lleva su URL https y el SHA-256 del archivo: si no coincide, no se instala. No se acepta ninguna URL, comando ni nombre de paquete del modelo.
const DIR_APPS = '/home/wichi/apps';
const TIPOS = { zip: ['unzip', ['-q', '-o']], 'tar.xz': ['tar', ['-xJf']], 'tar.gz': ['tar', ['-xzf']] };
function validarEntrada(e) {
  if (!e || typeof e !== 'object') return 'entrada no es un objeto';
  if (!/^[a-z][a-z0-9-]{1,30}$/.test(e.id || '')) return 'id inválido';
  if (['firefox', 'terminal', 'juego', 'wichi'].includes(e.id)) return 'id reservado';
  if (!/^https:\/\/[a-z0-9.-]+\/[^\s'"`$;|&<>]+$/i.test(e.url || '')) return 'url debe ser https y sin caracteres de shell';
  if (!/^[0-9a-f]{64}$/.test(e.sha256 || '')) return 'falta sha256 (64 hex)';
  if (!TIPOS[e.tipo]) return 'tipo debe ser zip, tar.xz o tar.gz';
  if (!e.ejecutable || /^\/|\.\./.test(e.ejecutable) || /[\s'"`$;|&<>]/.test(e.ejecutable)) return 'ejecutable debe ser una ruta relativa simple';
  if (!(Number(e.maxMB) > 0 && Number(e.maxMB) <= 600)) return 'maxMB debe estar entre 1 y 600';
  return '';
}
function cargarCatalogo() {
  const out = new Map();
  for (const f of ['/opt/pantalla/catalogo.json', '/opt/pantalla/catalogo-usuario.json', process.env.PANTALLA_CATALOGO || '']) {
    if (!f || !fs.existsSync(f)) continue;
    let lista; try { lista = JSON.parse(fs.readFileSync(f, 'utf8')); } catch (e) { console.error('[pantalla] catálogo ilegible', f, e.message); continue; }
    for (const e of Array.isArray(lista) ? lista : []) {
      const m = validarEntrada(e);
      if (m) { console.error('[pantalla] entrada de catálogo descartada (' + (e && e.id) + '): ' + m); continue; }
      out.set(e.id, e);
    }
  }
  return out;
}
const CATALOGO = cargarCatalogo();
// Apps que el AGENTE pidió agregar y el usuario aprobó (ver pedir_agregar_app): quedan en /priv/datos para que
// sobrevivan a que se reinicie la VM, separadas del catálogo cerrado (que nadie arma a mano, siempre con URL https
// y huella SHA-256 ya fijas). El agente nunca elige un id que ya exista: Slug() lo resuelve antes de guardar.
const ARCHIVO_AGENTE = '/priv/datos/catalogo-agente.json';
function cargarCatalogoAgente() {
  try { return JSON.parse(fs.readFileSync(ARCHIVO_AGENTE, 'utf8')); } catch { return []; }
}
function guardarEnCatalogoAgente(e) {
  const lista = cargarCatalogoAgente();
  lista.push(e);
  fs.mkdirSync('/priv/datos', { recursive: true });
  fs.writeFileSync(ARCHIVO_AGENTE, JSON.stringify(lista, null, 2));
}
for (const e of cargarCatalogoAgente()) { const m = validarEntrada(e); if (!m) CATALOGO.set(e.id, e); }
const comm = (e) => e.ejecutable.split('/').pop().slice(0, 15);
for (const e of CATALOGO.values()) { PROCESOS[e.id] = comm(e); APPS[e.id] = () => [`${DIR_APPS}/${e.id}/${e.ejecutable}`, e.args || []]; }
function slugDe(nombre) {
  let s = String(nombre || '').toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-+|-+$/g, '').slice(0, 24) || 'app';
  if (/^[a-z]/.test(s)) { /* ok */ } else s = 'a' + s;
  let id = s, n = 1;
  while (CATALOGO.has(id) || ['firefox', 'terminal', 'juego', 'wichi'].includes(id)) id = s + '-' + (++n);
  return id;
}
/** Como instalarDelCatalogo, pero para una app NUEVA que el agente propuso: no hay un SHA-256 previo que exigir —
 * se calcula al bajarla y se guarda ese, para que la próxima vez (o si se vuelve a pedir) quede fija de verdad. */
async function instalarNueva(e) {
  const tmp = `/tmp/descarga-${e.id}-${randomBytes(4).toString('hex')}.${e.tipo}`;
  try {
    const { createHash } = await import('node:crypto');
    const { Readable } = await import('node:stream');
    const { pipeline } = await import('node:stream/promises');
    const r = await fetch(e.url, { redirect: 'follow', signal: AbortSignal.timeout(10 * 60 * 1000) });
    if (!r.ok || !r.body) throw new Error('la descarga falló (HTTP ' + r.status + ')');
    if (!/^https:\/\//.test(r.url)) throw new Error('la descarga terminó en una dirección que no es https');
    const hash = createHash('sha256'); let bytes = 0; const tope = e.maxMB * 1024 * 1024;
    const cuenta = async function* (src) { for await (const c of src) { bytes += c.length; if (bytes > tope) throw new Error('el archivo supera los ' + e.maxMB + ' MB indicados'); hash.update(c); yield c; } };
    await pipeline(Readable.fromWeb(r.body), cuenta, fs.createWriteStream(tmp, { mode: 0o644 }));
    e.sha256 = hash.digest('hex');
    const destino = `${DIR_APPS}/${e.id}`;
    await run('setpriv', ['--reuid=' + UID_ESCRITORIO, '--regid=' + UID_ESCRITORIO, '--clear-groups', 'mkdir', '-p', destino]);
    const [bin, base] = TIPOS[e.tipo];
    const args = e.tipo === 'zip' ? [...base, tmp, '-d', destino] : [...base, tmp, '-C', destino];
    const [c2, a2] = comoUsuario(UID_ESCRITORIO, bin, args);
    await run(c2, a2, { timeout: 5 * 60 * 1000 });
    const exe = `${destino}/${e.ejecutable}`;
    if (!fs.existsSync(exe)) throw new Error('se descomprimió pero no aparece el ejecutable «' + e.ejecutable + '» dentro del paquete');
    await run('setpriv', ['--reuid=' + UID_ESCRITORIO, '--regid=' + UID_ESCRITORIO, '--clear-groups', 'chmod', '0755', exe]).catch(() => {});
    guardarEnCatalogoAgente(e);
    CATALOGO.set(e.id, e); PROCESOS[e.id] = comm(e); APPS[e.id] = () => [`${DIR_APPS}/${e.id}/${e.ejecutable}`, e.args || []];
    return `El usuario aprobó: instalé ${e.nombre || e.id} (${(bytes / 1048576).toFixed(0)} MB). Ábrela con abrir_aplicacion nombre=${e.id}. Queda en el catálogo para la próxima vez (catalogo_aplicaciones).`;
  } catch (err) {
    await run('rm', ['-rf', `${DIR_APPS}/${e.id}`]).catch(() => {});
    throw err;
  } finally { fs.rmSync(tmp, { force: true }); }
}
const instalada = (e) => fs.existsSync(`${DIR_APPS}/${e.id}/${e.ejecutable}`);
const ENUM_APPS = ['firefox', 'terminal', 'juego', 'wichi', ...CATALOGO.keys()];
const instalando = new Set();
async function instalarDelCatalogo(e) {
  if (instalada(e)) return `${e.nombre || e.id} ya estaba instalada.`;
  if (instalando.has(e.id)) throw new Error('ya se está instalando; espera y vuelve a intentar');
  instalando.add(e.id);
  const tmp = `/tmp/descarga-${e.id}-${randomBytes(4).toString('hex')}.${e.tipo}`;
  try {
    const { createHash } = await import('node:crypto');
    const { Readable } = await import('node:stream');
    const { pipeline } = await import('node:stream/promises');
    const r = await fetch(e.url, { redirect: 'follow', signal: AbortSignal.timeout(10 * 60 * 1000) });
    if (!r.ok || !r.body) throw new Error('la descarga falló (HTTP ' + r.status + ')');
    if (!/^https:\/\//.test(r.url)) throw new Error('la descarga terminó en una dirección que no es https');
    const hash = createHash('sha256'); let bytes = 0; const tope = e.maxMB * 1024 * 1024;
    const cuenta = async function* (src) { for await (const c of src) { bytes += c.length; if (bytes > tope) throw new Error('el archivo supera el tamaño máximo del catálogo (' + e.maxMB + ' MB)'); hash.update(c); yield c; } };
    await pipeline(Readable.fromWeb(r.body), cuenta, fs.createWriteStream(tmp, { mode: 0o644 }));
    const got = hash.digest('hex');
    if (got !== e.sha256) throw new Error('el SHA-256 no coincide (' + got.slice(0, 12) + '… ≠ ' + e.sha256.slice(0, 12) + '…): NO se instaló');
    const destino = `${DIR_APPS}/${e.id}`;
    await run('setpriv', ['--reuid=' + UID_ESCRITORIO, '--regid=' + UID_ESCRITORIO, '--clear-groups', 'mkdir', '-p', destino]);
    const [bin, base] = TIPOS[e.tipo];
    const args = e.tipo === 'zip' ? [...base, tmp, '-d', destino] : [...base, tmp, '-C', destino];
    const [c2, a2] = comoUsuario(UID_ESCRITORIO, bin, args);
    await run(c2, a2, { timeout: 5 * 60 * 1000 });
    const exe = `${destino}/${e.ejecutable}`;
    if (!fs.existsSync(exe)) throw new Error('se descomprimió pero no aparece el ejecutable «' + e.ejecutable + '»');
    await run('setpriv', ['--reuid=' + UID_ESCRITORIO, '--regid=' + UID_ESCRITORIO, '--clear-groups', 'chmod', '0755', exe]).catch(() => {});
    return `Instalé ${e.nombre || e.id} (${(bytes / 1048576).toFixed(0)} MB, SHA-256 verificado). Ábrela con abrir_aplicacion nombre=${e.id}.`;
  } catch (err) {
    await run('rm', ['-rf', `${DIR_APPS}/${e.id}`]).catch(() => {});   // nada a medias
    throw err;
  } finally { fs.rmSync(tmp, { force: true }); instalando.delete(e.id); }
}

/** Cada herramienta devuelve el texto de lo que hizo; si `foto` es true se adjunta una captura nueva. */
const TOOLS = {
  catalogo_aplicaciones: {
    description: 'Lista las aplicaciones que se pueden instalar en esta máquina virtual desde el catálogo cerrado (no se puede instalar nada fuera de él) y cuáles ya están instaladas. Sin captura.',
    schema: { type: 'object', properties: {} },
    foto: false,
    run: async () => (CATALOGO.size ? [...CATALOGO.values()].map((e) => `· ${e.id}: ${e.nombre || e.id} — ${e.descripcion || ''} [${instalada(e) ? 'instalada' : 'no instalada'}]`).join('\n') : 'El catálogo está vacío: no hay nada instalable.'),
  },
  instalar_aplicacion: {
    description: 'Descarga e instala una aplicación del catálogo cerrado (mira catalogo_aplicaciones). Solo se puede pedir el «id»: la dirección de descarga y su huella SHA-256 vienen del catálogo, no de ti. Tarda de segundos a unos minutos. Después se abre con abrir_aplicacion.',
    schema: { type: 'object', properties: { id: { type: 'string', enum: [...CATALOGO.keys()] } }, required: ['id'] },
    foto: false,
    run: async (a) => {
      const e = CATALOGO.get(a.id);
      if (!e) throw new Error('«' + a.id + '» no está en el catálogo. Usa catalogo_aplicaciones para ver las disponibles.');
      return instalarDelCatalogo(e);
    },
  },
  pedir_agregar_app: {
    description: 'Pide agregar al catálogo (y de paso instalar) una aplicación que NO está en catalogo_aplicaciones, dando tú la dirección de descarga. SIEMPRE se le pregunta al usuario antes (aunque esté en modo Auto): si dice que no, esta herramienta falla y no se instala nada; no lo intentes de nuevo sin que el usuario lo pida. Si dice que sí, se instala sin que tengas que configurar nada más. Solo .zip, .tar.gz o .tar.xz, y la dirección debe ser https.',
    schema: {
      type: 'object',
      properties: {
        nombre: { type: 'string', description: 'Nombre para mostrar, p. ej. "VLC"' },
        descripcion: { type: 'string', description: 'Una frase de qué es y para qué la quieres' },
        url: { type: 'string', description: 'Dirección https directa del .zip/.tar.gz/.tar.xz' },
        ejecutable: { type: 'string', description: 'Ruta relativa DENTRO del paquete al programa a correr, p. ej. "vlc-3.0/vlc"' },
        args: { type: 'array', items: { type: 'string' }, description: 'Argumentos opcionales para abrirla' },
        maxMB: { type: 'number', description: 'Tamaño máximo esperado en MB (entre 1 y 600); se detiene si se pasa' },
      },
      required: ['nombre', 'url', 'ejecutable', 'maxMB'],
    },
    foto: false,
    run: async (a) => {
      const id = slugDe(a.nombre);
      const tipo = /\.zip$/i.test(a.url) ? 'zip' : /\.tar\.xz$/i.test(a.url) ? 'tar.xz' : /\.(?:tar\.gz|tgz)$/i.test(a.url) ? 'tar.gz' : '';
      const e = { id, nombre: String(a.nombre || '').slice(0, 60), descripcion: String(a.descripcion || '').slice(0, 200), url: a.url, tipo, ejecutable: String(a.ejecutable || '').trim(), args: Array.isArray(a.args) ? a.args.slice(0, 10).map(String) : [], maxMB: Number(a.maxMB) };
      const m = validarEntrada({ ...e, sha256: '0'.repeat(64) }); // sha256 todavía no existe: se calcula al instalar
      if (m && m !== 'falta sha256 (64 hex)') throw new Error('No se puede agregar: ' + m);
      if (!tipo) throw new Error('La dirección debe terminar en .zip, .tar.gz, .tgz o .tar.xz');
      return instalarNueva(e);
    },
  },
  captura: {
    description: 'Toma una captura de la pantalla del escritorio virtual (1280×800). Úsala al empezar y siempre antes de decidir dónde hacer clic. Las coordenadas de la imagen son las de la pantalla (x de 0 a 1279, y de 0 a 799). Si tus clics fallan o caen en otro sitio, pide la captura con cuadricula=true: dibuja líneas cada 100 píxeles con su número.',
    schema: { type: 'object', properties: {} },
    foto: true,
    run: async () => `Pantalla de ${W}×${H} píxeles. Origen (0,0) arriba a la izquierda. x va de 0 a ${W - 1} e y de 0 a ${H - 1}.`,
  },
  esperar_pagina: {
    description: 'Espera a que la pantalla deje de cambiar (una página terminando de cargar, un aviso que aparece) hasta un máximo de 15 segundos y devuelve una captura. Úsala después de abrir una página o hacer clic en un enlace, antes de leer o de pulsar algo.',
    schema: { type: 'object', properties: { max_segundos: { type: 'number' } } },
    foto: true,
    run: async (a) => { const s = Math.min(15, Math.max(1, Number(a.max_segundos) || 8)); const r = await esperarEstable(s * 1000, 800); return r.estable ? `La pantalla se estabilizó tras ${(r.ms / 1000).toFixed(1)} s.` : `Pasaron ${s} s y la pantalla sigue cambiando (probablemente anuncios o animaciones); puedes continuar.`; },
  },
  leer_pagina: {
    description: 'Lee el TEXTO de la página que está en Firefox (selecciona todo y lo copia) y lo devuelve como texto, sin capturas. Es la forma más fiable de leer datos (user-agent, cifras, hashes, tablas): mejor que desplazarte mirando imágenes. El foco debe estar en la página (no en la barra de direcciones). Puedes limitar con «maximo» (caracteres, por defecto 8000) y saltar los primeros con «desde».',
    schema: { type: 'object', properties: { maximo: { type: 'integer' }, desde: { type: 'integer' } } },
    foto: false,
    run: async (a) => {
      await run('xdotool', ['key', '--clearmodifiers', 'ctrl+a']);
      await sleep(250);
      await run('xdotool', ['key', '--clearmodifiers', 'ctrl+c']);
      await sleep(400);
      let txt = '';
      try { txt = await run('xclip', ['-selection', 'clipboard', '-o'], { timeout: 8000 }); } catch { txt = ''; }
      await run('xdotool', ['key', '--clearmodifiers', 'ctrl+Home']).catch(() => {});
      txt = String(txt).replace(/\r/g, '').replace(/[ \t]+\n/g, '\n').replace(/\n{3,}/g, '\n\n').trim();
      const titulo = await tituloVentana();
      if (!txt) return `No pude leer texto (¿hay una página abierta con el foco en ella?). Pestaña: ${titulo}`;
      const desde = Math.max(0, Math.round(Number(a.desde) || 0));
      const max = Math.min(30000, Math.max(500, Math.round(Number(a.maximo) || 8000)));
      const trozo = txt.slice(desde, desde + max);
      const resto = txt.length - (desde + trozo.length);
      const url = /^(https?:\/\/\S+)$/.test(txt) ? '\n(Ojo: solo copié una dirección; el foco estaba en la barra de direcciones. Haz clic en un espacio vacío de la página y repite.)' : '';
      return `Pestaña: ${titulo}\nTexto de la página (${txt.length} caracteres${desde ? `, desde ${desde}` : ''}):\n${trozo}${resto > 0 ? `\n… faltan ${resto} caracteres: pide más con desde=${desde + trozo.length}.` : ''}${url}`;
    },
  },
  pestana: {
    description: 'Maneja las pestañas de Firefox sin cerrar la ventana. accion: «nueva» (con url opcional http/https), «siguiente», «anterior», «ir» (con n de 1 a 8) o «cerrar» (cierra la pestaña actual; si es la última, Firefox queda abierto con una pestaña vacía). Devuelve el título de la pestaña que queda activa.',
    schema: { type: 'object', properties: { accion: { type: 'string', enum: ['nueva', 'siguiente', 'anterior', 'ir', 'cerrar'] }, url: { type: 'string' }, n: { type: 'integer' } }, required: ['accion'] },
    foto: true,
    run: async (a) => {
      const k = (...t) => run('xdotool', ['key', '--clearmodifiers', ...t]);
      switch (a.accion) {
        case 'nueva':
          await k('ctrl+t'); await sleep(500);
          if (a.url) {
            if (!/^https?:\/\//i.test(a.url)) throw new Error('«url» debe empezar por http:// o https://');
            await run('xdotool', ['type', '--delay', '12', '--clearmodifiers', '--', a.url]); await sleep(150); await k('Return');
            await esperarEstable(8000, 1200);
          }
          break;
        case 'siguiente': await k('ctrl+Tab'); break;
        case 'anterior': await k('ctrl+shift+Tab'); break;
        case 'ir': { const n = Math.round(Number(a.n)); if (!(n >= 1 && n <= 8)) throw new Error('«n» debe ser de 1 a 8'); await k('alt+' + n); break; }
        case 'cerrar': await k('ctrl+w'); break;
        default: throw new Error('accion debe ser nueva, siguiente, anterior, ir o cerrar');
      }
      await sleep(500);
      return `Pestaña (${a.accion}) hecha. Pestaña activa: ${await tituloVentana()}`;
    },
  },
  zoom: {
    description: 'Amplía una región de la pantalla para leer texto pequeño o ver detalles. Da la esquina superior izquierda (x1, y1) y la inferior derecha (x2, y2) EN COORDENADAS DE LA PANTALLA. La imagen que recibes está ampliada, pero para hacer clic sigues usando las coordenadas de la pantalla completa, no las de la imagen ampliada.',
    schema: { type: 'object', properties: { x1: { type: 'integer' }, y1: { type: 'integer' }, x2: { type: 'integer' }, y2: { type: 'integer' } }, required: ['x1', 'y1', 'x2', 'y2'] },
    foto: true,
    zona: (a) => {
      const x1 = X(a.x1), y1 = Y(a.y1), x2 = X(a.x2), y2 = Y(a.y2);
      if (x2 - x1 < 20 || y2 - y1 < 20) throw new Error('La región debe medir al menos 20×20 píxeles (x2 > x1 e y2 > y1)');
      return { x: x1, y: y1, w: x2 - x1, h: y2 - y1 };
    },
    run: async (a) => { const z = TOOLS.zoom.zona(a); return `Región ampliada: (${z.x}, ${z.y}) a (${z.x + z.w}, ${z.y + z.h}) de la pantalla de ${W}×${H}. Para actuar, usa coordenadas de la pantalla completa.`; },
  },
  clic: {
    description: 'Hace clic en la posición (x, y) de la pantalla. boton: izquierdo (por defecto), medio o derecho. veces: 1, 2 (doble clic) o 3. Devuelve una captura nueva con un círculo rojo donde hiciste clic.',
    schema: { type: 'object', properties: { x: { type: 'integer' }, y: { type: 'integer' }, boton: { type: 'string', enum: ['izquierdo', 'medio', 'derecho'] }, veces: { type: 'integer', enum: [1, 2, 3] } }, required: ['x', 'y'] },
    foto: true,
    run: async (a) => {
      const x = X(a.x), y = Y(a.y), b = BOTON[a.boton ?? 'izquierdo'];
      if (!b) throw new Error('boton debe ser izquierdo, medio o derecho');
      const veces = [1, 2, 3].includes(Number(a.veces)) ? Number(a.veces) : 1;
      await xdo(['mousemove', '--sync', String(x), String(y), 'click', '--repeat', String(veces), '--delay', '80', b]);
      P().ultimo = { x, y };
      return `Clic ${a.boton ?? 'izquierdo'}${veces > 1 ? ' ×' + veces : ''} en (${x}, ${y}).`;
    },
  },
  mover: {
    description: 'Mueve el puntero a (x, y) sin hacer clic (por ejemplo, para abrir un menú al pasar por encima).',
    schema: { type: 'object', properties: { x: { type: 'integer' }, y: { type: 'integer' } }, required: ['x', 'y'] },
    foto: true,
    run: async (a) => { const x = X(a.x), y = Y(a.y); await xdo(['mousemove', '--sync', String(x), String(y)]); P().ultimo = { x, y }; return `Puntero en (${x}, ${y}).`; },
  },
  arrastrar: {
    description: 'Arrastra con el botón izquierdo desde (x1, y1) hasta (x2, y2).',
    schema: { type: 'object', properties: { x1: { type: 'integer' }, y1: { type: 'integer' }, x2: { type: 'integer' }, y2: { type: 'integer' } }, required: ['x1', 'y1', 'x2', 'y2'] },
    foto: true,
    run: async (a) => {
      const x1 = X(a.x1), y1 = Y(a.y1), x2 = X(a.x2), y2 = Y(a.y2);
      await xdo(['mousemove', '--sync', String(x1), String(y1), 'mousedown', '1', 'mousemove', '--sync', String(Math.round((x1 + x2) / 2)), String(Math.round((y1 + y2) / 2)), 'mousemove', '--sync', String(x2), String(y2), 'mouseup', '1']);
      P().ultimo = { x: x2, y: y2 };
      return `Arrastre de (${x1}, ${y1}) a (${x2}, ${y2}).`;
    },
  },
  escribir: {
    description: 'Escribe texto con el teclado en la ventana que tiene el foco (primero haz clic en el campo). Máximo 2000 caracteres. Para Enter, Tab o atajos usa «tecla».',
    schema: { type: 'object', properties: { texto: { type: 'string' } }, required: ['texto'] },
    foto: true,
    run: async (a) => {
      const t = String(a.texto ?? '');
      if (!t.length || t.length > 2000) throw new Error('«texto» debe tener entre 1 y 2000 caracteres');
      await run('xdotool', ['type', '--delay', '25', '--clearmodifiers', '--', t], { timeout: 60000 });
      return `Escribí ${t.length} caracteres.`;
    },
  },
  tecla: {
    description: 'Pulsa una tecla o un atajo, por ejemplo «Return», «Tab», «Escape», «ctrl+l», «alt+Left», «ctrl+a». Varias separadas por espacio se pulsan en orden («ctrl+l Return»).',
    schema: { type: 'object', properties: { teclas: { type: 'string' } }, required: ['teclas'] },
    foto: true,
    run: async (a) => {
      const k = String(a.teclas ?? '').trim();
      if (!/^[\w+\- ]{1,100}$/.test(k)) throw new Error('«teclas» no es válido (ejemplos: Return, ctrl+l, alt+Left)');
      await run('xdotool', ['key', '--clearmodifiers', ...k.split(/\s+/)]);
      return `Pulsé ${k}.`;
    },
  },
  mantener_tecla: {
    description: 'Mantiene pulsadas una o varias teclas a la vez durante unos segundos (0,1 a 10) y las suelta. Sirve para juegos y para mover algo de forma continua: «w» para avanzar, «w d» para avanzar girando, «shift» para correr, «space». Varias teclas separadas por espacio se pulsan juntas. Siempre las suelta al terminar.',
    schema: { type: 'object', properties: { teclas: { type: 'string' }, segundos: { type: 'number' } }, required: ['teclas', 'segundos'] },
    foto: true,
    run: async (a) => {
      const k = String(a.teclas ?? '').trim();
      if (!/^[\w+\- ]{1,60}$/.test(k)) throw new Error('«teclas» no es válido (ejemplos: w, "w d", shift, space)');
      const lista = k.split(/\s+/);
      if (lista.length > 6) throw new Error('Como máximo 6 teclas a la vez');
      const s = Number(a.segundos);
      if (!Number.isFinite(s) || s < 0.1 || s > 10) throw new Error('«segundos» debe estar entre 0,1 y 10');
      try {
        await run('xdotool', ['keydown', '--clearmodifiers', ...lista]);
        await sleep(Math.round(s * 1000));
      } finally {
        await run('xdotool', ['keyup', ...lista]).catch(() => {});
      }
      return `Mantuve ${lista.join(' + ')} durante ${s} s y las solté.`;
    },
  },
  cerrar_aplicacion: {
    description: 'Cierra una aplicación abierta: firefox, terminal o juego.',
    schema: { type: 'object', properties: { nombre: { type: 'string', enum: ENUM_APPS } }, required: ['nombre'] },
    foto: true,
    run: async (a) => {
      const proc = PROCESOS[a.nombre];
      if (!proc) throw new Error('nombre debe ser firefox, terminal o juego');
      await matar(proc);
      return `Cerré ${a.nombre}.`;
    },
  },
  leer_registro: {
    description: 'Lee las últimas líneas de la salida del juego (nombre «juego»): los FPS (cada segundo) y los errores. No devuelve captura. Útil para medir si el juego va fluido o para ver por qué falló.',
    schema: { type: 'object', properties: { nombre: { type: 'string', enum: ['juego'] }, lineas: { type: 'integer' } }, required: ['nombre'] },
    foto: false,
    run: async (a) => {
      const f = REGISTROS[a.nombre];
      if (!f) throw new Error('nombre debe ser juego');
      const n = Math.min(100, Math.max(1, Math.round(Number(a.lineas) || 20)));
      let txt = '';
      try { txt = fs.readFileSync(f, 'utf8'); } catch { return 'Aún no hay registro (¿abriste el juego?).'; }
      const l = txt.split('\n').filter((x) => x.trim()).slice(-n);
      return l.length ? l.join('\n') : '(registro vacío)';
    },
  },
  scroll: {
    description: 'Desplaza con la rueda del ratón. direccion: arriba, abajo, izquierda o derecha. cantidad: de 1 a 20 pasos (por defecto 5). Si das x e y, primero mueve el puntero ahí.',
    schema: { type: 'object', properties: { direccion: { type: 'string', enum: ['arriba', 'abajo', 'izquierda', 'derecha'] }, cantidad: { type: 'integer' }, x: { type: 'integer' }, y: { type: 'integer' } }, required: ['direccion'] },
    foto: true,
    run: async (a) => {
      const b = { arriba: '4', abajo: '5', izquierda: '6', derecha: '7' }[a.direccion];
      if (!b) throw new Error('direccion debe ser arriba, abajo, izquierda o derecha');
      const n = Math.min(20, Math.max(1, Math.round(Number(a.cantidad) || 5)));
      if (a.x !== undefined && a.y !== undefined) await xdo(['mousemove', '--sync', String(X(a.x)), String(Y(a.y))]);
      await run('xdotool', ['click', '--repeat', String(n), '--delay', '40', b]);
      return `Desplacé ${a.direccion} ${n} pasos.`;
    },
  },
  esperar: {
    description: 'Espera unos segundos (1 a 10) a que cargue una página o termine una animación y devuelve una captura.',
    schema: { type: 'object', properties: { segundos: { type: 'number' } } },
    foto: true,
    run: async (a) => { const s = Math.min(10, Math.max(1, Number(a.segundos) || 2)); await sleep(s * 1000); return `Esperé ${s} s.`; },
  },
  abrir_aplicacion: {
    description: 'Abre una aplicación del escritorio virtual: «firefox» (con url opcional http/https), «terminal» (una terminal dentro de esta máquina virtual, aislada de la computadora real) «juego» (el juego Carros, de Godot; va lento porque no hay tarjeta gráfica: espera unos 15 s a que cargue) o «wichi» (la app Wichi de escritorio, con sus propios datos aislados de tu PC). El juego guarda su registro (con los FPS) y puedes leerlo con leer_registro. También abre las aplicaciones del catálogo que ya hayas instalado con instalar_aplicacion (mira catalogo_aplicaciones).',
    schema: { type: 'object', properties: { nombre: { type: 'string', enum: ENUM_APPS }, url: { type: 'string' } }, required: ['nombre'] },
    foto: true,
    run: async (a) => {
      const def = APPS[a.nombre];
      if (!def) throw new Error('nombre debe ser firefox, terminal o juego');
      if (a.nombre === 'terminal' && SIN_TERMINAL) throw new Error('La terminal está desactivada en esta máquina virtual (hay credenciales dentro). Usa la aplicación o el navegador.');
      const [cmd, args] = def(a);
      if (CATALOGO.has(a.nombre) && !instalada(CATALOGO.get(a.nombre))) throw new Error('«' + a.nombre + '» aún no está instalada: usa instalar_aplicacion con id=' + a.nombre + '.');
      // cada pantalla extra tiene su propio perfil de Firefox: dos Firefox no pueden compartir un perfil (se bloquea)
      if (a.nombre === 'firefox' && P().perfil) {
        await run('setpriv', ['--reuid=' + UID_ESCRITORIO, '--regid=' + UID_ESCRITORIO, '--clear-groups', 'mkdir', '-p', P().perfil]).catch(() => {});
        args.unshift('-profile', P().perfil);
      }
      let stdio = 'ignore';
      let env = P().env;
      if (a.nombre === 'wichi') {
        if (!fs.existsSync(cmd)) throw new Error('La app Wichi no está instalada en esta máquina virtual');
        await matar(PROCESOS.wichi); // un solo ejemplar (en esta pantalla)
        env = { ...P().env, HOME: '/priv/datos', XDG_CONFIG_HOME: '/priv/datos/.config' };
        if (APP_CONEXION.url && APP_CONEXION.password) Object.assign(env, { WICHI_AUTOSERVER_URL: APP_CONEXION.url, WICHI_AUTOSERVER_PASSWORD: APP_CONEXION.password, WICHI_AUTOSERVER_NAME: APP_CONEXION.nombre });
        // la carpeta la crea y la posee el usuario de la app (el escritorio no puede entrar a /priv)
        await run('setpriv', ['--reuid=' + UID_APP, '--regid=' + UID_APP, '--clear-groups', 'mkdir', '-p', '/priv/datos/.config']).catch(() => {});
      }
      if (a.nombre === 'juego') {
        if (!fs.existsSync(cmd)) throw new Error('El juego no está instalado en esta máquina virtual');
        await matar(PROCESOS.juego); // un solo ejemplar (en esta pantalla)
        const fd = fs.openSync(REGISTROS.juego, 'w');
        stdio = ['ignore', fd, fd];
        env = { ...P().env, LIBGL_ALWAYS_SOFTWARE: '1', GALLIUM_DRIVER: 'llvmpipe', LP_NUM_THREADS: String(Math.max(1, Number(process.env.PANTALLA_HILOS) || 4)) };
      }
      const [c2, a2] = comoUsuario(a.nombre === 'wichi' ? UID_APP : UID_ESCRITORIO, cmd, args);
      const p = spawn(c2, a2, { env, detached: true, stdio, cwd: a.nombre === 'juego' ? '/opt/juego' : a.nombre === 'wichi' ? '/priv/datos' : '/home/wichi' });
      p.unref();
      await sleep(CATALOGO.has(a.nombre) ? 4000 : a.nombre === 'firefox' ? 3000 : a.nombre === 'juego' ? 12000 : a.nombre === 'wichi' ? 6000 : 1500);
      let estado = '';
      if (a.nombre === 'firefox') { const r = await esperarEstable(10000, 500); estado = ` Pestaña: ${await tituloVentana()}.${r.estable ? '' : ' La página sigue cargando o tiene animaciones.'}`; }
      return `Abrí ${a.nombre}${a.nombre === 'firefox' && a.url ? ' en ' + a.url : ''}${a.nombre === 'juego' ? ' (puede seguir cargando; espera y toma otra captura)' : ''}.${estado}`;
    },
  },
};

const EN_LOTE = ['clic', 'mover', 'arrastrar', 'escribir', 'tecla', 'mantener_tecla', 'scroll', 'esperar', 'esperar_pagina', 'pestana', 'abrir_aplicacion', 'cerrar_aplicacion'];
TOOLS.lote = {
  description: `Ejecuta VARIAS acciones seguidas en un solo paso (máx. 10) y devuelve UNA captura al final, para ir más rápido. Cada acción lleva «accion» (una de: ${EN_LOTE.join(', ')}) y los mismos datos que esa herramienta. Si una falla, se detiene y las demás no se ejecutan. Úsalo para secuencias seguras que ya conoces (clic en un campo + escribir + Enter); si dudas de dónde está algo, usa acciones sueltas y mira la captura entre ellas.`,
  schema: { type: 'object', properties: { acciones: { type: 'array', maxItems: 10, items: { type: 'object', properties: { accion: { type: 'string', enum: EN_LOTE }, x: { type: 'integer' }, y: { type: 'integer' }, boton: { type: 'string' }, veces: { type: 'integer' }, x1: { type: 'integer' }, y1: { type: 'integer' }, x2: { type: 'integer' }, y2: { type: 'integer' }, texto: { type: 'string' }, teclas: { type: 'string' }, segundos: { type: 'number' }, direccion: { type: 'string' }, cantidad: { type: 'integer' }, nombre: { type: 'string' }, url: { type: 'string' } }, required: ['accion'] } } }, required: ['acciones'] },
  foto: true,
  run: async (a) => {
    const lista = Array.isArray(a.acciones) ? a.acciones : [];
    if (!lista.length || lista.length > 10) throw new Error('«acciones» debe tener entre 1 y 10 acciones');
    for (const x of lista) if (!EN_LOTE.includes(x?.accion)) throw new Error(`Acción no permitida en un lote: ${x?.accion}`);
    const out = [];
    for (const [i, x] of lista.entries()) {
      try {
        out.push(`${i + 1}. ${await TOOLS[x.accion].run(x)}`);
        await sleep(x.accion === 'esperar' ? 0 : 400);
      } catch (e) {
        out.push(`${i + 1}. ERROR en «${x.accion}»: ${e?.message ?? e}. Se detuvo el lote; las siguientes (${lista.length - i - 1}) no se ejecutaron.`);
        return out.join('\n');
      }
    }
    return out.join('\n');
  },
};

// ── Pantallas: la principal (:99, la de siempre) y una por conversación ──
// Cada conversación que usa la VM tiene SU pantalla virtual (Xvfb) con su ratón, su Firefox y su cola de acciones, así dos chats trabajan a la vez sin pisarse.
// Dentro de una pantalla las acciones siguen haciéndose de una en una (un solo puntero).
const MAX_PANTALLAS = Math.max(1, Number(process.env.PANTALLA_MAX) || 3);
const INACTIVA_MS = Math.max(60_000, (Number(process.env.PANTALLA_INACTIVA_MIN) || 20) * 60_000);
const principal = { clave: 'principal', display: process.env.DISPLAY || ':99', env: ENV, ultimo: null, avisos: [], cola: Promise.resolve(), usado: Date.now(), enCurso: 0, perfil: null };
const pantallas = new Map();      // clave de la conversación → pantalla
const pantallaVncPorts = new Map(); // clave → puerto VNC websocket
const vncProcesos = new Map();      // clave → procesos x11vnc/websockify para limpiar
const creando = new Map();        // clave → promesa mientras se crea (para no crear dos veces)
let creacion = Promise.resolve();
const enCreacion = (fn) => { const q = creacion.then(fn, fn); creacion = q.catch(() => {}); return q; };
const als = new AsyncLocalStorage();
const P = () => als.getStore() ?? principal;
const enCola = (p, fn) => { const q = p.cola.then(fn, fn); p.cola = q.catch(() => {}); return q; };
const BAJAR = ['--reuid=' + UID_ESCRITORIO, '--regid=' + UID_ESCRITORIO, '--clear-groups', '--inh-caps=-all', '--bounding-set=-all', '--no-new-privs', 'env', 'HOME=/home/wichi'];
const CERO = String.fromCharCode(0);

/** Cierra, en la pantalla actual, los procesos con ese nombre exacto (otras pantallas no se tocan: se distingue por su variable DISPLAY). */
async function matar(proc) {
  const pids = String(await run('pgrep', ['-x', proc]).catch(() => '')).split('\n').map((x) => x.trim()).filter(Boolean);
  for (const pid of pids) {
    try {
      const env = fs.readFileSync('/proc/' + pid + '/environ', 'utf8').split(CERO);
      if (env.includes('DISPLAY=' + P().display)) process.kill(Number(pid), 'SIGTERM');
    } catch { /* ya no existe */ }
  }
}

async function crearPantalla(clave) {
  const usados = new Set([...pantallas.values()].map((p) => p.display));
  let n = 100; while (usados.has(':' + n)) n++;
  const display = ':' + n;
  const env = { ...ENV, DISPLAY: display };
  try { fs.rmSync('/tmp/.X' + n + '-lock', { force: true }); } catch { /* sin bloqueo viejo */ }
  const xvfb = spawn('setpriv', [...BAJAR, 'Xvfb', display, '-ac', '-screen', '0', `${W}x${H}x24`, '-nolisten', 'tcp'], { stdio: 'ignore', detached: true });
  xvfb.on('error', () => {});
  let listo = false;
  for (let i = 0; i < 60 && !listo; i++) { listo = await new Promise((r) => execFile('xdpyinfo', ['-display', display], { env }, (e) => r(!e))); if (!listo) await sleep(200); }
  if (!listo) { try { process.kill(-xvfb.pid); } catch { /* ya */ } throw new Error('No pude crear una pantalla nueva en la máquina virtual'); }
  const openbox = spawn('setpriv', [...BAJAR, 'DISPLAY=' + display, 'openbox'], { stdio: 'ignore', detached: true });
  openbox.on('error', () => {});
  execFile('setpriv', [...BAJAR, 'DISPLAY=' + display, 'xsetroot', '-solid', '#2b2f36'], { env }, () => {});
  // Levantar x11vnc + websockify para esta pantalla (solo si hay contraseña VNC configurada)
  const vncPass = process.env.PANTALLA_VNC_PASSWORD || '';
  if (vncPass) {
    const vncPort = VNC_PUERTO_BASE + (n - 100);          // 8933, 8934, 8935... según su pantalla, para no chocar (websockify → navegador)
    const rfbPort = 5901 + (n - 100);                     // 5901, 5902, 5903... (x11vnc interno)
    // como la pantalla principal, sin bajar de usuario: el archivo de la clave solo lo puede leer root (así el agente no lo ve)
    const x11vnc = spawn('x11vnc', ['-display', display, '-forever', '-shared', '-noxdamage', '-noshm', '-rfbauth', '/tmp/vnc/passwd', '-rfbport', String(rfbPort)], { env, stdio: 'ignore', detached: true });
    x11vnc.on('error', () => {});
    x11vnc.unref();
    const ws = spawn('websockify', ['--web', '/opt/noVNC', '0.0.0.0:' + vncPort, 'localhost:' + rfbPort], { stdio: 'ignore', detached: true });
    ws.unref();
    pantallaVncPorts.set(clave, vncPort);
    vncProcesos.set(clave, { x11vnc, ws });
  }
  return { clave, display, env, ultimo: null, avisos: [], cola: Promise.resolve(), usado: Date.now(), enCurso: 0, perfil: '/tmp/perfil-ff-' + n, xvfb, openbox };
}

async function liberar(p) {
  pantallas.delete(p.clave);
  pantallaVncPorts.delete(p.clave);
  const vnc = vncProcesos.get(p.clave);
  if (vnc) { try { vnc.x11vnc.kill(); } catch {}; try { vnc.ws.kill(); } catch {}; vncProcesos.delete(p.clave); }
  await als.run(p, async () => { for (const proc of Object.values(PROCESOS)) await matar(proc); });
  for (const h of [p.openbox, p.xvfb]) { try { process.kill(-h.pid, 'SIGTERM'); } catch { try { h.kill(); } catch { /* ya */ } } }
  try { fs.rmSync(p.perfil, { recursive: true, force: true }); } catch { /* sin perfil */ }
}

/** La pantalla de esa conversación (la crea si no existe). Sin clave: la principal. */
async function pantallaDe(claveCruda) {
  if (!claveCruda) return principal;
  const clave = String(claveCruda).replace(/[^\w-]/g, '').slice(0, 64);
  if (!clave) return principal;
  const ya = pantallas.get(clave);
  if (ya) { ya.usado = Date.now(); return ya; }
  if (creando.has(clave)) return creando.get(clave);
  // la creación va de una en una: si dos conversaciones piden pantalla a la vez, sin esto las dos elegirían el mismo número de pantalla
  const prom = enCreacion(async () => {
    const ya2 = pantallas.get(clave);
    if (ya2) { ya2.usado = Date.now(); return ya2; }
    if (pantallas.size >= MAX_PANTALLAS) {
      // se libera la que lleva más tiempo sin usarse, si ya no tiene nada en marcha y lleva un rato quieta
      const candidata = [...pantallas.values()].filter((p) => p.enCurso === 0 && Date.now() - p.usado > 30_000).sort((a, b) => a.usado - b.usado)[0];
      if (!candidata) throw new Error(`Ya hay ${pantallas.size} conversaciones usando la máquina virtual a la vez (el máximo). Espera a que una termine; las pantallas quietas se liberan solas.`);
      await liberar(candidata);
    }
    const p = await crearPantalla(clave);
    pantallas.set(clave, p);
    return p;
  });
  creando.set(clave, prom);
  try { return await prom; } finally { creando.delete(clave); }
}

// las pantallas que nadie usa se cierran solas (liberan memoria)
setInterval(() => {
  for (const p of [...pantallas.values()]) if (p.enCurso === 0 && Date.now() - p.usado > INACTIVA_MS) void liberar(p).catch(() => {});
}, 60_000).unref();

async function llamar(name, args, claveSesion) {
  const t = TOOLS[name];
  if (!t) return { content: [{ type: 'text', text: `Herramienta desconocida: ${name}` }], isError: true };
  let pant;
  try { pant = await pantallaDe(claveSesion); }
  catch (e) { return { content: [{ type: 'text', text: 'Error: ' + (e?.message ?? e) }], isError: true }; }
  pant.enCurso++; pant.usado = Date.now();
  return enCola(pant, () => als.run(pant, async () => {
    try {
      pant.avisos = [];
      let texto = await t.run(args ?? {});
      // tras una acción, se espera a que la pantalla se asiente (en vez de un tiempo fijo) para no devolver una imagen que ya cambió
      const SIN_ESPERA = new Set(['captura', 'esperar', 'esperar_pagina', 'zoom', 'lote', 'pestana', 'mover']);
      if (t.foto && !SIN_ESPERA.has(name)) {
        if (Number(args?.espera_ms) > 0) await sleep(Math.min(5000, Number(args.espera_ms)));
        else await esperarEstable(name === 'scroll' ? 1500 : 4000, 450);
      }
      if (pant.avisos.length) texto += '\n' + [...new Set(pant.avisos)].join('\n');
      const out = [{ type: 'text', text: texto }];
      if (t.foto) out.push({ type: 'image', data: await captura(t.zona ? t.zona(args ?? {}) : undefined, args?.cuadricula === true), mimeType: 'image/jpeg' });
      return { content: out };
    } catch (e) {
      return { content: [{ type: 'text', text: 'Error: ' + (e?.message ?? e) }], isError: true };
    } finally { pant.enCurso--; pant.usado = Date.now(); }
  }));
}

function respuesta(id, req) {
  const { method, params } = req;
  switch (method) {
    case 'initialize': return { jsonrpc: '2.0', id, result: { protocolVersion: PROTOCOL, capabilities: { tools: {} }, serverInfo: { name: 'wichi-pantalla', version: '0.2.0' }, instructions: `Escritorio virtual Linux de ${W}×${H} con Firefox y terminal (cada conversación tiene su propia pantalla). Toma una captura primero; después de cada acción recibes otra captura para comprobar el resultado.` } };
    case 'ping': return { jsonrpc: '2.0', id, result: {} };
    case 'tools/list': return { jsonrpc: '2.0', id, result: { tools: Object.entries(TOOLS).map(([name, t]) => ({ name, description: t.description, inputSchema: t.foto && name !== 'zoom' ? { ...t.schema, properties: { ...(t.schema.properties ?? {}), cuadricula: { type: 'boolean', description: 'true = dibuja una cuadrícula cada 100 píxeles con su número en la captura (para acertar con x e y)' } } } : t.schema })) } };
    default: return { jsonrpc: '2.0', id, error: { code: -32601, message: 'Método no soportado: ' + method } };
  }
}

const okToken = (h) => {
  const m = /^Bearer (.+)$/.exec(h ?? '');
  if (!m) return false;
  const a = Buffer.from(m[1]), b = Buffer.from(TOKEN);
  return a.length === b.length && timingSafeEqual(a, b);
};

const vistaCache = new Map();   // clave de pantalla → última imagen (250 ms)
const server = http.createServer(async (req, res) => {
  const send = (code, obj, extra = {}) => { res.writeHead(code, { 'Content-Type': 'application/json', ...extra }); res.end(obj === undefined ? '' : JSON.stringify(obj)); };
  if (req.method === 'GET' && req.url === '/health') return send(200, { ok: true, ancho: W, alto: H, pantallas: pantallas.size });
  if (!okToken(req.headers.authorization)) return send(401, { error: 'No autorizado' });
  // Vista en vivo para la app (no pasa por la cola del modelo): JPEG de la pantalla + dónde está el puntero (cabecera X-Puntero: «x,y,ancho,alto»)
  if (req.method === 'GET' && req.url.split('?')[0] === '/vista') {
    try {
      // ?sesion=<id de la conversación>: la pantalla de ESA conversación (si todavía no usó la VM, 404); sin parámetro, la principal
      const clave = new URL(req.url, 'http://x').searchParams.get('sesion');
      const pant = clave ? pantallas.get(String(clave).replace(/[^\w-]/g, '').slice(0, 64)) : principal;
      if (!pant) return send(404, { error: 'Esta conversación todavía no usó la máquina virtual' });
      const cache = vistaCache.get(pant.clave);
      if (cache && Date.now() - cache.t < 250) { res.writeHead(200, cache.h); return res.end(cache.b); }
      const { b, h } = await als.run(pant, async () => {
        const [png, pos] = await Promise.all([run('import', ['-window', 'root', 'png:-'], { buffer: true, timeout: 8000 }), run('xdotool', ['getmouselocation'], { timeout: 3000 }).catch(() => '')]);
        const m = /x:(\d+) y:(\d+)/.exec(String(pos));
        const b = await run('convert', ['png:-', '-resize', '960x', '-quality', '60', 'jpeg:-'], { input: png, buffer: true, timeout: 8000 });
        const h = { 'Content-Type': 'image/jpeg', 'Cache-Control': 'no-store', 'X-Puntero': `${m ? m[1] : -1},${m ? m[2] : -1},${W},${H}`, 'Access-Control-Expose-Headers': 'X-Puntero' };
        return { b, h };
      });
      vistaCache.set(pant.clave, { t: Date.now(), h, b });
      res.writeHead(200, h); return res.end(b);
    } catch (e) { return send(503, { error: 'Sin imagen: ' + (e?.message ?? e) }); }
  }
  if (req.method === 'GET' && req.url.split('?')[0] === '/vnc-url') {
    try {
      const clave = new URL(req.url, 'http://x').searchParams.get('sesion');
      let pant = null;
      if (clave) {
        pant = pantallas.get(String(clave).replace(/[^\w-]/g, '').slice(0, 64));
      }
      // Si no hay sesión específica o no existe, usar la primera pantalla secundaria disponible
      if (!pant) {
        for (const [k, p] of pantallas) {
          if (k !== 'principal') { pant = p; break; }
        }
      }
      if (!pant) return send(404, { error: 'Esta conversación todavía no usó la máquina virtual' });
      const puertoVNC = pantallaVncPorts.get(pant.clave);
      const pass = process.env.PANTALLA_VNC_PASSWORD || '';
      if (!puertoVNC || !pass) return send(404, { error: 'VNC no disponible para esta pantalla' });
      return send(200, { url: `http://127.0.0.1:${puertoVNC}/vnc.html`, password: pass });
    } catch (e) { return send(500, { error: 'Error: ' + (e?.message ?? e) }); }
  }
  if (req.method === 'DELETE') return send(200, {});
  if (req.method !== 'POST' || !req.url.startsWith('/mcp')) return send(404, { error: 'No existe' });
  const chunks = [];
  let n = 0;
  for await (const c of req) { n += c.length; if (n > 1 << 20) return send(413, { error: 'Mensaje demasiado grande' }); chunks.push(c); }
  let msg;
  try { msg = JSON.parse(Buffer.concat(chunks).toString('utf8')); } catch { return send(400, { jsonrpc: '2.0', id: null, error: { code: -32700, message: 'JSON inválido' } }); }
  if (msg.id === undefined) return send(202); // notificación
  const sid = req.headers['mcp-session-id'] || randomBytes(12).toString('hex');
  if (msg.method === 'tools/call') {
    const r = await llamar(msg.params?.name, msg.params?.arguments, req.headers['x-wichi-sesion']);
    return send(200, { jsonrpc: '2.0', id: msg.id, result: r }, { 'Mcp-Session-Id': sid });
  }
  return send(200, respuesta(msg.id, msg), { 'Mcp-Session-Id': sid });
});

server.listen(PORT, '0.0.0.0', () => console.log(`[pantalla] MCP en el puerto ${PORT}, pantalla ${W}x${H}`));
process.on('SIGTERM', () => server.close(() => process.exit(0)));
