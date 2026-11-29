// Equipo de agentes («telaraña» en estrella): un ORQUESTADOR lanza hasta 5 miembros (cada uno con su personalidad, su contexto y su tarea) y
// TODO pasa por él: los miembros no se hablan entre sí; si uno necesita algo de otro se lo pide al orquestador, que evalúa y aprueba o rechaza.
//  · Se activa por conversación (PATCH /api/session/{id} {equipo:true}); apagado por defecto: un equipo gasta bastantes más tokens que un solo agente.
//  · Lo trivial (un miembro avisa «terminé») llega al orquestador como dato, sin ronda de evaluación; solo las peticiones entre miembros se evalúan.
//  · Límites: 5 miembros, 3 trabajando a la vez (el resto espera en cola), un tope de rondas de mediación y un tope de tokens del equipo.
//  · Los miembros heredan el modo (Plan/Build/Auto) del orquestador y nunca lo amplían: no piden permisos (nadie los vería), y solo editan su «zona».
import { ToolError } from './tools.js';

export const MAX_MIEMBROS = 5;
export const MAX_VM = 3;
const NOMBRE_RE = /^[\p{L}\p{N}][\p{L}\p{N} _.-]{0,29}$/u;
const clave = (n) => String(n ?? '').trim().toLowerCase();
const cortar = (t, n) => { t = String(t ?? ''); return t.length > n ? t.slice(0, n) + '…' : t; };

export const NOMBRES_ORQ = ['equipo_lanzar', 'equipo_esperar', 'equipo_responder', 'equipo_enviar'];
export const NOMBRES_MIEMBRO = ['pedir_a_equipo'];
export const NOMBRES_EQUIPO = new Set([...NOMBRES_ORQ, ...NOMBRES_MIEMBRO]);

const miembroSpec = {
  type: 'object',
  properties: {
    nombre: { type: 'string', description: 'Nombre corto y único (p. ej. «Karen»)' },
    rol: { type: 'string', description: 'Su especialidad (p. ej. «Diseño de interfaz»)' },
    agente: { type: 'string', description: 'Id de un agente del perfil del usuario cuya personalidad y herramientas usa (opcional)' },
    personalidad: { type: 'string', description: 'Cómo trabaja y qué estilo tiene (opcional)' },
    tarea: { type: 'string', description: 'Su tarea completa: objetivo, contexto, qué debe devolver y qué NO debe hacer. No ve esta conversación ni las de los demás.' },
    zona: { type: 'array', items: { type: 'string' }, description: 'Rutas relativas (con * si hace falta, p. ej. «web/*») donde puede crear y editar. Sin zona solo lee. Reparte zonas que no se pisen.' },
    vm: { type: 'boolean', description: 'true: tiene su propia pantalla del escritorio virtual (máximo 3 miembros)' },
  },
  required: ['nombre', 'tarea'],
};

export const EQUIPO_TOOLS = {
  equipo_lanzar: {
    name: 'equipo_lanzar',
    description: 'Crea y arranca miembros del equipo (hasta 5 en total, 3 trabajando a la vez; los demás esperan turno). Cada uno trabaja en paralelo con su propio contexto. Vuelve enseguida con la lista; luego usa equipo_esperar.',
    parameters: { type: 'object', properties: { miembros: { type: 'array', items: miembroSpec } }, required: ['miembros'] },
  },
  equipo_esperar: {
    name: 'equipo_esperar',
    description: 'Espera novedades del equipo: peticiones de un miembro a otro (que debes evaluar con equipo_responder), preguntas para ti, fallos y, cuando ya no queda nadie trabajando, los informes finales. Los avisos de «terminé» no necesitan evaluación.',
    parameters: { type: 'object', properties: { segundos: { type: 'number', description: 'Máximo a esperar (por defecto 120, tope 600). 0 = solo ver el estado.' }, hasta_primero: { type: 'boolean', description: 'true: vuelve también cuando termine el primer miembro, sin esperar al resto' } } },
  },
  equipo_responder: {
    name: 'equipo_responder',
    description: 'Evalúa una petición o pregunta de un miembro. «aprobar» entrega su mensaje (o el tuyo, si lo reescribes en `mensaje`) al destinatario, que responde; si era una pregunta para ti, `mensaje` es tu respuesta. «rechazar» le dice que no, con tu motivo. Aprueba solo lo que sirva a la tarea y respete las zonas de cada uno.',
    parameters: { type: 'object', properties: { id: { type: 'string', description: 'Id de la petición (p1, p2…)' }, decision: { type: 'string', enum: ['aprobar', 'rechazar'] }, mensaje: { type: 'string' } }, required: ['id', 'decision'] },
  },
  equipo_enviar: {
    name: 'equipo_enviar',
    description: 'Manda una instrucción nueva a un miembro (por ejemplo corregir su trabajo o darle la siguiente tarea). Si ya terminó, vuelve a trabajar; si está trabajando, la recibe en su siguiente paso.',
    parameters: { type: 'object', properties: { para: { type: 'string', description: 'Nombre del miembro' }, mensaje: { type: 'string' } }, required: ['para', 'mensaje'] },
  },
  pedir_a_equipo: {
    name: 'pedir_a_equipo',
    description: 'Pide algo a otro miembro del equipo o hazle una pregunta al orquestador (para: «orquestador»). La petición pasa por el orquestador, que la evalúa; recibes la respuesta del destinatario o su rechazo. Úsala solo cuando de verdad necesites algo ajeno a tu zona.',
    parameters: { type: 'object', properties: { para: { type: 'string', description: 'Nombre del miembro, o «orquestador»' }, mensaje: { type: 'string', description: 'Qué necesitas, con el contexto completo (el destinatario no ve tu conversación)' } }, required: ['para', 'mensaje'] },
  },
};

