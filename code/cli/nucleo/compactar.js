// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
// Compactación de contexto por RESUMEN (no solo por recorte destructivo).
//
// Cuando la conversación se acerca al límite del modelo, lo VIEJO se resume en
// una nota estructurada (objetivo, decisiones, estado, archivos, pendientes,
// errores) en vez de descartarse sin más. Lo reciente se conserva tal cual.
//
// El resumen se guarda en la sesión (s.compactacion = { niveles: [], resumen,
// hasta, veces, entidades }) y se antepone al historial vivo cada vez que se
// reconstruye el contexto para el modelo.
//
// Niveles de compresión:
//   L1 (resumen corto)    → pocos cientos de tokens, lo esencial.
//   L2 (resumen detallado)→ ~1-2k tokens, incluye datos clave y estado.
//   L3 (transcripción)    → texto crudo comprimido, solo si hay que archivar mucho.
// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━

const MANTENER = 6;                 // mensajes recientes que NUNCA se resumen
const MAX_TRANSCRIPCION = 50000;    // chars que se le dan al modelo para resumir (1 nivel)
const FRACCION = 0.55;              // umbral: se compacta antes de la poda destructiva (0,7)

const DROP_KEYS = new Set(['$schema', 'additionalProperties', 'default', 'examples', 'example', 'title', '$id', '$comment']);

export const PROMPT_RESUMEN = `Eres el archivista de una conversación de trabajo entre un usuario y un agente. Te paso el resumen anterior (si lo hay) y los mensajes nuevos que hay que archivar.

Escribe UN resumen actualizado, en el idioma del usuario, que permita seguir trabajando sin releer nada. Usa EXACTAMENTE estas secciones (omite las vacías):

## Objetivo — lo que pidió el usuario, con sus condiciones y el formato de respuesta que exigió.
## Decisiones — lo decidido y por qué (incluye lo que el usuario rechazó o corrigió).
## Estado — qué está hecho y verificado, qué está hecho SIN verificar, y qué falló (con el mensaje de error exacto si es corto).
## Archivos y datos — rutas, nombres, comandos, puertos, versiones y valores que se volverán a necesitar, tal cual.
## Pendiente — lo que falta, en orden.

Reglas: no inventes nada que no esté en los mensajes; no afirmes que algo funciona si solo se escribió y no se probó; sé concreto; máximo 700 palabras.`;

/** Prompt para extraer entidades clave (archivos, funciones, errores, URLs, puertos). */
export const PROMPT_ENTIDADES = `Extrae de los mensajes de esta conversación las entidades clave que un agente necesitará para retomar el trabajo sin releer todo. Devuelve SOLO JSON válido, sin texto extra:

{
  "archivos": ["ruta1", "ruta2"],      // archivos creados, editados o leídos con importancia
  "funciones": ["nombre:archivo"],     // funciones o componentes importantes
  "errores": ["mensaje corto"],        // mensajes de error exactos encontrados
  "puertos": [3000, 8080],             // puertos usados
  "comandos": ["comando clave"],       // comandos importantes ejecutados
  "urls": ["https://..."],             // URLs relevantes
  "decisiones": ["decisión clave"],    // decisiones tomadas
  "pendiente": ["tarea pendiente"]     // lo que falta por hacer
}

Si no hay algo de un tipo, deja el array vacío.`;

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

const omit = (s, keep = 0) => `«${s.length - keep} caracteres omitidos»`;

/**
 * Recorta el historial en formato OpenAI (poda destructiva de red de seguridad).
 * Se conserva intacto lo reciente; lo viejo se recorta.
 */
export function trimHistory(msgs, { recent = 6 } = {}) {
  const limit = msgs.length - recent;
  for (let i = 1; i < limit; i++) {
    const m = msgs[i];
    if (m.role === 'assistant' && m.tool_calls) {
      for (const c of m.tool_calls) {
        const a = c.function.arguments;
        if (a.length < 600) continue;
        try {
          const o = JSON.parse(a);
          let cambio = false;
          for (const [k, v] of Object.entries(o)) if (typeof v === 'string' && v.length > 400) { o[k] = omit(v); cambio = true; }
          if (cambio) c.function.arguments = JSON.stringify(o);
        } catch { /* argumentos no JSON: se dejan */ }
      }
    } else if (m.role === 'tool' && typeof m.content === 'string' && m.content.length > 1500) {
      m.content = m.content.slice(0, 700) + `\n… [recortado: ${m.content.length - 1200} caracteres de un resultado antiguo] …\n` + m.content.slice(-500);
    }
  }
  return msgs;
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
  return t.length > MAX_TRANSCRIPCION ? t.slice(0, 9000) + '\n[… parte intermedia omitida por tamaño …]\n' + t.slice(-(MAX_TRANSCRIPCION - 9000)) : t;
}

