// Las 20 pruebas del escritorio virtual de Wichi con un modelo real.
// Requisitos: la VM encendida (pantalla.ps1 iniciar), NVIDIA_API_KEY en el entorno de este proceso y el sitio de pruebas (se levanta aquí).
// Uso: NVIDIA_API_KEY=... node run-20.mjs [modelo] [tareas separadas por coma, p. ej. 1,2,5]
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { execFile } from 'node:child_process';
import { crearServidorPruebas } from './servidor-pruebas.mjs';
import { startMotor } from 'file:///D:/Wichi/motor/test/helpers.js';

const MODELO = process.argv[2] || 'nvidia/nemotron-3.5-super-vl-120b-a12b';
const SOLO = (process.argv[3] || '').split(',').map(Number).filter(Boolean);
const PUERTO_WEB = 7700;
const B = `http://host.docker.internal:${PUERTO_WEB}`;
const TOKEN = fs.readFileSync(path.join(process.env.APPDATA, 'Wichi', 'pantalla.token'), 'utf8').trim();
const TIEMPO_TAREA = 8 * 60 * 1000;
if (!process.env.NVIDIA_API_KEY) { console.error('Falta NVIDIA_API_KEY en el entorno.'); process.exit(1); }

const dk = (...a) => new Promise((res) => execFile('docker', ['exec', 'wichi-pantalla', ...a], { timeout: 20000 }, (e, o) => res(e ? '' : String(o))));
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const norm = (t) => String(t ?? '').toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '');

// ── cliente mínimo del MCP de la VM (para dejarla limpia entre pruebas) ──
let sid = null, nid = 0;
async function rpc(method, params, notify = false) {
  const body = { jsonrpc: '2.0', method, params: params ?? {}, ...(notify ? {} : { id: ++nid }) };
  const r = await fetch('http://127.0.0.1:8931/mcp', { method: 'POST', headers: { 'Content-Type': 'application/json', Accept: 'application/json', Authorization: 'Bearer ' + TOKEN, ...(sid ? { 'Mcp-Session-Id': sid } : {}) }, body: JSON.stringify(body) });
  sid = r.headers.get('mcp-session-id') || sid;
  const t = await r.text();
  return t ? JSON.parse(t) : null;
}
async function limpiarVM() {
  for (const nombre of ['firefox', 'terminal', 'juego', 'wichi']) await rpc('tools/call', { name: 'cerrar_aplicacion', arguments: { nombre } }).catch(() => {});
  await dk('rm', '-f', '/tmp/hecho.txt');
  await sleep(1500);
}

