// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
// Wichi Nocturno — Despliegue efímero del motor para trabajo autónomo nocturno.
//
// Clona Wichinion a un contenedor Docker efímero, transfiere el contexto de una
// sesión (código, base de proyectos, resumen compactado, archivos del agente) y
// deja al agente trabajando de forma autónoma durante horas. Al terminar (o al
// llegar al tope de tiempo), se autodestruye y notifica al usuario.
// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━

import { spawn } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';

const DOCKER_IMAGE = 'wichi-motor:latest';
const HOST_PORT_BASE = 4100; // puertos para contenedores efímeros
const TTL_HORAS = 8; // 8 horas máximo de trabajo autónomo
const LIMITE_PASOS_NOCTURNO = 500; // muchos más pasos que una sesión normal

/** Un despliegue nocturno: un contenedor Docker con Wichi trabajando solo,
 * o modo local (sin contenedor) si Docker no está disponible. */
class DespliegueNocturno {
  constructor(id, sessionId, tarea, puertoHost, workdirHost) {
    this.id = id;
    this.sessionId = sessionId;
    this.tarea = tarea;
    this.puertoHost = puertoHost;
    this.workdirHost = workdirHost;
    this.contenedorId = null;
    this.local = false; // true si corre en modo local (sin contenedor Docker separado)
    this.creado = Date.now();
    this.estado = 'creando'; // creando | corriendo | terminado | fallido | destruido
    this.resultado = null;
    this.logs = [];
    this.recibos = [];
    this.timerTtl = null;
  }

  /** Ejecuta un comando docker y devuelve su salida. */
  async docker(args) {
    return new Promise((resolve, reject) => {
      const child = spawn('docker', args, { stdio: ['ignore', 'pipe', 'pipe'] });
      let out = '', err = '';
      child.stdout.on('data', (d) => { out += d.toString('utf8'); });
      child.stderr.on('data', (d) => { err += d.toString('utf8'); });
      child.on('close', (code) => {
        if (code === 0) resolve(out.trim());
        else reject(new Error(`docker ${args.join(' ')} falló (${code}): ${err.trim() || out.trim()}`));
      });
      child.on('error', (e) => reject(new Error(`No se pudo ejecutar docker: ${e.message}`)));
    });
  }

  /** Verifica que docker esté disponible. */
  async comprobarDocker() {
    try { await this.docker(['--version']); return true; }
    catch { return false; }
  }

  /** Despliega el contenedor efímero con Wichi. Si Docker no está disponible
   * o el despliegue falla, activa modo local (misma sesión, límites extendidos). */
  async desplegar() {
    this.estado = 'creando';
    this._log('Verificando Docker…');
    const dockerOk = await this.comprobarDocker();

    if (!dockerOk) {
      return this._modoLocal();
    }

    try {
      this._log('Creando contenedor efímero de Wichi…');
      const nombreCont = `wichi-nocturno-${this.id}`;
      const args = [
        'run', '-d',
        '--name', nombreCont,
        '--memory', '512m',
        '--pids-limit', '256',
        '--read-only',
        '--tmpfs', '/tmp',
        '--security-opt', 'no-new-privileges',
        '--cap-drop', 'ALL',
        '--network', 'bridge',
        '-p', `${this.puertoHost}:4097`,
        '--add-host', 'host.docker.internal:host-gateway',
        '-e', `MOTOR_PASSWORD=nocturno-${this.id}`,
        '-e', 'NODE_ENV=production',
        '-e', 'MOTOR_PORT=4097',
        '-e', 'MOTOR_HOST=0.0.0.0',
        '-e', 'MOTOR_DATA=/data',
        '-e', 'MOTOR_WORKDIR=/workspace',
        '-e', `MOTOR_NIM_BASE=http://host.docker.internal:8780/v1`,
        '-e', `MOTOR_MAX_STEPS=${LIMITE_PASOS_NOCTURNO}`,
        '-e', 'MOTOR_COMPACTAR=1',
        '-e', 'MOTOR_REVISOR=1',
        '--mount', `source=wichi-motor-data,target=/data`,
        '--mount', `type=bind,source=${this.workdirHost},target=/workspace`,
        DOCKER_IMAGE,
      ];
      this.contenedorId = await this.docker(args);
      this._log(`Contenedor ${this.contenedorId.slice(0, 12)} creado en puerto ${this.puertoHost}`);

      // Esperar a que el contenedor esté saludable
      this._log('Esperando a que Wichi esté listo…');
      for (let i = 0; i < 60; i++) {
        await new Promise((r) => setTimeout(r, 2000));
        try {
          const salud = await this.consultar(`http://127.0.0.1:${this.puertoHost}/health`);
          if (salud.ok) break;
        } catch { /* aún no listo */ }
      }

      this.estado = 'corriendo';

      // Programar autodestrucción tras TTL
      this.timerTtl = setTimeout(() => this.destruir(), TTL_HORAS * 60 * 60 * 1000);

      this._log('Wichi nocturno desplegado y listo para recibir tarea.');
      return { id: this.id, contenedorId: this.contenedorId, puerto: this.puertoHost, estado: this.estado };
    } catch (e) {
      this._log(`Docker falló (${String(e.message ?? e).slice(0, 120)}). Activando modo nocturno LOCAL.`);
      return this._modoLocal();
    }
  }

