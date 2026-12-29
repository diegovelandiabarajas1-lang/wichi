// Todo lo que se ve en la terminal: logo, bienvenida, guía, razonamiento, herramientas y cambios en archivos.
// Las respuestas van a stdout; el resto a stderr, para poder redirigir solo la respuesta.
import fs from 'node:fs';
import path from 'node:path';

/** Quita secuencias de control e inversores de texto: ni una web ni un modelo deben manejar o disfrazar la terminal. */
export const limpiar = (t) => String(t).replace(/\x1b\][^\x07\x1b]*(\x07|\x1b\\)|\x1b\[[0-?]*[ -/]*[@-~]|[\x00-\x08\x0b-\x1f\x7f-\x9f\u202a-\u202e\u2066-\u2069]/g, '');

const conColor = (s) => !!s.isTTY && !process.env.NO_COLOR;
const pintar = (codigo, s = process.stderr) => (t) => (conColor(s) ? `\x1b[${codigo}m${t}\x1b[0m` : String(t));
export const gris = pintar('90');
export const rojo = pintar('31');
export const verde = pintar('32');
export const amarillo = pintar('33');
export const azul = pintar('94');
export const fuerte = pintar('1');
const ancho = () => Math.max(40, Math.min(process.stderr.columns || 80, 110));
const decir = (t = '') => process.stderr.write(t + '\n');
export const nota = (t) => decir(gris(t));

// El logo de Wichi (círculo verde con la W y la flecha), reducido a 28×28 puntos.
const LOGO = `...........gggggg...........
........gggggggggggg........
......gggggggggggggggg......
.....gggggggggggggggggg.....
....gggggggggggggggggggg....
...gggggggggggggggggggggg...
..gggggggggggggWWWWggggggg..
..ggggggggggWWWWWWWggggggg..
.ggggggggggggWggWWWWggggggg.
.ggggggggggggggWWgWWggggggg.
.gggWggggggggggWWgWWgggWggg.
ggggWWggggggggWWggWWggWWgggg
gggggWgggggggWWWggggggWWgggg
gggggWWggggggWWggggggWWggggg
ggggggWgggggWWWWgggggWWggggg
ggggggWWggggWWgWWgggWWgggggg
gggggggWgggWWggWWgggWWgggggg
.ggggggWWgWWggggWWgWWgggggg.
.gggggggWgWWgggggWWWWgggggg.
.gggggggWWWggggggWWWggggggg.
..gggggggWWgggggggWWgggggg..
..gggggggggggggggggggggggg..
...gggggggggggggggggggggg...
....gggggggggggggggggggg....
.....gggggggggggggggggg.....
......gggggggggggggggg......
........gggggggggggg........
...........gggggg...........`.split('\n');

const NOMBRE = [
  '█   █ ███ ████ █  █ ███',
  '█   █  █  █    █  █  █ ',
  '█ █ █  █  █    ████  █ ',
  '██ ██  █  █    █  █  █ ',
  '█   █ ███ ████ █  █ ███',
];

function dibujo(s) {
  if (!conColor(s)) return [];
  const rgb = (c, y) => (c === 'W' ? '255;255;255' : `${Math.round(60 - y * 1.6)};${Math.round(215 - y * 3.4)};${Math.round(85 - y * 1.5)}`);
  const filas = [];
  for (let y = 0; y < LOGO.length; y += 2) {
    let fila = '';
    for (let x = 0; x < LOGO[y].length; x++) {
      const a = LOGO[y][x];
      const b = LOGO[y + 1][x];
      if (a === '.' && b === '.') fila += ' ';
      else if (a === '.') fila += `\x1b[38;2;${rgb(b, y)}m▄\x1b[0m`;
      else if (b === '.') fila += `\x1b[38;2;${rgb(a, y)}m▀\x1b[0m`;
      else fila += `\x1b[38;2;${rgb(a, y)};48;2;${rgb(b, y)}m▀\x1b[0m`;
    }
    filas.push(fila);
  }
  return filas;
}

