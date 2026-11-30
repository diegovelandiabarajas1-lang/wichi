import { IntegrationBase } from './base.js';

export class KaggleIntegration extends IntegrationBase {
  static TTL_SECONDS = 25 * 60;
  constructor() {
    super('kaggle');
    this.configured = false;
    this.username = '';
    this.apiKey = '';
  }

  async enable() {
    this.enabled = true;
    this.resetTimer();
    return { name: this.name, enabled: true, ttlSeconds: KaggleIntegration.TTL_SECONDS };
  }

  disable() {
    this.enabled = false;
    if (this.timer) clearTimeout(this.timer);
    this.timer = null;
    return { name: this.name, enabled: false };
  }

  async send(consulta, destino, from) {
    if (!this.enabled) throw new Error('Kaggle no está habilitado.');
    if (!this.username || !this.apiKey) throw new Error('Kaggle no configurado. Necesitas tu usuario y API Key de Kaggle.');
    // El usuario SIEMPRE es el configurado en el perfil. Nunca se acepta un 'from' del cliente.
    // En producción, Kaggle API verifica que las credenciales (usuario + API Key) coincidan.
    const usuario = this.username;
    const target = destino || 'dataset';
    // En producción: llamar a https://www.kaggle.com/api/v1/... con autenticación Basic (usuario:apiKey)
    return { sent: true, provider: 'kaggle', consulta, destino: target, usuario, timestamp: new Date().toISOString() };
  }
}
