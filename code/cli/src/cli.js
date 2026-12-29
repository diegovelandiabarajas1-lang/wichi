// Órdenes de la terminal.
import fs from 'node:fs';
import path from 'node:path';
import readline from 'node:readline';
import { cargar, carpeta, guardar, leerArchivo } from './config.js';
import { Conector, ErrorConector } from './conector.js';
import { amarillo, azul, gris, guia, limpiar, nota, portada, rojo, vista } from './pantalla.js';
import { barra, leerLinea, soltarTeclado, teclaDetener } from './entrada.js';
import { leerAdjunto, menciones, paraEnviar, soloRuta } from './adjuntos.js';
export { limpiar };

export const VERSION = JSON.parse(fs.readFileSync(new URL('../package.json', import.meta.url), 'utf8')).version;

function preguntar(pregunta, { oculto = false } = {}) {
  if (process.stdin.isTTY) return leerLinea(pregunta, { oculto });
  return new Promise((resolver) => {
    const rl = readline.createInterface({ input: process.stdin, output: process.stderr, terminal: false });
    let contestado = false;
    rl.question(pregunta, (r) => { contestado = true; rl.close(); resolver(r.trim()); });
    rl.on('close', () => { if (!contestado) resolver(''); });
  });
}
/** Estado que dura lo que la conversación: razonamiento visible y cambios ya aceptados en bloque. */
const nuevaCharla = () => ({ razonamiento: true, aceptarCambios: false, pantalla: null, tecla: null, detener: null, sesion: undefined });

/** Enseña lo que se va a hacer y pregunta. Sin terminal interactiva se rechaza. */
function permisos(charla, pantalla, { remoto = false } = {}) {
  return async (p, parte) => {
    if (p.action === 'websearch') return 'once';
    const vistaActual = pantalla ?? charla.pantalla ?? vista();
    const nombre = parte?.name ?? p.action;
    const entrada = parte?.state?.input ?? p.metadata ?? {};
    vistaActual.proponer(nombre, entrada, parte?.id);
    if (remoto) nota('(en tu nodo remoto)');
    for (const r of p.metadata?.reasons ?? []) process.stderr.write(amarillo('  ! ' + limpiar(r)) + '\n');
    const delicado = !!(p.metadata?.irreversible || p.metadata?.reason);
    const esCambio = p.action === 'edit' && !delicado && !remoto;
    if (esCambio && charla.aceptarCambios) return 'once';
    if (!process.stdin.isTTY) { nota('Rechazado: no hay terminal interactiva para aprobarlo.'); return 'reject'; }
    charla.tecla?.pausar();
    try {
      for (;;) {
        const r = (await preguntar(`${azul('¿Permitir?')} [s]í · [n]o · [v]er completo · [d]etener${esCambio ? ' · [t]odos los cambios de archivos' : ''} `)).toLowerCase();
        if (r === 'v') { vistaActual.proponer(nombre, entrada, parte?.id, true); continue; }
        if (r === 'd') { charla.detener?.(); return 'reject'; }
        if (r === 't' && esCambio) charla.aceptarCambios = true;
        const si = /^(s|si|sí)$/.test(r) || (r === 't' && esCambio);
        if (!si) nota('Rechazado.');
        vistaActual.esperar();
        return si ? 'once' : 'reject';
      }
    } finally {
      charla.tecla?.reanudar();
    }
  };
}

/** Envía un mensaje y lo pinta. La conversación queda en charla.sesion aunque se detenga a medias. Devuelve false si se detuvo. */
async function conversar(conector, texto, { charla = nuevaCharla(), local = true, adjuntos = [] } = {}) {
  const envio = paraEnviar(texto, adjuntos);
  const pantalla = vista({ carpeta: local ? process.cwd() : undefined, razonamiento: charla.razonamiento });
  const corte = new AbortController();
  charla.pantalla = pantalla;
  charla.detener = () => { if (corte.signal.aborted) return; pantalla.parar(); nota('\nDeteniendo…'); corte.abort(); };
  charla.tecla = teclaDetener(charla.detener);
  if (process.stdin.isTTY) nota('■ Esc para detener');
  let hubo = false;
  pantalla.esperar();
  try {
    charla.sesion ??= await conector.crearSesion();
    await conector.enviar(envio.texto, {
      sesion: charla.sesion,
      archivos: envio.archivos,
      senal: corte.signal,
      alPermiso: permisos(charla, pantalla, { remoto: !local }),
      alTexto: (t, nuevo) => { hubo = true; pantalla.texto(t, nuevo); },
      alRazonamiento: (t) => pantalla.razonamiento(t),
      alHerramienta: (n, estado, parte) => pantalla.herramienta(n, estado, parte),
    });
    pantalla.cerrar();
    if (!hubo && !corte.signal.aborted) nota('(sin respuesta)');
    return !corte.signal.aborted;
  } catch (e) {
    if (!corte.signal.aborted) throw e;
    pantalla.cerrar();
    return false;
  } finally {
    pantalla.parar();
    charla.tecla.cerrar();
    charla.tecla = null;
    if (corte.signal.aborted) process.stderr.write(rojo('■ Wichi detenido.') + '\n');
  }
}

