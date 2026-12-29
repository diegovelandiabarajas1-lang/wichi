// Políticas por conversación: límite de gasto, modelo propio para Plan y rechazo automático por categoría de permiso.
import { test, before, after } from 'node:test';
import assert from 'node:assert/strict';
import { fakeModel, delta, startMotor } from './helpers.js';
import { gastoTokens, limiteTokens, errorLimite, modeloDe } from '../src/politicas.js';

// ── funciones puras ────────────────────────────────────────────────
test('gasto: suma entrada, salida y razonamiento', () => {
  assert.equal(gastoTokens({ tokens: { input: 10, output: 5, reasoning: 3, cache: { read: 99, write: 99 } } }), 18);
  assert.equal(gastoTokens({}), 0);
});

test('límite: el de la conversación manda; si no, el del servidor; 0 = sin límite', () => {
  assert.equal(limiteTokens({}, {}), 0);
  assert.equal(limiteTokens({}, { MOTOR_LIMITE_TOKENS: '5000' }), 5000);
  assert.equal(limiteTokens({ limiteTokens: 100 }, { MOTOR_LIMITE_TOKENS: '5000' }), 100);
  assert.equal(limiteTokens({ limiteTokens: 0 }, { MOTOR_LIMITE_TOKENS: '5000' }), 0, '0 en la conversación = sin límite aunque el servidor tenga uno');
  assert.equal(limiteTokens({}, { MOTOR_LIMITE_TOKENS: 'abc' }), 0);
});

test('límite: error solo cuando se alcanza o supera', () => {
  const s = { limiteTokens: 100, tokens: { input: 60, output: 30, reasoning: 0 } };
  assert.equal(errorLimite(s, {}), null);
  s.tokens.output = 40;
  assert.match(errorLimite(s, {}), /límite de gasto.*100 de 100|límite de gasto.*\(100 de 100 tokens\)/);
  assert.equal(errorLimite({ tokens: { input: 1e9 } }, {}), null, 'sin límite configurado nunca falla');
});

test('modelo: MOTOR_MODELO_PLAN solo se usa en modo Plan', () => {
  const s = { modo: 'plan', model: { id: 'rapido', providerID: 'nvidia', variant: 'default' } };
  assert.equal(modeloDe(s, { MOTOR_MODELO_PLAN: 'nvidia/grande' }).id, 'grande');
  assert.equal(modeloDe(s, { MOTOR_MODELO_PLAN: 'nvidia/grande' }).providerID, 'nvidia');
  assert.equal(modeloDe(s, {}).id, 'rapido');
  assert.equal(modeloDe({ ...s, modo: undefined }, { MOTOR_MODELO_PLAN: 'grande' }).id, 'rapido');
  assert.equal(modeloDe({ ...s, modo: 'auto' }, { MOTOR_MODELO_PLAN: 'grande' }).id, 'rapido');
});

// ── con el motor y un modelo falso ─────────────────────────────────
const toolCall = (send, id, name, args) => {
  send(delta({ tool_calls: [{ index: 0, id, type: 'function', function: { name, arguments: JSON.stringify(args).slice(0, 8) } }] }));
  send(delta({ tool_calls: [{ index: 0, function: { arguments: JSON.stringify(args).slice(8) } }] }));
  send(delta({}, 'tool_calls'));
};
const lastUser = (b) => [...b.messages].reverse().find((m) => m.role === 'user')?.content ?? '';
const lastTool = (b) => (b.messages.at(-1).role === 'tool' ? b.messages.at(-1).content : null);

let fm, M;
const modelosUsados = [];
before(async () => {
  fm = await fakeModel(async ({ body, send }) => {
    modelosUsados.push(body.model);
    const uso = () => send({ choices: [], usage: { prompt_tokens: 60, completion_tokens: 40 } });   // como una API real: el uso llega al final
    const res = lastTool(body);
    if (res !== null) { send(delta({ content: 'RESULTADO: ' + res.slice(0, 200) })); send(delta({}, 'stop')); uso(); return; }
    if (lastUser(body).startsWith('SHELL')) { toolCall(send, 'call-sh', 'shell', { command: 'echo hola-politica', description: 'prueba' }); uso(); return; }
    send(delta({ content: 'hola' })); send(delta({}, 'stop')); uso();
  }, {});
  M = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: 'clave-falsa', MOTOR_MODELO_PLAN: 'nvidia/modelo-de-plan' } });
});
after(async () => { await M.close(); await fm.close(); });

