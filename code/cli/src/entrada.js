// La barra para escribir (un recuadro, como en un chat) y la tecla para detener a Wichi.
import readline from 'node:readline';
import { azul, gris } from './pantalla.js';

// El teclado se pone en modo directo una vez y así se queda hasta salir: en Windows, alternar de modo
// (lo que hace readline en cada pregunta) deja una lectura pendiente que se traga la línea siguiente.
function tomar(entrada, oyente) {
  readline.emitKeypressEvents(entrada);
  if (!entrada.isRaw) entrada.setRawMode?.(true);
  entrada.on('keypress', oyente);
  entrada.resume();
}

/** Devuelve el teclado a la terminal. Se llama una sola vez, al terminar. */
export function soltarTeclado(entrada = process.stdin) {
  if (!entrada.isRaw) return;
  entrada.pause();
  entrada.setRawMode(false);
}

/** Una línea corta (un permiso, una clave) con el mismo lector de teclas que la barra. */
export function leerLinea(pregunta, { oculto = false, entrada = process.stdin, salida = process.stderr } = {}) {
  return new Promise((resolver) => {
    const estado = { letras: [], cursor: 0, historial: [], indice: 0 };
    let escrito = '';
    const alTeclear = (texto, tecla = {}) => {
      const r = pulsar(estado, texto, tecla);
      const ahora = oculto ? '' : estado.letras.join('').replace(/\n/g, ' ');
      if (ahora !== escrito) { salida.write('\b \b'.repeat([...escrito].length) + ahora); escrito = ahora; }
      if (!r) return;
      entrada.off('keypress', alTeclear);
      salida.write('\n');
      resolver(r === 'salir' ? '' : estado.letras.join('').trim());
    };
    salida.write(pregunta);
    tomar(entrada, alTeclear);
  });
}

/** Cuántas columnas ocupa un carácter. */
const columnas = (c) => {
  const n = c.codePointAt(0);
  if (/\p{M}|\u200d/u.test(c)) return 0;
  return (n >= 0x1100 && n <= 0x115f) || (n >= 0x2e80 && n <= 0xa4cf) || (n >= 0xac00 && n <= 0xd7a3) || (n >= 0xf900 && n <= 0xfaff) || (n >= 0xff00 && n <= 0xff60) || n >= 0x1f300 ? 2 : 1;
};

/** Reparte el texto en filas de `ancho` columnas y dice dónde queda el cursor. */
export function maquetar(letras, cursor, ancho) {
  const filas = [''];
  let col = 0;
  let pos = { fila: 0, col: 0 };
  letras.forEach((c, i) => {
    const w = c === '\n' ? 0 : columnas(c);
    if (c !== '\n' && col + w > ancho) { filas.push(''); col = 0; }
    if (i === cursor) pos = { fila: filas.length - 1, col };
    if (c === '\n') { filas.push(''); col = 0; return; }
    filas[filas.length - 1] += c;
    col += w;
  });
  if (cursor >= letras.length) {
    if (col >= ancho) { filas.push(''); col = 0; }
    pos = { fila: filas.length - 1, col };
  }
  return { filas, pos };
}

/** Edición del texto, sin dibujar nada. Devuelve 'enviar', 'salir' o undefined. */
export function pulsar(estado, texto, tecla = {}) {
  const { letras } = estado;
  const poner = (t) => { const nuevas = [...t]; letras.splice(estado.cursor, 0, ...nuevas); estado.cursor += nuevas.length; };
  const sustituir = (t) => { letras.splice(0, letras.length, ...t); estado.cursor = letras.length; };
  const n = tecla.name;
  if (tecla.ctrl && n === 'c') { if (!letras.length) return 'salir'; sustituir(''); }
  else if (tecla.ctrl && n === 'd' && !letras.length) return 'salir';
  else if (tecla.ctrl && n === 'u') sustituir('');
  else if (tecla.ctrl && n === 'w') { let i = estado.cursor; while (i && letras[i - 1] === ' ') i--; while (i && letras[i - 1] !== ' ') i--; letras.splice(i, estado.cursor - i); estado.cursor = i; }
  else if (n === 'escape') sustituir('');
  else if (n === 'return') { if (tecla.meta) poner('\n'); else return 'enviar'; }
  else if (n === 'enter') poner('\n');                       // Ctrl+J
  else if (n === 'backspace') { if (estado.cursor) letras.splice(--estado.cursor, 1); }
  else if (n === 'delete') letras.splice(estado.cursor, 1);
  else if (n === 'left') estado.cursor = Math.max(0, estado.cursor - 1);
  else if (n === 'right') estado.cursor = Math.min(letras.length, estado.cursor + 1);
  else if (n === 'home' || (tecla.ctrl && n === 'a')) estado.cursor = 0;
  else if (n === 'end' || (tecla.ctrl && n === 'e')) estado.cursor = letras.length;
  else if ((n === 'up' || n === 'down') && estado.historial.length) {
    estado.indice = Math.max(0, Math.min(estado.historial.length, estado.indice + (n === 'up' ? -1 : 1)));
    sustituir(estado.historial[estado.indice] ?? '');
  } else if (n === 'tab') poner('  ');
  else if (texto && !tecla.ctrl && !/^[\x00-\x1f\x7f-\x9f]/.test(texto)) poner(texto);
  return undefined;
}