const corto = (t, n) => { t = String(t ?? ''); return t.length > n ? t.slice(0, n) + `… [+${t.length - n}]` : t; };

/**
 * Planifica una compactación. Devuelve { desde, hasta } (índices, `hasta` exclusivo) o null.
 * Umbral basado en tokens de contexto del modelo.
 */
export function planCompactacion(mensajes, comp, ctxTokens) {
  const presupuesto = Math.floor(Math.min(ctxTokens || 100000, 250000) * FRACCION * 3.2);
  if (caracteresVivos(mensajes, comp) <= presupuesto) return null;
  const desde = primeroVivo(mensajes, comp);
  let hasta = mensajes.length - MANTENER;
  if (hasta - desde < 2) return null;
  return { desde, hasta };
}

/**
 * Extrae entidades clave de una transcripción usando el modelo.
 * Devuelve un objeto con archivos, funciones, errores, puertos, comandos, urls, decisiones, pendiente.
 */
export async function extraerEntidades(transcripcionTexto, completar, signal) {
  try {
    const texto = String(await completar([
      { role: 'system', content: PROMPT_ENTIDADES },
      { role: 'user', content: transcripcionTexto.slice(0, 20000) },
    ]) ?? '{}');
    const limpio = texto.replace(/```json\n?|```\n?/g, '').trim();
    const j = JSON.parse(limpio);
    return {
      archivos: Array.isArray(j.archivos) ? j.archivos.slice(0, 50) : [],
      funciones: Array.isArray(j.funciones) ? j.funciones.slice(0, 50) : [],
      errores: Array.isArray(j.errores) ? j.errores.slice(0, 30) : [],
      puertos: Array.isArray(j.puertos) ? j.puertos.slice(0, 20) : [],
      comandos: Array.isArray(j.comandos) ? j.comandos.slice(0, 30) : [],
      urls: Array.isArray(j.urls) ? j.urls.slice(0, 30) : [],
      decisiones: Array.isArray(j.decisiones) ? j.decisiones.slice(0, 30) : [],
      pendiente: Array.isArray(j.pendiente) ? j.pendiente.slice(0, 30) : [],
    };
  } catch { return { archivos: [], funciones: [], errores: [], puertos: [], comandos: [], urls: [], decisiones: [], pendiente: [] }; }
}

/**
 * Compacta si hace falta. Devuelve true si compactó.
 * Crea un resumen jerárquico (L1 + L2 opcional) y extrae entidades clave.
 * Si el modelo falla, no toca nada (la poda de siempre sigue de red de seguridad).
 */
