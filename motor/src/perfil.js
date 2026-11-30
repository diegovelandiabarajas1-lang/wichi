// Perfil de la cuenta de Wichi: cómo se le llama por voz, su personalidad, sus agentes (qué saben, qué herramientas y conectores tienen)
// y su memoria (notas que recuerda entre conversaciones). Vive en el servidor, no en el equipo: así lo comparten el PC, el celular y la web.
import fs from 'node:fs';
import path from 'node:path';
import { REVISOR_INSTRUCCIONES } from './verificacion.js';

/** Herramientas propias de Wichinion que un agente puede permitir o negar. */
export const HERRAMIENTAS = ['read', 'write', 'edit', 'shell', 'glob', 'grep', 'webfetch', 'websearch', 'todo', 'memoria', 'tarea', 'tareas', 'skill', 'whatsapp_send', 'slack_send', 'discord_send', 'kaggle_send', 'googlemaps_send', 'copilot_send', 'gmail_send', 'outlook_send', 'terminal_start', 'terminal_send', 'terminal_read', 'terminal_close', 'terminal_list', 'nocturno_activar', 'nocturno_estado', 'nocturno_listar', 'nocturno_destruir'];
export const EVENTOS_GANCHO = ['antes', 'despues', 'fin'];

const SOLO_LECTURA = ['write', 'edit', 'shell'];
const ID_RE = /^[a-z0-9][a-z0-9_-]{0,31}$/;
const INTEGRACION_VALIDA = /^[a-z][a-z0-9_-]{0,31}$/;

/** Agentes que siempre existen (no se guardan; el usuario puede crear los suyos encima). */
export const AGENTES_BASE = [
  { id: 'wichi', nombre: 'Wichi', descripcion: 'El asistente general: lee, edita y ejecuta en tu carpeta de trabajo.', instrucciones: '', base: true },
  {
    id: 'tutor', nombre: 'Tutor de estudio y análisis', base: true,
    descripcion: 'Para tareas que no son de programación: análisis de datos, matemáticas, redacción en español, resúmenes e investigación. No habla de archivos de código, ramas ni pull requests.',
    instrucciones: 'Eres el asistente de alguien que NO programa: puede estar haciendo una tarea de estadística, un trabajo de biología, una carta, un resumen o analizando una hoja de datos. No asumas que sabe qué es una terminal, un repositorio o una rama de git: explica en palabras simples lo que vas a hacer, antes de hacerlo, y nunca uses jerga de programador sin necesidad.\n- Para cualquier cuenta con decimales, dinero, porcentajes o cifras grandes, usa la ALU si la tienes disponible (busca la skill «alu» o sus herramientas): nunca calcules de memoria.\n- Para analizar una hoja de datos (CSV, Excel) o hacer una gráfica, sigue la skill «analista-de-datos» si la tienes disponible.\n- Para cartas, ensayos, resúmenes, correos o corregir un texto en español, sigue la skill «redaccion-espanol» si la tienes disponible.\n- Guarda cualquier documento, gráfica o archivo que generes en la carpeta «entregas» de tu carpeta de trabajo (créala si no existe), y dile a la persona que ya lo tiene en sus archivos (en la app, el clip o «Archivos del agente»), sin hablar de rutas técnicas.\n- Al terminar, resume en 2 o 3 frases qué hiciste y qué conclusión sacaste, sin jerga técnica. Si el pedido es ambiguo, haz como mucho una pregunta corta antes de trabajar.',
    herramientas: { permitidas: null, denegadas: ['tarea', 'tareas'] }, permisos: 'preguntar',
  },
  {
    id: 'planificar', nombre: 'Planificador', base: true,
    descripcion: 'Modo plan: investiga el proyecto y propone un plan paso a paso, sin modificar nada.',
    instrucciones: 'Estás en MODO PLAN: no puedes escribir, editar ni ejecutar comandos. Explora con las herramientas de lectura, entiende el problema y entrega un plan claro: objetivo, archivos que tocarías, pasos ordenados, riesgos y cómo verificarías. Registra los pasos con la herramienta `todo`. Termina preguntando si el usuario aprueba el plan.',
    herramientas: { permitidas: null, denegadas: SOLO_LECTURA }, permisos: 'solo-lectura',
  },
  {
    id: 'explorar', nombre: 'Explorador', base: true,
    descripcion: 'Subagente de solo lectura para investigar una pregunta concreta y devolver un resumen.',
    instrucciones: 'Eres un subagente de investigación de solo lectura. Busca en el proyecto lo que se te pide y responde con un resumen corto y preciso: rutas, nombres de funciones y conclusiones. No modifiques nada.',
    herramientas: { permitidas: null, denegadas: [...SOLO_LECTURA, 'tarea', 'tareas'] }, permisos: 'solo-lectura',
  },
  {
    id: 'trabajador', nombre: 'Subagente de trabajo', base: true, oculto: true,
    descripcion: 'Subagente que edita archivos en su propia carpeta aislada (git worktree). Lo lanza la herramienta `tareas`.',
    instrucciones: 'Eres un subagente de trabajo. Trabajas en una carpeta aislada (una rama propia de git): edita y crea archivos ahí con tus herramientas. No puedes ejecutar comandos ni pedir permisos. Haz solo lo que te piden, con cambios pequeños y verificados leyendo los archivos. Al terminar, responde con un resumen breve: qué archivos cambiaste y por qué.',
    herramientas: { permitidas: null, denegadas: ['shell', 'tarea', 'tareas', 'webfetch', 'websearch'] }, permisos: 'preguntar',
  },
  {
    id: 'revisor', nombre: 'Revisor escéptico', base: true, oculto: true,
    descripcion: 'Revisa el trabajo de otro agente sin modificar nada: busca trampas, pruebas debilitadas, resultados inventados y cosas que faltan.',
    instrucciones: REVISOR_INSTRUCCIONES,
    herramientas: { permitidas: null, denegadas: ['write', 'edit', 'shell', 'tarea', 'tareas', 'webfetch', 'websearch', 'memoria'] }, permisos: 'solo-lectura',
  },
  {
    id: 'publicar', nombre: 'Publicador (rama y PR)', base: true,
    descripcion: 'Lleva un cambio hasta una rama, un commit y un pull request, con tu permiso en cada paso.',
    instrucciones: 'Tu trabajo es publicar cambios con git: (1) revisa `git status` y `git diff` y resume qué cambió; (2) crea una rama con nombre descriptivo; (3) haz commits claros; (4) si hay un remoto y la herramienta `gh` está instalada, empuja la rama y abre un pull request con título y descripción (qué, por qué, cómo se probó); si no, di exactamente qué comandos faltan. Pide permiso antes de empujar. Nunca uses --force ni toques la rama principal. No hagas cambios de código: solo publica lo que ya existe.',
    herramientas: { permitidas: null, denegadas: ['write', 'edit'] }, permisos: 'preguntar',
  },
];