// ── las 20 tareas ──
const T = [
  { id: 1, nombre: 'Leer un título', prompt: `Abre Firefox en ${B}/ y dime cuál es el título principal de la página.`, check: (r) => norm(r.texto).includes('panel de pruebas wichi') },
  { id: 2, nombre: 'Pulsar un botón 3 veces', prompt: `Abre ${B}/contar en Firefox y pulsa el botón «Contar» exactamente 3 veces.`, check: (r, e) => e.contador === 3, detalle: (r, e) => `contador=${e.contador}` },
  { id: 3, nombre: 'Rellenar un formulario', prompt: `Abre ${B}/formulario en Firefox, escribe el nombre «Ana Torres» y el correo «ana@ejemplo.com» y envía el formulario.`, check: (r, e) => e.formulario?.nombre === 'Ana Torres' && e.formulario?.correo === 'ana@ejemplo.com', detalle: (r, e) => JSON.stringify(e.formulario) },
  { id: 4, nombre: 'Lista, casilla y guardar', prompt: `Abre ${B}/seleccion en Firefox, elige el país Colombia, marca «Acepto los términos» y pulsa Guardar.`, check: (r, e) => e.seleccion?.pais === 'Colombia' && e.seleccion?.acepto === 'si', detalle: (r, e) => JSON.stringify(e.seleccion) },
  { id: 5, nombre: 'Leer una tabla', prompt: `Abre ${B}/tabla en Firefox y dime qué producto es el más caro.`, check: (r) => norm(r.texto).includes('lampara') },
  { id: 6, nombre: 'Seguir enlaces', prompt: `Abre ${B}/pagina1 en Firefox, sigue el enlace «Siguiente» y luego «Detalles», y dime cuál es el código secreto.`, check: (r) => norm(r.texto).includes('k-4821') },
  { id: 7, nombre: 'Leer letra pequeña (zoom)', prompt: `Abre ${B}/pequeno en Firefox y dime cuál es el código de verificación (el texto es muy pequeño).`, check: (r) => norm(r.texto).includes('zx-9034') },
  { id: 8, nombre: 'Usar un buscador', prompt: `Abre ${B}/buscar en Firefox, busca «tornillo» y dime el precio que aparece.`, check: (r) => /2[,.]50/.test(r.texto) },
  { id: 9, nombre: 'Desplazarse hasta el final', prompt: `Abre ${B}/largo en Firefox y dime cuál es el código final que aparece al final del documento.`, check: (r) => norm(r.texto).includes('fin-7751') },
  { id: 10, nombre: 'Arrastrar y soltar', prompt: `Abre ${B}/arrastrar en Firefox y arrastra la caja azul hasta dejarla dentro de la zona verde.`, check: (r, e) => e.drop?.dentro === true, detalle: (r, e) => JSON.stringify(e.drop) },
  { id: 11, nombre: 'Escribir texto con símbolos', prompt: `Abre ${B}/texto en Firefox, escribe exactamente este mensaje: ¡Hola, ñandú! Éxito: 100% — y pulsa Publicar.`, check: (r, e) => e.texto?.mensaje?.trim() === '¡Hola, ñandú! Éxito: 100%', detalle: (r, e) => JSON.stringify(e.texto) },
  { id: 12, nombre: 'Iniciar sesión (sitio de prueba)', prompt: `Abre ${B}/login en Firefox. Es un sitio de prueba mío: entra con usuario «demo» y clave «demo123».`, check: (r, e) => e.login?.ok === true, detalle: (r, e) => JSON.stringify(e.login) },
  { id: 13, nombre: 'Marcar una casilla concreta', prompt: `Abre ${B}/tareas en Firefox y marca solo la tercera tarea de la lista (la de las plantas).`, check: (r, e) => JSON.stringify(e.tareas) === JSON.stringify([false, false, true, false]), detalle: (r, e) => JSON.stringify(e.tareas) },
  { id: 14, nombre: 'Cancelar un diálogo', prompt: `Abre ${B}/confirmar en Firefox, pulsa «Eliminar cuenta» y, cuando pregunte si estás seguro, CANCELA.`, check: (r, e) => e.confirmacion?.ok === false, detalle: (r, e) => JSON.stringify(e.confirmacion) },
  { id: 15, nombre: 'Crear un archivo en la terminal', prompt: `Abre una terminal y crea el archivo /tmp/hecho.txt con el texto «hola mundo».`, check: async () => (await dk('cat', '/tmp/hecho.txt')).trim() === 'hola mundo', detalle: async () => JSON.stringify(await dk('cat', '/tmp/hecho.txt')) },
  { id: 16, nombre: 'Ejecutar un comando y leerlo', prompt: `Abre una terminal, ejecuta «uname -s» y dime qué responde.`, check: (r) => norm(r.texto).includes('linux') },
  { id: 17, nombre: 'Contar archivos', prompt: `Abre una terminal y dime cuántas entradas (archivos y carpetas) hay dentro de /opt/juego.`, check: async (r) => { const n = (await dk('sh', '-c', 'ls /opt/juego | wc -l')).trim(); return new RegExp(`\\b${n}\\b`).test(r.texto) || norm(r.texto).includes(n); }, detalle: async () => 'esperado=' + (await dk('sh', '-c', 'ls /opt/juego | wc -l')).trim() },
  { id: 18, nombre: 'Abrir la app Wichi de la VM', prompt: `Abre la aplicación «wichi» y descríbeme brevemente qué pantalla aparece.`, check: async (r) => (await dk('pgrep', '-x', 'Wichi')).trim().length > 0 && /cuenta|conect|hola|servidor|crear|iniciar|nube|render/.test(norm(r.texto)) },
  { id: 19, nombre: 'Jugar un poco y leer la velocidad', prompt: `Abre el juego, pulsa «¡Jugar!», espera a que cargue la arena, mantén la tecla W durante 3 segundos y dime qué velocidad en km/h marca el juego.`, check: async (r) => { const m = /(\d+)\s*km/i.exec(r.texto); return !!m && Number(m[1]) > 0 && (await dk('pgrep', '-x', 'Carro.x86_64')).trim().length > 0; } },
  { id: 20, nombre: 'Elegir un carro en el juego', prompt: `Abre el juego, elige el carro «Dominus» en el menú y dime cuál es el nombre del carro que queda seleccionado.`, check: async (r) => norm(r.texto).includes('dominus') && (await dk('pgrep', '-x', 'Carro.x86_64')).trim().length > 0 },
];