export const GUIA_ORQUESTADOR = `## Eres el ORQUESTADOR de un equipo de agentes
El usuario activó el modo Equipo. Úsalo SOLO si el proyecto es complejo y se divide en partes que se pueden hacer en paralelo; si no, hazlo tú solo (un equipo gasta muchos más tokens).
- Reparte con equipo_lanzar: hasta 5 miembros, cada uno con nombre, rol, tarea COMPLETA (objetivo, contexto, qué devolver, qué NO hacer), y una zona de archivos propia que no se pise con la de otro. Solo 3 trabajan a la vez y solo 3 pueden tener escritorio virtual (vm).
- Después llama a equipo_esperar. Todo pasa por ti: los miembros no se hablan; si uno pide algo a otro te llega una petición y la evalúas con equipo_responder (aprobar o rechazar, con motivo). Lo trivial («terminé») no hace falta evaluarlo.
- Cuando un miembro entregue, VERIFICA su resultado (lee los archivos, comprueba) antes de darlo por bueno; si falla, corrígelo con equipo_enviar.
- Hay un tope de rondas de mediación y de tokens: no los gastes en conversación inútil. Cuando todo esté hecho, responde al usuario con un resumen claro de lo que hizo cada miembro.
- Los permisos y el modo (Plan/Build/Auto) del equipo son los tuyos: no pueden más que tú.`;

export const guiaMiembro = (m) => `## Eres «${m.nombre}», miembro de un equipo de agentes${m.rol ? ' (' + m.rol + ')' : ''}
${m.personalidad ? m.personalidad + '\n' : ''}Un orquestador te asignó una tarea. No hablas con el usuario: tu último mensaje es tu informe para el orquestador (qué hiciste, qué archivos tocaste, qué falta).
- ${m.zona?.length ? 'Solo puedes crear y editar dentro de tu zona: ' + m.zona.join(', ') + '. Fuera de ella solo lees.' : 'No tienes zona de escritura: solo lees e investigas.'}
- No puedes pedir permisos. Si necesitas algo de otro miembro o una decisión, usa pedir_a_equipo (la evalúa el orquestador); no esperes respuestas largas.
- ${m.vm ? 'Tienes tu propia pantalla del escritorio virtual (herramientas pantalla_*), distinta de las de los demás.' : 'No tienes escritorio virtual.'}
- Sé directo y termina cuando cumplas tu tarea.`;

/** Un equipo por conversación raíz (en memoria; los miembros son sesiones hijas que sí se guardan). */
export class Equipos {
  constructor(runner) {
    this.r = runner;
    this.mapa = new Map();
  }
  get cfg() { return this.r.cfg.env ?? {}; }
  limites() {
    return {
      concurrencia: Math.max(1, Number(this.cfg.MOTOR_EQUIPO_CONCURRENCIA) || 3),
      rondas: Math.max(1, Number(this.cfg.MOTOR_EQUIPO_RONDAS) || 8),
      tokens: Math.max(1000, Number(this.cfg.MOTOR_EQUIPO_TOKENS) || 600000),
    };
  }

