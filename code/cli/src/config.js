// Configuración del CLI: ~/.wichi-cli/config.json (o la carpeta de WICHI_HOME). Las variables de entorno mandan sobre el archivo.
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { randomBytes } from 'node:crypto';

export const ESQUEMA = 1;
export const carpeta = (env = process.env) => path.resolve(env.WICHI_HOME || path.join(os.homedir(), '.wichi-cli'));
const archivo = (env) => path.join(carpeta(env), 'config.json');

export function leerArchivo(env = process.env) {
  let t;
  try { t = fs.readFileSync(archivo(env), 'utf8'); } catch (e) { if (e.code === 'ENOENT') return {}; throw e; }
  try { return JSON.parse(t.replace(/^\uFEFF/, '')); } catch { throw new Error(`El archivo ${archivo(env)} no es un JSON válido: corrígelo o bórralo.`); }
}

export function guardar(datos, env = process.env) {
  fs.mkdirSync(carpeta(env), { recursive: true, mode: 0o700 });
  const f = archivo(env);
  fs.writeFileSync(f + '.tmp', JSON.stringify({ esquema: ESQUEMA, ...datos }, null, 2) + '\n', { mode: 0o600 });
  fs.renameSync(f + '.tmp', f);
}

export function cargar(env = process.env) {
  const c = leerArchivo(env);
  if (Number(c.esquema ?? ESQUEMA) > ESQUEMA) throw new Error('La configuración es de una versión más nueva de Wichi CLI. Actualiza el CLI.');
  const url = env.WICHI_REMOTO_URL || c.remoto?.url || '';
  return {
    modelo: {
      baseURL: env.WICHI_MODELO_URL || c.modelo?.baseURL || 'https://integrate.api.nvidia.com/v1',
      id: env.WICHI_MODELO || c.modelo?.id || 'nvidia/nemotron-3.5-lightning-30b-a3b',
    },
    remoto: url ? {
      url,
      usuario: env.WICHI_REMOTO_USUARIO || c.remoto?.usuario || 'opencode',
      clave: env.WICHI_REMOTO_CLAVE || (c.remoto?.claveEnv ? env[c.remoto.claveEnv] : c.remoto?.clave) || '',
      esperaMs: Number(c.remoto?.esperaMs) || 10 * 60 * 1000,
      permitirSinCifrar: c.remoto?.permitirSinCifrar === true,
    } : null,
  };
}

/** Secreto local con el que el núcleo cifra la clave guardada. Protege de una copia casual, no de quien ya lee tu usuario. */
export function secretoLocal(env = process.env) {
  const f = path.join(carpeta(env), 'secreto');
  try { return fs.readFileSync(f, 'utf8').trim(); } catch (e) { if (e.code !== 'ENOENT') throw e; }
  fs.mkdirSync(carpeta(env), { recursive: true, mode: 0o700 });
  const s = randomBytes(32).toString('hex');
  fs.writeFileSync(f, s + '\n', { mode: 0o600, flag: 'wx' });
  return s;
}
