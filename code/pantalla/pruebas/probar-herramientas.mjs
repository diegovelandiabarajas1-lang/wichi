// Prueba directa (sin modelo) de las herramientas nuevas de la VM: coordenadas ajustadas, cuadrícula, esperar_pagina, leer_pagina y pestañas.
// Uso: node probar-herramientas.mjs   — necesita la VM encendida (pantalla.ps1 iniciar) y que el sitio de pruebas responda (se levanta aquí en :7701).
import fs from 'node:fs';
import { crearServidorPruebas } from './servidor-pruebas.mjs';

const token = fs.readFileSync(process.env.APPDATA + '\\Wichi\\pantalla.token', 'utf8').trim();
let sid = null;
async function rpc(method, params, notif = false) {
  const body = { jsonrpc: '2.0', method, params, ...(notif ? {} : { id: Math.floor(Math.random() * 1e9) }) };
  const r = await fetch('http://127.0.0.1:8931/mcp', { method: 'POST', headers: { 'Content-Type': 'application/json', Accept: 'application/json', Authorization: 'Bearer ' + token, ...(sid ? { 'Mcp-Session-Id': sid } : {}) }, body: JSON.stringify(body) });
  sid = r.headers.get('mcp-session-id') || sid;
  const t = await r.text();
  return t ? JSON.parse(t) : null;
}
const llamar = async (name, args = {}) => { const r = (await rpc('tools/call', { name, arguments: args })).result; return { texto: r.content.filter((c) => c.type === 'text').map((c) => c.text).join('\n'), imagen: r.content.find((c) => c.type === 'image'), error: !!r.isError }; };
let ok = 0, mal = 0;
const check = (nombre, cond, detalle = '') => { if (cond) { ok++; console.log('✅', nombre); } else { mal++; console.log('❌', nombre, detalle); } };

const web = crearServidorPruebas(7701);
await web.escuchar();
await rpc('initialize', { protocolVersion: '2025-03-26', capabilities: {}, clientInfo: { name: 'prueba', version: '0' } });
await rpc('notifications/initialized', {}, true);

const lista = (await rpc('tools/list')).result.tools.map((t) => t.name);
check('herramientas nuevas listadas', ['esperar_pagina', 'leer_pagina', 'pestana'].every((n) => lista.includes(n)), lista.join(','));

let r = await llamar('abrir_aplicacion', { nombre: 'firefox', url: 'http://host.docker.internal:7701/detalles' });
check('abrir firefox espera a la página y da el título', /Pestaña: /.test(r.texto), r.texto);

r = await llamar('leer_pagina');
check('leer_pagina devuelve el texto de la página', /K-4821/.test(r.texto) && !r.imagen, r.texto.slice(0, 200));

r = await llamar('clic', { x: 5000, y: 937 });
check('clic fuera de pantalla se ajusta (no falla) y avisa', !r.error && /Ajusté «x» de 5000 a 1279/.test(r.texto) && /Ajusté «y» de 937 a 799/.test(r.texto), r.texto);

r = await llamar('clic', { x: 868, y: 799 });
check('clic en la última fila (y=799) funciona (antes fallaba con xdotool --sync)', !r.error, r.texto);
r = await llamar('clic', { x: 600, y: 900 });
check('y=900 se ajusta a 799 y funciona', !r.error && /Ajusté «y» de 900 a 799/.test(r.texto), r.texto);

r = await llamar('captura', { cuadricula: true });
check('captura con cuadrícula devuelve imagen', !!r.imagen && r.imagen.data.length > 5000);
fs.writeFileSync(new URL('./cuadricula.jpg', import.meta.url), Buffer.from(r.imagen.data, 'base64'));

r = await llamar('esperar_pagina', { max_segundos: 6 });
check('esperar_pagina responde', !r.error && /estabiliz|sigue cambiando/.test(r.texto), r.texto);

r = await llamar('pestana', { accion: 'nueva', url: 'http://host.docker.internal:7701/pequeno' });
check('pestaña nueva con url', !r.error && /Pestaña activa/.test(r.texto), r.texto);
r = await llamar('leer_pagina');
check('segunda pestaña: lee su propio texto', /ZX-9034/.test(r.texto), r.texto.slice(0, 200));
r = await llamar('pestana', { accion: 'anterior' });
r = await llamar('leer_pagina');
check('volver a la primera pestaña', /K-4821/.test(r.texto), r.texto.slice(0, 200));
r = await llamar('pestana', { accion: 'cerrar' }); r = await llamar('pestana', { accion: 'cerrar' });
r = await llamar('captura');
check('cerrar la última pestaña NO cierra la ventana de Firefox', !r.error && !!r.imagen);
const w = (await llamar('abrir_aplicacion', { nombre: 'firefox', url: 'about:blank' })).texto;
check('se puede seguir usando Firefox', /Abrí firefox/.test(w), w);

await web.cerrar();
console.log(`\n${ok} bien, ${mal} mal`);
process.exit(mal ? 1 : 0);