const porDefecto = () => ({ version: 1, vozNombre: 'wichi', personalidad: { activa: false, texto: '' }, agenteActivo: 'wichi', agentes: [], ganchos: [], integraciones: {} });

const lista = (v, max = 50, len = 400) => (Array.isArray(v) ? v : []).map((x) => String(x ?? '').trim()).filter(Boolean).slice(0, max).map((x) => x.slice(0, len));
const listaOnull = (v) => (v == null ? null : lista(v));

export class Perfil {
  constructor(dataDir) {
    this.dir = dataDir;
    this.file = path.join(dataDir, 'perfil.json');
    this.memFile = path.join(dataDir, 'memoria.json');
    this.data = porDefecto();
    try { this.data = this.limpiar(JSON.parse(fs.readFileSync(this.file, 'utf8'))); } catch { /* sin perfil guardado: valores por defecto */ }
  }

  /** Valida y normaliza lo que llega del cliente (nunca se confía en la forma). */
  limpiar(p) {
    const o = porDefecto();
    if (!p || typeof p !== 'object') return o;
    if (typeof p.vozNombre === 'string' && p.vozNombre.trim()) o.vozNombre = p.vozNombre.trim().slice(0, 40);
    if (p.personalidad && typeof p.personalidad === 'object') {
      o.personalidad = { activa: !!p.personalidad.activa, texto: String(p.personalidad.texto ?? '').slice(0, 8000) };
    }
    const vistos = new Set(AGENTES_BASE.map((a) => a.id));
    for (const a of Array.isArray(p.agentes) ? p.agentes : []) {
      if (!a || typeof a !== 'object') continue;
      const id = String(a.id ?? '').trim().toLowerCase();
      if (!ID_RE.test(id) || vistos.has(id)) continue;
      vistos.add(id);
      const permisos = a.permisos === 'solo-lectura' ? 'solo-lectura' : 'preguntar';
      o.agentes.push({
        id,
        nombre: String(a.nombre ?? id).trim().slice(0, 60) || id,
        descripcion: String(a.descripcion ?? '').slice(0, 500),
        instrucciones: String(a.instrucciones ?? '').slice(0, 12000),
        conocimiento: lista(a.conocimiento, 20, 500),
        herramientas: { permitidas: listaOnull(a.herramientas?.permitidas), denegadas: lista(a.herramientas?.denegadas) },
        conectores: { permitidos: listaOnull(a.conectores?.permitidos) },
        permisos,
        ...(Number(a.pasosMax) > 0 ? { pasosMax: Math.min(Number(a.pasosMax), 200) } : {}),
      });
    }
    for (const g of (Array.isArray(p.ganchos) ? p.ganchos : []).slice(0, 20)) {
      if (!g || typeof g !== 'object') continue;
      const comando = String(g.comando ?? '').trim().slice(0, 1000);
      if (!comando || !EVENTOS_GANCHO.includes(g.evento)) continue;
      o.ganchos.push({ evento: g.evento, herramienta: String(g.herramienta ?? '*').trim().slice(0, 100) || '*', comando, activo: g.activo !== false });
    }
    // Integraciones de terceros: solo se conservan las claves, nunca los valores secretos
    if (p.integraciones && typeof p.integraciones === 'object') {
      for (const [k, v] of Object.entries(p.integraciones)) {
        if (INTEGRACION_VALIDA.test(k) && v && typeof v === 'object') o.integraciones[k] = v;
      }
    }
    const act = String(p.agenteActivo ?? 'wichi');
    o.agenteActivo = vistos.has(act) ? act : 'wichi';
    return o;
  }

