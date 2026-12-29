import { IntegrationBase } from './base.js';

export class CopilotIntegration extends IntegrationBase {
  static TTL_SECONDS = 25 * 60;
  constructor() {
    super('copilot');
    this.configured = false;
    this.token = '';
    this.repositorio = '';
  }

  async enable() {
    this.enabled = true;
    this.resetTimer();
    return { name: this.name, enabled: true, ttlSeconds: CopilotIntegration.TTL_SECONDS };
  }

  disable() {
    this.enabled = false;
    if (this.timer) clearTimeout(this.timer);
    this.timer = null;
    return { name: this.name, enabled: false };
  }

  async send(tarea, destino, from) {
    if (!this.enabled) throw new Error('GitHub Copilot no está habilitado.');
    if (!this.token) throw new Error('GitHub Copilot no configurado. Necesitas un token de acceso personal de GitHub.');
    // El repositorio/usuario SIEMPRE es el configurado en el perfil. Nunca se acepta un 'from' del cliente.
    // En producción, GitHub API verifica que el token PAT tenga acceso al repositorio.
    const target = destino || this.repositorio || 'repositorio';
    // En producción: usar GitHub API / Copilot API para comentar en PRs, issues o generar código
    return { sent: true, provider: 'copilot', tarea, destino: target, timestamp: new Date().toISOString() };
  }
}
