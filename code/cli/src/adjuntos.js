// Archivos que el usuario adjunta: texto (va dentro del mensaje) e imágenes (para modelos que ven).
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { resolveSafe } from '../nucleo/safety.js';
import { carpeta } from './config.js';

const MAX_TEXTO = 200 * 1024;
const MAX_IMAGEN = 4 * 1024 * 1024;
const MAX_TOTAL = 8 * 1024 * 1024;
const IMAGENES = { '.png': 'image/png', '.jpg': 'image/jpeg', '.jpeg': 'image/jpeg', '.gif': 'image/gif', '.webp': 'image/webp' };

/** Quita las comillas o las barras con que las terminales escriben una ruta al arrastrarla. */
export function ruta(t, base = process.cwd()) {
  let r = String(t).trim().replace(/^&\s*/, '').replace(/^(["'])(.*)\1$/s, '$2');
  if (process.platform !== 'win32') r = r.replace(/\\(.)/g, '$1');
  if (r === '~' || r.startsWith('~/') || r.startsWith('~\\')) r = os.homedir() + r.slice(1);
  return path.resolve(base, r);
}

const esArchivo = (p) => { try { return fs.statSync(p).isFile(); } catch { return false; } };

/** ¿El mensaje entero es la ruta de un archivo? (lo que pasa al arrastrarlo y pulsar Enter) */
export function soloRuta(texto, base) {
  const t = texto.trim();
  if (!t || t.includes('\n') || !/[\\/]/.test(t)) return null;
  const p = ruta(t, base);
  return esArchivo(p) ? p : null;
}

/** Los @archivo del mensaje que existen. El texto no se cambia. */
export function menciones(texto, base) {
  return [...texto.matchAll(/(?<![\w.])@("[^"\n]+"|[^\s"]+)/g)].map((m) => ruta(m[1].replace(/[.,;:!?)]+$/, ''), base)).filter(esArchivo);
}

/** Lee un archivo adjunto. Lanza un Error con el motivo si no se puede. */
export function leerAdjunto(archivo, { base = process.cwd(), env = process.env } = {}) {
  const p = ruta(archivo, base);
  const nombre = path.basename(p);
  if (!esArchivo(p)) throw new Error(`No existe el archivo ${archivo}`);
  // Se puede adjuntar desde cualquier carpeta, pero nunca claves ni los datos de Wichi.
  try { resolveSafe({ root: path.parse(p).root, protectedDirs: [carpeta(env)] }, p); } catch { throw new Error(`${nombre} es un archivo de claves o de Wichi: no se adjunta`); }
  const tam = fs.statSync(p).size;
  const mime = IMAGENES[path.extname(p).toLowerCase()];
  if (mime) {
    if (tam > MAX_IMAGEN) throw new Error(`${nombre} pesa más de 4 MB`);
    return { nombre, tam, imagen: true, uri: `data:${mime};base64,${fs.readFileSync(p).toString('base64')}` };
  }
  if (tam > MAX_TEXTO) throw new Error(`${nombre} pesa más de 200 KB: pide a Wichi que busque o lea partes dentro de la carpeta`);
  const buf = fs.readFileSync(p);
  if (buf.subarray(0, 8000).includes(0)) throw new Error(`${nombre} no es texto ni imagen (PDF, Word y comprimidos todavía no)`);
  return { nombre, tam, imagen: false, texto: buf.toString('utf8').replace(/^\uFEFF/, '') };
}

/** Lo que se envía al motor: el texto de los adjuntos dentro del mensaje y las imágenes aparte. */
export function paraEnviar(mensaje, adjuntos = []) {
  if (adjuntos.reduce((n, a) => n + a.tam, 0) > MAX_TOTAL) throw new Error('Los adjuntos pasan de 8 MB en total');
  const textos = adjuntos.filter((a) => !a.imagen).map((a) => `<archivo-adjunto nombre="${a.nombre.replace(/"/g, "'")}">\n${a.texto}\n</archivo-adjunto>`);
  return {
    texto: [mensaje, ...textos].join('\n\n'),
    archivos: adjuntos.filter((a) => a.imagen).map((a) => ({ uri: a.uri, name: a.nombre })),
  };
}
