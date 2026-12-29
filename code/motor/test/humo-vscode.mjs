// Prueba de humo con el CLIENTE REAL de la extensión de VS Code (D:\Wichi\vscode\out\api.js y model.js):
// hace lo mismo que la extensión al conectar, crear una conversación, enviar un mensaje y recibirlo en directo.
//   node test/humo-vscode.mjs                       → levanta un Motor propio (modelo real vía pasarela, NVIDIA_API_KEY del entorno)
//   MOTOR_URL=http://127.0.0.1:4097 MOTOR_PASSWORD=… node test/humo-vscode.mjs   → contra un Motor ya en marcha
// La contraseña y la clave nunca se imprimen.
import { createRequire } from 'node:module';
import path from 'node:path';
import fs from 'node:fs';
import os from 'node:os';
import { createMotor } from '../src/server.js';

const require = createRequire(import.meta.url);
const OUT = process.env.WICHI_VSCODE_OUT || 'D:/Wichi/vscode/out';
const { Api, locationQuery } = require(path.join(OUT, 'api.js'));
const { parseMessages, parseSession, toolKey } = require(path.join(OUT, 'model.js'));

let ok = true;
const check = (c, m) => { console.log((c ? 'OK   ' : 'FALLA') + ' ' + m); if (!c) { ok = false; process.exitCode = 1; } };

let motor, url = process.env.MOTOR_URL, pw = process.env.MOTOR_PASSWORD, tmp;
if (!url) {
  tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'motor-humo-'));
  pw = 'humo-' + Math.random().toString(36).slice(2);
  motor = createMotor({
    port: 0, host: '127.0.0.1', user: 'opencode', password: pw, dataDir: path.join(tmp, 'data'), workdir: tmp,
    nimBase: process.env.MOTOR_NIM_BASE || 'http://127.0.0.1:8780/v1',
    defaultModel: { id: 'nvidia/nemotron-3.5-lightning-30b-a3b', providerID: 'nvidia' }, projectID: 'h'.repeat(40), env: process.env,
  });
  url = 'http://127.0.0.1:' + (await motor.listen());
}
const api = new Api(url, pw);
const dir = process.env.MOTOR_DIR || (motor ? motor.cfg.workdir : '/workspace');
let sid;
try {
  check(await api.awake(5000), 'el servidor responde');
  const info = await api.get('/api/info');
  check(!!info.version, 'versión ' + info.version + (info.engine ? ' (' + info.engine + ')' : ''));

  const nv = await api.get('/api/integration/nvidia');
  const tieneClave = (nv.data.connections || []).length > 0;
  const pr = await api.get('/api/provider');
  check(pr.data.some((p) => p.id === 'nvidia'), 'proveedores: ' + pr.data.map((p) => p.id + ':' + p.activation).join(', '));
  if (!tieneClave && process.env.NVIDIA_API_KEY) {
    await api.post('/api/integration/nvidia/connect/key', { key: process.env.NVIDIA_API_KEY, label: 'humo' });
    check(true, 'clave de NVIDIA enviada al servidor (connect/key → 204)');
  }
  const ml = await api.get('/api/model?types=chat');
  const nvm = ml.data.filter((m) => m.providerID === 'nvidia' && m.enabled !== false);
  check(nvm.length > 0, nvm.length + ' modelos de NVIDIA');
  const modelo = nvm.find((m) => m.id.includes('lightning')) ?? nvm[0];

  const cmds = await api.get('/api/command?' + locationQuery(dir));
  check(Array.isArray(cmds.data), 'comandos: ' + cmds.data.length);

  const created = await api.post('/api/session', { location: { directory: dir }, model: { id: modelo.id, providerID: modelo.providerID } });
  const s = parseSession(created.data);
  sid = s.id;
  check(!!s.id && s.model === `${modelo.providerID}/${modelo.id}`, 'conversación creada ' + s.id + ' con ' + s.model);

  // Eventos en directo (misma lógica que handleEvent de wichi.ts)
  const ab = new AbortController();
  const live = { text: '', reasoning: '', started: false, ended: false, types: new Set() };
  const done = new Promise((resolve) => {
    (async () => {
      try {
        for await (const ev of api.events(ab.signal)) {
          live.types.add(ev.type);
          const d = ev.data ?? {};
          if (d.sessionID && d.sessionID !== sid) continue;
          if (ev.type === 'session.execution.started') live.started = true;
          else if (ev.type === 'session.text.delta') live.text += d.delta;
          else if (ev.type === 'session.reasoning.delta') live.reasoning += d.delta;
          else if (ev.type.startsWith('session.execution.') && ev.type !== 'session.execution.started') { live.ended = ev.type; resolve(); }
        }
      } catch { /* abortado */ }
    })();
  });
  await new Promise((r) => setTimeout(r, 400));

  const act0 = await api.get('/api/session/active');
  check(!act0.data[sid], 'la conversación nueva no está activa');
  await api.post(`/api/session/${sid}/prompt`, { text: 'Responde solo con la palabra: hola' });
  await Promise.race([done, new Promise((r) => setTimeout(r, 150000))]);
  ab.abort();
  check(live.started, 'llegó session.execution.started');
  check(live.text.trim().length > 0, 'texto recibido EN DIRECTO: «' + live.text.trim().slice(0, 50) + '»');
  check(live.ended === 'session.execution.succeeded', 'terminó con ' + live.ended);

  // Recarga como refreshChat()
  const r = await api.get(`/api/session/${sid}/message?order=desc&limit=100`);
  const items = parseMessages([...r.data].reverse());
  const kinds = [...new Set(items.map((i) => i.kind))];
  check(items[0]?.kind === 'user' && items.some((i) => i.kind === 'text' && i.text.trim() === live.text.trim()), 'parseMessages: ' + items.length + ' elementos (' + kinds.join(', ') + '), el texto guardado coincide con el del directo');
  const s2 = parseSession((await api.get(`/api/session/${sid}`)).data);
  check(!!s2.tokens && s2.tokens.i > 0 && s2.tokens.o > 0, 'tokens de la conversación: ' + JSON.stringify(s2.tokens));
  const lista = (await api.get('/api/session?limit=200&order=desc')).data.map(parseSession);
  check(lista.some((x) => x.id === sid), 'aparece en la lista de conversaciones (' + lista.length + ')');
  check(typeof toolKey === 'function', 'model.js cargado');

  const act = await api.get('/api/session/active');
  check(Object.keys(act.data).length === 0, '/api/session/active vacío al terminar');
  const itr = await api.post(`/api/session/${sid}/interrupt`);
  check(itr.interrupted === false, 'interrupt sin ejecución → {interrupted:false}');
} catch (e) {
  console.error('FALLA', e.message);
  process.exitCode = 1;
} finally {
  if (sid) { try { await api.del(`/api/session/${sid}`); console.log('INFO conversación de prueba borrada por su ID'); } catch { /* nada */ } }
  if (motor) { await motor.close(); fs.rmSync(tmp, { recursive: true, force: true }); }
}
console.log(ok && !process.exitCode ? 'TODO BIEN' : 'HUBO FALLAS');