  equipo(rootId, crear = true) {
    let t = this.mapa.get(rootId);
    if (!t && crear) {
      t = { rootId, miembros: new Map(), peticiones: new Map(), eventos: [], esperas: [], cola: [], corriendo: 0, rondas: 0, seq: 0, limite: false, concurrencia: this.limites().concurrencia, rondasMax: this.limites().rondas, tokensMax: this.limites().tokens };
      this.mapa.set(rootId, t);
    }
    return t;
  }

  tokensDe(t) {
    let n = 0;
    for (const m of t.miembros.values()) { const k = this.r.store.get(m.sessionID)?.session.tokens; if (k) n += (k.input ?? 0) + (k.output ?? 0) + (k.reasoning ?? 0); }
    return n;
  }

  /** Estado para los clientes (panel del equipo). */
  snapshot(rootId) {
    const t = this.equipo(rootId, false);
    const root = this.r.store.get(rootId)?.session;
    const base = { activo: !!root?.equipo, miembros: [], rondas: 0, maxRondas: this.limites().rondas, tokens: 0, maxTokens: this.limites().tokens, concurrencia: this.limites().concurrencia, pendientes: [], limite: false };
    if (!t) return base;
    return {
      ...base, rondas: t.rondas, maxRondas: t.rondasMax, maxTokens: t.tokensMax, concurrencia: t.concurrencia, limite: t.limite,
      tokens: this.tokensDe(t),
      miembros: [...t.miembros.values()].map((m) => ({ nombre: m.nombre, rol: m.rol, agente: m.agente, sessionID: m.sessionID, estado: m.estado, vm: !!m.vm, zona: m.zona ?? [], tokens: (() => { const k = this.r.store.get(m.sessionID)?.session.tokens; return k ? (k.input ?? 0) + (k.output ?? 0) + (k.reasoning ?? 0) : 0; })() })),
      pendientes: [...t.peticiones.values()].filter((p) => p.estado === 'pendiente').map((p) => ({ id: p.id, de: p.de, para: p.para, tipo: p.tipo })),
    };
  }
  avisar(t) {
    this.r.bus.emit('session.team.updated', { sessionID: t.rootId, equipo: this.snapshot(t.rootId) }, {});
    const ws = t.esperas.splice(0); for (const w of ws) w();
  }

  // ───────────── Herramientas del orquestador ─────────────
  async exec(nombre, s, run, input) {
    if (nombre === 'pedir_a_equipo') return this.pedir(s, run, input);
    if (!s.equipo || s.parentID) throw new ToolError('El modo Equipo no está activado en esta conversación.');
    if (s.modo === 'plan') throw new ToolError('MODO PLAN: no se pueden lanzar agentes del equipo en una conversación de solo lectura.');
    const t = this.equipo(s.id);
    if (nombre === 'equipo_lanzar') return this.lanzar(t, s, input);
    if (nombre === 'equipo_esperar') return this.esperar(t, run, input);
    if (nombre === 'equipo_responder') return this.responder(t, input);
    if (nombre === 'equipo_enviar') return this.enviar(t, input);
    throw new ToolError('Herramienta de equipo desconocida: ' + nombre);
  }

