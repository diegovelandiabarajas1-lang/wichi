// Cliente MCP: servidores remotos (HTTP «streamable») y locales (stdio, JSON-RPC por líneas).
import fs from 'node:fs';
import path from 'node:path';
import { spawn } from 'node:child_process';
import { cleanEnv } from './safety.js';

const PROTOCOL = '2025-03-26';

class RpcBase {
  constructor() { this.nextId = 1; }
  async init() {
    const r = await this.request('initialize', { protocolVersion: PROTOCOL, capabilities: {}, clientInfo: { name: 'wichinion', version: '0.3.0' } }, 20000);
    await this.notify('notifications/initialized', {});
    return r;
  }
}

class HttpRpc extends RpcBase {
  constructor(cfg) { super(); this.url = cfg.url; this.headers = cfg.headers ?? {}; this.sid = null; }
  async post(msg, timeout, wantReply, extra) {
    const res = await fetch(this.url, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', Accept: 'application/json, text/event-stream', ...(this.sid ? { 'Mcp-Session-Id': this.sid } : {}), ...this.headers, ...(extra ?? {}) },
      body: JSON.stringify(msg),
      signal: AbortSignal.timeout(timeout),
    });
    const sid = res.headers.get('mcp-session-id');
    if (sid) this.sid = sid;
    if (!res.ok) throw new Error(`HTTP ${res.status}`);
    if (!wantReply) { await res.arrayBuffer().catch(() => {}); return null; }
    const ct = res.headers.get('content-type') || '';
    const txt = await res.text();
    if (ct.includes('text/event-stream')) {
      for (const blk of txt.split(/\n\n+/)) {
        const data = blk.split('\n').filter((l) => l.startsWith('data:')).map((l) => l.slice(5).trim()).join('');
        if (!data) continue;
        try { const j = JSON.parse(data); if (j.id === msg.id) return j; } catch { /* siguiente */ }
      }
      throw new Error('Respuesta MCP vacía');
    }
    return JSON.parse(txt);
  }
  async request(method, params, timeout = 60000, extra) {
    const id = this.nextId++;
    const j = await this.post({ jsonrpc: '2.0', id, method, params }, timeout, true, extra);
    if (j.error) throw new Error(j.error.message || 'Error MCP');
    return j.result;
  }
  async notify(method, params) { await this.post({ jsonrpc: '2.0', method, params }, 10000, false).catch(() => {}); }
  close() { if (this.sid) fetch(this.url, { method: 'DELETE', headers: { 'Mcp-Session-Id': this.sid, ...this.headers } }).catch(() => {}); }
}

class StdioRpc extends RpcBase {
  constructor(cfg, cwd) {
    super();
    const [cmd, ...args] = cfg.command;
    this.pending = new Map();
    this.buf = '';
    this.child = spawn(cmd, args, { cwd, env: { ...cleanEnv(), ...(cfg.environment ?? {}) }, stdio: ['pipe', 'pipe', 'ignore'], windowsHide: true });
    this.dead = null;
    this.child.on('error', (e) => this.fail(e));
    this.child.on('close', () => this.fail(new Error('El servidor MCP se cerró')));
    this.child.stdout.on('data', (d) => {
      this.buf += d.toString('utf8');
      let i;
      while ((i = this.buf.indexOf('\n')) >= 0) {
        const line = this.buf.slice(0, i).trim();
        this.buf = this.buf.slice(i + 1);
        if (!line) continue;
        try {
          const j = JSON.parse(line);
          const p = this.pending.get(j.id);
          if (p) { this.pending.delete(j.id); clearTimeout(p.t); j.error ? p.rej(new Error(j.error.message || 'Error MCP')) : p.res(j.result); }
        } catch { /* ruido en stdout */ }
      }
    });
  }
  fail(e) { this.dead = e; for (const [, p] of this.pending) { clearTimeout(p.t); p.rej(e); } this.pending.clear(); }
  request(method, params, timeout = 60000) {
    if (this.dead) return Promise.reject(this.dead);
    const id = this.nextId++;
    return new Promise((res, rej) => {
      const t = setTimeout(() => { this.pending.delete(id); rej(new Error('MCP: tiempo agotado')); }, timeout);
      this.pending.set(id, { res, rej, t });
      this.child.stdin.write(JSON.stringify({ jsonrpc: '2.0', id, method, params }) + '\n');
    });
  }
  async notify(method, params) { if (!this.dead) this.child.stdin.write(JSON.stringify({ jsonrpc: '2.0', method, params }) + '\n'); }
  close() { try { this.child.kill(); } catch { /* ya */ } }
}

