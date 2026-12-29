// Carpetas de trabajo aisladas para subagentes que escriben: cada uno recibe su propio «git worktree» en una rama nueva,
// así varios pueden editar a la vez sin pisarse y tú revisas el resultado (rama + cambios) antes de unirlo a tu trabajo.
import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';

const git = (cwd, args, timeout = 20000) => execFileSync('git', args, { cwd, encoding: 'utf8', timeout, windowsHide: true, stdio: ['ignore', 'pipe', 'pipe'] });

/** Carpeta del repositorio git que contiene `dir`, o null si no es un repositorio (o no hay git). */
export function raizGit(dir) {
  try { return git(dir, ['rev-parse', '--show-toplevel']).trim() || null; } catch { return null; }
}

/** Crea una rama nueva y su worktree dentro de la carpeta de trabajo (`.wichi-trabajos/<id>`). */
export function crearWorktree(workdir, id) {
  const raiz = raizGit(workdir);
  if (!raiz) throw new Error('La carpeta de trabajo no es un repositorio git: un subagente aislado necesita git (usa «git init» y haz un primer commit).');
  try { git(raiz, ['rev-parse', '--verify', 'HEAD']); } catch { throw new Error('El repositorio aún no tiene ningún commit: haz uno para poder crear carpetas aisladas.'); }
  const base = path.join(workdir, '.wichi-trabajos');
  fs.mkdirSync(base, { recursive: true });
  try { // que git ignore esta carpeta para que no ensucie «git status»
    const ex = path.join(raiz, '.git', 'info', 'exclude');
    if (fs.existsSync(path.dirname(ex)) && !(fs.existsSync(ex) && fs.readFileSync(ex, 'utf8').includes('.wichi-trabajos'))) fs.appendFileSync(ex, '\n.wichi-trabajos/\n');
  } catch { /* si no se puede, solo se verá como carpeta sin seguimiento */ }
  const rama = 'wichi/' + id;
  const dir = path.join(base, id);
  git(raiz, ['worktree', 'add', '-b', rama, dir, 'HEAD'], 60000);
  return { dir, rama, raiz };
}

/** Qué cambió el subagente: confirma sus cambios en su rama (para que no se pierdan) y resume. */
export function cerrarWorktree(wt) {
  try {
    git(wt.dir, ['add', '-A']);
    const hay = git(wt.dir, ['status', '--porcelain']).trim();
    if (!hay) return { cambios: false, resumen: '(sin cambios)' };
    git(wt.dir, ['-c', 'user.name=Wichi', '-c', 'user.email=wichi@localhost', 'commit', '-m', 'Trabajo de un subagente de Wichi', '--no-verify']);
    const stat = git(wt.dir, ['diff', '--stat', 'HEAD~1', 'HEAD']).trim();
    return { cambios: true, resumen: stat.slice(0, 1500) };
  } catch (e) { return { cambios: false, resumen: 'No pude leer los cambios: ' + String(e.message).slice(0, 200) }; }
}