  lanzar(t, s, input) {
    const lista = Array.isArray(input.miembros) ? input.miembros.filter((x) => x && typeof x === 'object') : [];
    if (!lista.length) throw new ToolError('«miembros» debe ser una lista con al menos un miembro');
    if (t.miembros.size + lista.length > MAX_MIEMBROS) throw new ToolError(`Un equipo tiene como máximo ${MAX_MIEMBROS} miembros (ya hay ${t.miembros.size}).`);
    const visto = new Set(t.miembros.keys());
    let vms = [...t.miembros.values()].filter((m) => m.vm).length;
    const pantalla = this.r.mcp.tools().some((x) => x.server === 'pantalla');
    for (const x of lista) {
      const nombre = String(x.nombre ?? '').trim();
      if (!NOMBRE_RE.test(nombre) || clave(nombre) === 'orquestador') throw new ToolError(`Nombre de miembro inválido: «${nombre}» (usa letras, números o espacios, hasta 30)`);
      if (visto.has(clave(nombre))) throw new ToolError(`Ya hay un miembro llamado «${nombre}»`);
      visto.add(clave(nombre));
      if (!String(x.tarea ?? '').trim()) throw new ToolError(`A «${nombre}» le falta la tarea`);
      if (x.vm === true && ++vms > MAX_VM) throw new ToolError(`Solo ${MAX_VM} miembros pueden tener escritorio virtual a la vez.`);
    }
    const avisos = [];
    for (const x of lista) {
      const nombre = String(x.nombre).trim();
      const agentes = this.r.perfil?.agentes() ?? [];
      let agente = String(x.agente ?? '').trim();
      if (agente && !agentes.some((a) => a.id === agente)) { avisos.push(`«${nombre}»: no existe el agente «${agente}»; usa el general.`); agente = ''; }
      const vm = x.vm === true && pantalla;
      if (x.vm === true && !pantalla) avisos.push(`«${nombre}»: el escritorio virtual no está disponible; trabaja sin él.`);
      const zona = (Array.isArray(x.zona) ? x.zona : []).map((z) => String(z).trim().replace(/^\.?\/+/, '')).filter((z) => z && !z.includes('..')).slice(0, 12);
      const m = { nombre, rol: cortar(x.rol, 80), personalidad: cortar(x.personalidad, 1500), agente: agente || 'wichi', vm, zona, tarea: String(x.tarea).trim(), estado: 'en-cola', sessionID: '' };
      this.crearSesion(t, s, m);
      t.miembros.set(clave(nombre), m);
      t.cola.push(m);
    }
    this.avanzar(t);
    this.avisar(t);
    return `Equipo lanzado (${t.miembros.size}/${MAX_MIEMBROS}). ${this.resumenEstado(t)}${avisos.length ? '\nAvisos: ' + avisos.join(' ') : ''}\nSigue con equipo_esperar.`;
  }

  crearSesion(t, root, m) {
    const r = this.r;
    const child = r.store.create({ parentID: root.id, ...(root.modo ? { modo: root.modo } : {}), agent: m.agente, model: { ...root.model }, directory: root.location?.directory, projectID: r.cfg.projectID, metadata: { subagente: m.nombre, equipo: true } });
    child.sinPreguntas = true;
    child.equipoDe = root.id;
    child.equipoNombre = m.nombre; child.equipoRol = m.rol; child.equipoPers = m.personalidad; child.equipoVm = m.vm; child.zona = m.zona;
    if (m.vm) child.pantallaId = child.id;
    child.permissions = [...(root.permissions ?? []), ...m.zona.map((z) => ({ action: 'edit', resource: z, effect: 'allow' })), ...(m.vm ? [{ action: 'mcp', resource: 'pantalla/*', effect: 'allow' }] : [])];
    child.title = `Equipo: ${m.nombre}${m.rol ? ' · ' + m.rol : ''}`;
    r.store.save(child.id);
    r.bus.emit('session.created', { sessionID: child.id, slug: child.id.slice(-8).toLowerCase(), projectID: child.projectID, location: child.location, subpath: '', model: { id: child.model.id, providerID: child.model.providerID } }, { location: child.location });
    m.sessionID = child.id;
  }

  /** Arranca miembros de la cola mientras haya hueco (concurrencia). */
  avanzar(t) {
    while (!t.limite && t.corriendo < t.concurrencia && t.cola.length) {
      const m = t.cola.shift();
      this.iniciar(t, m, m.tarea);
    }
  }
  iniciar(t, m, texto) {
    const child = this.r.store.get(m.sessionID)?.session;
    if (!child) return;
    if (m.estado !== 'trabajando') t.corriendo++;
    m.estado = 'trabajando';
    this.r.prompt(child, { text: texto });
    this.vigilar(t, m);
  }
  vigilar(t, m) {
    if (m.vigilando) return;
    const p = this.r.active.get(m.sessionID)?.promise;
    if (!p) return;
    m.vigilando = true;
    p.then(() => { m.vigilando = false; this.terminado(t, m); });
  }

  ultimoTexto(sid) {
    const msgs = this.r.store.get(sid)?.messages ?? [];
    return msgs.filter((x) => x.type === 'assistant').flatMap((x) => (x.content ?? []).filter((p) => p.type === 'text').map((p) => p.text)).at(-1)?.trim() ?? '';
  }