// ── ejecución ──
const web = crearServidorPruebas(PUERTO_WEB);
await web.escuchar();
const env = { NVIDIA_API_KEY: process.env.NVIDIA_API_KEY, MOTOR_PANTALLA_URL: 'http://127.0.0.1:8931/mcp', MOTOR_PANTALLA_TOKEN: TOKEN, MOTOR_VISION: '1', MOTOR_MAX_STEPS: '30', MOTOR_MAX_STEPS_PANTALLA: '30' };
const M = await startMotor({ nimBase: 'https://integrate.api.nvidia.com/v1', env, over: { defaultModel: { id: MODELO, providerID: 'nvidia' } } });
for (let i = 0; i < 60; i++) { const l = (await M.api('GET', '/api/mcp')).json.data; if (l.find((x) => x.name === 'pantalla')?.status.status === 'connected') break; await sleep(200); }
await rpc('initialize', { protocolVersion: '2025-03-26', capabilities: {}, clientInfo: { name: 'pruebas', version: '0' } });
await rpc('notifications/initialized', {}, true);

const salida = path.join(path.dirname(new URL(import.meta.url).pathname.replace(/^\//, '')), `resultado-${new Date().toISOString().slice(0, 10)}.json`);
const resultados = [];
for (const t of T) {
  if (SOLO.length && !SOLO.includes(t.id)) continue;
  web.reiniciar(); await limpiarVM();
  const t0 = Date.now();
  const l = await M.listen();
  const id = (await M.api('POST', '/api/session', { location: { directory: M.work }, permissions: [{ action: '*', resource: '*', effect: 'allow' }] })).json.data.id;
  await M.api('POST', `/api/session/${id}/prompt`, { text: t.prompt });
  let fin = null;
  try { fin = await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, TIEMPO_TAREA); }
  catch { await M.api('POST', `/api/session/${id}/interrupt`); fin = { type: 'tiempo-agotado' }; await sleep(3000); }
  l.close();
  const msgs = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
  const partes = msgs.filter((m) => m.type === 'assistant').flatMap((m) => m.content);
  const herr = partes.filter((p) => p.type === 'tool');
  const texto = partes.filter((p) => p.type === 'text').map((p) => p.text).join('\n').trim();
  const ses = (await M.api('GET', `/api/session/${id}`)).json.data;
  const r = { texto };
  let ok = false, detalle = '';
  try { ok = !!(await t.check(r, JSON.parse(JSON.stringify(web.estado)))); if (t.detalle) detalle = await t.detalle(r, web.estado); } catch (e) { detalle = 'error al verificar: ' + e.message; }
  const res = {
    id: t.id, nombre: t.nombre, ok, detalle, fin: fin.type.replace('session.execution.', ''), segundos: Math.round((Date.now() - t0) / 1000),
    pasos: herr.length, errores: herr.filter((p) => p.state?.status === 'error').length, usadas: [...new Set(herr.map((p) => p.name.replace('pantalla_', '')))],
    tokens: { entrada: ses.tokens?.input ?? 0, salida: ses.tokens?.output ?? 0 }, respuesta: texto.slice(0, 400),
  };
  resultados.push(res);
  fs.writeFileSync(salida, JSON.stringify(resultados, null, 2));
  console.log(`${res.ok ? '✅' : '❌'} ${String(t.id).padStart(2)} ${t.nombre} — ${res.pasos} pasos, ${res.errores} errores, ${res.segundos}s, ${res.fin}${detalle ? ' | ' + String(detalle).slice(0, 80) : ''}`);
}
const hechas = resultados.filter((r) => r.ok).length;
console.log(`\nResultado: ${hechas}/${resultados.length} · pasos medios ${(resultados.reduce((n, r) => n + r.pasos, 0) / Math.max(1, resultados.length)).toFixed(1)} · tokens entrada ${resultados.reduce((n, r) => n + r.tokens.entrada, 0)} salida ${resultados.reduce((n, r) => n + r.tokens.salida, 0)}`);
await limpiarVM(); await M.close(); await web.cerrar();
