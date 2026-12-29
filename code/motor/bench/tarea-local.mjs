// Corre la tarea del simulador en un Wichinion LOCAL (proceso de Node, sin Docker) con la ALU real como MCP de confianza,
// y guarda la traza (export de la conversación) para repetir el cálculo de tokens sin gastar modelo.
//   node bench/tarea-local.mjs [etiqueta]      (MOTOR_CONTEXT_TRIM=0 desactiva la reducción de contexto)
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { spawn, spawnSync } from 'node:child_process';
import crypto from 'node:crypto';

const etiqueta = process.argv[2] || 'local';
const tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'wichinion-local-'));
const work = path.join(tmp, 'workspace');
fs.mkdirSync(path.join(work, 'herramientas'), { recursive: true });
for (const f of ['alu-mcp.pl', 'alu-lib.pl', 'alu.pl']) fs.copyFileSync('D:/ProyectNona/OpenCode/herramientas/' + f, path.join(work, 'herramientas', f));
const pw = crypto.randomBytes(18).toString('base64url');
const srv = spawn(process.execPath, ['D:/Wichi/motor/src/server.js'], { env: { ...process.env, MOTOR_PASSWORD: pw, MOTOR_PORT: '4098', MOTOR_HOST: '127.0.0.1', MOTOR_DATA: path.join(tmp, 'data'), MOTOR_WORKDIR: work }, stdio: 'ignore' });
const auth = 'Basic ' + Buffer.from('opencode:' + pw).toString('base64');
for (let i = 0; i < 100; i++) { try { if ((await fetch('http://127.0.0.1:4098/health')).ok) break; } catch { /* aún */ } await new Promise((r) => setTimeout(r, 100)); }
const put = (p, b) => fetch('http://127.0.0.1:4098' + p, { method: 'POST', headers: { Authorization: auth, 'Content-Type': 'application/json' }, body: JSON.stringify(b ?? {}) });
await fetch('http://127.0.0.1:4098/api/experimental/mcp/alu', { method: 'PUT', headers: { Authorization: auth, 'Content-Type': 'application/json' }, body: JSON.stringify({ config: { type: 'local', command: ['perl', path.join(work, 'herramientas', 'alu-mcp.pl')], trusted: true } }) });
await put('/api/experimental/mcp/alu/connect');
if (process.env.CON_NAVEGADOR !== '0') {
  const nav = JSON.parse(fs.readFileSync('D:/ProyectNona/OpenCode/opencode.json', 'utf8')).mcp.servers.navegador;
  await fetch('http://127.0.0.1:4098/api/experimental/mcp/navegador', { method: 'PUT', headers: { Authorization: auth, 'Content-Type': 'application/json' }, body: JSON.stringify({ config: { type: 'remote', url: nav.url.replace('host.docker.internal', '127.0.0.1'), headers: nav.headers } }) });
  await put('/api/experimental/mcp/navegador/connect');
}
await put('/api/integration/nvidia/connect/key', { key: process.env.NVIDIA_API_KEY, label: 'bench' });
let salida = '';
try {
  const r = spawnSync(process.execPath, ['D:/Wichi/motor/bench/tarea-simulador.mjs', 'local'], { env: { ...process.env, WICHINION_LOCAL_PW: pw, WICHINION_LOCAL_DIR: work }, encoding: 'utf8', timeout: 900000 });
  salida = r.stdout + r.stderr;
  const j = JSON.parse(fs.readFileSync('D:/Wichi/motor/bench/resultados/simulador-local.json', 'utf8'));
  fs.copyFileSync('D:/Wichi/motor/bench/resultados/simulador-local.json', `D:/Wichi/motor/bench/resultados/simulador-local-${etiqueta}.json`);
  const ex = await (await fetch(`http://127.0.0.1:4098/api/experimental/session/${j.sessionID}/export`, { headers: { Authorization: auth } })).json();
  fs.writeFileSync(`D:/Wichi/motor/bench/resultados/traza-simulador-${etiqueta}.json`, JSON.stringify(ex.data));
} finally {
  srv.kill();
  await new Promise((r) => setTimeout(r, 500));
  fs.rmSync(tmp, { recursive: true, force: true });
}
console.log(salida.split('\n').filter((l) => /^\[local\]/.test(l) && !/id de la conversación/.test(l)).join('\n'));
const j = JSON.parse(fs.readFileSync(`D:/Wichi/motor/bench/resultados/simulador-local-${etiqueta}.json`, 'utf8'));
console.log('por paso (entrada total, salida, herramientas):');
for (const p of j.porPaso) console.log(`  ${String(p.paso).padStart(2)}  ${String(p.entrada).padStart(6)}  ${String(p.salida).padStart(5)}  ${p.herramientas}`);
