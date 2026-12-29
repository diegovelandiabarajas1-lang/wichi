// Benchmarks de rendimiento: Motor de Wichi vs OpenCode real (Docker local) con las MISMAS operaciones.
//   node bench/perf.mjs            (usa la pasarela y NVIDIA_API_KEY del entorno para la parte con modelo)
//   SKIP_LLM=1 node bench/perf.mjs (solo la parte sin modelo)
// Solo toca sesiones de prueba que borra por su ID exacto. No imprime contraseñas ni claves.
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { spawn, spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { newMessageId, newSessionId } from '../src/ids.js';

const HERE = path.dirname(fileURLToPath(import.meta.url));
const OC_URL = process.env.OPENCODE_URL || 'http://localhost:4096';
const OC_PW = fs.readFileSync(process.env.OPENCODE_PASSWORD_FILE || 'D:/ProyectNona/OpenCode/docker/opencode-password.txt', 'utf8').trim();
const MODEL = { id: 'nvidia/nemotron-3.5-lightning-30b-a3b', providerID: 'nvidia' };
const SKIP_LLM = process.env.SKIP_LLM === '1';
const N = Number(process.env.BENCH_N) || 200;

// ── Motor como proceso aparte (para medir arranque y memoria de verdad) ──
const tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'motor-perf-'));
const work = path.join(tmp, 'trabajo');
fs.mkdirSync(work, { recursive: true });
const MOTOR_PW = 'perf-' + Math.random().toString(36).slice(2);
const port = 4300 + Math.floor(Math.random() * 500);
const t0 = performance.now();
const child = spawn(process.execPath, [path.join(HERE, '..', 'src', 'server.js')], {
  env: { ...process.env, MOTOR_PASSWORD: MOTOR_PW, MOTOR_PORT: String(port), MOTOR_HOST: '127.0.0.1', MOTOR_DATA: path.join(tmp, 'data'), MOTOR_WORKDIR: work, MOTOR_PERMISSIONS: 'allow-all' },
  stdio: 'ignore',
});
const M_URL = `http://127.0.0.1:${port}`;
let startupMs = null;
for (let i = 0; i < 200; i++) {
  try { const r = await fetch(M_URL + '/api/info', { headers: { Authorization: 'Basic ' + Buffer.from('opencode:' + MOTOR_PW).toString('base64') } }); if (r.ok) { startupMs = performance.now() - t0; break; } } catch { /* aún no */ }
  await new Promise((r) => setTimeout(r, 25));
}

const mk = (name, base, pw) => ({ name, base, auth: 'Basic ' + Buffer.from('opencode:' + pw).toString('base64'), created: [] });
const T = [mk('OpenCode', OC_URL, OC_PW), mk('Motor', M_URL, MOTOR_PW)];
const call = async (t, method, p, body) => {
  const r = await fetch(t.base + p, { method, headers: { Authorization: t.auth, ...(body ? { 'Content-Type': 'application/json' } : {}) }, body: body ? JSON.stringify(body) : undefined });
  const txt = await r.text();
  return { status: r.status, json: txt ? (() => { try { return JSON.parse(txt); } catch { return null; } })() : null };
};

// ── utilidades ──
const pct = (a, p) => { const s = [...a].sort((x, y) => x - y); return s[Math.min(s.length - 1, Math.floor((p / 100) * s.length))]; };
const stats = (a) => ({ n: a.length, p50: pct(a, 50), p95: pct(a, 95), p99: pct(a, 99), mean: a.reduce((x, y) => x + y, 0) / a.length });
const f = (x, d = 2) => (x == null ? '—' : x.toFixed(d));
const rows = [];
const row = (seccion, metrica, oc, mo, unidad, menorMejor = true) => {
  let ganador = '—';
  if (oc != null && mo != null && oc !== mo) { const ratio = menorMejor ? oc / mo : mo / oc; ganador = Math.abs(ratio - 1) < 0.15 ? 'empate' : ratio >= 1 ? `Motor ×${ratio.toFixed(1)}` : `OpenCode ×${(1 / ratio).toFixed(1)}`; }
  rows.push({ seccion, metrica, oc, mo, unidad, ganador });
  console.log(`${seccion.padEnd(12)} ${metrica.padEnd(44)} OpenCode ${String(oc == null ? '—' : f(oc)).padStart(10)}  Motor ${String(mo == null ? '—' : f(mo)).padStart(10)} ${unidad}  → ${ganador}`);
};
const rssMB = (pid) => {
  const r = spawnSync('powershell', ['-NoProfile', '-Command', `(Get-Process -Id ${pid}).WorkingSet64/1MB`], { encoding: 'utf8' });
  return Number(r.stdout.trim().replace(',', '.')) || null;
};
const dockerMem = () => {
  const r = spawnSync('docker', ['stats', '--no-stream', '--format', '{{.MemUsage}}', 'opencode'], { encoding: 'utf8' });
  const m = r.stdout.match(/([\d.]+)\s*(MiB|GiB)/);
  return m ? Number(m[1]) * (m[2] === 'GiB' ? 1024 : 1) : null;
};

