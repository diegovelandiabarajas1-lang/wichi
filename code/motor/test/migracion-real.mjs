// Migración real: exporta conversaciones del OpenCode local (solo lectura), las importa a un Motor y
// continúa una de ellas con el modelo real. Comprueba el camino «cambiar la dirección sin perder el historial».
//   node test/migracion-real.mjs        (NVIDIA_API_KEY en el entorno; no imprime contraseñas ni claves)
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { createMotor } from '../src/server.js';

const OC = process.env.OPENCODE_URL || 'http://localhost:4096';
const pw = fs.readFileSync(process.env.OPENCODE_PASSWORD_FILE || 'D:/ProyectNona/OpenCode/docker/opencode-password.txt', 'utf8').trim();
const H = { Authorization: 'Basic ' + Buffer.from('opencode:' + pw).toString('base64') };
const oc = async (p) => (await fetch(OC + p, { headers: H })).json();
let bad = 0;
const check = (c, m) => { console.log((c ? 'OK   ' : 'FALLA') + ' ' + m); if (!c) bad++; };

const tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'motor-migra-'));
const M_PW = 'm-' + Math.random().toString(36).slice(2);
const motor = createMotor({ port: 0, host: '127.0.0.1', user: 'opencode', password: M_PW, dataDir: path.join(tmp, 'd'), workdir: tmp, nimBase: process.env.MOTOR_NIM_BASE || 'http://127.0.0.1:8780/v1', defaultModel: { id: 'nvidia/nemotron-3.5-lightning-30b-a3b', providerID: 'nvidia' }, projectID: 'm'.repeat(40), env: process.env });
const base = 'http://127.0.0.1:' + (await motor.listen());
const MH = { Authorization: 'Basic ' + Buffer.from('opencode:' + M_PW).toString('base64'), 'Content-Type': 'application/json' };
const mo = async (method, p, body) => { const r = await fetch(base + p, { method, headers: MH, body: body ? JSON.stringify(body) : undefined }); const t = await r.text(); return { status: r.status, json: t ? JSON.parse(t) : null }; };
try {
  const list = (await oc('/api/session?limit=200&order=desc')).data.filter((s) => (s.tokens?.input ?? 0) > 0).slice(0, 12);
  console.log(`Se exportan ${list.length} conversaciones reales de OpenCode (solo lectura)…`);
  let imported = 0, tools = 0, withTools;
  for (const s of list) {
    const ex = await oc(`/api/experimental/session/${s.id}/export`);
    const r = await mo('POST', '/api/experimental/session/import', ex.data);
    if (r.status === 200) {
      imported++;
      const n = ex.data.messages.flatMap((m) => m.content ?? []).filter((p) => p.type === 'tool').length;
      tools += n;
      if (n && !withTools) withTools = s.id;
      const back = (await mo('GET', `/api/session/${s.id}/message?order=asc&limit=1000`)).json.data;
      if (JSON.stringify(back) !== JSON.stringify(ex.data.messages.slice(0, 1000))) { check(false, 'los mensajes de ' + s.id + ' cambiaron al importar'); }
    } else check(false, `importar ${s.id}: HTTP ${r.status} ${JSON.stringify(r.json).slice(0, 120)}`);
  }
  check(imported === list.length, `${imported}/${list.length} conversaciones importadas sin pérdida (${tools} llamadas a herramientas de OpenCode incluidas)`);

  if (process.env.NVIDIA_API_KEY && withTools) {
    await mo('POST', '/api/integration/nvidia/connect/key', { key: process.env.NVIDIA_API_KEY });
    const l = await fetch(base + '/api/event', { headers: MH });
    const events = []; (async () => { const rd = l.body.getReader(); const d = new TextDecoder(); let b = ''; for (;;) { const { done, value } = await rd.read().catch(() => ({ done: true })); if (done) break; b += d.decode(value, { stream: true }); let i; while ((i = b.indexOf('\n\n')) >= 0) { const blk = b.slice(0, i); b = b.slice(i + 2); if (blk.startsWith('data:')) events.push(JSON.parse(blk.slice(5))); } } })();
    await new Promise((r) => setTimeout(r, 300));
    await mo('POST', `/api/session/${withTools}/model`, { model: { id: 'nvidia/nemotron-3.5-lightning-30b-a3b', providerID: 'nvidia' } });
    await mo('POST', `/api/session/${withTools}/prompt`, { text: 'Resume en una sola frase de qué trataba esta conversación.' });
    const t0 = Date.now();
    while (Date.now() - t0 < 120000 && !events.some((e) => e.type?.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data?.sessionID === withTools)) await new Promise((r) => setTimeout(r, 200));
    const fin = events.find((e) => e.type?.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data?.sessionID === withTools);
    const msgs = (await mo('GET', `/api/session/${withTools}/message?order=desc&limit=5`)).json.data;
    const asst = msgs.find((m) => m.type === 'assistant');
    check(fin?.type === 'session.execution.succeeded', 'el Motor continuó la conversación importada (con historial de herramientas de OpenCode) → ' + fin?.type + ' ' + JSON.stringify(fin?.data?.error ?? ''));
    check(!!asst?.content?.some((p) => p.type === 'text' && p.text.trim()), 'respuesta: «' + (asst?.content?.filter((p) => p.type === 'text').map((p) => p.text).join('').trim().slice(0, 90) ?? '') + '»');
    l.body.cancel().catch(() => {});
  } else console.log('(continuación con modelo omitida: falta NVIDIA_API_KEY o no hubo conversación con herramientas)');
} finally {
  await motor.close();
  fs.rmSync(tmp, { recursive: true, force: true });
}
console.log(bad ? 'HUBO FALLAS' : 'TODO BIEN');
process.exitCode = bad ? 1 : 0;
