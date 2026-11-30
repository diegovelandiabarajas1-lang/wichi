// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
// Modo Nocturno — Trabajo autónomo prolongado de Wichi.
//
// Activa un modo en el que el agente puede trabajar durante horas sin
// supervisión, con límites de pasos ampliados, compactación de contexto
// forzada, revisor escéptico siempre encendido, y notificación automática
// al usuario al terminar (vía WhatsApp, Slack, Discord, Gmail u Outlook).
// ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━

export const MODO_NOCTURNO = 'nocturno';

/** Configuración del modo nocturno para una sesión. */
export class ModoNocturno {
  constructor(sessionId, tarea, canalNotificacion, integracionNotif) {
    this.sessionId = sessionId;
    this.tarea = tarea;
    this.activado = Date.now();
    this.terminado = null;
    this.canalNotificacion = canalNotificacion; // 'whatsapp' | 'slack' | 'discord' | 'gmail' | 'outlook' | null
    this.integracionNotif = integracionNotif; // nombre de la integración a usar para notificar
    this.limitePasos = 500;
    this.compactacionForzada = true;
    this.revisorSiempre = true;
    this.recibos = [];
    this.cambiosArchivo = 0;
    this.estado = 'activo'; // activo | terminado | fallido | detenido
    this.resumenFinal = null;
  }

  marcarTerminado(resumen, recibos) {
    this.estado = 'terminado';
    this.terminado = Date.now();
    this.resumenFinal = resumen;
    this.recibos = recibos;
  }

  marcarFallido(error) {
    this.estado = 'fallido';
    this.terminado = Date.now();
    this.resumenFinal = `FALLO: ${error}`;
  }

  /** Genera el texto de notificación para enviar al usuario. */
  textoNotificacion() {
    const duracion = this.terminado ? Math.round((this.terminado - this.activado) / 1000 / 60) : 0;
    const lineas = [
      `🌙 Wichi Nocturno — Trabajo terminado`,
      `Tarea: ${this.tarea.slice(0, 120)}`,
      `Duración: ${duracion} minutos`,
      `Estado: ${this.estado}`,
      '',
    ];
    if (this.resumenFinal) lineas.push(`Resumen: ${this.resumenFinal.slice(0, 500)}`);
    if (this.recibos?.length) {
      lineas.push(`Recibos: ${this.recibos.filter((r) => r.ok).length}/${this.recibos.length} comprobaciones pasaron`);
    }
    lineas.push('');
    lineas.push('Revisa los archivos entregados y los recibos en la sesión.');
    return lineas.join('\n');
  }
}

/** Gestor de modo nocturno para todas las sesiones. */
export class ModoNocturnoManager {
  constructor() {
    this.sesiones = new Map(); // sessionId -> ModoNocturno
  }

  activar(sessionId, tarea, canalNotificacion, integracionNotif) {
    if (this.sesiones.has(sessionId)) throw new Error(`La sesión ${sessionId} ya está en modo nocturno.`);
    const m = new ModoNocturno(sessionId, tarea, canalNotificacion, integracionNotif);
    this.sesiones.set(sessionId, m);
    return m;
  }

  obtener(sessionId) {
    const m = this.sesiones.get(sessionId);
    if (!m) throw new Error(`La sesión ${sessionId} no está en modo nocturno.`);
    return m;
  }

  estaActivo(sessionId) {
    return this.sesiones.has(sessionId) && this.sesiones.get(sessionId).estado === 'activo';
  }

  listar() {
    const out = [];
    for (const [sid, m] of this.sesiones) {
      out.push({
        sessionId: sid,
        tarea: m.tarea,
        estado: m.estado,
        activado: m.activado,
        terminado: m.terminado,
        canal: m.canalNotificacion,
      });
    }
    return out;
  }

  terminar(sessionId, resumen, recibos) {
    const m = this.obtener(sessionId);
    m.marcarTerminado(resumen, recibos);
    return m;
  }

  fallar(sessionId, error) {
    const m = this.obtener(sessionId);
    m.marcarFallido(error);
    return m;
  }

  detener(sessionId) {
    const m = this.obtener(sessionId);
    m.estado = 'detenido';
    m.terminado = Date.now();
    return m;
  }

  /** Limpia sesiones nocturnas terminadas antiguas (>24h). */
  limpiarAntiguas() {
    const ahora = Date.now();
    const LIMITE = 24 * 60 * 60 * 1000;
    for (const [sid, m] of this.sesiones) {
      if ((m.estado === 'terminado' || m.estado === 'fallido' || m.estado === 'detenido') && ahora - (m.terminado || m.activado) > LIMITE) {
        this.sesiones.delete(sid);
      }
    }
  }
}

// Instancia global
export const modoNocturno = new ModoNocturnoManager();

// Limpieza periódica cada hora
setInterval(() => modoNocturno.limpiarAntiguas(), 60 * 60 * 1000).unref();
