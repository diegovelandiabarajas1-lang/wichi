// Llamada REAL al modelo: Motor → pasarela NIM local (8780) → NVIDIA.
// Necesita NVIDIA_API_KEY en el entorno (nunca se imprime) y la pasarela en marcha; si no, se salta.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { startMotor } from './helpers.js';

const key = process.env.NVIDIA_API_KEY;
const nim = process.env.MOTOR_NIM_BASE || 'http://127.0.0.1:8780/v1';
const modelo = process.env.MOTOR_TEST_MODEL || 'nvidia/nemotron-3.5-lightning-30b-a3b';

async function destinoVivo() {
  try {
    const r = await fetch(nim.replace(/\/v1$/, '') + '/health', { signal: AbortSignal.timeout(2500) }).catch(() => null);
    if (r?.ok) return true;
    const r2 = await fetch(nim + '/models', { signal: AbortSignal.timeout(4000) });
    return r2.ok;
  } catch { return false; }
}

const vivo = key ? await destinoVivo() : false;
const razon = !key ? 'falta NVIDIA_API_KEY en el entorno' : !vivo ? `no responde ${nim}` : false;

test('modelo real: prompt → texto en directo, mensaje guardado con tokens', { skip: razon, timeout: 180000 }, async () => {
  const M = await startMotor({ nimBase: nim, env: { NVIDIA_API_KEY: key } });
  const l = await M.listen();
  try {
    const c = await M.api('POST', '/api/session', { location: { directory: M.work }, model: { id: modelo, providerID: 'nvidia' } });
    const id = c.json.data.id;
    const p = await M.api('POST', `/api/session/${id}/prompt`, { text: 'Responde solo con la palabra: hola' });
    assert.equal(p.status, 200);
    const fin = await l.waitFor((e) => ['succeeded', 'failed', 'interrupted'].some((x) => e.type === 'session.execution.' + x) && e.data.sessionID === id, 150000);
    assert.equal(fin.type, 'session.execution.succeeded', 'la ejecución terminó con ' + fin.type + ' ' + JSON.stringify(fin.data.error ?? ''));
    const deltas = l.events.filter((e) => e.type === 'session.text.delta' && e.data.sessionID === id).map((e) => e.data.delta).join('');
    assert.ok(deltas.trim().length > 0, 'llegó texto en directo');
    const msgs = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
    const a = msgs.find((m) => m.type === 'assistant');
    assert.ok(a, 'hay mensaje del asistente');
    assert.equal(a.content.filter((x) => x.type === 'text').map((x) => x.text).join(''), deltas, 'lo guardado coincide con lo emitido en directo');
    assert.ok(a.tokens.input > 0 && a.tokens.output > 0, 'tokens: ' + JSON.stringify(a.tokens));
    assert.ok(a.time.firstToken >= a.time.created && a.time.completed >= a.time.firstToken);
    assert.match(a.finish, /stop|length/);
    const s = (await M.api('GET', `/api/session/${id}`)).json.data;
    assert.ok(s.tokens.input >= a.tokens.input);
    console.log(`   respuesta real (${modelo}): «${deltas.trim().slice(0, 60)}» tokens=${JSON.stringify(a.tokens)}`);
  } finally { l.close(); await M.close(); }
});
