// Compactación del contexto: cuando la conversación se acerca al límite del modelo, lo VIEJO se resume en una nota fija
// (objetivo, decisiones, estado, pendientes, datos clave) en vez de descartarse sin más. Lo reciente se conserva tal cual.
// El resumen se guarda en la sesión (`s.compactacion = { hasta, resumen, veces }`): `hasta` es el id del último mensaje resumido.

const MANTENER = 6;                 // mensajes recientes que nunca se resumen
const MAX_TRANSCRIPCION = 60000;    // caracteres que se le dan al modelo para resumir
const FRACCION = 0.55;              // umbral: se compacta antes de que la poda destructiva (0,7) tenga que actuar

export const PROMPT_RESUMEN = `Eres el archivista de una conversación de trabajo entre un usuario y un agente. Te paso el resumen anterior (si lo hay) y los mensajes nuevos que hay que archivar.
Escribe UN resumen actualizado, en el idioma del usuario, que permita seguir trabajando sin releer nada. Usa EXACTAMENTE estas secciones (omite las vacías):
## Objetivo — lo que pidió el usuario, con sus condiciones y el formato de respuesta que exigió.
## Decisiones — lo decidido y por qué (incluye lo que el usuario rechazó o corrigió).
## Estado — qué está hecho y verificado, qué está hecho SIN verificar, y qué falló (con el mensaje de error exacto si es corto).
## Archivos y datos — rutas, nombres, comandos, puertos, versiones y valores que se volverán a necesitar, tal cual.
## Pendiente — lo que falta, en orden.
Reglas: no inventes nada que no esté en los mensajes; no afirmes que algo funciona si solo se escribió y no se probó; sé concreto; máximo 700 palabras.`;

const corto = (t, n) => { t = String(t ?? ''); return t.length > n ? t.slice(0, n) + `… [+${t.length - n}]` : t; };

/** Largo aproximado (caracteres) de un mensaje guardado. */
export function largoMensaje(m) {
  if (m.type === 'user' || m.type === 'synthetic') return typeof m.text === 'string' ? m.text.length : 0;
  if (m.type !== 'assistant') return 0;
  let n = 0;
  for (const p of m.content ?? []) {
    if (p.type === 'text') n += p.text?.length ?? 0;
    else if (p.type === 'tool') n += JSON.stringify(p.state?.input ?? {}).length + (p.state?.content ?? []).reduce((k, c) => k + (c.type === 'text' ? (c.text?.length ?? 0) : 1500), 0);
  }
  return n;
}

/** Índice del primer mensaje todavía sin resumir. */
export const primeroVivo = (mensajes, comp) => {
  if (!comp?.hasta) return 0;
  const i = mensajes.findIndex((m) => m.id === comp.hasta);
  return i < 0 ? 0 : i + 1;
};

export const caracteresVivos = (mensajes, comp) => mensajes.slice(primeroVivo(mensajes, comp)).reduce((n, m) => n + largoMensaje(m), 0) + (comp?.resumen?.length ?? 0);

/**
 * ¿Hay que compactar? Sí si lo vivo pasa del umbral y hay suficientes mensajes viejos para resumir.
 * Devuelve { desde, hasta } (índices, `hasta` exclusivo) o null.
 */
export function planCompactacion(mensajes, comp, ctxTokens) {
  const presupuesto = Math.floor(Math.min(ctxTokens || 100000, 250000) * FRACCION * 3.2);
  if (caracteresVivos(mensajes, comp) <= presupuesto) return null;
  const desde = primeroVivo(mensajes, comp);
  let hasta = mensajes.length - MANTENER;
  // se conservan los últimos MANTENER mensajes aunque estén dentro de una misma petición larga (el texto literal de la petición en curso se guarda aparte)
  if (hasta - desde < 2) return null;
  return { desde, hasta };
}