const crear = async (modo) => (await M.api('POST', '/api/session', { location: { directory: M.work }, ...(modo ? { modo } : {}) })).json.data.id;
async function pedir(id, text) {
  const l = await M.listen();
  await M.api('POST', `/api/session/${id}/prompt`, { text });
  const fin = await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 40000);
  const msgs = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
  l.close();
  const partes = msgs.filter((m) => m.type === 'assistant').flatMap((m) => m.content);
  const idle = msgs.filter((m) => m.type === 'idle').at(-1);
  return { fin, idle, texto: partes.filter((p) => p.type === 'text').map((p) => p.text).join(''), tool: partes.filter((p) => p.type === 'tool').at(-1) };
}

test('PATCH limiteTokens: valida y se puede borrar', async () => {
  const id = await crear();
  let r = await M.api('PATCH', `/api/session/${id}`, { limiteTokens: 1234 });
  assert.equal((await M.api('GET', `/api/session/${id}`)).json.data.limiteTokens, 1234);
  r = await M.api('PATCH', `/api/session/${id}`, { limiteTokens: -5 });
  assert.equal(r.status, 400);
  r = await M.api('PATCH', `/api/session/${id}`, { limiteTokens: 'mucho' });
  assert.equal(r.status, 400);
  await M.api('PATCH', `/api/session/${id}`, { limiteTokens: null });
  assert.equal((await M.api('GET', `/api/session/${id}`)).json.data.limiteTokens, undefined);
});

test('límite de gasto: con el límite ya superado, el agente NO llama al modelo y termina con un error claro', async () => {
  const id = await crear();
  await M.api('PATCH', `/api/session/${id}`, { limiteTokens: 50 });
  const r1 = await pedir(id, 'primero');   // gasto 0 < 50: corre y gasta 100 tokens
  assert.equal(r1.idle.outcome, 'succeeded');
  const info = (await M.api('GET', `/api/session/${id}`)).json.data;
  assert.ok(info.tokens.input + info.tokens.output >= 100, 'el modelo falso reportó 60 + 40 tokens (el título de la conversación suma algo más)');
  const antes = modelosUsados.length;
  const r2 = await pedir(id, 'segundo');   // 100 >= 50: se corta antes de llamar al modelo
  assert.equal(modelosUsados.length, antes, 'no debe llamar al modelo');
  assert.equal(r2.idle.outcome, 'failed');
  assert.match(r2.idle.error.message, /límite de gasto.*\(\d+ de 50 tokens\)/);
  // subir el límite deja continuar
  await M.api('PATCH', `/api/session/${id}`, { limiteTokens: 0 });
  const r3 = await pedir(id, 'tercero');
  assert.equal(r3.idle.outcome, 'succeeded');
});

test('modo Plan usa MOTOR_MODELO_PLAN; Build usa el de la conversación', async () => {
  modelosUsados.length = 0;
  const plan = await crear('plan');
  await pedir(plan, 'hola');
  assert.ok(modelosUsados.length > 0 && modelosUsados.every((m) => m === 'modelo-de-plan'), 'Plan: ' + modelosUsados.join(','));
  modelosUsados.length = 0;
  const build = await crear();
  await pedir(build, 'hola');
  assert.ok(modelosUsados.length > 0 && modelosUsados.every((m) => m !== 'modelo-de-plan'), 'Build: ' + modelosUsados.join(','));
});

test('rechazar: la categoría rechazada no pregunta NI en Auto, y el resto sigue igual', async () => {
  const id = await crear('auto');
  assert.equal((await M.api('PATCH', `/api/session/${id}`, { rechazar: ['shell'] })).status < 300, true);
  assert.deepEqual((await M.api('GET', `/api/session/${id}`)).json.data.rechazar, ['shell']);
  const r = await pedir(id, 'SHELL');
  assert.match(r.texto, /rechaza autom[aá]ticamente la categor[ií]a «shell»/);
  assert.doesNotMatch(r.texto, /hola-politica\n?$/);
  // sin la política, el mismo comando corre en Auto
  await M.api('PATCH', `/api/session/${id}`, { rechazar: [] });
  const r2 = await pedir(id, 'SHELL');
  assert.match(r2.texto, /hola-politica/);
});

test('PATCH rechazar: solo categorías conocidas', async () => {
  const id = await crear();
  assert.equal((await M.api('PATCH', `/api/session/${id}`, { rechazar: ['volar'] })).status, 400);
  assert.equal((await M.api('PATCH', `/api/session/${id}`, { rechazar: 'shell' })).status, 400);
  assert.equal((await M.api('PATCH', `/api/session/${id}`, { rechazar: null })).status < 300, true);
});
