// Batería de compatibilidad: las MISMAS peticiones contra OpenCode real y contra el Motor, comparando FORMAS
// (claves y tipos) de las respuestas y de los eventos SSE.
//   node bench/compat.mjs                 → OpenCode en :4096 (contraseña de su archivo, sin imprimirla) vs un Motor propio
//   OPENCODE_URL=… OPENCODE_PASSWORD_FILE=… MOTOR_URL=… MOTOR_PASSWORD=… node bench/compat.mjs
// Solo lecturas y sesiones de prueba que se borran por su ID exacto. Nunca imprime contraseñas ni claves.
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { createMotor } from '../src/server.js';

const OC_URL = process.env.OPENCODE_URL || 'http://localhost:4096';
const OC_PW = process.env.OPENCODE_PASSWORD || fs.readFileSync(process.env.OPENCODE_PASSWORD_FILE || 'D:/ProyectNona/OpenCode/docker/opencode-password.txt', 'utf8').trim();
const OC_DIR = process.env.OPENCODE_DIR || '/workspace';
const MODEL = { id: 'nvidia/nemotron-3.5-lightning-30b-a3b', providerID: 'nvidia' };
const SKIP_LLM = process.env.SKIP_LLM === '1';

// ── objetivos ──
let motor, tmp, M_URL = process.env.MOTOR_URL, M_PW = process.env.MOTOR_PASSWORD, M_DIR;
if (!M_URL) {
  tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'motor-compat-'));
  const work = path.join(tmp, 'trabajo');
  fs.mkdirSync(path.join(work, '.opencode', 'commands'), { recursive: true });
  fs.mkdirSync(path.join(work, '.opencode', 'skills', 'demo'), { recursive: true });
  fs.writeFileSync(path.join(work, 'AGENTS.md'), '# Proyecto de prueba\nLínea dos.\n');
  fs.writeFileSync(path.join(work, '.opencode', 'commands', 'demo.md'), '---\ndescription: "Demo"\n---\nHaz una demo: $ARGUMENTS\n');
  fs.writeFileSync(path.join(work, '.opencode', 'skills', 'demo', 'SKILL.md'), '---\nname: demo\ndescription: "Skill de demostración"\n---\n# Demo\nTexto.\n');
  M_PW = 'compat-' + Math.random().toString(36).slice(2);
  motor = createMotor({ port: 0, host: '127.0.0.1', user: 'opencode', password: M_PW, dataDir: path.join(tmp, 'data'), workdir: work, nimBase: process.env.MOTOR_NIM_BASE || 'http://127.0.0.1:8780/v1', defaultModel: MODEL, projectID: 'c'.repeat(40), env: { ...process.env, MOTOR_PERMISSIONS: 'allow-all' } });
  M_URL = 'http://127.0.0.1:' + (await motor.listen());
  M_DIR = work;
}
M_DIR ||= process.env.MOTOR_DIR || '/workspace';

class Target {
  constructor(name, base, pw, dir) { this.name = name; this.base = base; this.dir = dir; this.auth = 'Basic ' + Buffer.from('opencode:' + pw).toString('base64'); this.sessions = []; this.events = []; }
  async call(method, p, body, raw) {
    const r = await fetch(this.base + p, { method, headers: { Authorization: this.auth, ...(body !== undefined ? { 'Content-Type': 'application/json' } : {}) }, body: body !== undefined ? JSON.stringify(body) : raw, signal: AbortSignal.timeout(60000) });
    const t = await r.text();
    let j; try { j = t ? JSON.parse(t) : undefined; } catch { j = undefined; }
    return { status: r.status, json: j, text: t, ctype: r.headers.get('content-type') };
  }
  listen() {
    this.ab = new AbortController();
    return fetch(this.base + '/api/event', { headers: { Authorization: this.auth }, signal: this.ab.signal }).then(async (r) => {
      (async () => {
        const rd = r.body.getReader(); const dec = new TextDecoder(); let b = '';
        try { for (;;) { const { done, value } = await rd.read(); if (done) break; b += dec.decode(value, { stream: true }); let i; while ((i = b.indexOf('\n\n')) >= 0) { const blk = b.slice(0, i); b = b.slice(i + 2); if (blk.startsWith('data:')) { try { this.events.push(JSON.parse(blk.slice(5))); } catch { /* */ } } } } } catch { /* abortado */ }
      })();
    });
  }
  async waitIdle(id, ms = 150000) {
    const t0 = Date.now();
    while (Date.now() - t0 < ms) {
      if (this.events.some((e) => e.type?.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data?.sessionID === id)) return true;
      await new Promise((r) => setTimeout(r, 100));
    }
    return false;
  }
}
const oc = new Target('OpenCode', OC_URL, OC_PW, OC_DIR);
const mo = new Target('Motor', M_URL, M_PW, M_DIR);

