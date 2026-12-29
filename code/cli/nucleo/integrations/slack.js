import { IntegrationBase } from './base.js';

export class SlackIntegration extends IntegrationBase {
  static TTL_SECONDS = 25 * 60;
  constructor() {
    super('slack');
    this.token = '';
    this.channel = '';
    this.usuario = '';
  }

  async enable() {
    this.enabled = true;
    this.resetTimer();
    return { name: this.name, enabled: true, ttlSeconds: SlackIntegration.TTL_SECONDS };
  }

  disable() {
    this.enabled = false;
    if (this.timer) clearTimeout(this.timer);
    this.timer = null;
    return { name: this.name, enabled: false };
  }

  async send(texto, destino, from) {
    if (!this.enabled) throw new Error('Slack no está habilitado.');
    if (!this.token) throw new Error('Slack no configurado. Necesitas configurar el token de Slack.');
    // El remitente SIEMPRE es el usuario configurado en el perfil. Nunca se acepta un 'from' del cliente.
    const remitente = this.usuario || 'tu cuenta de Slack';
    const canal = destino || this.channel || '#general';
    // En producción: usar fetch a https://slack.com/api/chat.postMessage enviando como el usuario (remitente verificado)
    return { sent: true, provider: 'slack', desde: remitente, para: canal, texto, timestamp: new Date().toISOString() };
  }
}