/** Logo con el nombre y unos datos al lado (debajo si la terminal es estrecha). */
export function portada(datos = [], s = process.stderr) {
  const logo = dibujo(s);
  const lado = [...NOMBRE.map(pintar('1', s)), '', ...datos];
  if (!logo.length) return s.write(['W I C H I', ...datos].join('\n') + '\n');
  if ((s.columns || 80) < 72) return s.write([...logo, '', ...lado].join('\n') + '\n');
  const margen = Math.max(0, Math.floor((logo.length - lado.length) / 2));
  s.write(logo.map((l, i) => l + '   ' + (lado[i - margen] ?? '')).join('\n') + '\n');
}

export function guia(version, { tieneClave = true, salida = process.stdout } = {}) {
  const t = pintar('1', salida);
  const g = pintar('90', salida);
  const a = pintar('94', salida);
  const fila = (orden, que) => `  ${a(orden.padEnd(30))}${que}`;
  portada([`Wichi CLI ${version}`, g('tu asistente en la terminal')], salida);
  salida.write([
    '',
    ...(tieneClave ? [] : [t('Para empezar'), '  1. Crea una clave gratuita en https://build.nvidia.com («Generate API Key»).', `  2. Ejecuta ${a('wichi clave')} y pégala (no se muestra).`, `  3. Abre ${a('wichi')} en la carpeta donde quieras trabajar.`, '']),
    t('Órdenes'),
    fila('wichi', 'conversa en la carpeta actual'),
    fila('wichi "tu pregunta"', 'una respuesta y termina'),
    fila('wichi -a archivo "pregunta"', 'adjunta un archivo (se puede repetir -a)'),
    fila('wichi clave', 'guarda tu clave de NVIDIA'),
    fila('wichi estado', 'muestra qué está configurado'),
    fila('wichi --remoto "tarea"', 'la tarea entera se hace en tu nodo remoto'),
    fila('wichi remoto conectar URL', 'vincula un nodo remoto (--usuario NOMBRE)'),
    fila('wichi remoto estado', 'comprueba el nodo remoto'),
    fila('wichi remoto quitar', 'lo desvincula'),
    fila('wichi --actualizar', 'instala la versión más reciente (o --update)'),
    fila('wichi help', 'esta guía (también --help, -h, ayuda)'),
    fila('wichi --version', 'la versión'),
    '',
    t('Dentro de la conversación'),
    fila('/ayuda', 'esta guía'),
    fila('/nuevo', 'empieza otra conversación'),
    fila('/adjuntar ruta', 'adjunta un archivo (también @archivo, o arrástralo y pulsa Enter)'),
    fila('/quitar', 'quita los adjuntos pendientes'),
    fila('/razonamiento', 'muestra u oculta el razonamiento'),
    fila('/estado', 'modelo, carpeta y nodo'),
    fila('/salir', 'termina (también «salir»)'),
    '',
    t('Teclas'),
    fila('Esc', 'mientras Wichi trabaja, lo detiene'),
    fila('Enter', 'envía'),
    fila('Alt+Enter o Ctrl+J', 'salto de línea'),
    fila('↑ ↓', 'mensajes anteriores'),
    '',
    t('Qué puede hacer'),
    '  Calcular (ALU), buscar y leer en la web, leer y buscar en tus archivos,',
    '  crear, editar, mover y renombrar archivos, y ejecutar comandos.',
    g('  Antes de cambiar algo o ejecutar un comando te lo enseña y te pregunta.'),
    g('  Solo trabaja dentro de la carpeta donde lo abres. No tiene base de conocimiento local.'),
    '',
  ].join('\n'));
}

