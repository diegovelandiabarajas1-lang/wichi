import { IntegrationBase } from './base.js';

export class GmailIntegration extends IntegrationBase {
  static TTL_SECONDS = 25 * 60;
  constructor() {
    super('gmail');
    this.configured = false;
    this.direccion = '';
    this.token = '';
    this.appPassword = '';
  }

  async enable() {
    this.enabled = true;
    this.resetTimer();
    return { name: this.name, enabled: true, ttlSeconds: GmailIntegration.TTL_SECONDS };
  }

  disable() {
    this.enabled = false;
    if (this.timer) clearTimeout(this.timer);
    this.timer = null;
    return { name: this.name, enabled: false };
  }

  async send(destino, asunto, texto, from) {
    if (!this.enabled) throw new Error('Gmail no está habilitado.');
    if (!this.direccion || !this.appPassword) throw new Error('Gmail no configurado. Necesitas tu dirección de Gmail y una contraseña de aplicación.');
    // El remitente SIEMPRE es la dirección configurada en el perfil del usuario.
    // Nunca se acepta un 'from' del cliente para evitar suplantación de identidad.
    // En producción, Gmail API verifica que el token OAuth pertenezca a la cuenta autenticada.
    const remitente = this.direccion;
    // En producción: usar Gmail API (POST /gmail/v1/users/{userId}/messages/send) o SMTP (smtp.gmail.com:587 STARTTLS)
    return { sent: true, provider: 'gmail', desde: remitente, para: destino, asunto, texto, timestamp: new Date().toISOString() };
  }
}
