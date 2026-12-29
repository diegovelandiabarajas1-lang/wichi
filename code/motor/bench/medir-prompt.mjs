// Mide de qué se compone lo que el Wichinion manda al modelo en cada paso (en caracteres y tokens aprox.).
//   node bench/medir-prompt.mjs   (usa los MCP reales de opencode.json y los registra en un Motor temporal)
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { createMotor } from '../src/server.js';
import { toolSpecs } from '../src/tools.js';
import { compactTool } from '../src/contexto.js';
import { buildSystem, loadAgentsMd, loadSkills } from '../src/instructions.js';

const tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'medir-'));
const work = path.join(tmp, 'w'); fs.mkdirSync(work);
const src = JSON.parse(fs.readFileSync('D:/ProyectNona/OpenCode/opencode.json', 'utf8')).mcp.servers;
const m = createMotor({ port: 0, host: '127.0.0.1', user: 'opencode', password: 'medicion-larga-123', secret: 'medicion-larga-123', dataDir: path.join(tmp, 'd'), workdir: work, nimBase: 'http://127.0.0.1:1/v1', defaultModel: { id: 'x', providerID: 'nvidia' }, projectID: 'p'.repeat(40), env: { MOTOR_MCP_AUTOCONNECT: '0' } });
await m.mcp.put('alu', { type: 'local', command: ['perl', 'D:/ProyectNona/OpenCode/herramientas/alu-mcp.pl'] });
await m.mcp.put('navegador', { type: 'remote', url: src.navegador.url.replace('host.docker.internal', '127.0.0.1'), headers: src.navegador.headers });
await m.mcp.connect('alu'); await m.mcp.connect('navegador');
const tk = (s) => Math.round(s.length / 3.5);
const base = JSON.stringify(toolSpecs([]));
const porServer = {};
for (const t of m.mcp.tools()) porServer[t.server] = (porServer[t.server] ?? 0) + JSON.stringify({ type: 'function', function: { name: t.name, description: t.description, parameters: t.parameters } }).length;
const sys = buildSystem({ dir: '/workspace', root: work, skills: loadSkills(work), agentsMd: loadAgentsMd(work, work) });
console.log(`prompt del sistema:            ${sys.length} car ≈ ${tk(sys)} tokens`);
console.log(`herramientas integradas (8):   ${base.length} car ≈ ${tk(base)} tokens`);
for (const [s, n] of Object.entries(porServer)) console.log(`MCP «${s}» (${m.mcp.tools().filter((t) => t.server === s).length} herramientas): ${n} car ≈ ${tk('x'.repeat(n))} tokens`);
console.log(`TOTAL fijo por paso:           ≈ ${tk(sys) + tk(base) + Object.values(porServer).reduce((a, n) => a + Math.round(n / 3.5), 0)} tokens`);
const cmp = {};
for (const t of m.mcp.tools()) cmp[t.server] = (cmp[t.server] ?? 0) + JSON.stringify({ type: 'function', function: compactTool(t) }).length;
for (const [s, n] of Object.entries(cmp)) console.log(`MCP «${s}» COMPACTO:        ${n} car ≈ ${tk('x'.repeat(n))} tokens  (−${Math.round(100 - (n * 100) / porServer[s])} %)`);
fs.rmSync(tmp, { recursive: true, force: true });
process.exit(0);