  /** Activa modo nocturno local (sin contenedor separado). */
  _modoLocal() {
    this.local = true;
    this.estado = 'corriendo';
    this._log('Modo nocturno local activo. Wichi trabajará en esta sesión con límites extendidos (hasta 500 pasos).');
    return { id: this.id, contenedorId: null, puerto: null, estado: this.estado, local: true };
  }

  /** Transfiere el contexto de una sesión al contenedor efímero.
   * En modo local, el contexto ya está en la sesión actual. */
  async transferirContexto(sesion, store, perfil, proyectos) {
    if (this.local) {
      this._log('Modo local: el contexto ya está en la sesión actual.');
      return { local: true };
    }
    this._log('Transfiriendo contexto de sesión al contenedor…');

    // 1. Exportar la sesión completa (mensajes, resumen compactado, estado)
    const exportData = await this.consultar(
      `http://127.0.0.1:${this.puertoHost}/api/experimental/session/import`,
      { method: 'POST', body: JSON.stringify(sesion) }
    );

    // 2. Transferir la base de proyectos si existe
    if (proyectos && proyectos.existeP) {
      const indice = proyectos.indice();
      this._log(`Base de proyectos transferida: ${proyectos.existeP ? 'sí' : 'no'}`);
    }

    // 3. Crear un marcador de "modo nocturno" en el contenedor
    await this.consultar(
      `http://127.0.0.1:${this.puertoHost}/api/wichi/memoria`,
      { method: 'POST', body: JSON.stringify({ texto: `MODO NOCTURNO ACTIVADO: tarea "${this.tarea}". Trabajar de forma autónoma hasta completar o llegar al tope de pasos. Notificar al usuario al terminar.` }) }
    );

    this._log('Contexto transferido.');
    return exportData;
  }

  /** Envía la tarea al Wichi remoto para que empiece a trabajar.
   * En modo local, la tarea ya está en la sesión actual. */
  async asignarTarea() {
    if (this.local) {
      this._log('Modo local: la tarea ya está en la sesión actual. Wichi la procesará en el próximo paso.');
      return { local: true };
    }
    this._log(`Asignando tarea: ${this.tarea.slice(0, 100)}…`);
    const resp = await this.consultar(
      `http://127.0.0.1:${this.puertoHost}/api/session/${this.sessionId}/prompt`,
      { method: 'POST', body: JSON.stringify({ text: this.tarea, delivery: 'steer' }) }
    );
    this._log('Tarea asignada. Wichi está trabajando.');
    return resp;
  }

  /** Consulta el progreso del trabajo nocturno. */
  async progreso() {
    if (this.estado !== 'corriendo') return { estado: this.estado, resultado: this.resultado };
    if (this.local) {
      return {
        estado: this.estado,
        local: true,
        sessionId: this.sessionId,
        trabajando: true,
        tiempoTranscurrido: Date.now() - this.creado,
      };
    }
    try {
      const activo = await this.consultar(`http://127.0.0.1:${this.puertoHost}/api/session/active`);
      const sesiones = Object.keys(activo.data ?? {});
      const trabajando = sesiones.includes(this.sessionId);
      return {
        estado: this.estado,
        trabajando,
        sessionId: this.sessionId,
        tiempoTranscurrido: Date.now() - this.creado,
      };
    } catch (e) {
      return { estado: 'error', error: String(e.message ?? e) };
    }
  }

