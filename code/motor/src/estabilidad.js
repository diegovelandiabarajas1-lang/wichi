// Estabilidad del proceso: un error suelto (una promesa rechazada que nadie atrapó, una excepción dentro de un temporizador) no debe tumbar al Motor
// con todas las conversaciones en marcha. Se registra y se sigue; si los errores no paran (5 en un minuto), algo está roto de verdad y se sale para que
// Docker (o la app) lo reinicie limpio.

/**
 * @param {object} o
 * @param {NodeJS.EventEmitter} o.proc          process (o un emisor falso en las pruebas)
 * @param {(m: string) => void} o.log           dónde escribir el aviso
 * @param {(tipo: string, mensaje: string) => void} [o.audit]  registro de auditoría
 * @param {() => Promise<void> | void} [o.guardar]            guarda lo pendiente antes de salir
 * @param {(code: number) => void} o.exit
 * @param {(s: string) => string} [o.limpiar]   quita secretos del texto
 * @returns {{ errores: () => number }}
 */
export function instalarManejadores({ proc, log, audit, guardar, exit, limpiar = (s) => s, maxEnVentana = 5, ventanaMs = 60000, ahora = () => Date.now() }) {
  const marcas = [];
  let saliendo = false;
  const registra = (tipo, e) => {
    const texto = limpiar(String(e?.stack ?? e ?? 'error desconocido')).slice(0, 2000);
    log(`[motor] ERROR (${tipo}): ${texto}`);
    try { audit?.(tipo, texto.slice(0, 500)); } catch { /* auditar no puede ser lo que falle */ }
    const t = ahora();
    marcas.push(t);
    while (marcas.length && t - marcas[0] > ventanaMs) marcas.shift();
    if (marcas.length >= maxEnVentana && !saliendo) {
      saliendo = true;
      log(`[motor] ${marcas.length} errores sin manejar en menos de ${Math.round(ventanaMs / 1000)} s: guardo lo pendiente y salgo para reiniciar limpio.`);
      Promise.resolve().then(() => guardar?.()).catch(() => {}).finally(() => exit(1));
    }
  };
  proc.on('unhandledRejection', (e) => registra('promesa sin manejar', e));
  proc.on('uncaughtException', (e) => registra('excepción sin capturar', e));
  return { errores: () => marcas.length };
}
