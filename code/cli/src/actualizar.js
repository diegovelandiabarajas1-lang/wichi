// «wichi --update»: reinstala el CLI desde la release más reciente de Wichi.
import { spawnSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';

export const URL_PAQUETE = 'https://github.com/diegovelandiabarajas1-lang/wichi/releases/latest/download/wichi-cli.tgz';

const versionInstalada = () => JSON.parse(fs.readFileSync(new URL('../package.json', import.meta.url), 'utf8')).version;

/** La orden y la dirección son fijas. Se lanza desde la carpeta personal para no ejecutar un «npm» puesto en la carpeta actual. */
function npm(argumentos) {
  const opciones = { stdio: 'inherit', cwd: os.homedir(), env: { ...process.env, NoDefaultCurrentDirectoryInExePath: '1' } };
  return process.platform === 'win32'
    ? spawnSync(process.env.ComSpec || 'cmd.exe', ['/d', '/s', '/c', `npm ${argumentos.join(' ')}`], opciones)
    : spawnSync('npm', argumentos, opciones);
}

export function actualizar({ ejecutar = npm, decir = (t) => process.stdout.write(t + '\n'), leer = versionInstalada } = {}) {
  const antes = leer();
  decir(`Wichi CLI ${antes}. Descargando la versión más reciente…`);
  const r = ejecutar(['install', '-g', URL_PAQUETE]);
  if (r.error || r.status !== 0) {
    decir('No se pudo actualizar; sigues con la versión que tenías. Revisa tu conexión y que «npm» funcione.');
    if (process.platform !== 'win32') decir('Si el error es de permisos (EACCES), ejecuta: npm config set prefix ~/.local');
    return 1;
  }
  const despues = leer();
  decir(despues === antes ? `Ya tienes la última versión (${despues}).` : `Listo: ahora tienes la ${despues} (antes ${antes}). Tu clave y tu configuración se conservan.`);
  return 0;
}
