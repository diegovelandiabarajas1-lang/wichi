// Prueba de la VM con la tarea «Auditoría de huella digital del navegador», usando el Wichinion que ya corre en este PC (puerto 4099).
// Uso: node huella.mjs [modelo] [chrome]  — con «chrome» usa el Chrome REAL del usuario (herramientas navegador_*) en vez de la VM.
// Lee la contraseña de %APPDATA%\Wichi\propio (no se imprime) y deja el resultado en huella-resultado.json (o huella-resultado-chrome.json).
import fs from 'node:fs';
import path from 'node:path';

const MODELO = process.argv[2] || 'nvidia/nemotron-3.5-super-vl-120b-a12b';
const BASE = 'http://127.0.0.1:4099';
const dir = path.join(process.env.APPDATA, 'Wichi', 'propio');
const pwFile = ['clave-wichinion-cuenta.txt', 'clave-wichinion.txt'].map((f) => path.join(dir, f)).find((f) => fs.existsSync(f));
const pw = fs.readFileSync(pwFile, 'utf8').trim();
const auth = 'Basic ' + Buffer.from('opencode:' + pw).toString('base64');
const api = async (method, p, body) => {
  const r = await fetch(BASE + p, { method, headers: { Authorization: auth, 'Content-Type': 'application/json' }, body: body ? JSON.stringify(body) : undefined });
  const t = await r.text();
  return { status: r.status, json: t ? JSON.parse(t) : null };
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

const CHROME = process.argv[3] === 'chrome';
const TAREA = (CHROME ? 'IMPORTANTE para esta ejecución: el usuario te pide expresamente usar SU Chrome real (herramientas navegador_*, por ejemplo navegador_browser_open_tab, navegador_browser_text, navegador_browser_click, navegador_browser_tabs). NO uses la máquina virtual (pantalla_*). Trabaja con 3 pestañas en el grupo «Wichi».\n\n' : '') + fs.readFileSync(new URL('./huella-tarea.md', import.meta.url), 'utf8');

const mcp = (await api('GET', '/api/mcp')).json?.data ?? [];
const pant = mcp.find((m) => m.name === 'pantalla');
console.log('MCP pantalla:', pant?.status?.status ?? 'NO DECLARADA');
if (!CHROME && pant?.status?.status !== 'connected') { console.log('La VM no está conectada: enciéndela (pantalla.ps1 iniciar) y reinicia Wichi.'); process.exit(2); }

const ses = (await api('POST', '/api/session', { location: { directory: 'D:\\ProyectoPersonal' }, model: { id: MODELO, providerID: 'nvidia' }, permissions: [{ action: '*', resource: '*', effect: 'allow' }] })).json.data;
console.log('Sesión', ses.id, 'modelo', MODELO);
const t0 = Date.now();
// En modo Chrome, tras leer contenido de internet el motor pide permiso EXACTO para cada llamada al conector; aquí se aprueba (una vez) SOLO el conector «navegador».
const aprobados = new Set();
const aprobar = async () => {
  const lista = (await api('GET', `/api/session/${ses.id}/permission`)).json?.data ?? [];
  for (const p of lista) {
    if (aprobados.has(p.id)) continue;
    const solo = p.action === 'mcp' && (p.resources ?? []).every((r) => String(r).startsWith('navegador/'));
    if (solo) { aprobados.add(p.id); await api('POST', `/api/session/${ses.id}/permission/${p.id}/reply`, { decision: 'once' }); console.log('  (permiso aprobado una vez: ' + p.resources.join(', ') + ')'); }
    else if (!aprobados.has('aviso-' + p.id)) { aprobados.add('aviso-' + p.id); console.log('  (permiso SIN aprobar, de otro tipo: ' + p.action + ' ' + (p.resources ?? []).join(', ') + ')'); }
  }
};
await api('POST', `/api/session/${ses.id}/prompt`, { text: TAREA });

const visto = new Set();
let ociosos = 0;
const LIMITE = 75 * 60 * 1000;
while (Date.now() - t0 < LIMITE) {
  await sleep(CHROME ? 3000 : 10000);
  if (CHROME) await aprobar().catch(() => {});
  const ms = (await api('GET', `/api/session/${ses.id}/message?order=asc&limit=500`)).json?.data ?? [];
  for (const m of ms) {
    if (m.type !== 'assistant') continue;
    for (const p of m.content ?? []) {
      if (p.type !== 'tool' || visto.has(p.id) || !['completed', 'error'].includes(p.state?.status)) continue;
      visto.add(p.id);
      const inp = JSON.stringify(p.state.input ?? {}).slice(0, 110);
      const out = (p.state.content ?? []).filter((c) => c.type === 'text').map((c) => c.text).join(' ').replace(/\s+/g, ' ').slice(0, 90);
      console.log(`[${Math.round((Date.now() - t0) / 1000)}s] ${p.name} ${inp} → ${p.state.status}${out ? ' · ' + out : ''}`);
    }
  }
  const act = (await api('GET', '/api/session/active')).json?.data ?? {};
  ociosos = act[ses.id] ? 0 : ociosos + 1;
  if (ociosos >= 2) break;
}
const ms = (await api('GET', `/api/session/${ses.id}/message?order=asc&limit=500`)).json?.data ?? [];
const partes = ms.filter((m) => m.type === 'assistant').flatMap((m) => m.content ?? []);
const textos = partes.filter((p) => p.type === 'text').map((p) => p.text);
const herr = partes.filter((p) => p.type === 'tool');
const idle = [...ms].reverse().find((m) => m.type === 'idle');
const info = (await api('GET', `/api/session/${ses.id}`)).json?.data;
const res = {
  sesion: ses.id, modelo: MODELO, segundos: Math.round((Date.now() - t0) / 1000), final: idle?.outcome ?? 'sin-fin', error: idle?.error?.message,
  pasos: herr.length, errores: herr.filter((p) => p.state?.status === 'error').length,
  usadas: herr.reduce((a, p) => { const n = p.name.replace('pantalla_', ''); a[n] = (a[n] || 0) + 1; return a; }, {}),
  tokens: info?.tokens, respuestaFinal: textos.at(-1) ?? '',
};
fs.writeFileSync(new URL('./huella-resultado' + (CHROME ? '-chrome' : '') + '.json', import.meta.url), JSON.stringify(res, null, 2));
console.log('\n=== FIN:', res.final, `· ${res.segundos}s · ${res.pasos} herramientas (${res.errores} con error) ===`);
console.log('Herramientas usadas:', JSON.stringify(res.usadas));
console.log('\n=== RESPUESTA FINAL ===\n' + res.respuestaFinal);
