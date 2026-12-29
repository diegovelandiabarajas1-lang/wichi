// Puntos de restauración del CÓDIGO: antes de cada tanda de cambios del agente se guarda una foto de la carpeta de trabajo en un
// repositorio git «sombra» (fuera del proyecto: el .git del usuario no se toca) y se puede volver a cualquiera.
// Cubre lo que cambia el shell (borrar, mover, sed -i, compilar…), que el revertir por archivo de write/edit no ve.
import fs from 'node:fs';
import path from 'node:path';
import { spawnSync } from 'node:child_process';

const EXCLUIR = ['node_modules/', '.git/', 'bin/', 'obj/', '__pycache__/', '*.pyc', '.venv/', 'venv/', 'dist/', 'build/', 'target/', '.next/', '.cache/', '.pytest_cache/', '*.log', '*.tmp', '.DS_Store'];
const MAX_ARCHIVO = 5 * 1024 * 1024;     // no se fotografían archivos de más de 5 MB
const MAX_ARCHIVOS = 20000;
const MAX_PUNTOS = 60;

export class Puntos {
  constructor({ dir, audit, git = 'git' }) { this.base = path.join(dir, 'puntos'); this.audit = audit; this.git = git; this.cola = new Map(); }

  repo(id) { if (!/^ses_[A-Za-z0-9]{8,64}$/.test(id)) throw new Error('sesión inválida'); return path.join(this.base, id + '.git'); }

  g(id, trabajo, args, opts = {}) {
    const r = spawnSync(this.git, ['--git-dir=' + this.repo(id), '--work-tree=' + trabajo, '-c', 'user.name=Wichi', '-c', 'user.email=wichi@local', '-c', 'commit.gpgsign=false', '-c', 'core.autocrlf=false', '-c', 'core.quotepath=false', '-c', 'gc.auto=0', ...args],
      { encoding: 'utf8', timeout: opts.timeout ?? 30000, maxBuffer: 16 * 1024 * 1024, env: { ...process.env, GIT_TERMINAL_PROMPT: '0' } });
    return r;
  }

  iniciar(id, trabajo) {
    const repo = this.repo(id);
    if (!fs.existsSync(path.join(repo, 'HEAD'))) {
      fs.mkdirSync(repo, { recursive: true });
      const r = spawnSync(this.git, ['init', '--bare', '-q', repo], { encoding: 'utf8' });
      if (r.status !== 0) throw new Error('git init: ' + (r.stderr || r.stdout).slice(0, 150));
    }
    fs.mkdirSync(path.join(repo, 'info'), { recursive: true });
    fs.writeFileSync(path.join(repo, 'info', 'exclude'), EXCLUIR.join('\n') + '\n');
    void trabajo;
  }

  /** Archivos grandes: se añaden al «exclude» para que no se fotografíen. */
  excluirGrandes(id, trabajo) {
    let n = 0; const grandes = [];
    const rec = (d, rel) => {
      let es; try { es = fs.readdirSync(d, { withFileTypes: true }); } catch { return; }
      for (const e of es) {
        if (n > MAX_ARCHIVOS) return;
        if (e.name === '.git' || e.name === 'node_modules' || /^(bin|obj|__pycache__|\.venv|venv|dist|build|target|\.next|\.cache|\.pytest_cache)$/.test(e.name)) continue;
        const p = path.join(d, e.name), r = rel ? rel + '/' + e.name : e.name;
        if (e.isDirectory()) rec(p, r); else { n++; try { if (fs.statSync(p).size > MAX_ARCHIVO) grandes.push('/' + r); } catch { /* */ } }
      }
    };
    rec(trabajo, '');
    if (n > MAX_ARCHIVOS) return { demasiados: true };
    if (grandes.length) fs.appendFileSync(path.join(this.repo(id), 'info', 'exclude'), grandes.join('\n') + '\n');
    return { demasiados: false, grandes: grandes.length };
  }

  /**
   * Foto de la carpeta de trabajo. Devuelve { id, etiqueta, time, nuevo } o null si no se pudo (no es motivo para frenar al agente).
   * Si nada cambió desde el último punto, devuelve ese mismo (nuevo:false).
   */
  async crear(sessionID, trabajo, etiqueta) {
    // en serie por sesión
    const previo = this.cola.get(sessionID) ?? Promise.resolve();
    const p = previo.then(() => this.crearAhora(sessionID, trabajo, etiqueta)).catch((e) => { this.audit?.log('puntos.fallo', { sessionID, error: String(e.message ?? e).slice(0, 160) }); return null; });
    this.cola.set(sessionID, p);
    return p;
  }