  terminado(t, m) {
    const child = this.r.store.get(m.sessionID)?.session;
    const outcome = child?.outcome ?? 'failed';
    const texto = this.ultimoTexto(m.sessionID);
    if (m.estado === 'trabajando') t.corriendo = Math.max(0, t.corriendo - 1);
    m.estado = outcome === 'succeeded' ? 'listo' : outcome === 'interrupted' ? 'detenido' : 'fallo';
    m.resumen = cortar(texto, 4000);
    const pet = m.entrega; m.entrega = null;
    if (pet && pet.estado === 'entregada') {
      pet.estado = 'cerrada';
      if (m.estado === 'listo' && texto) pet.resolve(`Respuesta de ${m.nombre}:\n${cortar(texto, 4000)}`);
      else pet.resolve(`${m.nombre} no pudo responder (${m.estado}).`);
    } else {
      t.eventos.push({ tipo: m.estado === 'listo' ? 'terminado' : m.estado === 'detenido' ? 'detenido' : 'fallo', nombre: m.nombre, texto: m.resumen, error: outcome === 'failed' ? child?.error ?? '' : '' });
    }
    this.revisarLimites(t);
    this.avanzar(t);
    this.avisar(t);
  }

  revisarLimites(t) {
    if (t.limite) return;
    const n = this.tokensDe(t);
    if (n > t.tokensMax) {
      t.limite = true;
      t.eventos.push({ tipo: 'limite', texto: `Se superó el tope de tokens del equipo (${n} > ${t.tokensMax}). Se detuvo a los miembros; resume con lo que hay.` });
      this.detenerMiembros(t, 'Tope de tokens del equipo');
    }
  }
  detenerMiembros(t, motivo) {
    for (const m of t.miembros.values()) if (m.estado === 'trabajando' || m.estado === 'esperando') this.r.interrupt(m.sessionID);
    for (const m of t.cola.splice(0)) m.estado = 'detenido';
    for (const p of t.peticiones.values()) if (p.estado === 'pendiente' || p.estado === 'entregada') { p.estado = 'cerrada'; p.reject(new ToolError(motivo)); }
  }
  /** El orquestador terminó o se apagó el modo: se detiene a los miembros que sigan trabajando. */
  cerrar(rootId, motivo = 'El orquestador terminó') {
    const t = this.equipo(rootId, false);
    if (!t) return;
    this.detenerMiembros(t, motivo);
    this.avisar(t);
  }
  olvidar(rootId) {
    const t = this.equipo(rootId, false);
    if (!t) return;
    this.detenerMiembros(t, 'Conversación borrada');
    clearInterval(t.reloj);
    this.mapa.delete(rootId);
  }

  resumenEstado(t) {
    const lineas = [...t.miembros.values()].map((m) => `- ${m.nombre}${m.rol ? ' (' + m.rol + ')' : ''}: ${m.estado}${m.vm ? ' · VM' : ''}${m.zona.length ? ' · zona ' + m.zona.join(', ') : ' · solo lectura'}`);
    return `\nMiembros:\n${lineas.join('\n') || '(ninguno)'}\nRondas de mediación ${t.rondas}/${t.rondasMax} · tokens del equipo ${this.tokensDe(t)}/${t.tokensMax}`;
  }

