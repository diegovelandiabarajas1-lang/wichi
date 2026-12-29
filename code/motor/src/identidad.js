// Quién llama al Motor cuando entra por un proxy de confianza (p. ej. «tailscale serve»).
// Detrás de ese proxy TODAS las conexiones llegan desde 127.0.0.1: sin esto, el bloqueo por intentos fallidos trataba a toda tu red de Tailscale como un solo
// cliente (un dispositivo que fallara 10 veces bloqueaba también a tu celular). `tailscale serve` REESCRIBE X-Forwarded-For y Tailscale-User-Login con los valores
// reales (se comprobó mandando cabeceras falsas), así que sirven para saber quién es; eso solo es cierto si el puerto del Motor únicamente es alcanzable por ese
// proxy (el contenedor publica 127.0.0.1:4097), por eso hay que activarlo a propósito con MOTOR_TRUST_PROXY=1.

/** Lista de direcciones de X-Forwarded-For, de la más cercana al cliente a la más lejana al servidor (la primera es la que pone el primer proxy o la que finge el cliente). */
const xff = (req) => String(req.headers['x-forwarded-for'] || '').split(',').map((s) => s.trim()).filter(Boolean);

/** Identificador del cliente para el bloqueo por intentos fallidos. Con proxy de confianza se usa la ÚLTIMA entrada (la que añadió el proxy, no la que pudo fingir el cliente). */
export function ipCliente(req, confiarProxy) {
  if (confiarProxy) { const l = xff(req); if (l.length) return l[l.length - 1]; }
  return req.socket?.remoteAddress || '?';
}

/** ¿La petición pasó por un proxy? (trae X-Forwarded-For) */
export const viaProxy = (req) => xff(req).length > 0;

/** Lista de correos permitidos (MOTOR_TS_LOGINS=a@b.com,c@d.com): minúsculas, sin vacíos. */
export const parseLogins = (txt) => String(txt ?? '').split(',').map((s) => s.trim().toLowerCase()).filter(Boolean);

/**
 * ¿Esta petición está permitida por usuario de Tailscale? Solo se exige a las peticiones que vienen por el proxy; las directas (del mismo equipo) no pasan por aquí.
 * Devuelve null si está bien o el motivo si se rechaza.
 */
export function rechazoPorUsuario(req, logins, confiarProxy) {
  if (!confiarProxy || !logins.length || !viaProxy(req)) return null;
  const usuario = String(req.headers['tailscale-user-login'] || '').trim().toLowerCase();
  if (!usuario) return 'La petición no trae usuario de Tailscale (dispositivo con etiqueta o compartido): no permitido';
  return logins.includes(usuario) ? null : `El usuario de Tailscale «${usuario}» no está permitido`;
}
