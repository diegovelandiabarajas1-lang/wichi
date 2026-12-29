// Ganchos (hooks): comandos tuyos que Wichinion ejecuta en momentos concretos de una conversación.
//   antes   → justo antes de usar una herramienta; si el comando falla (código ≠ 0) la herramienta se BLOQUEA y el agente recibe su mensaje.
//   despues → tras usar una herramienta con éxito (para formatear, ejecutar pruebas, anotar…).
//   fin     → cuando el agente termina de responder (para avisarte, hacer commit, etc.).
// Los ganchos se configuran solo desde el perfil de la cuenta (el agente no puede tocarlos) y corren en el equipo del servidor.
import { spawn } from 'node:child_process';
import { cleanEnv } from './safety.js';

/** ¿Este gancho aplica a esta herramienta? «herramienta» es «*» o una lista separada por comas (shell,edit,write). */
export function coincide(g, tool) {
  if (!g || g.activo === false) return false;
  const lista = String(g.herramienta ?? '*').split(',').map((x) => x.trim()).filter(Boolean);
  return lista.includes('*') || lista.includes(tool);
}

/** Ejecuta el comando del gancho. Devuelve { codigo, salida }. Nunca lanza: un gancho roto no tumba al agente. */
export function ejecutar(g, ctx, { timeoutMs = 30000 } = {}) {
  return new Promise((resolve) => {
    let salida = '';
    let terminado = false;
    const fin = (codigo) => { if (terminado) return; terminado = true; clearTimeout(t); resolve({ codigo, salida: salida.trim().slice(0, 4000) }); };
    let child;
    try {
      child = spawn(g.comando, { shell: true, cwd: ctx.cwd, env: { ...cleanEnv(), WICHI_EVENTO: ctx.evento, WICHI_HERRAMIENTA: ctx.tool ?? '', WICHI_SESION: ctx.sessionID ?? '', WICHI_RESULTADO: ctx.resultado ?? '' }, stdio: ['pipe', 'pipe', 'pipe'], windowsHide: true });
    } catch (e) { return resolve({ codigo: 127, salida: 'No pude ejecutar el gancho: ' + e.message }); }
    const t = setTimeout(() => { try { child.kill('SIGKILL'); } catch { /* ya terminó */ } salida += '\n[el gancho tardó más de 30 s y se cortó]'; fin(124); }, timeoutMs);
    child.stdout.on('data', (d) => { salida += d; if (salida.length > 8000) salida = salida.slice(0, 8000); });
    child.stderr.on('data', (d) => { salida += d; if (salida.length > 8000) salida = salida.slice(0, 8000); });
    child.on('error', (e) => { salida += 'No pude ejecutar el gancho: ' + e.message; fin(127); });
    child.on('close', (c) => fin(c ?? 1));
    try { child.stdin.end(JSON.stringify({ evento: ctx.evento, herramienta: ctx.tool, entrada: ctx.input, sesion: ctx.sessionID, resultado: ctx.resultado })); } catch { /* sin stdin */ }
  });
}
