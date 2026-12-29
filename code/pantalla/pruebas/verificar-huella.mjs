// Comprueba contra las pestañas REALES de la VM los valores que dio el modelo en la auditoría de huella digital.
import fs from 'node:fs';
const token = fs.readFileSync(process.env.APPDATA + '\\Wichi\\pantalla.token', 'utf8').trim();
let sid = null;
async function rpc(method, params, notif = false) {
  const body = { jsonrpc: '2.0', method, params, ...(notif ? {} : { id: Math.floor(Math.random() * 1e9) }) };
  const r = await fetch('http://127.0.0.1:8931/mcp', { method: 'POST', headers: { 'Content-Type': 'application/json', Accept: 'application/json', Authorization: 'Bearer ' + token, ...(sid ? { 'Mcp-Session-Id': sid } : {}) }, body: JSON.stringify(body) });
  sid = r.headers.get('mcp-session-id') || sid;
  const t = await r.text();
  return t ? JSON.parse(t) : null;
}
const llamar = async (name, args = {}) => (await rpc('tools/call', { name, arguments: args })).result.content.filter((c) => c.type === 'text').map((c) => c.text).join('\n');
await rpc('initialize', { protocolVersion: '2025-03-26', capabilities: {}, clientInfo: { name: 'verif', version: '0' } });
await rpc('notifications/initialized', {}, true);

const buscar = (txt, re, ancho = 160) => { const m = re.exec(txt); return m ? txt.slice(Math.max(0, m.index - 60), m.index + ancho).replace(/\s+/g, ' ') : '(no aparece)'; };
const salida = {};
for (const n of [1, 2, 3]) {
  const nav = await llamar('pestana', { accion: 'ir', n });
  await new Promise((r) => setTimeout(r, 1500));
  const t = await llamar('leer_pagina', { maximo: 30000 });
  salida[n] = { cab: nav.split('\n').pop(), t };
  console.log(`\n=== Pestaña ${n}: ${t.split('\n')[0]} (${t.length} caracteres)`);
  if (n === 1) {
    console.log('UA:', buscar(t, /Mozilla\/5\.0/));
    console.log('Zona horaria:', buscar(t, /time ?zone|timezone/i));
    console.log('Idioma:', buscar(t, /language/i));
    console.log('Resolución:', buscar(t, /screen (size|resolution)|1280/i));
  }
  if (n === 2) {
    console.log('Hash canvas 0E52…:', /0E52154B00E1EB94A13F1CD20C5886B5/i.test(t) ? 'COINCIDE con lo que dijo el modelo' : 'NO aparece');
    console.log('Hashes hex de 32 en la página:', [...new Set(t.match(/\b[0-9A-F]{32}\b/gi) || [])].join(', ') || '(ninguno)');
    console.log('Unicidad:', buscar(t, /uniqueness|unique/i));
  }
  if (n === 3) {
    console.log('GPU:', buscar(t, /llvmpipe|graphics card|renderer/i));
    console.log('Núcleos:', buscar(t, /cpu cores|logical|hardwareConcurrency|cores/i));
    console.log('RAM:', buscar(t, /memory|ram/i));
  }
}
fs.writeFileSync(new URL('./verificar-huella.json', import.meta.url), JSON.stringify(salida, null, 2));