/** Separa los -a / --adjuntar de la orden. */
function separarAdjuntos(args) {
  const resto = [];
  const archivos = [];
  for (let i = 0; i < args.length; i++) {
    if (args[i] === '-a' || args[i] === '--adjuntar') { if (args[i + 1] === undefined) throw new Error('Falta el archivo después de ' + args[i]); archivos.push(args[++i]); }
    else resto.push(args[i]);
  }
  return { resto, archivos };
}

const tamano = (n) => (n < 1024 ? `${n} B` : n < 1024 * 1024 ? `${Math.round(n / 1024)} KB` : `${(n / 1048576).toFixed(1)} MB`);
async function ordenRemoto(args) {
  const [accion, ...resto] = args;
  const archivo = leerArchivo();
  if (accion === 'quitar') { delete archivo.remoto; guardar(archivo); console.log('Nodo remoto desvinculado.'); return 0; }
  if (accion === 'conectar') {
    const url = resto.find((a) => !a.startsWith('--'));
    if (!url) { nota('Falta la dirección: wichi remoto conectar https://mi-vps.ejemplo'); return 2; }
    const i = resto.indexOf('--usuario');
    const usuario = i >= 0 ? resto[i + 1] : 'opencode';
    const clave = process.env.WICHI_REMOTO_CLAVE || await preguntar('Contraseña del nodo: ', { oculto: true });
    const estado = await new Conector({ url, usuario, clave }).estado();
    if (estado.estado !== 'conectado') { nota(`No se guardó. ${estado.detalle}`); return 1; }
    guardar({ ...archivo, remoto: { url, usuario, clave } });
    console.log(`Conectado a ${url} (Wichinion ${estado.version}, ${estado.latenciaMs} ms).`);
    return 0;
  }
  if (accion === 'estado') {
    const { remoto } = cargar();
    if (!remoto) { console.log('Sin nodo remoto configurado.'); return 0; }
    const e = await new Conector(remoto).estado();
    console.log(e.estado === 'conectado' ? `${remoto.url}: conectado (Wichinion ${e.version}, ${e.latenciaMs} ms)` : `${remoto.url}: ${e.estado}. ${e.detalle}`);
    return e.estado === 'conectado' ? 0 : 1;
  }
  nota('Usa: wichi remoto conectar URL | estado | quitar');
  return 2;
}