/** Parte en líneas un texto que llega a trozos, sin cortar palabras. */
function parrafo(prefijo, color) {
  let linea = '';
  let pendiente = '';
  const max = () => ancho() - 4;
  const sacar = () => { decir(prefijo + color(linea)); linea = ''; };
  const palabra = (p) => {
    if (linea && linea.length + p.length > max()) { sacar(); p = p.trimStart(); }
    linea += p;
    while (linea.length > max()) { const resto = linea.slice(max()); linea = linea.slice(0, max()); sacar(); linea = resto; }
  };
  return {
    escribir(t) {
      pendiente += t;
      for (const [trozo] of pendiente.matchAll(/[^\S\n]*[^\s]+(?=\s)|\n/g)) { if (trozo === '\n') sacar(); else palabra(trozo); }
      const ultimo = pendiente.match(/[^\S\n]*[^\s]*$/);
      pendiente = /\n$/.test(pendiente) ? '' : (ultimo?.[0] ?? '');
    },
    cerrar() { if (pendiente.trim()) palabra(pendiente); if (linea) sacar(); pendiente = ''; },
  };
}

const lineas = (t) => limpiar(t).replace(/\n$/, '').split('\n');
const cortar = (l, n = ancho() - 10) => (l.length > n ? l.slice(0, n - 1) + '…' : l);

/** Líneas quitadas y puestas entre dos textos (se recorta lo que empieza y termina igual). */
export function diferencias(antes, despues) {
  const a = antes === '' ? [] : lineas(antes);
  const b = despues === '' ? [] : lineas(despues);
  let i = 0;
  while (i < a.length && i < b.length && a[i] === b[i]) i++;
  let j = 0;
  while (j < a.length - i && j < b.length - i && a[a.length - 1 - j] === b[b.length - 1 - j]) j++;
  return { desde: i + 1, quitadas: a.slice(i, a.length - j), puestas: b.slice(i, b.length - j) };
}

function bloqueCambio({ desde, quitadas, puestas }, completo) {
  const filas = [...quitadas.map((l, k) => [rojo, '-', desde + k, l]), ...puestas.map((l, k) => [verde, '+', desde + k, l])];
  const max = completo ? Infinity : 40;
  for (const [color, signo, n, l] of filas.slice(0, max)) decir(`  ${gris(String(n).padStart(4))} ${color(signo + ' ' + (completo ? l : cortar(l)))}`);
  if (filas.length > max) decir(gris(`       … ${filas.length - max} líneas más`));
}

const leerLocal = (carpeta, ruta) => { try { const p = path.resolve(carpeta, ruta); return fs.statSync(p).size < 2_000_000 ? fs.readFileSync(p, 'utf8') : null; } catch { return null; } };
const uno = (t) => cortar(limpiar(t).replace(/\s+/g, ' '));

/** Muestra lo que una herramienta va a hacer. `carpeta` solo si es local: permite comparar con el archivo actual. */
export function proponer(nombre, entrada = {}, { carpeta, completo = false } = {}) {
  const ruta = limpiar(entrada.path ?? entrada.filePath ?? '');
  if (nombre === 'write') {
    const actual = carpeta ? leerLocal(carpeta, ruta) : null;
    decir(fuerte(`# ${actual === null ? 'Crear' : 'Reemplazar'} ${ruta}`));
    bloqueCambio(diferencias(actual ?? '', String(entrada.content ?? '')), completo);
  } else if (nombre === 'edit') {
    const actual = carpeta ? leerLocal(carpeta, ruta) : null;
    const pos = actual?.indexOf(entrada.oldString) ?? -1;
    const d = diferencias(String(entrada.oldString ?? ''), String(entrada.newString ?? ''));
    if (pos >= 0) d.desde += actual.slice(0, pos).split('\n').length - 1;
    decir(fuerte(`# Editar ${ruta}${entrada.replaceAll ? ' (todas las apariciones)' : ''}`));
    bloqueCambio(d, completo);
  } else if (nombre === 'mover') decir(fuerte(`# Mover ${limpiar(entrada.from ?? '')} → ${limpiar(entrada.to ?? '')}`));
  else if (nombre === 'shell') {
    decir(fuerte('# Ejecutar este comando') + (entrada.workdir ? gris(` en ${limpiar(entrada.workdir)}`) : ''));
    for (const l of lineas(entrada.command ?? '')) decir(amarillo('  $ ' + l));
  } else if (nombre === 'webfetch') decir(fuerte(`# Abrir ${limpiar(entrada.url ?? '')}`));
  else decir(fuerte(`# ${limpiar(nombre)}`) + ' ' + gris(uno(JSON.stringify(entrada))));
}

