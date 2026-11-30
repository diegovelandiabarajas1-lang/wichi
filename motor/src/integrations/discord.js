import { IntegrationBase } from './base.js';

export class DiscordIntegration extends IntegrationBase {
  static TTL_SECONDS = 25 * 60;
  constructor() {
    super('discord');
    this.token = '';
    this.channelId = '';
    this.usuario = '';
  }

  async enable() {
    this.enabled = true;
    this.resetTimer();
    return { name: this.name, enabled: true, ttlSeconds: DiscordIntegration.TTL_SECONDS };
  }

  disable() {
    this.enabled = false;
    if (this.timer) clearTimeout(this.timer);
    this.timer = null;
    return { name: this.name, enabled: false };
  }

  async send(texto, destino, from) {
    if (!this.enabled) throw new Error('Discord no está habilitado.');
    if (!this.token) throw new Error('Discord no configurado. Necesitas configurar el token de Discord.');
    // El remitente SIEMPRE es el usuario configurado en el perfil. Nunca se acepta un 'from' del cliente.
    const remitente = this.usuario || 'tu cuenta de Discord';
    const canalId = destino || this.channelId;
    // En producción: usar Discord API POST /channels/{channel.id}/messages enviando como el usuario (remitente verificado)
    return { sent: true, provider: 'discord', desde: remitente, para: canalId, texto, timestamp: new Date().toISOString() };
  }
}
