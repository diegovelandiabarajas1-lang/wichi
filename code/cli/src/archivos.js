// Herramientas de archivos del CLI: añade «mover» y protege la carpeta del propio CLI (claves y contraseñas).
import fs from 'node:fs';
import path from 'node:path';
import { resolveSafe, isInside } from '../nucleo/safety.js';
import { ToolError } from '../nucleo/tools.js';

export const MOVER = {
  description: 'Mueve o renombra un archivo o una carpeta dentro de la carpeta de trabajo. No sobrescribe: el destino no debe existir.',
  parameters: { type: 'object', required: ['from', 'to'], properties: { from: { type: 'string', description: 'Ruta actual' }, to: { type: 'string', description: 'Ruta nueva' } } },
  permission: (i, ctx) => {
    const rel = (p) => path.relative(ctx.root, ctx.path(p)).split(path.sep).join('/') || '.';
    return { action: 'edit', resources: [rel(i.from), rel(i.to)], metadata: { path: i.from, destino: i.to } };
  },
  async run(i, ctx) {
    const de = ctx.path(i.from);
    const a = ctx.path(i.to);
    if (path.relative(ctx.root, de) === '') throw new ToolError('No se puede mover la carpeta de trabajo');
    if (ctx.protectedDirs.some((d) => isInside(de, d))) throw new ToolError('Esa carpeta contiene datos protegidos de Wichi');
    if (!fs.existsSync(de)) throw new ToolError(`No existe: ${i.from}`);
    // Cambiar solo mayúsculas en Windows o macOS: el «destino» es el mismo archivo.
    if (fs.existsSync(a) && fs.statSync(a).ino !== fs.statSync(de).ino) throw new ToolError(`Ya existe ${i.to}: no lo sobrescribo`);
    fs.mkdirSync(path.dirname(a), { recursive: true });
    fs.renameSync(de, a);
    return { content: [{ type: 'text', text: `Movido ${i.from} → ${i.to}` }], metadata: { truncated: false } };
  },
};

/** glob y grep recorren carpetas: se quitan de la salida los archivos de secretos y los de Wichi. */
export function sinSecretos(herramienta) {
  return {
    ...herramienta,
    async run(i, ctx) {
      const r = await herramienta.run(i, ctx);
      const permitida = (linea) => {
        const ruta = linea.replace(/:\d+: .*$/s, '');
        if (!ruta || /^(…|Found |Sin coincidencias)/.test(ruta)) return true;
        try { resolveSafe({ root: ctx.root, protectedDirs: ctx.protectedDirs }, ruta); return true; } catch { return false; }
      };
      return { ...r, content: r.content.map((c) => (c.type === 'text' ? { ...c, text: c.text.split('\n').filter(permitida).join('\n') } : c)) };
    },
  };
}