  async esperar(t, run, input) {
    const max = Math.min(600, Math.max(0, Number(input.segundos ?? 120)));
    const hasta = input.hasta_primero === true;
    const quieto = () => ![...t.miembros.values()].some((m) => m.estado === 'trabajando' || m.estado === 'en-cola' || m.estado === 'esperando') && ![...t.peticiones.values()].some((p) => p.estado === 'pendiente');
    const listo = () => t.eventos.some((e) => e.tipo === 'peticion' || e.tipo === 'pregunta' || e.tipo === 'fallo' || e.tipo === 'limite' || (hasta && e.tipo === 'terminado')) || quieto();
    const fin = Date.now() + max * 1000;
    if (!t.reloj) { t.reloj = setInterval(() => this.revisarLimites(t), 4000); t.reloj.unref?.(); }
    while (max > 0 && !listo() && Date.now() < fin) {
      await new Promise((res) => {
        const w = () => { clearTimeout(tm); run.abort.signal.removeEventListener('abort', w); res(); };
        const tm = setTimeout(w, Math.max(50, fin - Date.now()));
        t.esperas.push(w);
        run.abort.signal.addEventListener('abort', w, { once: true });
      });
      if (run.abort.signal.aborted) break;
    }
    if (quieto()) { clearInterval(t.reloj); t.reloj = null; }
    const evs = t.eventos.splice(0);
    const partes = evs.map((e) => {
      if (e.tipo === 'peticion') return `- [PETICIÓN ${e.id}] ${e.de} → ${e.para}: «${cortar(e.texto, 1500)}»  (evalúala con equipo_responder id=${e.id})`;
      if (e.tipo === 'pregunta') return `- [PREGUNTA ${e.id}] ${e.de} → orquestador: «${cortar(e.texto, 1500)}»  (respóndela con equipo_responder id=${e.id}, decision=aprobar y tu respuesta en mensaje)`;
      if (e.tipo === 'terminado') return `- [TERMINÓ] ${e.nombre}: ${cortar(e.texto, 2500) || '(sin informe)'}`;
      if (e.tipo === 'detenido') return `- [DETENIDO] ${e.nombre}${e.texto ? ': ' + cortar(e.texto, 800) : ''}`;
      if (e.tipo === 'fallo') return `- [FALLÓ] ${e.nombre}${e.error?.message ? ': ' + e.error.message : ''}${e.texto ? ' — ' + cortar(e.texto, 800) : ''}`;
      return `- [LÍMITE] ${e.texto}`;
    });
    return `${partes.length ? 'Novedades:\n' + partes.join('\n') : max === 0 ? 'Sin novedades nuevas.' : 'Sin novedades (se agotó la espera).'}\n${this.resumenEstado(t)}${quieto() ? '\nNadie está trabajando ahora.' : ''}`;
  }

  responder(t, input) {
    this.revisarLimites(t);
    const p = t.peticiones.get(String(input.id ?? '').trim());
    if (!p || p.estado !== 'pendiente') throw new ToolError(`No hay una petición pendiente «${input.id}».`);
    const mensaje = String(input.mensaje ?? '').trim();
    const dec = String(input.decision ?? '');
    if (!['aprobar', 'rechazar'].includes(dec)) throw new ToolError('«decision» debe ser aprobar o rechazar');
    const de = t.miembros.get(clave(p.de));
    const reanudar = () => { if (de && de.estado === 'esperando') de.estado = 'trabajando'; };
    if (dec === 'rechazar') {
      p.estado = 'cerrada'; reanudar();
      p.resolve(`El orquestador rechazó tu petición${mensaje ? ': ' + mensaje : '.'}`);
      this.avisar(t);
      return `Rechazada la petición ${p.id} de ${p.de}.`;
    }
    if (p.tipo === 'pregunta') {
      p.estado = 'cerrada'; reanudar();
      p.resolve(`Respuesta del orquestador: ${mensaje || '(sin comentarios)'}`);
      this.avisar(t);
      return `Respondida la pregunta ${p.id} de ${p.de}.`;
    }
    const dest = t.miembros.get(clave(p.para));
    if (!dest) { p.estado = 'cerrada'; reanudar(); p.resolve(`No existe el miembro «${p.para}».`); throw new ToolError(`No existe el miembro «${p.para}».`); }
    if (t.rondas >= t.rondasMax) { p.estado = 'cerrada'; reanudar(); p.resolve('Se agotaron las rondas de mediación del equipo.'); throw new ToolError(`Se agotaron las rondas de mediación (${t.rondasMax}). Resuelve el resto tú.`); }
    if (dest.estado === 'esperando' || dest.estado === 'en-cola') { p.estado = 'cerrada'; reanudar(); p.resolve(`${dest.nombre} no puede atender ahora (${dest.estado}).`); throw new ToolError(`${dest.nombre} no puede atender ahora (${dest.estado}); la petición se devolvió a ${p.de}.`); }
    t.rondas++;
    p.estado = 'entregada';
    dest.entrega = p;
    this.mandar(t, dest, `De parte de «${p.de}» (aprobado por el orquestador): ${mensaje || p.texto}\nResponde de forma breve y concreta a lo que pide.`);
    this.avisar(t);
    return `Petición ${p.id} aprobada y entregada a ${dest.nombre}. Cuando responda, ${p.de} recibirá su respuesta. (Ronda ${t.rondas}/${t.rondasMax})`;
  }

