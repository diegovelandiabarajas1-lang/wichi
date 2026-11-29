// Entorno de desarrollo aislado: si MOTOR_SHELL_URL apunta a un servidor de ejecución (contenedor wichi-dev, con Node, Python, .NET, JDK y git),
// la herramienta `shell` manda los comandos allí en vez de ejecutarlos en el contenedor mínimo del motor. Si el entorno está apagado,
// cae al shell del propio motor (que sigue siendo un contenedor sin privilegios) y se lo dice al agente.
export class Entorno {
  constructor(env = {}) {
    this.url = String(env.MOTOR_SHELL_URL || '').replace(/\/+$/, '');
    this.token = String(env.MOTOR_SHELL_TOKEN || '');
    this.raiz = String(env.MOTOR_SHELL_RAIZ || '/workspace');
    this.vivo = false;
    this.ultimo = 0;
    this.info = null;
  }
  get configurado() { return !!this.url && !!this.token; }
  /** Respuesta síncrona del último chequeo (se refresca en segundo plano y antes de cada comando). */
  activo() { return this.configurado && this.vivo; }

  async comprobar(maxEdadMs = 3000) {
    if (!this.configurado) return false;
    if (Date.now() - this.ultimo < maxEdadMs) return this.vivo;
    try {
      const r = await fetch(this.url + '/health', { signal: AbortSignal.timeout(1500) });
      this.vivo = r.ok; this.info = r.ok ? await r.json() : null;
    } catch { this.vivo = false; this.info = null; }
    this.ultimo = Date.now();
    return this.vivo;
  }

  /** ¿Se puede ejecutar aquí un comando con esta carpeta? (el entorno solo ve la carpeta de trabajo) */
  sirvePara(cwd) {
    const c = String(cwd).replace(/\\/g, '/');
    return c === this.raiz || c.startsWith(this.raiz + '/');
  }

  async ejecutar({ command, cwd, timeout, signal }) {
    const ac = new AbortController();
    const onAbort = () => ac.abort();
    signal?.addEventListener('abort', onAbort, { once: true });
    try {
      const r = await fetch(this.url + '/exec', {
        method: 'POST',
        headers: { Authorization: 'Bearer ' + this.token, 'Content-Type': 'application/json' },
        body: JSON.stringify({ command, cwd, timeout }),
        signal: ac.signal,
      });
      const j = await r.json().catch(() => ({}));
      if (!r.ok) throw new Error(j.error || `el entorno respondió ${r.status}`);
      return j;
    } finally { signal?.removeEventListener('abort', onAbort); }
  }
}

export const ENTORNO_GUIA = `## Entorno de desarrollo
Tus comandos de shell se ejecutan en un entorno de desarrollo AISLADO (contenedor sin privilegios) con git, Node 24 + npm, Python 3, .NET 8 SDK, JDK 17 y compilador de C/C++. Solo ves la carpeta de trabajo (/workspace) y tu carpeta personal de caché; no tienes claves ni acceso a la computadora del usuario. La red está limitada a los registros de paquetes (npm, PyPI, NuGet, Maven, Gradle): no hay internet libre ni \`git push\`. Úsalo para compilar y correr pruebas de verdad: no afirmes que algo funciona si no lo ejecutaste y viste el resultado.`;
