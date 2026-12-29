// Corre UNA tarea larga (simulador de rondas) en un servidor (Wichinion u OpenCode) con el mismo modelo y mide todo.
//   node bench/tarea-simulador.mjs wichinion|opencode
// Contraseñas: de sus archivos / entorno, nunca se imprimen. Los permisos que pida el servidor se responden «once»
// (la tarea los autoriza: crear archivos, ejecutar node, usar la ALU) y se cuentan.
import fs from 'node:fs';

const lado = process.argv[2];
const MODEL = { id: 'nvidia/nemotron-3.5-lightning-30b-a3b', providerID: 'nvidia' };
const cfg = lado === 'local'
  ? { base: 'http://127.0.0.1:4098', pw: process.env.WICHINION_LOCAL_PW, dir: process.env.WICHINION_LOCAL_DIR, host: '' }
  : lado === 'opencode'
  ? { base: 'http://localhost:4096', pw: fs.readFileSync('D:/ProyectNona/OpenCode/docker/opencode-password.txt', 'utf8').trim(), dir: '/workspace', host: 'D:/ProyectNona/OpenCode/pruebas/simulador-rondas' }
  : { base: 'http://127.0.0.1:4097', pw: fs.readFileSync('D:/Wichi/motor/data-docker/motor.env', 'utf8').match(/^MOTOR_PASSWORD=(.*)$/m)[1].trim(), dir: '/workspace', host: 'D:/Wichi/motor/workspace-docker/pruebas/simulador-rondas' };
const auth = 'Basic ' + Buffer.from('opencode:' + cfg.pw).toString('base64');
const api = async (m, p, b) => { const r = await fetch(cfg.base + p, { method: m, headers: { Authorization: auth, ...(b ? { 'Content-Type': 'application/json' } : {}) }, body: b ? JSON.stringify(b) : undefined }); const t = await r.text(); let j = null; try { j = t ? JSON.parse(t) : null; } catch { /* */ } return { status: r.status, json: j }; };

const TAREA = fs.readFileSync('D:/Wichi/motor/bench/tarea-simulador.txt', 'utf8').trim();

const events = []; const ab = new AbortController();
fetch(cfg.base + '/api/event', { headers: { Authorization: auth }, signal: ab.signal }).then(async (r) => { const rd = r.body.getReader(); const d = new TextDecoder(); let b = ''; try { for (;;) { const { done, value } = await rd.read(); if (done) break; b += d.decode(value, { stream: true }); let i; while ((i = b.indexOf('\n\n')) >= 0) { const blk = b.slice(0, i); b = b.slice(i + 2); if (blk.startsWith('data:')) { try { events.push(JSON.parse(blk.slice(5))); } catch { /* */ } } } } } catch { /* cerrado */ } }).catch(() => {});
await new Promise((r) => setTimeout(r, 400));

const EXISTENTE = process.argv[3]; // analizar una conversación ya hecha en vez de lanzar otra
const id = EXISTENTE || (await api('POST', '/api/session', { location: { directory: cfg.dir }, model: MODEL })).json.data.id;
console.log(`[${lado}] sesión ${id}`);
const asked = []; const repondidos = new Set();
const lazo = setInterval(async () => {
  for (const e of events.filter((x) => x.type === 'permission.asked')) {
    const rq = e.data.request ?? e.data;
    if (rq.sessionID !== id || repondidos.has(rq.id)) continue;
    repondidos.add(rq.id);
    asked.push({ action: rq.action, resources: (rq.resources ?? []).map((x) => String(x).slice(0, 80)), strict: !!rq.metadata?.strict });
    await api('POST', `/api/session/${id}/permission/${rq.id}/reply`, { decision: 'once' });
  }
}, 250);
const t0 = Date.now();
if (!EXISTENTE) await api('POST', `/api/session/${id}/prompt`, { text: TAREA });
const fin = async () => events.find((e) => e.type?.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data?.sessionID === id);
while (!EXISTENTE && Date.now() - t0 < 900000 && !(await fin())) await new Promise((r) => setTimeout(r, 500));
let ms = Date.now() - t0;
clearInterval(lazo);
const finEv = await fin();
await new Promise((r) => setTimeout(r, 1500));

const msgs = [];
for (let cur = null, i = 0; i < 20; i++) {
  const r = (await api('GET', `/api/session/${id}/message?limit=100${cur ? '&cursor=' + cur : '&order=asc'}`)).json;
  msgs.push(...(r?.data ?? []));
  cur = r?.cursor?.next;
  if (!r?.data || r.data.length < 100) break;
}
const asst = msgs.filter((m) => m.type === 'assistant');
const partes = asst.flatMap((m) => m.content);
const tokens = asst.reduce((a, m) => ({ input: a.input + (m.tokens?.input ?? 0), output: a.output + (m.tokens?.output ?? 0), reasoning: a.reasoning + (m.tokens?.reasoning ?? 0), cacheRead: a.cacheRead + (m.tokens?.cache?.read ?? 0), cacheWrite: a.cacheWrite + (m.tokens?.cache?.write ?? 0) }), { input: 0, output: 0, reasoning: 0, cacheRead: 0, cacheWrite: 0 });
const sesion = (await api('GET', `/api/session/${id}`)).json.data;
const herr = {};
let errores = 0;
for (const p of partes.filter((x) => x.type === 'tool')) { herr[p.name] = (herr[p.name] ?? 0) + 1; if (p.state?.status === 'error') errores++; }
if (EXISTENTE) { const u0 = msgs.find((m) => m.type === 'user'); const idle = [...msgs].reverse().find((m) => m.type === 'idle'); ms = (idle?.time?.created ?? 0) - (u0?.time?.created ?? 0); }
const porPaso = asst.map((m, i) => ({ paso: i + 1, entrada: (m.tokens?.input ?? 0) + (m.tokens?.cache?.read ?? 0), salida: m.tokens?.output ?? 0, herramientas: (m.content ?? []).filter((p) => p.type === 'tool').map((p) => p.name).join('+') }));
const res = {
  porPaso,
  lado, sessionID: id, terminó: finEv?.type ?? ([...msgs].reverse().find((m) => m.type === 'idle') ? 'session.execution.' + [...msgs].reverse().find((m) => m.type === 'idle').outcome : 'timeout'), ms, pasos: asst.length, llamadasHerramienta: partes.filter((x) => x.type === 'tool').length, herramientas: herr, erroresDeHerramienta: errores, permisos: asked,
  tokens, tokensSesion: sesion?.tokens, texto: partes.filter((x) => x.type === 'text').map((x) => x.text).join('\n'),
  detalle: partes.filter((x) => x.type === 'tool').map((p) => ({ name: p.name, estado: p.state?.status, entrada: JSON.stringify(p.state?.input ?? {}).slice(0, 160) })),
};
fs.writeFileSync(`D:/Wichi/motor/bench/resultados/simulador-${lado}.json`, JSON.stringify(res, null, 1));
console.log(`[${lado}] ${res.terminó} en ${(ms / 1000).toFixed(1)} s; pasos ${res.pasos}; herramientas ${res.llamadasHerramienta} ${JSON.stringify(herr)}; errores ${errores}; permisos ${asked.length}`);
console.log(`[${lado}] tokens`, JSON.stringify(tokens), 'sesión', JSON.stringify(sesion?.tokens));
ab.abort();
console.log(`[${lado}] id de la conversación para borrarla luego: ${id}`);