  /** Entrega un mensaje a un miembro (lo despierta si ya había terminado). */
  mandar(t, m, texto) {
    const child = this.r.store.get(m.sessionID)?.session;
    if (!child) throw new ToolError(`La sesión de «${m.nombre}» ya no existe.`);
    if (this.r.active.has(m.sessionID)) { this.r.prompt(child, { text: texto }); this.vigilar(t, m); if (m.estado !== 'trabajando') { m.estado = 'trabajando'; t.corriendo++; } }
    else this.iniciar(t, m, texto);
  }

  enviar(t, input) {
    const m = t.miembros.get(clave(input.para));
    if (!m) throw new ToolError(`No existe el miembro «${input.para}». Hay: ${[...t.miembros.values()].map((x) => x.nombre).join(', ') || 'ninguno'}`);
    const msg = String(input.mensaje ?? '').trim();
    if (!msg) throw new ToolError('Falta el mensaje');
    if (m.estado === 'esperando') throw new ToolError(`${m.nombre} está esperando una respuesta; vuelve a intentarlo luego.`);
    if (m.estado === 'en-cola') { m.tarea += '\n\nInstrucción nueva del orquestador: ' + msg; return `${m.nombre} aún no empezó; la instrucción se sumó a su tarea.`; }
    if (t.limite) throw new ToolError('Se superó el tope de tokens del equipo: no se pueden dar más instrucciones.');
    this.mandar(t, m, 'Instrucción del orquestador: ' + msg);
    this.avisar(t);
    return `Enviado a ${m.nombre}.`;
  }

  // ───────────── Herramienta de los miembros ─────────────
  async pedir(s, run, input) {
    const t = this.equipo(s.equipoDe, false);
    const m = t && [...t.miembros.values()].find((x) => x.sessionID === s.id);
    if (!t || !m) throw new ToolError('No formas parte de un equipo activo.');
    this.revisarLimites(t);
    if (t.limite) throw new ToolError('El equipo alcanzó su tope de tokens: termina con lo que tienes.');
    const para = String(input.para ?? '').trim();
    const texto = String(input.mensaje ?? '').trim();
    if (!para || !texto) throw new ToolError('Faltan «para» y «mensaje»');
    const aOrq = clave(para) === 'orquestador';
    if (!aOrq) {
      const dest = t.miembros.get(clave(para));
      if (!dest) throw new ToolError(`No existe el miembro «${para}». Hay: ${[...t.miembros.values()].filter((x) => x !== m).map((x) => x.nombre).join(', ') || 'ninguno'}, o «orquestador».`);
      if (dest === m) throw new ToolError('No puedes pedírtelo a ti mismo.');
      if (dest.estado === 'esperando') throw new ToolError(`${dest.nombre} está esperando una respuesta y no puede atenderte ahora.`);
    }
    if (t.rondas >= t.rondasMax) throw new ToolError(`Se agotaron las rondas de mediación del equipo (${t.rondasMax}). Resuélvelo con lo que tienes o termina.`);
    const id = 'p' + (++t.seq);
    const pet = { id, de: m.nombre, para: aOrq ? 'orquestador' : t.miembros.get(clave(para)).nombre, tipo: aOrq ? 'pregunta' : 'peticion', texto, estado: 'pendiente' };
    const prom = new Promise((resolve, reject) => { pet.resolve = resolve; pet.reject = reject; });
    t.peticiones.set(id, pet);
    m.estado = 'esperando';
    t.eventos.push({ tipo: pet.tipo, id, de: pet.de, para: pet.para, texto });
    this.avisar(t);
    const tope = setTimeout(() => { if (pet.estado !== 'cerrada') { pet.estado = 'cerrada'; if (m.estado === 'esperando') m.estado = 'trabajando'; pet.reject(new ToolError('El orquestador no respondió a tiempo.')); } }, 10 * 60 * 1000);
    tope.unref?.();
    const onAbort = () => { if (pet.estado !== 'cerrada') { pet.estado = 'cerrada'; pet.reject(new ToolError('Interrumpido')); } };
    run.abort.signal.addEventListener('abort', onAbort, { once: true });
    try {
      const r = await prom;
      if (m.estado === 'esperando') m.estado = 'trabajando';
      return r;
    } finally {
      clearTimeout(tope);
      run.abort.signal.removeEventListener('abort', onAbort);
      if (m.estado === 'esperando') m.estado = 'trabajando';
      this.avisar(t);
    }
  }
}