// ── formas ──
const typeOf = (v) => (v === null ? 'null' : Array.isArray(v) ? 'array' : typeof v);
const normKey = (k) => (/^(ses|msg|per|evt|cred|call)[_-]/.test(k) ? '{id}' : k);
function shape(v, p = '$', out = new Map()) {
  const t = typeOf(v);
  const cur = out.get(p) ?? new Set();
  cur.add(t);
  out.set(p, cur);
  if (t === 'array') v.slice(0, 8).forEach((x) => shape(x, p + '[]', out));
  else if (t === 'object') for (const [k, x] of Object.entries(v)) shape(x, p + '.' + normKey(k), out);
  return out;
}
const report = [];
const summary = { checks: 0, ok: 0, missing: 0, types: 0, extra: 0, status: 0 };
function compare(name, a, b, { ignoreMissing = [], ignoreExtra = [], note, map } = {}) {
  summary.checks++;
  if (map) { a = { ...a, json: map(a.json) }; b = { ...b, json: map(b.json) }; }
  const lines = [];
  if (a.status !== b.status) { lines.push(`ESTADO: OpenCode ${a.status} vs Motor ${b.status}`); summary.status++; }
  if (a.ctype?.split(';')[0] !== b.ctype?.split(';')[0] && a.status === b.status && a.status !== 204) lines.push(`CONTENT-TYPE: ${a.ctype} vs ${b.ctype}`);
  const sa = a.json === undefined ? new Map() : shape(a.json);
  const sb = b.json === undefined ? new Map() : shape(b.json);
  let miss = 0, typ = 0, ext = 0;
  const vacios = [...sb].filter(([p, t]) => t.has('array') && !sb.has(p + '[]')).map(([p]) => p + '[]'); // listas vacías en el Motor: sin elementos que comparar
  for (const [p, ta] of sa) {
    if (ignoreMissing.some((r) => r.test(p))) continue;
    if (vacios.some((v) => p === v || p.startsWith(v + '.') || p.startsWith(v + '['))) continue;
    const tb = sb.get(p);
    if (!tb) { lines.push(`FALTA en Motor: ${p} (${[...ta].join('|')})`); miss++; continue; }
    const norm = (s) => new Set([...s].filter((x) => x !== 'null'));
    const na = norm(ta), nb = norm(tb);
    if (na.size && nb.size && ![...na].some((x) => nb.has(x))) { lines.push(`TIPO ${p}: OpenCode ${[...ta].join('|')} vs Motor ${[...tb].join('|')}`); typ++; }
  }
  for (const [p, tb] of sb) if (!sa.has(p) && !ignoreExtra.some((r) => r.test(p))) { lines.push(`extra en Motor: ${p} (${[...tb].join('|')})`); ext++; }
  summary.missing += miss; summary.types += typ; summary.extra += ext;
  if (!lines.length || (!miss && !typ && a.status === b.status)) summary.ok++;
  report.push({ name, ok: !miss && !typ && a.status === b.status, lines, note });
}
const both = async (name, method, p, body, opts, pm) => {
  const [a, b] = await Promise.all([oc.call(method, p.replace('{DIR}', encodeURIComponent(oc.dir)), body && (typeof body === 'function' ? body(oc) : body)), mo.call(method, (pm ?? p).replace('{DIR}', encodeURIComponent(mo.dir)), body && (typeof body === 'function' ? body(mo) : body))]);
  compare(name, a, b, opts);
  return [a, b];
};

