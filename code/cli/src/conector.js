// Conector con un Wichinion (el local que arranca el CLI o el de un nodo remoto): estado, autenticación y fallos de red.
const esperar = (ms) => new Promise((r) => setTimeout(r, ms));

export class ErrorConector extends Error {
  /** tipo: 'sin-red' | 'no-autorizado' | 'bloqueado' | 'inseguro' | 'servidor' | 'tiempo' */
  constructor(tipo, mensaje) { super(mensaje); this.name = 'ErrorConector'; this.tipo = tipo; }
}

/** Sin HTTPS solo se admite este equipo, la red privada y Tailscale: la contraseña viaja en cada petición. */
export function direccionSegura(url) {
  const u = new URL(url);
  if (u.protocol === 'https:') return true;
  if (u.protocol !== 'http:') return false;
  const h = u.hostname.replace(/^\[|\]$/g, '');
  if (h === 'localhost' || h === '::1' || h.endsWith('.ts.net')) return true;
  const o = /^(\d+)\.(\d+)\.\d+\.\d+$/.exec(h);
  if (!o) return false;
  const [a, b] = [Number(o[1]), Number(o[2])];
  return a === 127 || a === 10 || (a === 192 && b === 168) || (a === 172 && b >= 16 && b <= 31) || (a === 100 && b >= 64 && b <= 127);
}

export class Conector {
  constructor({ url, usuario = 'opencode', clave, esperaMs = 10 * 60 * 1000, permitirSinCifrar = false, reintentos = 3, pausaMs = 700 }) {
    let segura;
    try { segura = direccionSegura(url); } catch { throw new ErrorConector('servidor', `Dirección no válida: ${url}`); }
    if (!segura && !permitirSinCifrar) throw new ErrorConector('inseguro', `${url} no usa HTTPS y está fuera de tu red. Usa https:// o Tailscale.`);
    this.url = url.replace(/\/+$/, '');
    this.cabecera = 'Basic ' + Buffer.from(`${usuario}:${clave ?? ''}`).toString('base64');
    Object.assign(this, { esperaMs, reintentos, pausaMs });
  }

  /** Solo se reintentan las lecturas: repetir un envío podría ejecutar dos veces la misma tarea. */
  async pedir(metodo, ruta, cuerpo, { plazoMs = 30_000 } = {}) {
    const intentos = metodo === 'GET' ? this.reintentos : 1;
    for (let i = 1; ; i++) {
      let r;
      try {
        r = await fetch(this.url + ruta, {
          method: metodo, redirect: 'error', signal: AbortSignal.timeout(plazoMs),
          headers: { authorization: this.cabecera, ...(cuerpo !== undefined ? { 'content-type': 'application/json' } : {}) },
          body: cuerpo !== undefined ? JSON.stringify(cuerpo) : undefined,
        });
      } catch (e) {
        if (i < intentos) { await esperar(this.pausaMs * i); continue; }
        throw new ErrorConector('sin-red', `No pude hablar con ${this.url} (${e.cause?.code ?? e.name}).`);
      }
      if (r.status === 401 || r.status === 403) throw new ErrorConector('no-autorizado', 'El nodo rechazó el usuario o la contraseña.');
      if (r.status === 429) throw new ErrorConector('bloqueado', 'El nodo pide esperar: demasiados intentos o ejecuciones a la vez.');
      if ([502, 503, 504].includes(r.status) && i < intentos) { await esperar(this.pausaMs * i); continue; }
      const texto = await r.text();
      let datos = null;
      try { datos = texto ? JSON.parse(texto) : null; } catch { /* no es del motor */ }
      if (!r.ok) throw new ErrorConector('servidor', datos?.message ?? `El nodo respondió con el error ${r.status}.`);
      if (texto && datos === null) throw new ErrorConector('servidor', 'Esa dirección no responde como un Wichinion.');
      return datos;
    }
  }

  async estado() {
    const t = Date.now();
    try {
      const info = await this.pedir('GET', '/api/info', undefined, { plazoMs: 8000 });
      if (info?.engine !== 'wichinion') return { estado: 'servidor', detalle: 'Responde algo que no es Wichinion.' };
      return { estado: 'conectado', version: info.engineVersion, latenciaMs: Date.now() - t };
    } catch (e) {
      if (e instanceof ErrorConector) return { estado: e.tipo, detalle: e.message };
      throw e;
    }
  }

