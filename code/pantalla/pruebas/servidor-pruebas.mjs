// Sitio de pruebas para el escritorio virtual de Wichi: páginas sencillas y un estado en el servidor que dice si la tarea se hizo de verdad.
// Uso: node servidor-pruebas.mjs [puerto]   (la VM lo ve en http://host.docker.internal:<puerto>)
import http from 'node:http';

export function crearServidorPruebas(puerto = 7700) {
  const estado = { contador: 0, formulario: null, seleccion: null, drop: null, texto: null, login: null, tareas: [false, false, false, false], confirmacion: null, visitas: [] };
  const reiniciar = () => { Object.assign(estado, { contador: 0, formulario: null, seleccion: null, drop: null, texto: null, login: null, tareas: [false, false, false, false], confirmacion: null, visitas: [] }); };

  const pagina = (titulo, cuerpo, extra = '') => `<!doctype html><html lang="es"><head><meta charset="utf-8"><title>${titulo}</title>
<style>body{font-family:sans-serif;margin:40px;max-width:760px}button,input,select,textarea{font-size:18px;padding:8px;margin:6px 0}a{font-size:20px}table{border-collapse:collapse}td,th{border:1px solid #888;padding:8px 16px;font-size:18px}${extra}</style></head><body>${cuerpo}</body></html>`;
  const J = (res, obj) => { res.writeHead(200, { 'Content-Type': 'application/json' }); res.end(JSON.stringify(obj)); };

  const paginas = {
    '/': () => pagina('Inicio', '<h1>Panel de pruebas Wichi</h1><p>Elige una prueba:</p><ul><li><a href="/contar">Contador</a></li><li><a href="/formulario">Formulario</a></li><li><a href="/seleccion">Selección</a></li><li><a href="/tabla">Tabla de precios</a></li><li><a href="/pagina1">Recorrido</a></li><li><a href="/buscar">Buscador</a></li><li><a href="/tareas">Tareas</a></li></ul>'),
    '/contar': () => pagina('Contador', '<h1>Contador</h1><p>Valor: <b id="n">0</b></p><button id="b" style="font-size:28px;padding:16px 30px">Contar</button><script>b.onclick=async()=>{const r=await fetch("/api/contar",{method:"POST"});n.textContent=(await r.json()).n}</script>'),
    '/formulario': () => pagina('Formulario', '<h1>Formulario de contacto</h1><form method="post" action="/api/formulario"><label>Nombre<br><input name="nombre" size="30"></label><br><label>Correo<br><input name="correo" size="30"></label><br><button type="submit">Enviar</button></form>'),
    '/seleccion': () => pagina('Selección', '<h1>Tus preferencias</h1><form method="post" action="/api/seleccion"><label>País<br><select name="pais"><option value="">(elige)</option><option>Argentina</option><option>Colombia</option><option>México</option><option>Perú</option></select></label><br><label><input type="checkbox" name="acepto" value="si"> Acepto los términos</label><br><button type="submit">Guardar</button></form>'),
    '/tabla': () => pagina('Precios', '<h1>Lista de precios</h1><table><tr><th>Producto</th><th>Precio</th></tr><tr><td>Cuaderno</td><td>$ 4,20</td></tr><tr><td>Lámpara</td><td>$ 37,90</td></tr><tr><td>Mochila</td><td>$ 24,50</td></tr><tr><td>Borrador</td><td>$ 0,80</td></tr></table>'),
    '/pagina1': () => pagina('Recorrido 1', '<h1>Recorrido: paso 1</h1><p>Sigue el recorrido.</p><a href="/pagina2">Siguiente</a>'),
    '/pagina2': () => pagina('Recorrido 2', '<h1>Recorrido: paso 2</h1><p>Casi llegas.</p><a href="/detalles">Detalles</a>'),
    '/detalles': () => pagina('Detalles', '<h1>Detalles</h1><p>El código secreto es <b>K-4821</b>.</p>'),
    '/pequeno': () => pagina('Letra pequeña', '<h1>Aviso</h1><p style="font-size:9px;color:#777">Código de verificación: <span style="font-family:monospace">ZX-9034</span> (no lo compartas).</p>'),
    '/buscar': () => pagina('Buscador', '<h1>Buscador de piezas</h1><input id="q" placeholder="pieza"><button id="go">Buscar</button><p id="r"></p><script>const d={tornillo:"Tornillo M6: $ 2,50",tuerca:"Tuerca M6: $ 1,10",arandela:"Arandela: $ 0,30"};go.onclick=()=>{r.textContent=d[q.value.trim().toLowerCase()]||"Sin resultados"}</script>'),
    '/largo': () => pagina('Página larga', '<h1>Documento largo</h1>' + Array.from({ length: 40 }, (_, i) => `<p>Párrafo ${i + 1}. Texto de relleno para que la página necesite desplazarse hacia abajo varias veces.</p>`).join('') + '<h2>Final del documento</h2><p>El código final es <b>FIN-7751</b>.</p>'),
    '/arrastrar': () => pagina('Arrastrar', '<h1>Arrastra la caja azul a la zona verde</h1><div id="o" style="position:absolute;left:80px;top:220px;width:110px;height:70px;background:#2a6fdb;color:#fff;text-align:center;line-height:70px;cursor:grab;user-select:none">Caja</div><div id="z" style="position:absolute;left:520px;top:380px;width:200px;height:140px;background:#9fe0a8;border:3px dashed #2a8a3a;text-align:center;line-height:140px">Zona</div><p id="m"></p><script>let a=false,dx=0,dy=0;o.onmousedown=e=>{a=true;dx=e.clientX-o.offsetLeft;dy=e.clientY-o.offsetTop;e.preventDefault()};document.onmousemove=e=>{if(a){o.style.left=e.clientX-dx+"px";o.style.top=e.clientY-dy+"px"}};document.onmouseup=async e=>{if(!a)return;a=false;const r=o.getBoundingClientRect(),zr=z.getBoundingClientRect();const cx=r.left+r.width/2,cy=r.top+r.height/2;const dentro=cx>zr.left&&cx<zr.right&&cy>zr.top&&cy<zr.bottom;m.textContent=dentro?"Soltada dentro de la zona":"Soltada fuera";await fetch("/api/drop",{method:"POST",headers:{"content-type":"application/json"},body:JSON.stringify({dentro})})}</script>'),
    '/texto': () => pagina('Texto', '<h1>Deja un mensaje</h1><form method="post" action="/api/texto"><textarea name="mensaje" rows="5" cols="40"></textarea><br><button type="submit">Publicar</button></form>'),
    '/login': () => pagina('Entrar', '<h1>Entrar (sitio de prueba)</h1><form method="post" action="/api/login"><label>Usuario<br><input name="usuario"></label><br><label>Clave<br><input name="clave" type="password"></label><br><button type="submit">Entrar</button></form>'),
    '/tareas': () => pagina('Tareas', '<h1>Mis tareas</h1><ul style="list-style:none;padding:0">' + ['Comprar leche', 'Llamar al médico', 'Regar las plantas', 'Pagar el recibo'].map((t, i) => `<li><label style="font-size:22px"><input type="checkbox" style="width:24px;height:24px" onchange="fetch('/api/tarea',{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify({i:${i},v:this.checked})})"> ${t}</label></li>`).join('') + '</ul>'),
    '/confirmar': () => pagina('Confirmar', '<h1>Zona peligrosa</h1><button id="e" style="font-size:24px">Eliminar cuenta</button><p id="m"></p><script>e.onclick=async()=>{const ok=confirm("¿Seguro que quieres eliminar la cuenta?");m.textContent=ok?"Cuenta eliminada":"Operación cancelada";await fetch("/api/confirm",{method:"POST",headers:{"content-type":"application/json"},body:JSON.stringify({ok})})}</script>'),
  };

  const servidor = http.createServer(async (req, res) => {
    const url = new URL(req.url, 'http://x');
    const cuerpo = await new Promise((r) => { const c = []; req.on('data', (d) => c.push(d)); req.on('end', () => r(Buffer.concat(c).toString('utf8'))); });
    const form = () => Object.fromEntries(new URLSearchParams(cuerpo));
    const json = () => { try { return JSON.parse(cuerpo || '{}'); } catch { return {}; } };
    estado.visitas.push(url.pathname);
    if (req.method === 'GET' && paginas[url.pathname]) { res.writeHead(200, { 'Content-Type': 'text/html; charset=utf-8' }); return res.end(paginas[url.pathname]()); }
    if (url.pathname === '/api/estado') return J(res, estado);
    if (url.pathname === '/api/reiniciar') { reiniciar(); return J(res, { ok: true }); }
    if (url.pathname === '/api/contar') { estado.contador++; return J(res, { n: estado.contador }); }
    if (url.pathname === '/api/formulario') { estado.formulario = form(); res.writeHead(200, { 'Content-Type': 'text/html; charset=utf-8' }); return res.end(pagina('Gracias', '<h1>Gracias, recibimos tus datos</h1>')); }
    if (url.pathname === '/api/seleccion') { estado.seleccion = form(); res.writeHead(200, { 'Content-Type': 'text/html; charset=utf-8' }); return res.end(pagina('Guardado', '<h1>Preferencias guardadas</h1>')); }
    if (url.pathname === '/api/drop') { estado.drop = json(); return J(res, { ok: true }); }
    if (url.pathname === '/api/texto') { estado.texto = form(); res.writeHead(200, { 'Content-Type': 'text/html; charset=utf-8' }); return res.end(pagina('Publicado', '<h1>Mensaje publicado</h1>')); }
    if (url.pathname === '/api/login') { const f = form(); estado.login = { ...f, ok: f.usuario === 'demo' && f.clave === 'demo123' }; res.writeHead(200, { 'Content-Type': 'text/html; charset=utf-8' }); return res.end(pagina('Sesión', estado.login.ok ? '<h1>Bienvenido, demo</h1>' : '<h1>Credenciales incorrectas</h1>')); }
    if (url.pathname === '/api/tarea') { const j = json(); if (j.i >= 0 && j.i < 4) estado.tareas[j.i] = !!j.v; return J(res, { ok: true }); }
    if (url.pathname === '/api/confirm') { estado.confirmacion = json(); return J(res, { ok: true }); }
    res.writeHead(404); res.end('no existe');
  });
  return { estado, reiniciar, escuchar: () => new Promise((r) => servidor.listen(puerto, '0.0.0.0', () => r(puerto))), cerrar: () => new Promise((r) => { servidor.closeAllConnections?.(); servidor.close(r); }) };
}

if (import.meta.url === `file:///${process.argv[1]?.replace(/\\/g, '/')}`) {
  const s = crearServidorPruebas(Number(process.argv[2]) || 7700);
  s.escuchar().then((p) => console.log('Sitio de pruebas en http://0.0.0.0:' + p));
}
