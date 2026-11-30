export class IntegrationBase {
  constructor(name) {
    this.name = name;
    this.enabled = false;
    this.timer = null;
    this.ttlMs = 25 * 60 * 1000; // 25 minutos
  }

  enable() {
    this.enabled = true;
    this.resetTimer();
    return { name: this.name, enabled: true, ttlSeconds: this.ttlMs / 1000 };
  }

  disable() {
    this.enabled = false;
    if (this.timer) clearTimeout(this.timer);
    this.timer = null;
    return { name: this.name, enabled: false };
  }

  resetTimer() {
    if (this.timer) clearTimeout(this.timer);
    this.timer = setTimeout(() => {
      this.enabled = false;
      this.timer = null;
    }, this.ttlMs);
  }

  async send(to, text) {
    throw new Error(`send() no implementado en ${this.name}`);
  }
}