export async function main(argumentos) {
  let nucleo;
  try {
    const { resto: args, archivos } = separarAdjuntos(argumentos);
    if (args[0] === '--version' || args[0] === '-v') { console.log(VERSION); return 0; }
    if (['--help', '-h', 'help', 'ayuda'].includes(args[0])) { guia(VERSION); return 0; }
    if (args[0] === '--actualizar' || args[0] === '--update') { const { actualizar } = await import('./actualizar.js'); return actualizar(); }
    if (args[0] === 'remoto') return await ordenRemoto(args.slice(1));

    const config = cargar();
    if (args[0] === '--remoto') {
      if (!config.remoto) { nota('No hay nodo remoto. Usa: wichi remoto conectar URL'); return 2; }
      const tarea = args.slice(1).join(' ').trim();
      if (!tarea) { nota('Falta la tarea.'); return 2; }
      return (await conversar(new Conector(config.remoto), tarea, { local: false })) ? 0 : 1;
    }

    const { arrancar } = await import('./nucleo.js');
    const charla = nuevaCharla();
    nucleo = await arrancar({
      config,
      ganchos: {
        alPermisoRemoto: permisos(charla, null, { remoto: true }),
        alHerramientaRemota: (n, e) => { if (e === 'running') { charla.pantalla?.cerrar(); nota(`· remoto: ${n}…`); } },
      },
    });
    if (args[0] === 'clave') {
      const k = await preguntar('Pega tu clave de NVIDIA (no se muestra): ', { oculto: true });
      if (!/^nvapi-.{8,}/.test(k)) { nota('Esa no parece una clave de NVIDIA (empiezan por nvapi-). No se guardó.'); return 1; }
      nucleo.guardarClave(k);
      console.log('Clave guardada.');
      return 0;
    }
    if (args[0] === 'estado') {
      console.log(`Wichi CLI ${VERSION}\ncarpeta: ${carpeta()}\nmodelo: ${config.modelo.id}\ndirección: ${config.modelo.baseURL}\nclave de NVIDIA: ${nucleo.tieneClave() ? 'configurada' : 'falta (wichi clave)'}\nnodo remoto: ${config.remoto?.url ?? 'sin configurar'}`);
      return 0;
    }
    if (args[0]?.startsWith('-')) { nota(`No conozco «${args[0]}». Usa: wichi --help`); return 2; }
    if (archivos.length && !args.length) { nota('Falta la pregunta: wichi -a archivo "qué hago con esto"'); return 2; }
    const faltaClave = !nucleo.tieneClave() && config.modelo.baseURL.includes('nvidia.com');
    if (faltaClave && !args.length) { guia(VERSION, { tieneClave: false }); return 0; }
    if (faltaClave) { nota('Falta tu clave: ejecuta «wichi clave» o define NVIDIA_API_KEY. Es gratis en https://build.nvidia.com («wichi help» explica cómo).'); return 1; }

    const veImagenes = nucleo.motor.runner.veImagenes(config.modelo.id);
    const pendientes = [];
    const adjuntar = (archivo) => {
      const a = leerAdjunto(archivo);
      pendientes.push(a);
      nota(`+ ${a.nombre} (${tamano(a.tam)})`);
      if (a.imagen && !veImagenes) nota(`  El modelo ${config.modelo.id} no ve imágenes: solo sabrá su nombre.`);
    };

    if (args.length) {
      archivos.forEach(adjuntar);
      menciones(args.join(' ')).forEach(adjuntar);
      return (await conversar(nucleo.conector, args.join(' '), { charla, adjuntos: pendientes })) ? 0 : 1;
    }

    const resumen = () => [`Wichi CLI ${VERSION}`, gris('modelo  ') + config.modelo.id, gris('carpeta ') + process.cwd(), gris('nodo    ') + (config.remoto?.url ?? 'sin nodo remoto')];
    portada(resumen());
    nota('\nEnter envía · /ayuda para ver las órdenes · /salir para terminar');
    const historial = [];
    const pie = () => [
      ...(pendientes.length ? [`+ ${pendientes.map((a) => a.nombre).join('  + ')}   (/quitar)`] : []),
      `+ /adjuntar · ${config.modelo.id} · ${path.basename(process.cwd()) || process.cwd()}`,
    ];
    for (;;) {
      process.stderr.write('\n');
      const linea = process.stdin.isTTY ? await barra({ historial, pie }) : await preguntar(`${azul('┃')} `);
      if (linea === null || ['salir', 'exit', '/salir'].includes(linea)) return 0;
      if (!linea) { if (process.stdin.isTTY) continue; return 0; }
      historial.push(linea);
      try {
        if (linea === '/ayuda' || linea === '/help') { guia(VERSION); continue; }
        if (linea === '/nuevo') { charla.sesion = undefined; charla.aceptarCambios = false; pendientes.length = 0; nota('Conversación nueva.'); continue; }
        if (linea === '/razonamiento') { charla.razonamiento = !charla.razonamiento; nota(`Razonamiento ${charla.razonamiento ? 'visible' : 'oculto'}.`); continue; }
        if (linea === '/estado') { process.stderr.write(resumen().join('\n') + '\n'); continue; }
        if (linea === '/quitar') { pendientes.length = 0; nota('Sin adjuntos.'); continue; }
        if (linea.startsWith('/adjuntar')) {
          const que = linea.slice('/adjuntar'.length).trim();
          if (que) adjuntar(que); else nota('Escribe /adjuntar y la ruta, o arrastra el archivo a esta ventana y pulsa Enter.');
          continue;
        }
        const arrastrado = soloRuta(linea);
        if (arrastrado) { adjuntar(arrastrado); continue; }
        if (/^\/[a-z]+$/.test(linea)) { nota(`No conozco ${linea}. Escribe /ayuda.`); continue; }
        menciones(linea).forEach(adjuntar);
        await conversar(nucleo.conector, linea, { charla, adjuntos: pendientes });
        pendientes.length = 0;
      } catch (e) {
        process.stderr.write(rojo(e.message) + '\n');
      }
    }  } catch (e) {
    nota(e.message);
    return 1;
  } finally {
    soltarTeclado();
    await nucleo?.cerrar();
  }
}
