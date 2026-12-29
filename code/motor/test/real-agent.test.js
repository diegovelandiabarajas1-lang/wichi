// Agente REAL con herramientas: el modelo de NVIDIA (por la pasarela) lee, busca, edita y ejecuta de verdad.
// Se salta sola si falta NVIDIA_API_KEY o la pasarela no responde.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { startMotor } from './helpers.js';

const key = process.env.NVIDIA_API_KEY;
const nim = process.env.MOTOR_NIM_BASE || 'http://127.0.0.1:8780/v1';
const modelo = process.env.MOTOR_TEST_MODEL || 'nvidia/nemotron-3.5-lightning-30b-a3b';
const vivo = key ? await fetch(nim + '/models', { signal: AbortSignal.timeout(4000) }).then((r) => r.ok).catch(() => false) : false;
const razon = !key ? 'falta NVIDIA_API_KEY' : !vivo ? `no responde ${nim}` : false;
const ALLOW = [{ action: '*', resource: '*', effect: 'allow' }];

async function tarea(M, prompt) {
  const l = await M.listen();
  const id = (await M.api('POST', '/api/session', { location: { directory: M.work }, model: { id: modelo, providerID: 'nvidia' }, permissions: ALLOW })).json.data.id;
  const t0 = Date.now();
  const resp = (async () => { for (;;) { const ev = await l.waitFor((e) => e.type === 'permission.asked' && e.data.sessionID === id && !resp.done.has(e.data.id), 240000).catch(() => null); if (!ev) return; resp.done.add(ev.data.id); await M.api('POST', `/api/session/${id}/permission/${ev.data.id}/reply`, { decision: 'once' }); } })();
  resp.done = new Set();
  await M.api('POST', `/api/session/${id}/prompt`, { text: prompt });
  const fin = await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 240000);
  const msgs = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
  l.close();
  const parts = msgs.filter((m) => m.type === 'assistant').flatMap((m) => m.content);
  return { fin, ms: Date.now() - t0, tools: parts.filter((p) => p.type === 'tool'), text: parts.filter((p) => p.type === 'text').map((p) => p.text).join(''), steps: msgs.filter((m) => m.type === 'assistant').length };
}

test('agente real: lee un archivo, lo edita y comprueba con bash', { skip: razon, timeout: 280000 }, async () => {
  const M = await startMotor({ nimBase: nim, env: { NVIDIA_API_KEY: key } });
  try {
    fs.writeFileSync(path.join(M.work, 'suma.js'), 'export function suma(a, b) {\n  return a - b; // BUG\n}\n');
    const r = await tarea(M, 'En suma.js la función suma tiene un error. Léela, corrígela con la herramienta edit para que sume, y luego comprueba con bash que `node -e "import(\'./suma.js\').then(m=>console.log(m.suma(2,3)))"` imprime 5. Al final di solo: LISTO.');
    console.log(`   agente real: ${r.steps} pasos, ${r.tools.length} herramientas (${r.tools.map((t) => t.name).join(', ')}), ${(r.ms / 1000).toFixed(1)} s`);
    assert.equal(r.fin.type, 'session.execution.succeeded', JSON.stringify(r.fin.data));
    assert.ok(r.tools.some((t) => t.name === 'read' || t.name === 'bash'), 'usó herramientas');
    assert.match(fs.readFileSync(path.join(M.work, 'suma.js'), 'utf8'), /a \+ b/);
  } finally { await M.close(); }
});