  crearAhora(sessionID, trabajo, etiqueta) {
    if (!trabajo || !fs.existsSync(trabajo)) return null;
    this.iniciar(sessionID, trabajo);
    const lim = this.excluirGrandes(sessionID, trabajo);
    if (lim.demasiados) { this.audit?.log('puntos.omitido', { sessionID, motivo: 'demasiados archivos' }); return null; }
    let r = this.g(sessionID, trabajo, ['add', '-A', '--ignore-errors']);
    if (r.status !== 0 && !/ignore/i.test(r.stderr)) { /* se intenta seguir con lo añadido */ }
    const hay = this.g(sessionID, trabajo, ['rev-parse', '--verify', '-q', 'HEAD']).status === 0;
    const limpio = hay ? this.g(sessionID, trabajo, ['diff', '--cached', '--quiet']).status === 0 : false;
    if (hay && limpio) {
      const h = this.g(sessionID, trabajo, ['log', '-1', '--format=%H%x09%ct%x09%s']).stdout.trim().split('\t');
      return { id: h[0], time: Number(h[1]) * 1000, etiqueta: h[2], nuevo: false, trabajo };
    }
    r = this.g(sessionID, trabajo, ['commit', '-q', '--allow-empty', '-m', String(etiqueta ?? 'punto').replace(/\s+/g, ' ').slice(0, 120)]);
    if (r.status !== 0) throw new Error('commit: ' + (r.stderr || r.stdout).slice(0, 150));
    const h = this.g(sessionID, trabajo, ['log', '-1', '--format=%H%x09%ct%x09%s']).stdout.trim().split('\t');
    this.recortar(sessionID, trabajo);
    // Sin la etiqueta: por defecto es un trozo del último mensaje del usuario (run.js), que puede llevar contenido o secretos que pegó.
    // El registro de auditoría nunca anota contenidos (igual que la herramienta write); la etiqueta completa queda solo en el propio
    // punto de restauración (visible para la misma persona que escribió el mensaje, no un dato nuevo para quien lea el registro).
    this.audit?.log('puntos.creado', { sessionID, id: h[0].slice(0, 12) });
    return { id: h[0], time: Number(h[1]) * 1000, etiqueta: h[2], nuevo: true, trabajo };
  }

  /** Conserva solo los últimos MAX_PUNTOS (squash del resto no hace falta: git los deja alcanzables; se avisa en la lista). */
  recortar() { /* los commits son baratos (deduplicados); no se borra historia */ }

  listar(sessionID, trabajo) {
    if (!fs.existsSync(path.join(this.repo(sessionID), 'HEAD'))) return [];
    const r = this.g(sessionID, trabajo ?? this.base, ['log', `-${MAX_PUNTOS}`, '--format=%H%x09%ct%x09%s']);
    if (r.status !== 0) return [];
    return r.stdout.split('\n').filter(Boolean).map((l) => { const [id, ct, ...s] = l.split('\t'); return { id, time: Number(ct) * 1000, etiqueta: s.join('\t') }; });
  }

  /** Archivos que cambiarían al volver a `id` (para enseñar antes de confirmar). */
  vista(sessionID, trabajo, id) {
    this.crearAhora(sessionID, trabajo, 'antes de mirar');   // para comparar contra el estado actual
    const r = this.g(sessionID, trabajo, ['diff', '--name-status', id, 'HEAD']);
    return r.stdout.split('\n').filter(Boolean).map((l) => { const [estado, ...f] = l.split('\t'); return { estado, archivo: f.join('\t') }; });
  }

  /** Vuelve la carpeta a como estaba en `id`. Antes guarda el estado actual (así volver también se puede deshacer). */
  restaurar(sessionID, trabajo, id) {
    if (!/^[0-9a-f]{7,40}$/.test(String(id))) throw new Error('id de punto inválido');
    if (!fs.existsSync(path.join(this.repo(sessionID), 'HEAD'))) throw new Error('esta conversación no tiene puntos de restauración');
    if (this.g(sessionID, trabajo, ['cat-file', '-e', id + '^{commit}']).status !== 0) throw new Error('ese punto no existe');
    const antes = this.crearAhora(sessionID, trabajo, 'antes de volver atrás');
    let r = this.g(sessionID, trabajo, ['reset', '--hard', '-q', id]);
    if (r.status !== 0) throw new Error('no se pudo volver: ' + (r.stderr || r.stdout).slice(0, 150));
    r = this.g(sessionID, trabajo, ['clean', '-fdq']);     // quita lo creado después (respeta las exclusiones: node_modules, etc.)
    this.audit?.log('puntos.restaurado', { sessionID, a: id.slice(0, 12), copiaDelEstadoPrevio: antes?.id?.slice(0, 12) });
    return { restaurado: id, antes: antes?.id ?? null };
  }
}
