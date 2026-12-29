import { IntegrationBase } from './base.js';

export class WhatsAppIntegration extends IntegrationBase {
  static TTL_SECONDS = 25 * 60;
  constructor() {
    super('whatsapp');
    this.configured = false;
    this.token = '';
    this.phoneNumber = '';
  }

  async enable() {
    this.enabled = true;
    this.resetTimer();
    return { name: this.name, enabled: true, ttlSeconds: WhatsAppIntegration.TTL_SECONDS };
  }

  disable() {
    this.enabled = false;
    if (this.timer) clearTimeout(this.timer);
    this.timer = null;
    return { name: this.name, enabled: false };
  }

  async send(texto, destino, from) {
    if (!this.enabled) throw new Error('WhatsApp no está habilitado.');
    if (!this.token) throw new Error('WhatsApp no configurado. Necesitas configurar el token de WhatsApp Business o Webhook.');
    // El remitente SIEMPRE es el número configurado en el perfil del usuario. Nunca se acepta un 'from' del cliente para evitar suplantación de identidad.
    const remitente = this.phoneNumber || 'tu número';
    // En producción: llamar a la API de WhatsApp Business / Cloud API enviando como remitente (número verificado del usuario)
    return { sent: true, provider: 'whatsapp', desde: remitente, para: destino, texto, timestamp: new Date().toISOString() };
  }
}
