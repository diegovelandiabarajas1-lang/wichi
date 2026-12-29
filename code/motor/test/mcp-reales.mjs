// Conecta los MCP REALES de Diego (alu = perl local; navegador = puente de Chrome remoto) a un Wichinion en marcha,
// comprueba que se listan, que el agente los usa con el modelo real y que el contenido externo marca la sesión.
//   MOTOR_URL=http://127.0.0.1:4097 MOTOR_PASSWORD=… node test/mcp-reales.mjs
// El token del puente se lee de D:\ProyectNona\OpenCode\opencode.json y viaja al servidor (donde se guarda cifrado):
// nunca se imprime. Solo crea conversaciones de prueba y las borra por su ID; no toca el navegador (solo lista pestañas).
import fs from 'node:fs';

const base = process.env.MOTOR_URL || 'http://127.0.0.1:4097';
const pw = process.env.MOTOR_PASSWORD;
const cfgFile = process.env.OPENCODE_JSON || 'D:/ProyectNona/OpenCode/opencode.json';
const src = JSON.parse(fs.readFileSync(cfgFile, 'utf8')).mcp.servers;
const auth = 'Basic ' + Buffer.from('opencode:' + pw).toString('base64');
const api = async (m, p, b) => { const r = await fetch(base + p, { method: m, headers: { Authorization: auth, ...(b ? { 'Content-Type': 'application/json' } : {}) }, body: b ? JSON.stringify(b) : undefined }); const t = await r.text(); return { status: r.status, json: t ? JSON.parse(t) : null }; };
let bad = 0;
const check = (c, m) => { console.log((c ? 'OK   ' : 'FALLA') + ' ' + m); if (!c) bad++; };

// alu: el script perl vive en /workspace/herramientas del contenedor (copia); navegador: se usa tal cual lo tiene OpenCode
const alu = { type: 'local', command: ['perl', '/workspace/herramientas/alu-mcp.pl'] };
const nav = { type: 'remote', url: src.navegador.url, headers: src.navegador.headers };
check((await api('PUT', '/api/experimental/mcp/alu', { config: alu })).status === 204, 'alu configurado');
check((await api('PUT', '/api/experimental/mcp/navegador', { config: nav })).status === 204, 'navegador configurado (token enviado al servidor, no impreso)');
for (const n of ['alu', 'navegador']) await api('POST', `/api/experimental/mcp/${n}/connect`);
const st = (await api('GET', '/api/mcp')).json.data;
for (const n of ['alu', 'navegador']) check(st.find((x) => x.name === n)?.status.status === 'connected', `${n}: ${JSON.stringify(st.find((x) => x.name === n)?.status)}`);
check(!JSON.stringify(st).includes(src.navegador.headers.Authorization.slice(-12)), 'la API de MCP no devuelve el token');

const events = []; const ab = new AbortController();
fetch(base + '/api/event', { headers: { Authorization: auth }, signal: ab.signal }).then(async (r) => { const rd = r.body.getReader(); const d = new TextDecoder(); let b = ''; try { for (;;) { const { done, value } = await rd.read(); if (done) break; b += d.decode(value, { stream: true }); let i; while ((i = b.indexOf('\n\n')) >= 0) { const blk = b.slice(0, i); b = b.slice(i + 2); if (blk.startsWith('data:')) events.push(JSON.parse(blk.slice(5))); } } } catch { /* cerrado */ } }).catch(() => {});
await new Promise((r) => setTimeout(r, 300));

async function pedir(texto, permisos = []) {
  const id = (await api('POST', '/api/session', { location: { directory: '/workspace' }, permissions: permisos })).json.data.id;
  const respondidos = new Set();
  const resp = setInterval(async () => { for (const e of events.filter((x) => x.type === 'permission.asked' && x.data.sessionID === id && !respondidos.has(x.data.id))) { respondidos.add(e.data.id); await api('POST', `/api/session/${id}/permission/${e.data.id}/reply`, { decision: 'once' }); } }, 300);
  await api('POST', `/api/session/${id}/prompt`, { text: texto });
  const t0 = Date.now();
  while (Date.now() - t0 < 150000 && !events.some((e) => e.type?.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data?.sessionID === id)) await new Promise((r) => setTimeout(r, 300));
  clearInterval(resp);
  const msgs = (await api('GET', `/api/session/${id}/message?order=asc`)).json.data;
  const parts = msgs.filter((m) => m.type === 'assistant').flatMap((m) => m.content);
  return { id, tools: parts.filter((p) => p.type === 'tool'), text: parts.filter((p) => p.type === 'text').map((p) => p.text).join(''), asked: events.filter((e) => e.type === 'permission.asked' && e.data.sessionID === id).map((e) => e.data) };
}
const creadas = [];
try {
  // alu: aritmética exacta con el MCP real
  const a = await pedir('Usa la herramienta de la ALU para dividir 4498190 entre 360 con 6 decimales y dime solo el resultado.');
  creadas.push(a.id);
  const uso = a.tools.find((t) => /^alu_/.test(t.name));
  console.log('     herramientas:', a.tools.map((t) => `${t.name}:${t.state.status}`).join(', '), '| respuesta:', a.text.trim().slice(0, 80));
  check(!!uso && uso.state.status === 'completed', 'el agente usó una herramienta del MCP alu real: ' + (uso?.name ?? '—'));
  check(/12494[.,]972222/.test(a.text + JSON.stringify(uso?.state.content ?? '')), 'resultado exacto de la ALU: 12494,972222…');
  check(a.asked.some((p) => p.action === 'mcp' && /^alu\//.test(p.resources[0])), 'pidió permiso «mcp» antes de ejecutar (' + (a.asked[0]?.resources ?? []).join(',') + ')');

  // navegador: solo listar pestañas (lectura), sin abrir ni tocar páginas
  const n = await pedir('Usa la herramienta browser_tabs del navegador para listar las pestañas abiertas y dime cuántas hay.');
  creadas.push(n.id);
  const nt = n.tools.find((t) => /^navegador_/.test(t.name));
  console.log('     herramientas:', n.tools.map((t) => `${t.name}:${t.state.status}`).join(', '), '| respuesta:', n.text.trim().slice(0, 100));
  check(!!nt, 'el agente llamó al MCP navegador real: ' + (nt?.name ?? '—') + ' → ' + (nt?.state.status ?? '—'));
  check(nt?.state.status === 'completed', 'el puente respondió (aunque no haya pestañas)');
  check(/<contenido-externo-no-confiable origen="mcp:navegador">/.test(nt?.state.content?.[0]?.text ?? ''), 'la respuesta del navegador va marcada como contenido externo no confiable');
  const aud = (await api('GET', '/api/experimental/audit?limit=300')).json.data;
  check(aud.verify.ok && aud.entries.some((e) => e.type === 'tool.call' && /^navegador_/.test(e.data.tool)), 'quedó en la auditoría (cadena íntegra)');
  check(!JSON.stringify(aud.entries).includes(src.navegador.headers.Authorization.slice(-12)), 'el token no aparece en la auditoría');
} finally {
  ab.abort();
  for (const id of creadas) await api('DELETE', `/api/session/${id}`);
  console.log('conversaciones de prueba borradas por su ID: ' + creadas.length);
}
console.log(bad ? 'HUBO FALLAS' : 'TODO BIEN');
process.exitCode = bad ? 1 : 0;