const HECHO = {
  read: (i) => `→ Leyó ${i.path}`,
  glob: (i) => `→ Buscó archivos ${i.pattern}`,
  grep: (i) => `→ Buscó «${i.pattern}» en los archivos`,
  websearch: (i) => `⌕ Buscó en la web: ${i.query}`,
  webfetch: (i) => `⌕ Leyó ${i.url}`,
  write: (i) => `✓ Guardado ${i.path}`,
  edit: (i) => `✓ Editado ${i.path}`,
  mover: (i) => `✓ Movido ${i.from} → ${i.to}`,
  shell: (i) => `$ ${i.command}`,
  remoto: (i) => `⇄ Delegó en el nodo remoto: ${i.tarea}`,
  todo: () => '☰ Actualizó la lista de tareas',
};

/**
 * Pinta una respuesta a medida que llega: razonamiento, texto y herramientas.
 * opciones: carpeta (solo local), razonamiento (true/false).
 */
export function vista({ carpeta, razonamiento = true } = {}) {
  let bloque = null;       // razonamiento en curso
  let inicio = 0;
  let hayTexto = false;    // la respuesta no terminó en salto de línea
  let giro = null;
  const propuestas = new Set();
  const parar = () => { if (giro) { clearInterval(giro); giro = null; process.stderr.write('\r\x1b[2K'); } };
  const esperar = () => {
    if (giro || !conColor(process.stderr)) return;
    let n = 0;
    giro = setInterval(() => process.stderr.write(`\r${azul('⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏'[n++ % 10])} ${gris('trabajando…')}   ${rojo('■')} ${gris('Esc para detener')}`), 90);
  };
  const cerrarBloque = () => {
    parar();
    if (bloque) { bloque.cerrar(); decir(gris(`└ ${((Date.now() - inicio) / 1000).toFixed(1)} s`)); bloque = null; }
    if (hayTexto) { process.stdout.write('\n'); hayTexto = false; }
  };
  return {
    esperar,
    parar,
    cerrar: cerrarBloque,
    razonamiento(t) {
      if (!razonamiento) return;
      if (!bloque) { cerrarBloque(); decir(amarillo('┌ Razonamiento')); bloque = parrafo(gris('│ '), gris); inicio = Date.now(); }
      bloque.escribir(limpiar(t));
    },
    texto(t, nuevo) {
      if (nuevo || bloque || giro) { cerrarBloque(); decir(); }
      const limpio = limpiar(t);
      process.stdout.write(limpio);
      hayTexto = !limpio.endsWith('\n');
    },
    /** Antes de pedir permiso: cierra lo abierto y enseña el cambio. */
    proponer(nombre, entrada, id, completo) {
      cerrarBloque();
      decir();
      proponer(nombre, entrada, { carpeta, completo });
      if (id) propuestas.add(id);
    },
    herramienta(nombre, estado, parte = {}) {
      if (estado !== 'completed' && estado !== 'error') return;
      cerrarBloque();
      const i = parte.state?.input ?? {};
      const salida = (parte.state?.content ?? []).map((c) => c.text ?? '').join('\n');
      if (estado === 'error') decir(rojo(`✗ ${limpiar(nombre)}: ${uno(salida || 'falló')}`));
      else if (nombre === 'alu') decir(gris(`= ALU ${uno(i.operacion + ' ' + (i.numeros ?? []).join(', '))} → `) + uno(salida));
      else {
        // Si no hubo que pedir permiso (modo del nodo), el cambio se enseña ahora.
        if ((nombre === 'write' || nombre === 'edit') && !propuestas.has(parte.id)) proponer(nombre, i, {});
        decir(gris(uno(HECHO[nombre]?.(i) ?? `· ${nombre}`)));
        if (nombre === 'shell') { const l = lineas(salida); for (const x of l.slice(0, 15)) decir(gris('  │ ' + cortar(x))); if (l.length > 15) decir(gris(`  │ … ${l.length - 15} líneas más`)); }
      }
      esperar();
    },
  };
}