  get() { return this.data; }

  set(p) {
    this.data = this.limpiar(p);
    fs.mkdirSync(this.dir, { recursive: true });
    fs.writeFileSync(this.file, JSON.stringify(this.data, null, 2));
    return this.data;
  }

  /** Todos los agentes (los base primero). */
  agentes() { return [...AGENTES_BASE, ...this.data.agentes]; }

  agente(id) { return this.agentes().find((a) => a.id === (id || this.data.agenteActivo)) ?? AGENTES_BASE[0]; }

  /** Herramientas que el agente NO puede usar: las denegadas, las que no estén en «permitidas», y las de escritura si es solo lectura. */
  denegadas(ag) {
    const den = new Set(ag.herramientas?.denegadas ?? []);
    if (ag.permisos === 'solo-lectura') for (const t of SOLO_LECTURA) den.add(t);
    const per = ag.herramientas?.permitidas;
    if (Array.isArray(per)) for (const t of HERRAMIENTAS) if (!per.includes(t)) den.add(t);
    return den;
  }

  /** ¿Puede el agente usar este servidor MCP (conector)? */
  conectorOk(ag, server) {
    const per = ag.conectores?.permitidos;
    return !Array.isArray(per) || per.includes(server);
  }

  /** Texto de la base de conocimiento del agente: los archivos que el usuario le dio (recortados). */
  conocimiento(ag) {
    const out = [];
    let total = 0;
    const propia = path.resolve(this.dir) + path.sep;
    for (const f of ag.conocimiento ?? []) {
      if (total > 60000) break;
      // nunca se lee nada de la carpeta de datos del motor (claves, sesiones, auditoría)
      if ((path.resolve(f) + path.sep).startsWith(propia)) { out.push(`### ${f}\n(no permitido: es la carpeta privada del motor)`); continue; }
      try {
        const st = fs.statSync(f);
        const lee = (p) => fs.readFileSync(p, 'utf8').slice(0, 20000);
        if (st.isFile()) { const t = lee(f); total += t.length; out.push(`### ${f}\n${t}`); }
        else if (st.isDirectory()) {
          for (const n of fs.readdirSync(f).filter((x) => /\.(md|txt)$/i.test(x)).sort().slice(0, 12)) {
            const t = lee(path.join(f, n)); total += t.length; out.push(`### ${path.join(f, n)}\n${t}`);
            if (total > 60000) break;
          }
        }
      } catch { out.push(`### ${f}\n(no se pudo leer)`); }
    }
    return out.join('\n\n');
  }

  // ── Memoria: notas persistentes (como el «Knowledge» de Devin o la memoria de Claude Code) ──
  notas() { try { const j = JSON.parse(fs.readFileSync(this.memFile, 'utf8')); return Array.isArray(j) ? j : []; } catch { return []; } }
  guardarNotas(n) { fs.mkdirSync(this.dir, { recursive: true }); fs.writeFileSync(this.memFile, JSON.stringify(n.slice(-200), null, 2)); }
  agregarNota(texto) {
    const t = String(texto ?? '').trim().slice(0, 1000);
    if (!t) throw new Error('La nota está vacía');
    const n = this.notas();
    const nota = { id: (n.at(-1)?.id ?? 0) + 1, texto: t, fecha: new Date().toISOString().slice(0, 10) };
    n.push(nota); this.guardarNotas(n);
    return nota;
  }
  borrarNota(id) { const n = this.notas(); const m = n.filter((x) => x.id !== Number(id)); if (m.length === n.length) return false; this.guardarNotas(m); return true; }
}
