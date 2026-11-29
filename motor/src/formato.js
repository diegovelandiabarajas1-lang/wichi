// Formato de respuesta pedido por el usuario («solo dime "listo" o "falló"»). Si el usuario fija las respuestas posibles, la respuesta final
// DEBE ser una de ellas: ni informes, ni evidencia, ni avisos. Se detecta de forma determinista (sin modelo) y, si el agente no lo respeta,
// el cierre guiado le pide que conteste de nuevo (máx. 2 veces por turno).

const ORDEN = /\b(?:solo|sólo|solamente|únicamente|unicamente|exclusivamente)\s+(?:dime|di|dime\s+al\s+final|responde|respóndeme|respondeme|contesta|escribe|dame|devuelve|muestra)\b/i;
const ORDEN2 = /\b(?:responde|respóndeme|respondeme|contesta|dime|di|escribe|devuelve)\s+(?:al\s+final\s+)?(?:solo|sólo|solamente|únicamente|unicamente|exclusivamente)\b/i;
const CITA = /["“”«»]([^"“”«»\n]{1,40})["“”«»]/g;

/** → { permitidas: string[] } si el texto del usuario fija las respuestas posibles; si no, null. */
export function formatoEstricto(texto) {
  const t = String(texto ?? '');
  for (const frase of t.split(/(?<=[.!?\n])\s+|\n+/)) {
    if (!(ORDEN.test(frase) || ORDEN2.test(frase))) continue;
    const citas = [...frase.matchAll(CITA)].map((m) => m[1].trim()).filter(Boolean);
    if (citas.length) return { permitidas: [...new Set(citas)], frase: frase.trim().slice(0, 200) };
  }
  return null;
}

const quitaAcentos = (s) => s.normalize('NFD').replace(/[̀-ͯ]/g, '');
/** Texto «limpio» de una respuesta: sin markdown, comillas ni puntuación de cierre. */
export const normalizar = (s) => quitaAcentos(String(s ?? '').toLowerCase().replace(/[*_`#>~"“”«»'’]/g, ' ').replace(/[.!¡?¿:;,\s]+$/g, '').replace(/^[.!¡?¿:;,\s]+/g, '').replace(/\s+/g, ' ').trim());

/** ¿La respuesta final es exactamente una de las permitidas? */
export function cumpleFormato(final, fmt) {
  if (!fmt) return true;
  const f = normalizar(final);
  return fmt.permitidas.some((p) => normalizar(p) === f);
}

export const avisoFormato = (fmt, intento) => `Tu respuesta final NO respeta el formato que pidió el usuario («${fmt.frase}»). `
  + `Responde ahora ÚNICAMENTE con una de estas opciones, textualmente y sin nada más (sin informe, sin evidencia, sin markdown, sin explicación): ${fmt.permitidas.map((p) => '«' + p + '»').join(' o ')}. `
  + `Elige según lo que de verdad quedó comprobado: si algo no se pudo verificar o falló, usa la opción de fallo.${intento > 1 ? ' Es tu último intento.' : ''}`;
