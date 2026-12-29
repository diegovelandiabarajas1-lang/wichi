import { IntegrationBase } from './base.js';
import { WhatsAppIntegration } from './whatsapp.js';
import { SlackIntegration } from './slack.js';
import { DiscordIntegration } from './discord.js';
import { KaggleIntegration } from './kaggle.js';
import { GoogleMapsIntegration } from './googlemaps.js';
import { CopilotIntegration } from './copilot.js';
import { GmailIntegration } from './gmail.js';
import { OutlookIntegration } from './outlook.js';

export class IntegrationManager {
  constructor() {
    this.integrations = new Map();
    this.register('whatsapp', new WhatsAppIntegration());
    this.register('slack', new SlackIntegration());
    this.register('discord', new DiscordIntegration());
    this.register('kaggle', new KaggleIntegration());
    this.register('googlemaps', new GoogleMapsIntegration());
    this.register('copilot', new CopilotIntegration());
    this.register('gmail', new GmailIntegration());
    this.register('outlook', new OutlookIntegration());
  }

  register(name, integration) {
    this.integrations.set(name, integration);
  }

  get(name) {
    return this.integrations.get(name);
  }

  list() {
    const out = {};
    for (const [name, inst] of this.integrations) {
      out[name] = {
        enabled: inst.isEnabled(),
        ttlSeconds: inst.constructor.TTL_SECONDS || 1500,
      };
    }
    return out;
  }

  enable(name) {
    const inst = this.integrations.get(name);
    if (!inst) throw new Error(`Integración desconocida: ${name}`);
    return inst.enable();
  }

  disable(name) {
    const inst = this.integrations.get(name);
    if (!inst) throw new Error(`Integración desconocida: ${name}`);
    return inst.disable();
  }

  async send(name, text, target) {
    const inst = this.integrations.get(name);
    if (!inst) throw new Error(`Integración desconocida: ${name}`);
    if (!inst.isEnabled()) throw new Error(`Integración "${name}" está apagada. Enciéndela primero.`);
    // El remitente (from) SIEMPRE se resuelve internamente desde el perfil del usuario (guardado al configurar la integración).
    // Nunca se acepta un 'from' del cliente para evitar suplantación de identidad.
    return await inst.send(text, target);
  }
}