export class Mcp {
  constructor({ dir, workdir, vault, env = {} }) {
    this.vault = vault;
    this.env = env;
    this.saludCache = new Map();
    this.locked = false;
    this.file = path.join(dir, 'mcp.json');
    // Conectores que el usuario apagó con los interruptores de la app (navegador, pantalla…): no se ofrecen al modelo. Se recuerdan entre reinicios.
    this.apagadosFile = path.join(dir, 'apagados.json');
    this.apagados = new Set();
    try { const j = JSON.parse(fs.readFileSync(this.apagadosFile, 'utf8')); if (Array.isArray(j)) this.apagados = new Set(j.filter((x) => typeof x === 'string')); } catch { /* sin archivo */ }
    this.workdir = workdir;
    this.servers = new Map(); // name → {config, status, client, tools}
    let saved = {};
    try {
      const r = vault ? vault.readJson(this.file) : { value: undefined };
      saved = r.value ?? {};
    } catch (e) { this.locked = true; console.error('[motor] ' + e.message + ' (mcp.json)'); }
    const seed = Mcp.fromFiles(workdir);
    // Escritorio virtual de Wichi (carpeta `pantalla`): MOTOR_PANTALLA_URL + MOTOR_PANTALLA_TOKEN lo declaran sin tocar archivos.
    if (env.MOTOR_PANTALLA_URL && env.MOTOR_PANTALLA_TOKEN) {
      seed.pantalla = { type: 'remote', url: env.MOTOR_PANTALLA_URL, headers: { Authorization: 'Bearer ' + env.MOTOR_PANTALLA_TOKEN }, sandbox: true, alwaysOn: true };
    }
    // «Wichi in Chrome» (puente local): MOTOR_NAVEGADOR_URL + MOTOR_NAVEGADOR_TOKEN lo declaran. Sin `sandbox`: pide permiso como cualquier herramienta externa.
    if (env.MOTOR_NAVEGADOR_URL && env.MOTOR_NAVEGADOR_TOKEN && !seed.navegador) {
      seed.navegador = { type: 'remote', url: env.MOTOR_NAVEGADOR_URL, headers: { Authorization: 'Bearer ' + env.MOTOR_NAVEGADOR_TOKEN } };
    }
    for (const [n, c] of Object.entries({ ...seed, ...saved })) this.servers.set(n, { config: c, status: { status: c.enabled === false ? 'disabled' : 'disconnected' }, tools: [] });
  }

  /** Servidores MCP declarados en `opencode.json` y `.opencode/opencode.json` de la carpeta de trabajo (`mcp.servers`; gana el segundo). */
  static fromFiles(workdir) {
    const out = {};
    for (const f of ['opencode.json', path.join('.opencode', 'opencode.json')]) {
      let j;
      try { j = JSON.parse(fs.readFileSync(path.join(workdir, f), 'utf8')); } catch { continue; }
      const sv = j?.mcp?.servers ?? j?.mcp;
      if (!sv || typeof sv !== 'object' || Array.isArray(sv)) continue;
      for (const [n, c] of Object.entries(sv)) {
        if (!/^[\w.-]{1,60}$/.test(n) || !c || typeof c !== 'object') continue;
        const type = c.type === 'remote' || (!c.type && c.url) ? 'remote' : 'local';
        if (type === 'local' ? !Array.isArray(c.command) || !c.command.length || c.command.some((x) => typeof x !== 'string') : typeof c.url !== 'string') continue;
        // `perl herramientas/alu-mcp.pl`: un argumento que es un archivo de la carpeta de trabajo se vuelve absoluto
        // (los intérpretes que cargan módulos junto al script, como perl, fallan con rutas relativas).
        const command = type === 'local' ? c.command.map((x, i) => {
          if (i === 0 || path.isAbsolute(x) || x.startsWith('-')) return x;
          const abs = path.join(workdir, x);
          // con barras normales: el perl de Git for Windows no reconoce la barra invertida como separador
          try { return fs.statSync(abs).isFile() ? abs.split(path.sep).join('/') : x; } catch { return x; }
        }) : undefined;
        out[n] = { ...c, type, ...(command ? { command } : {}) };
      }
    }
    return out;
  }