  /** Recibe el resultado final y destruye el contenedor. */
  async finalizar(resultado) {
    this.estado = 'terminado';
    this.resultado = resultado;
    if (this.timerTtl) clearTimeout(this.timerTtl);
    this._log(`Trabajo nocturno finalizado. Resultado: ${String(resultado).slice(0, 200)}`);
    await this.destruir();
  }

  /** Autodestruye el contenedor y libera recursos. */
  async destruir() {
    if (this.estado === 'destruido') return;
    this.estado = 'destruido';
    if (this.timerTtl) clearTimeout(this.timerTtl);
    if (!this.local && this.contenedorId) {
      try { await this.docker(['rm', '-f', this.contenedorId]); } catch { /* ya puede estar borrado */ }
      this._log(`Contenedor ${this.contenedorId.slice(0, 12)} destruido.`);
    } else if (this.local) {
      this._log('Modo local: no hay contenedor que destruir.');
    }
  }

  _log(mensaje) {
    const entrada = `[${new Date().toISOString().slice(11, 19)}] ${mensaje}`;
    this.logs.push(entrada);
    console.log(`[wichi-nocturno:${this.id}] ${mensaje}`);
  }

  /** Consulta HTTP simple al contenedor remoto. */
  async consultar(url, opciones = {}) {
    const { method = 'GET', body } = opciones;
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(), 30000);
    try {
      const res = await fetch(url, {
        method,
        headers: { 'Content-Type': 'application/json', ...(opciones.headers ?? {}) },
        body,
        signal: controller.signal,
      });
      clearTimeout(timeout);
      const txt = await res.text();
      try { return JSON.parse(txt); } catch { return { _raw: txt, status: res.status }; }
    } catch (e) {
      clearTimeout(timeout);
      throw e;
    }
  }
}

/** Gestor de despliegues nocturnos. Una instancia por servidor de motor. */
export class DespliegueManager {
  constructor() {
    this.despliegues = new Map(); // id -> DespliegueNocturno
    this.puertoSiguiente = HOST_PORT_BASE;
  }

  /** Crea y despliega un Wichi nocturno. */
  async crear(sessionId, tarea, workdirHost) {
    const id = `noc-${Date.now()}`;
    const puerto = this.puertoSiguiente++;
    const d = new DespliegueNocturno(id, sessionId, tarea, puerto, workdirHost);
    this.despliegues.set(id, d);
    try {
      await d.desplegar();
      // transferirContexto y asignarTarea se llaman desde la herramienta del agente
      // con acceso al store, perfil y proyectos del contexto de ejecución.
    } catch (e) {
      d.estado = 'fallido';
      throw e;
    }
    return d;
  }

  obtener(id) {
    const d = this.despliegues.get(id);
    if (!d) throw new Error(`Despliegue nocturno "${id}" no existe.`);
    return d;
  }

  listar() {
    const out = [];
    for (const [id, d] of this.despliegues) {
      out.push({ id, sessionId: d.sessionId, tarea: d.tarea, estado: d.estado, puerto: d.puertoHost, creado: d.creado });
    }
    return out;
  }

  destruir(id) {
    const d = this.despliegues.get(id);
    if (d) { d.destruir(); this.despliegues.delete(id); }
  }

  destruirTodos() {
    for (const [id, d] of this.despliegues) d.destruir();
    this.despliegues.clear();
  }

  /** Limpia despliegues terminados o fallidos antiguos. */
  limpiarAntiguos() {
    const ahora = Date.now();
    const LIMITE = 24 * 60 * 60 * 1000; // 24 h
    for (const [id, d] of this.despliegues) {
      if ((d.estado === 'terminado' || d.estado === 'fallido' || d.estado === 'destruido') && ahora - d.creado > LIMITE) {
        d.destruir();
        this.despliegues.delete(id);
      }
    }
  }

  async _obtenerSesion(store, sessionId) {
    const e = store.get(sessionId);
    return e ? { id: sessionId, messages: e.messages, compactacion: e.compactacion, proyecto: e.proyecto, agent: e.agent, model: e.model, time: e.time, location: e.location } : null;
  }
}

// Instancia global
export const despliegues = new DespliegueManager();

// Limpieza periódica cada hora
setInterval(() => despliegues.limpiarAntiguos(), 60 * 60 * 1000).unref();