async function latency(t, label, method, p, body, n = N) {
  const xs = [];
  for (let i = 0; i < 10; i++) await call(t, method, p, body); // calentar
  for (let i = 0; i < n; i++) { const a = performance.now(); const r = await call(t, method, p, body); xs.push(performance.now() - a); if (r.status >= 500) throw new Error(label + ' ' + r.status); }
  return stats(xs);
}
async function throughput(t, p, conc = 16, total = N * 5) {
  let sent = 0;
  const a = performance.now();
  await Promise.all(Array.from({ length: conc }, async () => { while (sent < total) { sent++; await call(t, 'GET', p); } }));
  return total / ((performance.now() - a) / 1000);
}

try {
  console.log(`Motor listo en ${f(startupMs, 0)} ms. Latencias con n=${N}.\n`);
  row('arranque', 'Motor: de «node» a primera respuesta 200', null, startupMs, 'ms');

  // ── memoria en reposo ──
  const memIdleOC = dockerMem(); const memIdleMo = rssMB(child.pid);
  row('memoria', 'RAM en reposo', memIdleOC, memIdleMo, 'MB');

  // ── latencia de endpoints ──
  const sess = [];
  for (const t of T) { const r = await call(t, 'POST', '/api/session', { location: { directory: t.name === 'Motor' ? work : '/workspace' }, model: MODEL }); t.sid = r.json.data.id; t.created.push(t.sid); sess.push(r.status); }
  const endpoints = [
    ['GET /api/info', 'GET', () => '/api/info'],
    ['GET /api/session/active', 'GET', () => '/api/session/active'],
    ['GET /api/session/{id}', 'GET', (t) => `/api/session/${t.sid}`],
    ['GET /api/session?limit=50', 'GET', () => '/api/session?limit=50&order=desc'],
    ['GET /api/model?types=chat', 'GET', () => '/api/model?types=chat'],
    ['GET /api/command', 'GET', () => '/api/command'],
    ['GET …/message?limit=100', 'GET', (t) => `/api/session/${t.sid}/message?order=desc&limit=100`],
  ];
  for (const [label, m, pf] of endpoints) {
    const [a, b] = [await latency(T[0], label, m, pf(T[0])), await latency(T[1], label, m, pf(T[1]))];
    row('latencia', `${label} p50`, a.p50, b.p50, 'ms');
    row('latencia', `${label} p99`, a.p99, b.p99, 'ms');
  }
  for (const [label, p] of [['GET /api/info', '/api/info'], ['GET /api/session/active', '/api/session/active']]) {
    row('rendimiento', `${label} (16 en paralelo)`, await throughput(T[0], p), await throughput(T[1], p), 'req/s', false);
  }

  // ── crear y borrar sesiones ──
  const cd = [];
  for (const t of T) {
    const ids = []; const a = performance.now();
    for (let i = 0; i < 40; i++) ids.push((await call(t, 'POST', '/api/session', { location: { directory: t.name === 'Motor' ? work : '/workspace' }, model: MODEL })).json.data.id);
    const mid = performance.now();
    for (const id of ids) await call(t, 'DELETE', `/api/session/${id}`);
    cd.push([40 / ((mid - a) / 1000), 40 / ((performance.now() - mid) / 1000)]);
  }
  row('sesiones', 'crear sesiones', cd[0][0], cd[1][0], 'ops/s', false);
  row('sesiones', 'borrar sesiones', cd[0][1], cd[1][1], 'ops/s', false);

  // ── SSE: conexión y difusión a 50 clientes ──
  const fan = [];
  for (const t of T) {
    const K = 50; const got = []; const conn = [];
    const abs = [];
    const t1 = performance.now();
    await Promise.all(Array.from({ length: K }, async (_, i) => {
      const ab = new AbortController(); abs.push(ab);
      const r = await fetch(t.base + '/api/event', { headers: { Authorization: t.auth }, signal: ab.signal });
      const rd = r.body.getReader(); const dec = new TextDecoder(); let b = ''; let first = true;
      conn[i] = performance.now() - t1;
      (async () => { try { for (;;) { const { done, value } = await rd.read(); if (done) break; b += dec.decode(value, { stream: true }); if (b.includes('session.created')) { got[i] ??= performance.now(); } if (first) first = false; } } catch { /* cerrado */ } })();
    }));
    await new Promise((r) => setTimeout(r, 300));
    const tc = performance.now();
    const s = await call(t, 'POST', '/api/session', { location: { directory: t.name === 'Motor' ? work : '/workspace' }, model: MODEL });
    t.created.push(s.json.data.id);
    for (let i = 0; i < 100 && got.filter(Boolean).length < K; i++) await new Promise((r) => setTimeout(r, 10));
    fan.push({ conn: Math.max(...conn), recv: got.filter(Boolean).length, lat: got.length ? Math.max(...got.filter(Boolean)) - tc : null });
    abs.forEach((a) => a.abort());
    await new Promise((r) => setTimeout(r, 200));
  }
  row('SSE', '50 clientes conectados: tiempo hasta el último', fan[0].conn, fan[1].conn, 'ms');
  row('SSE', 'difusión de un evento a 50 clientes (el último)', fan[0].lat, fan[1].lat, 'ms');

  // ── conversación larga: importar 2000 mensajes, paginar y exportar ──
  const big = (t) => {
    const id = newSessionId();
    const now = Date.now();
    const msgs = [];
    for (let i = 0; i < 1000; i++) {
      const tm = now - (1000 - i) * 1000;
      msgs.push({ id: newMessageId(), time: { created: tm }, text: 'Pregunta número ' + i + ' ' + 'lorem ipsum '.repeat(8), type: 'user' });
      msgs.push({ id: newMessageId(), time: { created: tm + 100, firstToken: tm + 300, streamed: tm + 800, completed: tm + 810 }, type: 'assistant', agent: 'build', model: { ...MODEL, variant: 'default' }, content: [{ type: 'text', text: 'Respuesta número ' + i + ' ' + 'dolor sit amet '.repeat(20) }], finish: 'stop', rawFinish: 'stop', cost: 0, tokens: { input: 100, output: 50, reasoning: 0, cache: { read: 0, write: 0 } } });
    }
    return { id, body: { info: { id, projectID: 'x'.repeat(40), model: { ...MODEL, variant: 'default' }, cost: 0, tokens: { input: 0, output: 0, reasoning: 0, cache: { read: 0, write: 0 } }, time: { created: now - 2e6, updated: now }, title: 'Conversación larga de prueba', location: { directory: t.name === 'Motor' ? work : '/workspace' } }, messages: msgs } };
  };
  const lg = [];
  for (const t of T) {
    const { id, body } = big(t);
    const a = performance.now();
    const r = await call(t, 'POST', '/api/experimental/session/import', body);
    const impMs = performance.now() - a;
    if (r.status !== 200) { lg.push(null); console.log(`   (${t.name}: importar devolvió ${r.status}; sin comparar la conversación larga)`); continue; }
    t.created.push(id);
    const lats = [];
    for (let i = 0; i < 40; i++) { const x = performance.now(); await call(t, 'GET', `/api/session/${id}/message?order=desc&limit=100`); lats.push(performance.now() - x); }
    const x = performance.now(); let cur = null; let pages = 0; let total = 0;
    for (;;) { const p = await call(t, 'GET', `/api/session/${id}/message?limit=100${cur ? '&cursor=' + cur : '&order=asc'}`); pages++; total += p.json.data.length; cur = p.json.cursor?.next; if (!p.json.data.length || p.json.data.length < 100) break; }
    const trav = performance.now() - x;
    const e = performance.now(); await call(t, 'GET', `/api/experimental/session/${id}/export`); const expMs = performance.now() - e;
    lg.push({ impMs, p50: stats(lats).p50, trav, pages, total, expMs });
  }
  if (lg[0] && lg[1]) {
    row('conv. larga', 'importar 2000 mensajes', lg[0].impMs, lg[1].impMs, 'ms');
    row('conv. larga', 'página de 100 mensajes (p50)', lg[0].p50, lg[1].p50, 'ms');
    row('conv. larga', `recorrer todo con cursores (${lg[1].total} msgs)`, lg[0].trav, lg[1].trav, 'ms');
    row('conv. larga', 'exportar', lg[0].expMs, lg[1].expMs, 'ms');
  }

  const memLoadOC = dockerMem(); const memLoadMo = rssMB(child.pid);
  row('memoria', 'RAM tras la carga (SSE, 2000 msgs, sesiones)', memLoadOC, memLoadMo, 'MB');

  // ── con modelo real: misma pregunta, mismo modelo, misma pasarela ──
  if (!SKIP_LLM && process.env.NVIDIA_API_KEY) {
    const runs = Number(process.env.BENCH_LLM_RUNS) || 5;
    const res = { OpenCode: { first: [], total: [], inTok: [] }, Motor: { first: [], total: [], inTok: [] } };
    for (const t of T) {
      // clave en el Motor (OpenCode ya tiene la suya guardada)
      if (t.name === 'Motor') await call(t, 'POST', '/api/integration/nvidia/connect/key', { key: process.env.NVIDIA_API_KEY, label: 'bench' });
      for (let i = 0; i < runs; i++) {
        const s = (await call(t, 'POST', '/api/session', { location: { directory: t.name === 'Motor' ? work : '/workspace' }, model: MODEL })).json.data.id;
        t.created.push(s);
        const ab = new AbortController();
        let tFirst = null; let tEnd = null;
        const r = await fetch(t.base + '/api/event', { headers: { Authorization: t.auth }, signal: ab.signal });
        const rd = r.body.getReader(); const dec = new TextDecoder();
        const done = (async () => { let b = ''; try { for (;;) { const { done: d, value } = await rd.read(); if (d) break; b += dec.decode(value, { stream: true }); let k; while ((k = b.indexOf('\n\n')) >= 0) { const blk = b.slice(0, k); b = b.slice(k + 2); if (!blk.startsWith('data:')) continue; let e; try { e = JSON.parse(blk.slice(5)); } catch { continue; } if (e.data?.sessionID !== s) continue; if ((e.type === 'session.text.delta' || e.type === 'session.reasoning.delta') && tFirst == null) tFirst = performance.now(); if (e.type === 'session.execution.succeeded' || e.type === 'session.execution.failed') { tEnd = performance.now(); return; } } } } catch { /* cerrado */ } })();
        await new Promise((r2) => setTimeout(r2, 200));
        const a = performance.now();
        await call(t, 'POST', `/api/session/${s}/prompt`, { text: 'Responde solo con la palabra: hola' });
        await Promise.race([done, new Promise((r2) => setTimeout(r2, 120000))]);
        ab.abort();
        const msgs = (await call(t, 'GET', `/api/session/${s}/message?order=asc`)).json.data;
        const asst = msgs.find((m) => m.type === 'assistant');
        if (tFirst && tEnd && asst) { res[t.name].first.push(tFirst - a); res[t.name].total.push(tEnd - a); res[t.name].inTok.push(asst.tokens.input + asst.tokens.cache.read); }
      }
    }
    const med = (x) => (x.length ? pct(x, 50) : null);
    row('modelo real', 'primer token (mediana) — mismo modelo y pasarela', med(res.OpenCode.first), med(res.Motor.first), 'ms');
    row('modelo real', 'respuesta completa (mediana)', med(res.OpenCode.total), med(res.Motor.total), 'ms');
    row('modelo real', 'tokens de entrada por pregunta simple', med(res.OpenCode.inTok), med(res.Motor.inTok), 'tokens');
  } else console.log('(parte con modelo real omitida: falta NVIDIA_API_KEY o SKIP_LLM=1)');
} finally {
  for (const t of T) for (const id of t.created) { try { await call(t, 'DELETE', `/api/session/${id}`); } catch { /* ya */ } }
  child.kill();
  await new Promise((r) => setTimeout(r, 300));
  fs.rmSync(tmp, { recursive: true, force: true });
}

const md = [`# Rendimiento: Motor de Wichi vs OpenCode 2.3.0 (${new Date().toISOString().slice(0, 16).replace('T', ' ')} UTC)`, '', `PC de Diego (${os.cpus()[0].model.trim()}, ${os.cpus().length} hilos, Node ${process.version}); OpenCode en Docker local; el Motor como proceso de Node. n=${N} por latencia. «×» = veces mejor.`, '', '| Sección | Métrica | OpenCode | Motor | Unidad | Mejor |', '|---|---|---:|---:|---|---|'];
for (const r of rows) md.push(`| ${r.seccion} | ${r.metrica} | ${r.oc == null ? '—' : f(r.oc)} | ${r.mo == null ? '—' : f(r.mo)} | ${r.unidad} | ${r.ganador} |`);
fs.mkdirSync(path.join(HERE, 'resultados'), { recursive: true });
fs.writeFileSync(path.join(HERE, 'resultados', 'perf-ultimo.md'), md.join('\n') + '\n');
fs.writeFileSync(path.join(HERE, 'resultados', 'perf-ultimo.json'), JSON.stringify(rows, null, 1));
console.log('\nGuardado en bench/resultados/perf-ultimo.md');
