// Detector de acciones que NO se pueden revertir con un punto de restauración: lo que sale de la carpeta de trabajo
// (publicar, enviar, subir, borrar en un servidor), lo que borra fuera de ella o destruye historia, y los cambios en bases de datos.
// Devuelve el motivo (texto para el usuario) o null. Es una red de seguridad heurística: ante la duda NO bloquea lo claramente reversible
// (borrar o editar archivos dentro de la carpeta de trabajo vuelve con un punto de restauración).
import path from 'node:path';

const PARTES = (cmd) => String(cmd ?? '').split(/&&|\|\||;|\n|\|(?!\|)/).map((x) => x.trim()).filter(Boolean);
const quitarEnv = (s) => s.replace(/^(?:[A-Za-z_][A-Za-z0-9_]*=\S*\s+)+/, '').replace(/^(?:sudo|nohup|time|command|exec)\s+/, '');

const REGLAS = [
  [/^git\s+(?:-C\s+\S+\s+)?push\b/, 'git push: publica en un repositorio remoto'],
  [/^git\s+(?:-C\s+\S+\s+)?(?:reflog\s+expire|gc\s+--prune|filter-branch|filter-repo)\b/, 'reescribe o destruye la historia de git'],
  [/^git\s+(?:-C\s+\S+\s+)?branch\s+(?:-D|--delete\s+--force)\b/, 'borra una rama de git a la fuerza'],
  [/^git\s+(?:-C\s+\S+\s+)?tag\s+-d\b/, 'borra una etiqueta de git'],
  [/^npm\s+(?:publish|unpublish|deprecate|owner|access)\b/, 'npm: publica o cambia un paquete público'],
  [/^(?:twine\s+upload|cargo\s+publish|gem\s+push|dotnet\s+nuget\s+push|poetry\s+publish|flutter\s+pub\s+publish)\b/, 'publica un paquete'],
  [/^docker\s+(?:push|system\s+prune|volume\s+(?:rm|prune)|rmi)\b/, 'docker: sube una imagen o borra volúmenes/imágenes'],
  [/^gh\s+(?:release\s+(?:create|delete|upload)|repo\s+(?:delete|create|edit|archive)|pr\s+(?:merge|close|create)|issue\s+(?:close|delete|create)|workflow\s+run|secret\s+(?:set|delete)|api\s+.*(?:-X|--method)\s*(?:POST|PUT|PATCH|DELETE))\b/, 'gh: cambia algo en GitHub'],
  [/^(?:kubectl\s+(?:delete|apply|replace|scale|drain)|terraform\s+(?:apply|destroy)|helm\s+(?:install|upgrade|uninstall)|aws\s+\S+\s+(?:delete|terminate|rm|put|create)|gcloud\s+.*\s(?:delete|create)|az\s+.*\s(?:delete|create))\b/, 'cambia infraestructura en la nube'],
  [/^(?:scp|sftp|ftp|rsync|rclone)\b.*(?:\S+@\S+:|:\/\/)/, 'copia archivos a otra máquina o servicio'],
  [/^(?:ssh|mosh)\s/, 'ejecuta comandos en otra máquina'],
  [/^(?:sendmail|mail|mailx|msmtp|swaks)\b/, 'envía un correo'],
  [/^(?:shred|wipefs|mkfs(?:\.\w+)?|fdisk|parted|dd)\b/, 'destruye datos de forma irrecuperable'],
  [/^(?:truncate)\b/, 'vacía un archivo'],
  [/^(?:shutdown|reboot|halt|poweroff|init\s+[06])\b/, 'apaga o reinicia la máquina'],
];

