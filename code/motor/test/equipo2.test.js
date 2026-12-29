// Modo Equipo, segunda parte: cada miembro con VM usa SU pantalla; el que no tiene VM no la ve; rechazos, tope de rondas y de tokens.
import { test, before, after } from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import { fakeModel, delta, startMotor, sleep } from './helpers.js';

const TOKEN = 'token-de-prueba-123456';
async function fakeMcp() {
  const seen = [];
  const srv = http.createServer(async (req, res) => {
    const chunks = [];
    for await (const c of req) chunks.push(c);
    const msg = JSON.parse(Buffer.concat(chunks).toString() || '{}');
    seen.push({ method: msg.method, name: msg.params?.name, sesion: req.headers['x-wichi-sesion'] });
    const send = (o) => { res.writeHead(200, { 'Content-Type': 'application/json', 'Mcp-Session-Id': 's1' }); res.end(JSON.stringify(o)); };
    if (msg.id === undefined) { res.writeHead(202); return res.end(); }
    if (msg.method === 'initialize') return send({ jsonrpc: '2.0', id: msg.id, result: { protocolVersion: '2025-03-26', capabilities: { tools: {} }, serverInfo: { name: 'falso', version: '0' } } });
    if (msg.method === 'tools/list') return send({ jsonrpc: '2.0', id: msg.id, result: { tools: [{ name: 'captura', description: 'Captura', inputSchema: { type: 'object', properties: {} } }] } });
    if (msg.method === 'tools/call') return send({ jsonrpc: '2.0', id: msg.id, result: { content: [{ type: 'text', text: 'Pantalla de 1280x800' }] } });
    send({ jsonrpc: '2.0', id: msg.id, error: { code: -32601, message: 'no' } });
  });
  await new Promise((r) => srv.listen(0, '127.0.0.1', r));
  return { url: `http://127.0.0.1:${srv.address().port}/mcp`, seen, close: () => new Promise((r) => { srv.closeAllConnections?.(); srv.close(r); }) };
}
const toolCall = (send, id, name, args) => {
  const j = JSON.stringify(args);
  send(delta({ tool_calls: [{ index: 0, id, type: 'function', function: { name, arguments: j.slice(0, 8) } }] }));
  send(delta({ tool_calls: [{ index: 0, function: { arguments: j.slice(8) } }] }));
  send(delta({}, 'tool_calls'));
};
const texto = (send, t) => { send(delta({ content: t })); send(delta({}, 'stop')); };
const lastUser = (b) => [...b.messages].reverse().find((m) => m.role === 'user')?.content ?? '';

let mcp, fm, M;
const ofrecidas = {};          // nombre del miembro -> herramientas
let usoTokens = 0;             // cuántos tokens «gasta» cada respuesta del modelo falso (para el tope)
let rondasPedidas = 0;

before(async () => {
  mcp = await fakeMcp();
  fm = await fakeModel(async ({ body, send }) => {
    const sistema = String(body.messages[0]?.content ?? '');
    const esOrq = sistema.includes('ORQUESTADOR');
    const quien = esOrq ? 'orq' : /Eres «(\w+)», miembro de un equipo/.exec(sistema)?.[1] ?? '?';
    ofrecidas[quien] = (body.tools ?? []).map((t) => t.function.name);
    const fin = body.messages.at(-1);
    const u = lastUser(body);
    const tokens = () => { if (usoTokens) send({ choices: [], usage: { prompt_tokens: usoTokens, completion_tokens: 10 } }); };
    if (esOrq) {
      if (fin.role === 'tool') {
        const c = fin.content;
        const p = /\[(?:PETICIÓN|PREGUNTA) (p\d+)\]/.exec(c);
        if (/^Equipo lanzado/.test(c) || (!p && !c.includes('Nadie está trabajando') && !c.startsWith('Rechazada') && !c.startsWith('Petición'))) return toolCall(send, 'e' + Math.random().toString(36).slice(2, 7), 'equipo_esperar', { segundos: 30 });
        if (p) return toolCall(send, 'r' + p[1], 'equipo_responder', u.startsWith('RECHAZA') ? { id: p[1], decision: 'rechazar', mensaje: 'no hace falta' } : { id: p[1], decision: 'aprobar', mensaje: 'sigue' });
        if (c.startsWith('Rechazada') || c.startsWith('Petición')) return toolCall(send, 'e' + Math.random().toString(36).slice(2, 7), 'equipo_esperar', { segundos: 30 });
        return texto(send, 'FIN: ' + c.replace(/\s+/g, ' ').slice(0, 1200));
      }
      if (u.startsWith('VM2') ) return toolCall(send, 'l1', 'equipo_lanzar', { miembros: [
        { nombre: 'Uno', tarea: 'TAREA: usa la pantalla', vm: true }, { nombre: 'Dos', tarea: 'TAREA: usa la pantalla', vm: true }, { nombre: 'Tres', tarea: 'TAREA: sin pantalla' }] });
      if (u.startsWith('VM4')) return toolCall(send, 'l4', 'equipo_lanzar', { miembros: ['A', 'B', 'C', 'D'].map((n) => ({ nombre: n, tarea: 'x', vm: true })) });
      if (u.startsWith('RECHAZA') || u.startsWith('RONDAS')) return toolCall(send, 'l2', 'equipo_lanzar', { miembros: [{ nombre: 'Ana', tarea: 'TAREA: pide tres cosas a Beto' }, { nombre: 'Beto', tarea: 'TAREA: espera y responde' }] });
      if (u.startsWith('TOKENS')) return toolCall(send, 'l3', 'equipo_lanzar', { miembros: [{ nombre: 'Gaston', tarea: 'TAREA: sigue pidiendo' }] });
      return texto(send, 'solo');
    }
    // miembros
    if (fin.role === 'tool') {
      if (quien === 'Gaston' && !/tope de tokens/.test(fin.content)) { tokens(); return toolCall(send, 'g' + Math.random().toString(36).slice(2, 6), 'pedir_a_equipo', { para: 'orquestador', mensaje: 'sigo' }); }
      if (quien === 'Uno' || quien === 'Dos') return texto(send, `${quien}: usé la pantalla`);
      if (quien === 'Ana' && /Respuesta de Beto|rechazó|agotaron/.test(fin.content)) {
        // Ana pide otra vez hasta que el equipo la corte
        if (rondasPedidas < 6 && !/agotaron|rechaz/.test(fin.content)) { rondasPedidas++; return toolCall(send, 'ana' + rondasPedidas, 'pedir_a_equipo', { para: 'Beto', mensaje: 'otra cosa ' + rondasPedidas }); }
        return texto(send, 'Ana terminó con: ' + fin.content.slice(0, 160));
      }
      return texto(send, `${quien} recibió: ${fin.content.slice(0, 160)}`);
    }
    if (u.includes('De parte de')) return texto(send, 'Beto responde');
    tokens();
    if (quien === 'Uno' || quien === 'Dos') return toolCall(send, 'c-' + quien, 'pantalla_captura', {});
    if (quien === 'Ana') { rondasPedidas = 1; return toolCall(send, 'ana1', 'pedir_a_equipo', { para: 'Beto', mensaje: 'dato 1' }); }
    if (quien === 'Gaston') return toolCall(send, 'g' + Math.random().toString(36).slice(2, 6), 'pedir_a_equipo', { para: 'orquestador', mensaje: 'sigo' });
    return texto(send, `${quien}: hecho`);
  });
  M = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: 'clave-falsa', MOTOR_PANTALLA_URL: mcp.url, MOTOR_PANTALLA_TOKEN: TOKEN, MOTOR_EQUIPO_RONDAS: '2', MOTOR_EQUIPO_TOKENS: '5000' } });
  for (let i = 0; i < 50; i++) { const l = (await M.api('GET', '/api/mcp')).json.data; if (l.find((x) => x.name === 'pantalla')?.status.status === 'connected') break; await sleep(100); }
});
after(async () => { await M.close(); await fm.close(); await mcp.close(); });