  persist() {
    const o = {};
    for (const [n, s] of this.servers) o[n] = s.config;
    if (this.locked) throw new Error('La configuración MCP está bloqueada: secreto equivocado o archivo alterado');
    this.vault.writeJson(this.file, o);
  }

  list() { return [...this.servers].map(([name, s]) => ({ name, status: s.status })); }
  has(n) { return this.servers.has(n); }
  /** Un servidor MCP «de confianza» (config.trusted=true, lo decide el dueño: p. ej. la ALU local) no marca la sesión como manchada. */
  /** Servidores que siempre mandan sus esquemas (config.alwaysOn=true). */
  alwaysOn() { return new Set([...this.servers].filter(([, s]) => s.config.alwaysOn === true).map(([n]) => n)); }
  trusted(n) { return this.servers.get(n)?.config?.trusted === true; }
  /** Servidor que corre en una máquina virtual desechable (config.sandbox=true, lo decide el dueño): sus acciones no exigen permiso EXACTO cada vez aunque la sesión esté manchada. */
  sandboxed(n) { return this.servers.get(n)?.config?.sandbox === true; }

  async put(name, config) {
    if (!/^[\w.-]{1,60}$/.test(name)) throw new Error('Nombre de servidor inválido');
    if (config?.type === 'local' ? !Array.isArray(config.command) || !config.command.length : typeof config?.url !== 'string') throw new Error('Configuración MCP inválida');
    await this.disconnect(name);
    this.servers.set(name, { config, status: { status: 'disconnected' }, tools: [] });
    this.persist();
  }

  async remove(name) {
    await this.disconnect(name);
    this.servers.delete(name);
    this.persist();
  }

  async connect(name) {
    const s = this.servers.get(name);
    if (!s) throw new Error('Servidor MCP desconocido');
    await this.disconnect(name);
    try {
      s.client = s.config.type === 'local' ? new StdioRpc(s.config, this.workdir) : new HttpRpc(s.config);
      await s.client.init();
      const r = await s.client.request('tools/list', {}, 20000);
      s.tools = (r.tools ?? []).map((t) => ({ name: t.name, description: t.description ?? '', parameters: t.inputSchema ?? { type: 'object', properties: {} } }));
      s.status = { status: 'connected' };
    } catch (e) {
      try { s.client?.close(); } catch { /* ya */ }
      s.client = null;
      s.tools = [];
      s.status = { status: 'failed', error: String(e.message ?? e).slice(0, 200) };
    }
    return s.status;
  }

  async disconnect(name) {
    const s = this.servers.get(name);
    if (!s) return;
    try { s.client?.close(); } catch { /* ya */ }
    s.client = null;
    s.tools = [];
    s.status = { status: s.config.enabled === false ? 'disabled' : 'disconnected' };
  }

  /** Herramientas de todos los servidores conectados, con nombre `servidor_herramienta`. */
  tools() {
    const out = [];
    for (const [server, s] of this.servers) for (const t of s.tools) out.push({ server, tool: t.name, name: `${server}_${t.name}`.replace(/[^\w-]/g, '_').slice(0, 64), description: `[MCP ${server}] ${t.description}`, parameters: t.parameters });
    return out;
  }

  /**
   * Servidores cuya «salud» dice que NO sirven ahora mismo. Hoy: el puente de Chrome («navegador») cuando su /health dice `extension:false`
   * (el puente está encendido pero la extensión no está conectada a Chrome): sus herramientas no se ofrecen al modelo, para que no pierda
   * tiempo ni pida permisos por algo que va a fallar. Si el /health no contesta o no tiene ese dato, se asume que sirve.
   */
  setApagado(n, apagado) {
    if (apagado) this.apagados.add(n); else this.apagados.delete(n);
    try { fs.writeFileSync(this.apagadosFile, JSON.stringify([...this.apagados])); } catch { /* solo se pierde el recuerdo */ }
  }