/**
 * Muestra la barra y espera un mensaje. pie() son las líneas de debajo (adjuntos, modelo).
 * Devuelve el texto, o null si se quiere salir.
 */
export function barra({ historial = [], pie = () => [], entrada = process.stdin, salida = process.stderr } = {}) {
  return new Promise((resolver) => {
    const estado = { letras: [], cursor: 0, historial, indice: historial.length };
    let filaCursor = 0;     // filas entre el borde superior y el cursor
    let retorno = null;     // Enter pendiente: si llega más texto enseguida, era un salto de línea de algo pegado
    const ancho = () => Math.max(30, Math.min(salida.columns || 80, 110));
    const borrar = () => { if (filaCursor) salida.write(`\x1b[${filaCursor}A`); salida.write('\r\x1b[J'); filaCursor = 0; };
    const dibujar = (cerrada = false) => {
      const w = ancho() - 1;
      const { filas, pos } = maquetar(estado.letras, estado.cursor, w - 4);
      const relleno = (f) => f + ' '.repeat(Math.max(0, w - 4 - [...f].reduce((s, c) => s + columnas(c), 0)));
      const hueco = !estado.letras.length && !cerrada ? gris('Escribe a Wichi…'.slice(0, w - 4)) + ' '.repeat(Math.max(0, w - 4 - 16)) : null;
      const cuerpo = filas.map((f, i) => `${azul('│')} ${i === 0 && hueco ? hueco : relleno(f)} ${azul('│')}`);
      const abajo = cerrada ? [] : pie().map((l) => gris(' ' + l.slice(0, w - 2)));
      borrar();
      const todo = [azul('╭' + '─'.repeat(w - 2) + '╮'), ...cuerpo, azul('╰' + '─'.repeat(w - 2) + '╯'), ...abajo];
      salida.write(todo.join('\n'));
      if (cerrada) { salida.write('\n'); return; }
      const subir = todo.length - 1 - (pos.fila + 1);
      if (subir) salida.write(`\x1b[${subir}A`);
      salida.write(`\r\x1b[${pos.col + 2}C`);
      filaCursor = pos.fila + 1;
    };
    const terminar = (valor) => {
      entrada.off('keypress', alTeclear);
      salida.off?.('resize', redibujar);
      if (valor === null) borrar(); else dibujar(true);
      resolver(valor === null ? null : valor.trim());
    };
    const redibujar = () => dibujar();
    const alTeclear = (texto, tecla) => {
      if (retorno) { clearTimeout(retorno); retorno = null; pulsar(estado, '', { name: 'enter' }); }
      const r = pulsar(estado, texto, tecla);
      if (r === 'salir') return terminar(null);
      if (r === 'enviar') { retorno = setTimeout(() => { retorno = null; terminar(estado.letras.join('')); }, 40); return undefined; }
      return dibujar();
    };
    salida.on?.('resize', redibujar);
    tomar(entrada, alTeclear);
    dibujar();
  });
}

/** Mientras Wichi trabaja: Esc (o Ctrl+C) lo detiene. pausar() cede el teclado para preguntar un permiso. */
export function teclaDetener(alDetener, { entrada = process.stdin } = {}) {
  if (!entrada.isTTY) return { pausar() {}, reanudar() {}, cerrar() {} };
  let activa = false;
  const alTeclear = (_t, tecla = {}) => { if (tecla.name === 'escape' || (tecla.ctrl && tecla.name === 'c')) alDetener(); };
  const reanudar = () => { if (!activa) { activa = true; tomar(entrada, alTeclear); } };
  const pausar = () => { if (activa) { activa = false; entrada.off('keypress', alTeclear); } };
  reanudar();
  return { pausar, reanudar, cerrar: pausar };
}
