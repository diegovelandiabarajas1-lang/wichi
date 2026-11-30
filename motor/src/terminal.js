// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
// Terminal persistente para Wichinion.
//
// Cada comando se ejecuta como un proceso separado pero el estado
// (directorio de trabajo, variables de entorno) se conserva entre llamadas.
// Esto es más robusto que mantener un shell interactivo abierto (evita problemas
// de sincronización de stdin/stdout, funciona en contenedores read-only, etc.).
//
// Accesible desde:
//   - herramienta `terminal_*` del agente (dentro de una sesión)
//   - endpoints HTTP /api/wichi/terminal/* (desde las apps del ecosistema: móvil, PC, VS Code)
// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━

import { spawn } from 'node:child_process';
import path from 'node:path';
import { analyzeShell } from './shellpolicy.js';
import { cleanEnv } from './safety.js';

const WIN = process.platform === 'win32';
const MAX_OUTPUT = 200000;   // 200 KB por lectura
const INACTIVITY_MS = 10 * 60 * 1000; // 10 min sin uso → se cierra sola
const COMMAND_TIMEOUT_MS = 300000; // 5 min por comando

/** Un terminal persistente: mantiene estado (workdir, env) entre comandos. */
class PersistentTerminal {
  constructor(id, workdir, envExtra = {}) {
    this.id = id;
    this.created = Date.now();
    this.lastActivity = Date.now();
    this.workdir = workdir;
    this.envExtra = envExtra;
    this.closed = false;
    this.buffer = ''; // salida acumulada del último comando no leída
    this._timer = setTimeout(() => this.cerrar(), INACTIVITY_MS);
  }

  /** Actualiza la actividad y reinicia el temporizador de inactividad. */
  _act() {
    this.lastActivity = Date.now();
    if (this._timer) clearTimeout(this._timer);
    this._timer = setTimeout(() => this.cerrar(), INACTIVITY_MS);
  }

  /** Envía un comando al terminal y devuelve su salida. El workdir se conserva. */
  async ejecutar(comando) {
    if (this.closed) throw new Error(`Terminal "${this.id}" está cerrada.`);
    this._act();

    // Análisis de seguridad igual que la herramienta shell normal
    const a = analyzeShell(comando, { root: this.workdir, dataDir: this.workdir, sandbox: true });
    if (a.deny) throw new Error('Comando denegado por la política de seguridad: ' + a.deny);

    // En Windows: cmd /c. En Unix: sh -c.
    const bin = WIN ? process.env.MOTOR_SHELL || 'cmd.exe' : '/bin/sh';
    const args = WIN ? ['/c', comando] : ['-c', `cd "${this.workdir}" && ${comando}`];

    const env = { ...cleanEnv(), ...this.envExtra };

    return new Promise((resolve, reject) => {
      let out = '';
      let timer;
      const onAbort = () => { try { child.kill('SIGKILL'); } catch {} reject(new Error('Comando interrumpido')); };

      const child = spawn(bin, args, {
        cwd: this.workdir,
        env,
        stdio: ['ignore', 'pipe', 'pipe'],
        detached: !WIN,
        windowsHide: true,
      });

      timer = setTimeout(() => {
        try { child.kill('SIGKILL'); } catch {}
        reject(new Error(`Comando superó los ${COMMAND_TIMEOUT_MS / 1000} segundos`));
      }, COMMAND_TIMEOUT_MS);

      child.stdout.on('data', (d) => { out += d.toString('utf8'); });
      child.stderr.on('data', (d) => { out += d.toString('utf8'); });

      child.on('error', (e) => {
        clearTimeout(timer);
        reject(new Error('No se pudo ejecutar el comando: ' + e.message));
      });

      child.on('close', (code) => {
        clearTimeout(timer);
        this.buffer = out;
        if (code === 0) {
          resolve(out || '(sin salida)');
        } else {
          resolve(out + `\n[código de salida ${code}]`);
        }
      });
    });
  }

  /** Lee la salida acumulada del último comando sin enviar comando nuevo. */
  leer() {
    this._act();
    const salida = this.buffer;
    this.buffer = '';
    return salida || '(sin salida nueva)';
  }

  /** Cierra el terminal y libera sus recursos. */
  cerrar() {
    if (this.closed) return;
    this.closed = true;
    if (this._timer) clearTimeout(this._timer);
    this.buffer = '';
  }

  estaVivo() { return !this.closed; }

  /** Cambia el directorio de trabajo del terminal (persiste para el siguiente comando). */
  async cd(nuevaRuta) {
    if (this.closed) throw new Error(`Terminal "${this.id}" está cerrada.`);
    const abs = path.resolve(this.workdir, nuevaRuta);
    this.workdir = abs;
    return abs;
  }
}

/** Gestor de terminales persistentes. Una instancia por servidor de motor. */
export class TerminalManager {
  constructor() {
    this.terminales = new Map(); // id -> PersistentTerminal
  }

  crear(id, workdir, envExtra = {}) {
    if (this.terminales.has(id)) throw new Error(`Terminal "${id}" ya existe.`);
    const t = new PersistentTerminal(id, workdir, envExtra);
    this.terminales.set(id, t);
    return t;
  }

  obtener(id) {
    const t = this.terminales.get(id);
    if (!t) throw new Error(`Terminal "${id}" no existe.`);
    return t;
  }

  listar() {
    const out = [];
    for (const [id, t] of this.terminales) {
      out.push({ id, vivo: t.estaVivo(), cerrado: t.closed, creado: t.created, ultimaActividad: t.lastActivity, workdir: t.workdir });
    }
    return out;
  }

  cerrar(id) {
    const t = this.terminales.get(id);
    if (t) { t.cerrar(); this.terminales.delete(id); }
  }

  cerrarTodos() {
    for (const [id, t] of this.terminales) t.cerrar();
    this.terminales.clear();
  }

  limpiarInactivas() {
    const ahora = Date.now();
    for (const [id, t] of this.terminales) {
      if (t.closed || ahora - t.lastActivity > INACTIVITY_MS) {
        t.cerrar();
        this.terminales.delete(id);
      }
    }
  }
}

// Instancia global (una por proceso de motor)
export const terminales = new TerminalManager();

// Limpieza periódica cada 5 minutos
setInterval(() => terminales.limpiarInactivas(), 5 * 60 * 1000).unref();