/** Texto compacto de los mensajes a archivar (para el modelo que resume). */
export function transcripcion(mensajes) {
  const l = [];
  for (const m of mensajes) {
    if (m.type === 'user' || m.type === 'synthetic') { if (m.text) l.push(`USUARIO${m.type === 'synthetic' ? ' (sistema)' : ''}: ${corto(m.text, 2500)}`); continue; }
    if (m.type !== 'assistant') continue;
    for (const p of m.content ?? []) {
      if (p.type === 'text' && p.text?.trim()) l.push(`AGENTE: ${corto(p.text, 1800)}`);
      else if (p.type === 'tool') {
        const salida = (p.state?.content ?? []).map((c) => (c.type === 'text' ? c.text : '[imagen]')).join('\n');
        l.push(`HERRAMIENTA ${p.name} ${corto(JSON.stringify(p.state?.input ?? {}), 400)} → ${p.state?.status === 'error' ? 'ERROR: ' : ''}${corto(salida, 700)}`);
      }
    }
  }
  const t = l.join('\n');
  // si es enorme se conserva el PRINCIPIO (la petición original) y lo más reciente; se omite lo del medio
  return t.length > MAX_TRANSCRIPCION ? t.slice(0, 9000) + '\n[… parte intermedia omitida por tamaño …]\n' + t.slice(-(MAX_TRANSCRIPCION - 9000)) : t;
}

/**
 * Compacta si hace falta. `completar(messages)` → texto (inyectado: así se prueba sin modelo).
 * Devuelve true si compactó. Si el modelo falla, no toca nada (la poda de siempre sigue de red de seguridad).
 */
export async function compactarSi({ s, mensajes, ctxTokens, completar, audit }) {
  const plan = planCompactacion(mensajes, s.compactacion, ctxTokens);
  if (!plan) return false;
  const viejos = mensajes.slice(plan.desde, plan.hasta);
  const entrada = [
    s.compactacion?.resumen ? `RESUMEN ANTERIOR:\n${s.compactacion.resumen}\n` : 'RESUMEN ANTERIOR: (ninguno)\n',
    `MENSAJES NUEVOS A ARCHIVAR:\n${transcripcion(viejos)}`,
  ].join('\n');
  let texto = '';
  try { texto = String(await completar([{ role: 'system', content: PROMPT_RESUMEN }, { role: 'user', content: entrada }]) ?? ''); } catch (e) { audit?.log('contexto.compactar.fallo', { sessionID: s.id, error: String(e.message ?? e).slice(0, 160) }); return false; }
  texto = texto.replace(/<think>[\s\S]*?<\/think>/g, '').trim();
  if (texto.length < 80) { audit?.log('contexto.compactar.fallo', { sessionID: s.id, error: 'resumen demasiado corto' }); return false; }
  const ultimoUsuario = [...viejos].reverse().find((m) => m.type === 'user' && typeof m.text === 'string');
  s.compactacion = { peticion: ultimoUsuario ? ultimoUsuario.text.slice(0, 3000) : (s.compactacion?.peticion ?? ''), hasta: mensajes[plan.hasta - 1].id, resumen: texto.slice(0, 12000), veces: (s.compactacion?.veces ?? 0) + 1, resumidos: (s.compactacion?.resumidos ?? 0) + viejos.length, time: Date.now() };
  audit?.log('contexto.compactado', { sessionID: s.id, mensajes: viejos.length, caracteres: texto.length, veces: s.compactacion.veces });
  return true;
}

/** Texto que se antepone al historial vivo. */
export const notaResumen = (comp) => `[Resumen de la parte anterior de esta conversación (${comp.resumidos} mensajes archivados). Es tu memoria de lo ya hecho: confía en ella, pero si algo importante no aparece, verifícalo en los archivos.]\n\n${comp.resumen}${comp.peticion ? `

[Última petición del usuario que se resumió, tal cual (por si sigue en curso):]
${comp.peticion}` : ''}`;