  async crearSesion() { return (await this.pedir('POST', '/api/session', {})).data.id; }

  async mensajes(sesion) { return (await this.pedir('GET', `/api/session/${sesion}/message?limit=60&order=desc`)).data.reverse(); }

  /**
   * Envía un texto y espera la respuesta. alPermiso(peticion, parte) -> 'once' | 'reject'.
   * alTexto(trozo, nuevo), alRazonamiento(trozo, nuevo) y alHerramienta(nombre, estado, parte) informan del avance.
   */
  async enviar(texto, { sesion, archivos = [], alPermiso, alTexto, alRazonamiento, alHerramienta, senal, intervaloMs = 300 } = {}) {
    sesion ??= await this.crearSesion();
    const viejos = new Set((await this.mensajes(sesion)).map((m) => m.id));
    await this.pedir('POST', `/api/session/${sesion}/prompt`, { text: texto, ...(archivos.length ? { files: archivos } : {}) });
    const escrito = new Map();
    const avisadas = new Set();
    const contestadas = new Set();
    const limite = Date.now() + this.esperaMs;
    let respuesta = '';
    let quieto = 0;
    let cortes = 0;
    for (;;) {
      if (senal?.aborted || Date.now() > limite) {
        await this.pedir('POST', `/api/session/${sesion}/interrupt`, {}).catch(() => {});
        // Se espera a que pare de verdad, para que el siguiente mensaje no se mezcle con esta tarea.
        for (let i = 0; i < 50; i++) {
          const activos = await this.pedir('GET', '/api/session/active').catch(() => null);
          if (!activos?.data?.[sesion]) break;
          await esperar(100);
        }
        throw new ErrorConector('tiempo', senal?.aborted ? 'Cancelado.' : 'Se agotó el tiempo de espera y detuve la tarea.');
      }
      let activos, permisos, mensajes;
      try {
        activos = (await this.pedir('GET', '/api/session/active')).data;
        permisos = (await this.pedir('GET', `/api/session/${sesion}/permission`)).data;
        mensajes = await this.mensajes(sesion);
        cortes = 0;
      } catch (e) {
        if (e.tipo === 'sin-red' && ++cortes <= 3) { await esperar(2000 * cortes); continue; }
        throw e;
      }
      const nuevos = mensajes.filter((m) => !viejos.has(m.id) && m.type === 'assistant');
      const partes = [];
      for (const m of nuevos) {
        (m.content ?? []).forEach((p, i) => {
          const id = `${m.id}:${i}`;
          if ((p.type === 'text' || p.type === 'reasoning') && p.text) {
            if (p.type === 'text') partes.push(p.text);
            const antes = escrito.get(id) ?? 0;
            if (p.text.length > antes) { (p.type === 'text' ? alTexto : alRazonamiento)?.(p.text.slice(antes), antes === 0); escrito.set(id, p.text.length); }
          } else if (p.type === 'tool') {
            const clave = `${id}:${p.state?.status}`;
            if (!avisadas.has(clave)) { avisadas.add(clave); alHerramienta?.(p.name, p.state?.status, p); }
          }
        });
      }
      respuesta = partes.join('\n\n');
      // Los permisos se atienden después de mostrar lo anterior, con los datos de la herramienta que los pide.
      for (const p of permisos) {
        if (contestadas.has(p.id)) continue;
        contestadas.add(p.id);
        const parte = nuevos.flatMap((m) => m.content ?? []).find((c) => c.type === 'tool' && c.id === p.source?.id);
        const decision = (await alPermiso?.(p, parte)) === 'once' ? 'once' : 'reject';
        await this.pedir('POST', `/api/session/${sesion}/permission/${p.id}/reply`, { decision });
      }
      if (!activos[sesion] && !permisos.length) {
        const fallo = nuevos.find((m) => m.error)?.error;
        if (fallo) throw new ErrorConector('servidor', fallo.message ?? String(fallo));
        if (nuevos.length || ++quieto > 10) return { sesion, texto: respuesta };
      } else quieto = 0;
      await esperar(intervaloMs);
    }
  }
}