  async noDisponibles() {
    const ttl = Number(this.env?.MOTOR_SALUD_MS) || 4000;
    const out = new Set(this.apagados);
    await Promise.all([...this.servers].map(async ([n, s]) => {
      const url = s.config?.salud ?? (n === 'navegador' && typeof s.config?.url === 'string' ? s.config.url.replace(/\/mcp\/?$/, '/health') : null);
      if (!url) return;
      const c = this.saludCache.get(n);
      if (c && Date.now() - c.t < ttl) { if (!c.ok) out.add(n); return; }
      let ok = true;
      try { const r = await fetch(url, { signal: AbortSignal.timeout(1500) }); const j = await r.json(); if (j && j.extension === false) ok = false; } catch { ok = true; }
      this.saludCache.set(n, { t: Date.now(), ok });
      if (!ok) out.add(n);
    }));
    return out;
  }

  /** `ctx.sesion`: la conversación que llama. Solo el escritorio virtual la recibe (cabecera X-Wichi-Sesion): así cada conversación tiene su propia pantalla. */
  async call(server, tool, args, signal, ctx) {
    const s = this.servers.get(server);
    if (!s?.client) throw new Error(`El servidor MCP «${server}» no está conectado`);
    const extra = server === 'pantalla' && ctx?.sesion && /^[\w-]{1,80}$/.test(ctx.sesion) ? { 'X-Wichi-Sesion': ctx.sesion } : undefined;
    const r = await s.client.request('tools/call', { name: tool, arguments: args ?? {} }, 120000, extra);
    signal?.throwIfAborted();
    const content = (r.content ?? []).map((c) => {
      if (c.type === 'text') return { type: 'text', text: String(c.text) };
      // las capturas de pantalla viajan como imagen (el modelo las recibe si ve imágenes); el resto se resume en una nota
      if (c.type === 'image' && typeof c.data === 'string' && /^image\/(png|jpeg|webp|gif)$/.test(c.mimeType ?? '') && c.data.length < 6_000_000) return { type: 'image', mimeType: c.mimeType, data: c.data };
      return { type: 'text', text: `[${c.type}${c.mimeType ? ' ' + c.mimeType : ''}]` };
    });
    return { content: content.length ? content : [{ type: 'text', text: '(sin contenido)' }], isError: !!r.isError };
  }

  /** Al arrancar se reconectan los servidores guardados (en segundo plano, sin bloquear el arranque). */
  async connectAll() {
    await Promise.allSettled([...this.servers].filter(([, s]) => s.config.enabled !== false).map(([n]) => this.connect(n)));
    for (const [n, s] of this.servers) if (s.status.status === 'failed') console.error(`[motor] AVISO: el servidor MCP «${n}» no arrancó: ${s.status.error}. Sus herramientas no estarán disponibles.`);
  }

  /**
   * Reintenta los servidores que quedaron en «failed» (típico: el motor arrancó ANTES que el puente de Chrome o la VM, y esos servidores no existían todavía).
   * Sin esto, el agente decía «no tengo las herramientas browser_* / pantalla_*» hasta que alguien reconectaba a mano. Se llama antes de cada paso del agente;
   * cada servidor se reintenta como mucho cada `cadaMs` y la espera total se limita a `maxMs`, para no frenar a nadie si siguen caídos.
   */
  async reintentarCaidos({ cadaMs = 15000, maxMs = 4000 } = {}) {
    const ahora = Date.now();
    const caidos = [...this.servers].filter(([, s]) => s.status.status === 'failed' && s.config.enabled !== false && ahora - (s.ultimoIntento ?? 0) >= cadaMs);
    if (!caidos.length) return [];
    for (const [, s] of caidos) s.ultimoIntento = ahora;
    const intento = Promise.allSettled(caidos.map(([n]) => this.connect(n)));
    await Promise.race([intento, new Promise((r) => setTimeout(r, maxMs).unref?.())]);
    return caidos.map(([n, s]) => n).filter((n) => this.servers.get(n)?.status.status === 'connected');
  }

  async shutdown() { for (const n of this.servers.keys()) await this.disconnect(n); }
}
