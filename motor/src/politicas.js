// Políticas por conversación: límite de gasto y modelo propio para el modo Plan. Funciones puras (se prueban sin modelo).

/** Tokens gastados por la conversación (entrada + salida + razonamiento, acumulados). */
export function gastoTokens(s) {
  const t = s?.tokens ?? {};
  return (t.input ?? 0) + (t.output ?? 0) + (t.reasoning ?? 0);
}

/** Límite de gasto vigente: el de la conversación (`limiteTokens`) o, si no tiene, el del servidor (MOTOR_LIMITE_TOKENS). 0 = sin límite. */
export function limiteTokens(s, env) {
  if (Number.isFinite(s?.limiteTokens)) return s.limiteTokens;
  const v = Number(env?.MOTOR_LIMITE_TOKENS);
  return Number.isFinite(v) && v > 0 ? Math.floor(v) : 0;
}

/** Si se superó el límite, el mensaje de error; si no, null. */
export function errorLimite(s, env) {
  const lim = limiteTokens(s, env);
  if (!(lim > 0)) return null;
  const usado = gastoTokens(s);
  if (usado < lim) return null;
  return `Se alcanzó el límite de gasto de esta conversación (${usado} de ${lim} tokens). Súbelo en los ajustes de la conversación o empieza otra.`;
}

/** Modelo de la conversación. En modo Plan se usa MOTOR_MODELO_PLAN si está definido (p. ej. uno que razona más, solo para planificar). */
export function modeloDe(s, env) {
  const plan = String(env?.MOTOR_MODELO_PLAN ?? '').trim();
  if (s?.modo === 'plan' && plan) return { ...s.model, id: plan.replace(/^nvidia\//, ''), providerID: s.model?.providerID ?? 'nvidia' };
  return s.model;
}