const SQL = /\b(?:drop\s+(?:table|database|schema|index)|truncate\s+table|alter\s+table\s+\w+\s+drop)\b|\bdelete\s+from\s+\w+\s*(?:;|$|["\x27])/i;
const CLIENTES_BD = /\b(?:psql|mysql|mariadb|sqlite3|sqlcmd|mongosh|redis-cli|cqlsh)\b/i;

function destinosRm(parte) {
  const a = parte.split(/\s+/).slice(1).filter((x) => !x.startsWith('-') || x === '-');
  return a.map((x) => x.replace(/^["']|["']$/g, ''));
}

/** ¿Un borrado recursivo/forzado sale de la carpeta de trabajo o apunta a algo peligroso? */
function rmPeligroso(parte, cwd) {
  const flags = parte.split(/\s+/).filter((x) => /^-[A-Za-z-]+$/.test(x)).join('');
  if (!/[rRf]|--recursive|--force/.test(flags) && !/\s-[a-zA-Z]*[rRf]/.test(parte)) return null;
  for (const d of destinosRm(parte)) {
    if (/^(?:\/|~|\$HOME|\$\{HOME\}|\*|\.\.?\/?|\/\*|~\/.*)$/.test(d)) return 'borra la raíz, tu carpeta personal o «todo» (' + d + ')';
    if (/(?:^|\/)\.git(?:\/|$)/.test(d)) return 'borra la historia de git (.git)';
    if (/[$`]/.test(d)) return 'borra una ruta calculada (' + d.slice(0, 40) + ') que no se puede comprobar antes';
    if (d.startsWith('~') ) return 'borra dentro de tu carpeta personal (' + d + ')';
    if (cwd && path.isAbsolute(d)) {
      const rel = path.relative(cwd, d);
      if (rel.startsWith('..') || path.isAbsolute(rel)) return 'borra fuera de la carpeta de trabajo (' + d + ')';
    }
    if (d.split('/').includes('..')) return 'borra con «..» fuera de la carpeta de trabajo (' + d + ')';
  }
  return null;
}

/** Motivo si el comando de shell es irreversible; null si no. */
export function shellIrreversible(command, cwd) {
  const cmd = String(command ?? '');
  for (const parte0 of PARTES(cmd)) {
    const parte = quitarEnv(parte0);
    for (const [re, why] of REGLAS) if (re.test(parte)) return why;
    if (/^rm\b/.test(parte)) { const m = rmPeligroso(parte, cwd); if (m) return m; }
    if (/^find\b/.test(parte) && /\s-delete\b|\s-exec\s+rm\b/.test(parte) && /\s(?:\/|~)(?:\s|$)/.test(parte)) return 'borra archivos con find fuera de la carpeta de trabajo';
    if (/^(?:curl|wget|http|https|xh)\b/.test(parte) && (/(?:-X|--request)\s*['"]?(?:POST|PUT|PATCH|DELETE)\b/i.test(parte) || /\s(?:-d|--data(?:-\w+)?|-F|--form|-T|--upload-file|--post-data|--post-file|--method=(?:POST|PUT|DELETE|PATCH))\b/.test(parte))) return 'envía datos a un servidor (' + (parte.match(/https?:\/\/[^\s'"]+/)?.[0] ?? 'internet').slice(0, 60) + ')';
    if (/^(?:python3?|node|ruby|perl)\b/.test(parte) && /\b(?:requests\.(?:post|put|delete|patch)|urlopen\(|smtplib|fetch\([^)]*method\s*:\s*['"](?:POST|PUT|DELETE|PATCH))/i.test(parte)) return 'un script que envía datos a un servidor';
  }
  if (CLIENTES_BD.test(cmd) && SQL.test(cmd)) return 'cambia o borra datos de una base de datos';
  return null;
}

const MCP_ACTUA = /(?:^|_|-|\/)(?:send|post|publish|delete|remove|destroy|drop|pay|transfer|purchase|buy|order|submit|reply|forward|invite|merge|deploy|revoke|cancel|archive|share)(?:_|-|$|\/)/i;

/** Motivo para una herramienta MCP de un servidor que NO es el escritorio aislado. */
export function mcpIrreversible(server, tool, sandboxed, input) {
  // Agregar una app nueva al catálogo de la VM SIEMPRE pregunta, aunque el servidor sea el escritorio aislado:
  // descarga y deja instalado código elegido por el agente, así que vale la pena que el usuario vea qué es antes.
  if (server === 'pantalla' && tool === 'pedir_agregar_app') return `quiere agregar «${input?.nombre ?? '?'}» (${input?.url ?? '?'}) al catálogo de aplicaciones de la VM`;
  if (sandboxed) return null;
  return MCP_ACTUA.test(String(tool)) ? `la herramienta «${server}/${tool}» actúa fuera de esta máquina (enviar, publicar, borrar o pagar)` : null;
}

/** Punto de entrada: motivo o null. */
export function esIrreversible({ tool, input, cwd, mcp, sandboxed }) {
  if (mcp) return mcpIrreversible(mcp.server, mcp.tool, sandboxed, input);
  if (tool === 'shell') return shellIrreversible(input?.command, cwd);
  return null;
}