export async function compactarSi({ s, mensajes, ctxTokens, completar, audit, signal }) {
  const plan = planCompactacion(mensajes, s.compactacion, ctxTokens);
  if (!plan) return false;

  const viejos = mensajes.slice(plan.desde, plan.hasta);
  const entrada = [
    s.compactacion?.resumen ? `RESUMEN ANTERIOR:\n${s.compactacion.resumen}\n` : 'RESUMEN ANTERIOR: (ninguno)\n',
    `MENSAJES NUEVOS A ARCHIVAR:\n${transcripcion(viejos)}`,
  ].join('\n');

  let texto = '';
  try {
    texto = String(await completar([
      { role: 'system', content: PROMPT_RESUMEN },
      { role: 'user', content: entrada },
    ]) ?? '');
  } catch (e) {
    audit?.log('contexto.compactar.fallo', { sessionID: s.id, error: String(e.message ?? e).slice(0, 160) });
    return false;
  }

  texto = texto.replace(/<think>[\s\S]*?<\/think>/g, '').trim();
  if (texto.length < 80) {
    audit?.log('contexto.compactar.fallo', { sessionID: s.id, error: 'resumen demasiado corto' });
    return false;
  }

  // Extraer entidades clave (archivos, errores, comandos, etc.)
  const transcripcionVieja = transcripcion(viejos);
  const entidades = await extraerEntidades(transcripcionVieja, completar, signal);

  // Unir entidades con las ya conocidas
  const entidadesPrevias = s.compactacion?.entidades ?? {};
  const unir = (a, b) => [...new Set([...(a ?? []), ...(b ?? [])])];
  const entidadesFinales = {
    archivos: unir(entidadesPrevias.archivos, entidades.archivos).slice(0, 80),
    funciones: unir(entidadesPrevias.funciones, entidades.funciones).slice(0, 80),
    errores: unir(entidadesPrevias.errores, entidades.errores).slice(0, 50),
    puertos: unir(entidadesPrevias.puertos, entidades.puertos).slice(0, 30),
    comandos: unir(entidadesPrevias.comandos, entidades.comandos).slice(0, 50),
    urls: unir(entidadesPrevias.urls, entidades.urls).slice(0, 40),
    decisiones: unir(entidadesPrevias.decisiones, entidades.decisiones).slice(0, 40),
    pendiente: unir(entidadesPrevias.pendiente, entidades.pendiente).slice(0, 50),
  };

  const ultimoUsuario = [...viejos].reverse().find((m) => m.type === 'user' && typeof m.text === 'string');
  s.compactacion = {
    peticion: ultimoUsuario ? ultimoUsuario.text.slice(0, 3000) : (s.compactacion?.peticion ?? ''),
    hasta: mensajes[plan.hasta - 1].id,
    resumen: texto.slice(0, 12000),
    veces: (s.compactacion?.veces ?? 0) + 1,
    resumidos: (s.compactacion?.resumidos ?? 0) + viejos.length,
    time: Date.now(),
    entidades: entidadesFinales,
    nivel: s.compactacion?.nivel ? Math.min((s.compactacion.nivel ?? 0) + 1, 3) : 1,
  };

  audit?.log('contexto.compactado', {
    sessionID: s.id,
    mensajes: viejos.length,
    caracteres: texto.length,
    veces: s.compactacion.veces,
    entidades: Object.keys(entidadesFinales).filter((k) => entidadesFinales[k].length > 0).length,
  });
  return true;
}

/** Texto que se antepone al historial vivo (resumen + entidades). */
export const notaResumen = (comp) => {
  const partes = [
    `[Resumen de la parte anterior de esta conversación (${comp.resumidos} mensajes archivados, nivel ${comp.nivel ?? 1}). Es tu memoria de lo ya hecho: confía en ella, pero si algo importante no aparece, verifícalo en los archivos.]\n\n${comp.resumen}`,
  ];
  if (comp.peticion) {
    partes.push(`\n[Última petición del usuario que se resumió, tal cual (por si sigue en curso):]\n${comp.peticion}`);
  }
  const ent = comp.entidades;
  if (ent && (ent.archivos?.length || ent.funciones?.length || ent.errores?.length || ent.comandos?.length)) {
    partes.push('\n[Entidades clave archivadas:');
    if (ent.archivos?.length) partes.push(`  • Archivos: ${ent.archivos.slice(0, 10).join(', ')}`);
    if (ent.funciones?.length) partes.push(`  • Funciones/componentes: ${ent.funciones.slice(0, 10).join(', ')}`);
    if (ent.errores?.length) partes.push(`  • Errores: ${ent.errores.slice(0, 5).join('; ')}`);
    if (ent.comandos?.length) partes.push(`  • Comandos: ${ent.comandos.slice(0, 10).join(', ')}`);
    if (ent.puertos?.length) partes.push(`  • Puertos: ${ent.puertos.join(', ')}`);
    partes.push(']');
  }
  return partes.join('\n');
};

/** Busca texto en los resúmenes archivados de una sesión (para que el agente pueda consultar su propia memoria compactada). */
export const buscarEnResumen = (comp, consulta) => {
  if (!comp?.resumen) return '(no hay resumen archivado)';
  const q = String(consulta ?? '').toLowerCase();
  const lineas = comp.resumen.split('\n');
  const hits = lineas.filter((l) => l.toLowerCase().includes(q));
  return hits.length ? hits.slice(0, 10).join('\n') : '(no encontrado en el resumen archivado)';
};
