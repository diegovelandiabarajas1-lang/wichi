import { IntegrationBase } from './base.js';

export class OutlookIntegration extends IntegrationBase {
  static TTL_SECONDS = 25 * 60;
  constructor() {
    super('outlook');
    this.configured = false;
    this.direccion = '';
    this.token = '';
    this.appPassword = '';
  }

  async enable() {
    this.enabled = true;
    this.resetTimer();
    return { name: this.name, enabled: true, ttlSeconds: OutlookIntegration.TTL_SECONDS };
  }

  disable() {
    this.enabled = false;
    if (this.timer) clearTimeout(this.timer);
    this.timer = null;
    return { name: this.name, enabled: false };
  }

  async send(destino, asunto, texto, from) {
    if (!this.enabled) throw new Error('Outlook no está habilitado.');
    if (!this.direccion || (!this.token && !this.appPassword)) throw new Error('Outlook no configurado. Necesitas tu dirección de Outlook y un token de Microsoft Graph o contraseña de aplicación.');
    // El remitente SIEMPRE es la dirección configurada en el perfil del usuario.
    // Nunca se acepta un 'from' del cliente para evitar suplantación de identidad.
    // En producción, Microsoft Graph verifica que el token OAuth pertenezca a la cuenta autenticada.
    const remitente = this.direccion;
    // En producción: usar Microsoft Graph API (POST /me/sendMail) o SMTP (smtp.office365.com:587)
    return { sent: true, provider: 'outlook', desde: remitente, para: destino, asunto, texto, timestamp: new Date().toISOString() };
  }
}
