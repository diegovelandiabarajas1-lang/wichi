import { IntegrationBase } from './base.js';

export class GoogleMapsIntegration extends IntegrationBase {
  static TTL_SECONDS = 25 * 60;
  constructor() {
    super('googlemaps');
    this.configured = false;
    this.apiKey = '';
  }

  async enable() {
    this.enabled = true;
    this.resetTimer();
    return { name: this.name, enabled: true, ttlSeconds: GoogleMapsIntegration.TTL_SECONDS };
  }

  disable() {
    this.enabled = false;
    if (this.timer) clearTimeout(this.timer);
    this.timer = null;
    return { name: this.name, enabled: false };
  }

  async send(ubicacion, accion, from) {
    if (!this.enabled) throw new Error('Google Maps no está habilitado.');
    if (!this.apiKey) throw new Error('Google Maps no configurado. Necesitas una API Key de Google Cloud (Maps y Places).');
    // La API Key SIEMPRE es la configurada en el perfil. Nunca se acepta un 'from' del cliente.
    // En producción, Google Cloud verifica que la API Key esté activa y vinculada al proyecto.
    const action = accion || 'consulta';
    // En producción: llamar a Google Maps Platform (Places API, Distance Matrix, Geocoding, etc.)
    return { sent: true, provider: 'googlemaps', ubicacion, accion: action, timestamp: new Date().toISOString() };
  }
}
