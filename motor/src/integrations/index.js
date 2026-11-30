export { IntegrationBase } from './base.js';
export { WhatsAppIntegration } from './whatsapp.js';
export { SlackIntegration } from './slack.js';
export { DiscordIntegration } from './discord.js';
export { KaggleIntegration } from './kaggle.js';
export { GoogleMapsIntegration } from './googlemaps.js';
export { CopilotIntegration } from './copilot.js';
export { GmailIntegration } from './gmail.js';
export { OutlookIntegration } from './outlook.js';

import { IntegrationManager } from './manager.js';
export { IntegrationManager };
export const integrations = new IntegrationManager();