async function equipoTurno(texto, extra = {}) {
  const id = (await M.api('POST', '/api/session', { location: { directory: M.work }, modo: 'auto', ...extra })).json.data.id;
  await M.api('PATCH', `/api/session/${id}`, { equipo: true });
  const l = await M.listen();
  await M.api('POST', `/api/session/${id}/prompt`, { text: texto });
  await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 60000);
  l.close();
  const msgs = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
  const partes = msgs.filter((m) => m.type === 'assistant').flatMap((m) => m.content);
  return { id, partes, final: partes.filter((p) => p.type === 'text').map((p) => p.text).join(' ') };
}

test('cada miembro con VM usa SU propia pantalla (cabecera distinta); el que no tiene VM no recibe herramientas pantalla_*', async () => {
  mcp.seen.length = 0;
  const r = await equipoTurno('VM2 prueba');
  assert.match(r.final, /FIN:/);
  const llamadasMcp = mcp.seen.filter((x) => x.method === 'tools/call');
  assert.equal(llamadasMcp.length, 2, JSON.stringify(llamadasMcp));
  const sesiones = llamadasMcp.map((x) => x.sesion);
  assert.equal(new Set(sesiones).size, 2, 'dos pantallas distintas: ' + sesiones);
  assert.ok(!sesiones.includes(r.id), 'ninguna es la del orquestador');
  const hijos = (await M.api('GET', '/api/session')).json.data.filter((s) => s.parentID === r.id);
  for (const s of sesiones) assert.ok(hijos.some((h) => h.id === s && h.equipoVm), 'la cabecera es el id de un miembro con VM');
  assert.ok(ofrecidas.Uno.includes('pantalla_captura'));
  assert.ok(!ofrecidas.Tres.includes('pantalla_captura'), 'Tres no tiene VM: ' + ofrecidas.Tres.filter((n) => n.startsWith('pantalla')));
});

test('más de 3 miembros con VM: error', async () => {
  const r = await equipoTurno('VM4 prueba');
  const t = r.partes.find((p) => p.type === 'tool' && p.name === 'equipo_lanzar');
  assert.match(t.state.error.message, /Solo 3 miembros/);
});

test('el orquestador puede RECHAZAR una petición y el miembro recibe el motivo', async () => {
  const r = await equipoTurno('RECHAZA todo');
  assert.match(r.final, /rechaz/i, r.final);
  assert.match(r.final, /no hace falta/);
});

test('tope de rondas: pasado el límite, las peticiones se cortan con un aviso', async () => {
  rondasPedidas = 0;
  const r = await equipoTurno('RONDAS prueba');
  assert.match(r.final, /agotaron/i, r.final);
  const eq = (await M.api('GET', `/api/session/${r.id}/equipo`)).json.data;
  assert.equal(eq.rondas, 2, 'se usaron exactamente las 2 rondas permitidas');
});

test('tope de tokens: el equipo se detiene y el orquestador lo sabe', async () => {
  usoTokens = 4000;
  try {
    const r = await equipoTurno('TOKENS prueba');
    const eq = (await M.api('GET', `/api/session/${r.id}/equipo`)).json.data;
    assert.equal(eq.limite, true);
    assert.match(r.final, /tope de tokens/i, r.final);
  } finally { usoTokens = 0; }
});