const LOC = 'location%5Bdirectory%5D={DIR}';
const created = [];
try {
  await oc.listen(); await mo.listen();
  await new Promise((r) => setTimeout(r, 500));

  // ── básicas ──
  await both('GET /api/info', 'GET', '/api/info', undefined, { ignoreExtra: [/engine/] });
  const [a401, b401] = await Promise.all([fetch(OC_URL + '/api/info'), fetch(M_URL + '/api/info')]);
  compare('401 sin credenciales', { status: a401.status, json: await a401.json(), ctype: a401.headers.get('content-type') }, { status: b401.status, json: await b401.json(), ctype: b401.headers.get('content-type') });
  await both('404 ruta desconocida', 'GET', '/api/no-existe');
  await both('GET /api/session/active', 'GET', '/api/session/active');
  await both('404 sesión inexistente', 'GET', '/api/session/ses_noexiste');
  await both('400 cursor+order', 'GET', '/api/session?limit=2&order=desc&cursor=eyJ4IjoxfQ');
  const soloNvidia = (j) => (j && Array.isArray(j.data) ? { ...j, data: j.data.filter((x) => x.providerID === 'nvidia') } : j);
  await both('GET /api/model?types=chat (nvidia)', 'GET', `/api/model?types=chat&${LOC}`, undefined, { map: soloNvidia, ignoreMissing: [/\.headers/] }); // cabeceras de marca de OpenCode: sin interés
  await both('GET /api/provider (nvidia)', 'GET', `/api/provider?${LOC}`, undefined, { map: soloNvidia });
  await both('GET /api/integration/nvidia', 'GET', `/api/integration/nvidia?${LOC}`);
  await both('GET /api/command', 'GET', `/api/command?${LOC}`);
  await both('GET /api/skill', 'GET', `/api/skill?${LOC}`);
  await both('GET /api/mcp', 'GET', `/api/mcp?${LOC}`);
  await both('GET /api/permission/request', 'GET', `/api/permission/request?${LOC}`);
  await both('GET /api/permission/saved', 'GET', '/api/permission/saved');
  await both('GET /api/fs/list', 'GET', `/api/fs/list?path=.&${LOC}`, undefined, { ignoreExtra: [/./] });

  // ── sesión de prueba (se borra por su ID) ──
  const [ca, cb] = await Promise.all([oc.call('POST', '/api/session', { location: { directory: oc.dir }, model: MODEL }), mo.call('POST', '/api/session', { location: { directory: mo.dir }, model: MODEL })]);
  compare('POST /api/session', ca, cb);
  const sa = ca.json.data.id, sb = cb.json.data.id;
  oc.sessions.push(sa); mo.sessions.push(sb);
  created.push([oc, sa], [mo, sb]);
  compare('GET /api/session/{id}', await oc.call('GET', `/api/session/${sa}`), await mo.call('GET', `/api/session/${sb}`));
  compare('POST …/model (204)', await oc.call('POST', `/api/session/${sa}/model`, { model: MODEL }), await mo.call('POST', `/api/session/${sb}/model`, { model: MODEL }));
  compare('POST …/interrupt (sin ejecución)', await oc.call('POST', `/api/session/${sa}/interrupt`), await mo.call('POST', `/api/session/${sb}/interrupt`));
  compare('GET …/permission', await oc.call('GET', `/api/session/${sa}/permission`), await mo.call('GET', `/api/session/${sb}/permission`));

  if (!SKIP_LLM) {
    // ── chat simple ──
    const [pa, pb] = await Promise.all([oc.call('POST', `/api/session/${sa}/prompt`, { text: 'Responde solo con la palabra: hola' }), mo.call('POST', `/api/session/${sb}/prompt`, { text: 'Responde solo con la palabra: hola' })]);
    compare('POST …/prompt', pa, pb);
    const [wa, wb] = await Promise.all([oc.waitIdle(sa), mo.waitIdle(sb)]);
    report.push({ name: 'la ejecución termina (chat)', ok: wa && wb, lines: wa && wb ? [] : [`OpenCode ${wa} / Motor ${wb}`] });
    const [ma, mb] = await Promise.all([oc.call('GET', `/api/session/${sa}/message?order=asc`), mo.call('GET', `/api/session/${sb}/message?order=asc`)]);
    compare('GET …/message (user+assistant+idle)', ma, mb, { ignoreExtra: [/metadata/] });
    compare('GET …/message?order=desc&limit=1', await oc.call('GET', `/api/session/${sa}/message?order=desc&limit=1`), await mo.call('GET', `/api/session/${sb}/message?order=desc&limit=1`));
    compare('GET /api/session/{id} tras responder', await oc.call('GET', `/api/session/${sa}`), await mo.call('GET', `/api/session/${sb}`));
    compare('GET /api/experimental/session/{id}/export', await oc.call('GET', `/api/experimental/session/${sa}/export`), await mo.call('GET', `/api/experimental/session/${sb}/export`), { ignoreExtra: [/metadata/] });

    // ── agente con herramienta (solo lectura) ──
    const [ta, tb] = await Promise.all([oc.call('POST', '/api/session', { location: { directory: oc.dir }, model: MODEL }), mo.call('POST', '/api/session', { location: { directory: mo.dir }, model: MODEL })]);
    const ia = ta.json.data.id, ib = tb.json.data.id;
    created.push([oc, ia], [mo, ib]);
    const q = 'Usa la herramienta read para leer el archivo AGENTS.md y dime cuál es su primera línea.';
    await Promise.all([oc.call('POST', `/api/session/${ia}/prompt`, { text: q }), mo.call('POST', `/api/session/${ib}/prompt`, { text: q })]);
    const [xa, xb] = await Promise.all([oc.waitIdle(ia), mo.waitIdle(ib)]);
    report.push({ name: 'la ejecución termina (agente con read)', ok: xa && xb, lines: xa && xb ? [] : [`OpenCode ${xa} / Motor ${xb}`] });
    const [na, nb] = await Promise.all([oc.call('GET', `/api/session/${ia}/message?order=asc`), mo.call('GET', `/api/session/${ib}/message?order=asc`)]);
    const toolPart = (r) => r.json.data.filter((m) => m.type === 'assistant').flatMap((m) => m.content).find((p) => p.type === 'tool');
    const pa2 = toolPart(na), pb2 = toolPart(nb);
    compare('parte «tool» de un mensaje (read)', { status: 200, json: pa2, ctype: 'x' }, { status: 200, json: pb2, ctype: 'x' }, { ignoreExtra: [/metadata/] });
    compare('mensaje assistant con herramienta', { status: 200, json: na.json.data.find((m) => m.type === 'assistant'), ctype: 'x' }, { status: 200, json: nb.json.data.find((m) => m.type === 'assistant'), ctype: 'x' }, { ignoreExtra: [/metadata/, /native/] });
  }

  await new Promise((r) => setTimeout(r, 1500)); // deja llegar los títulos
  await both('GET /api/session (lista, con sesiones ya usadas)', 'GET', '/api/session?limit=5&order=desc', undefined, { ignoreMissing: [/.permissions/] });

  // ── eventos ──
  await new Promise((r) => setTimeout(r, 800));
  const byType = (t) => {
    const m = new Map();
    for (const e of t.events) {
      if (!e.data || (e.data.sessionID && !t.sessions.includes(e.data.sessionID) && !created.some(([x, id]) => x === t && id === e.data.sessionID))) continue;
      const s = m.get(e.type) ?? new Map();
      shape({ ...e, id: undefined }, '$', s);
      m.set(e.type, s);
    }
    return m;
  };
  const ea = byType(oc), eb = byType(mo);
  const evLines = [];
  let evMissingTypes = 0, evKeyMissing = 0;
  const known = new Set(['server.connected', 'session.created', 'session.renamed', 'session.inbox.enqueued', 'session.inbox.delivered', 'session.execution.started', 'session.execution.succeeded', 'session.step.started', 'session.step.first-token', 'session.step.streamed', 'session.step.ended', 'session.reasoning.started', 'session.reasoning.delta', 'session.reasoning.ended', 'session.text.started', 'session.text.delta', 'session.text.ended', 'session.usage.updated', 'session.tool.input.started', 'session.tool.input.delta', 'session.tool.input.ended', 'session.tool.called', 'session.tool.success', 'session.tool.failed', 'permission.asked', 'permission.replied']);
  for (const [t, sh] of ea) {
    if (!eb.has(t)) { if (known.has(t)) { evLines.push(`evento ausente en Motor: ${t}`); evMissingTypes++; } else evLines.push(`(info) OpenCode emite ${t}; el Motor no`); continue; }
    for (const [p, ty] of sh) { if (/\.durable|\.metadata|\.location\./.test(p) && !eb.get(t).has(p)) continue; if (!eb.get(t).has(p)) { evLines.push(`${t}: falta ${p} (${[...ty].join('|')})`); evKeyMissing++; } }
  }
  for (const t of eb.keys()) if (!ea.has(t)) evLines.push(`(info) el Motor emite ${t}; OpenCode no en estas pruebas`);
  report.push({ name: `eventos SSE (${ea.size} tipos en OpenCode, ${eb.size} en el Motor)`, ok: !evMissingTypes && !evKeyMissing, lines: evLines });
  summary.checks++; if (!evMissingTypes && !evKeyMissing) summary.ok++;
  summary.missing += evKeyMissing + evMissingTypes;
} finally {
  oc.ab?.abort(); mo.ab?.abort();
  for (const [t, id] of created) { try { await t.call('DELETE', `/api/session/${id}`); } catch { /* ya */ } }
  if (motor) { await motor.close(); fs.rmSync(tmp, { recursive: true, force: true }); }
}

// ── salida ──
const md = [`# Compatibilidad Motor vs OpenCode (${new Date().toISOString().slice(0, 16).replace('T', ' ')} UTC)`, '', `Comprobaciones: **${summary.checks}** · iguales: **${summary.ok}** · claves que faltan en el Motor: **${summary.missing}** · tipos distintos: **${summary.types}** · estados distintos: **${summary.status}** · claves extra del Motor (informativo): ${summary.extra}`, ''];
for (const r of report) {
  md.push(`${r.ok ? '✅' : '❌'} **${r.name}**`);
  for (const l of r.lines) md.push(`   - ${l}`);
}
const text = md.join('\n');
console.log(text);
const outDir = path.join(path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1')), 'resultados');
fs.mkdirSync(outDir, { recursive: true });
fs.writeFileSync(path.join(outDir, 'compat-ultimo.md'), text + '\n');
process.exitCode = summary.missing + summary.types + summary.status ? 1 : 0;
