// Etapas 0 y 1 contra un modelo FALSO (rápido y repetible). La prueba con el modelo real está en real.test.js.
import { test, before, after } from 'node:test';
import assert from 'node:assert/strict';
import { fakeModel, delta, startMotor, sleep } from './helpers.js';

let fm, M;
before(async () => {
  fm = await fakeModel(async ({ body, send }) => {
    const last = body.messages.at(-1).content;
    if (last.includes('LENTO')) {
      send(delta({ content: 'empiezo' }));
      for (let i = 0; i < 100; i++) { await sleep(100); try { send(delta({ content: ' x' })); } catch { return; } }
      return;
    }
    if (last.includes('ROTO')) { send({ error: { message: 'modelo caído' } }); return; }
    send(delta({ reasoning_content: 'pienso ' }));
    send(delta({ reasoning_content: 'un poco' }));
    send(delta({ content: 'Hola, ' }));
    send(delta({ content: `eco: ${last}` }));
    send({ ...delta({}, 'stop'), usage: { prompt_tokens: 120, completion_tokens: 20, completion_tokens_details: { reasoning_tokens: 8 }, prompt_tokens_details: { cached_tokens: 20 } } });
  });
  M = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: 'clave-falsa' } });
});
after(async () => { await M.close(); await fm.close(); });

test('autenticación: sin credenciales 401, con contraseña mala 401, buena 200', async () => {
  const sin = await fetch(M.base + '/api/info');
  assert.equal(sin.status, 401);
  assert.equal((await sin.json())._tag, 'UnauthorizedError');
  const mala = await fetch(M.base + '/api/info', { headers: { Authorization: 'Basic ' + Buffer.from('opencode:mala').toString('base64') } });
  assert.equal(mala.status, 401);
  const otro = await fetch(M.base + '/api/info', { headers: { Authorization: 'Basic ' + Buffer.from('root:' + 'prueba-no-secreta').toString('base64') } });
  assert.equal(otro.status, 401);
  const ok = await M.api('GET', '/api/info');
  assert.equal(ok.status, 200);
  assert.ok(ok.json.version && ok.json.pid && Array.isArray(ok.json.urls));
});

test('ruta desconocida: 404 vacío', async () => {
  const r = await M.api('GET', '/api/no-existe');
  assert.equal(r.status, 404);
});

test('sesiones: crear, leer, listar, paginar por cursor, borrar', async () => {
  const ids = [];
  for (let i = 0; i < 5; i++) {
    const c = await M.api('POST', '/api/session', { location: { directory: M.work } });
    assert.equal(c.status, 200);
    const s = c.json.data;
    assert.match(s.id, /^ses_[0-9a-f]{12}[0-9A-Za-z]{14}$/);
    assert.deepEqual(s.model, { id: 'nvidia/nemotron-3.5-lightning-30b-a3b', providerID: 'nvidia', variant: 'default' });
    assert.deepEqual(s.tokens, { input: 0, output: 0, reasoning: 0, cache: { read: 0, write: 0 } });
    assert.equal(s.cost, 0);
    assert.equal(s.location.directory, M.work);
    ids.push(s.id);
    await sleep(3);
  }
  const g = await M.api('GET', `/api/session/${ids[0]}`);
  assert.equal(g.json.data.id, ids[0]);

  const all = await M.api('GET', '/api/session?limit=200&order=desc');
  assert.ok(all.json.data.length >= 5);
  assert.equal(all.json.data[0].id, ids[4], 'la más reciente primero');

  const p1 = await M.api('GET', '/api/session?limit=2&order=desc');
  assert.equal(p1.json.data.length, 2);
  const cur = JSON.parse(Buffer.from(p1.json.cursor.next, 'base64url'));
  assert.equal(cur.order, 'desc');
  assert.equal(cur.anchor.direction, 'next');
  const p2 = await M.api('GET', `/api/session?limit=2&cursor=${p1.json.cursor.next}`);
  assert.equal(p2.json.data[0].id, all.json.data[2].id);
  const back = await M.api('GET', `/api/session?limit=2&cursor=${p2.json.cursor.previous}`);
  assert.deepEqual(back.json.data.map((s) => s.id), p1.json.data.map((s) => s.id));
  const conOrden = await M.api('GET', `/api/session?limit=2&order=desc&cursor=${p1.json.cursor.next}`);
  assert.equal(conOrden.status, 400);
  assert.equal(conOrden.json._tag, 'InvalidCursorError');

  for (const id of ids) assert.equal((await M.api('DELETE', `/api/session/${id}`)).status, 204);
  const gone = await M.api('GET', `/api/session/${ids[0]}`);
  assert.equal(gone.status, 404);
  assert.equal(gone.json._tag, 'SessionNotFoundError');
});

test('SSE: server.connected al abrir, content-type correcto', async () => {
  const l = await M.listen();
  assert.equal(l.status, 200);
  assert.match(l.ctype, /text\/event-stream/);
  const ev = await l.waitFor((e) => e.type === 'server.connected');
  assert.ok(ev.id.startsWith('evt_'));
  l.close();
});

test('chat: prompt → eventos en directo, mensajes con la forma de OpenCode, tokens y título', async () => {
  const l = await M.listen();
  const c = await M.api('POST', '/api/session', { location: { directory: M.work } });
  const id = c.json.data.id;
  const p = await M.api('POST', `/api/session/${id}/prompt`, { text: 'di hola' });
  assert.equal(p.status, 200);
  assert.equal(p.json.data.type, 'user');
  assert.match(p.json.data.id, /^msg_/);
  assert.equal(p.json.data.payload.text, 'di hola');

  await l.waitFor((e) => e.type === 'session.execution.succeeded' && e.data.sessionID === id);
  const types = l.events.filter((e) => e.data?.sessionID === id).map((e) => e.type);
  const idx = (t) => types.indexOf(t);
  for (const t of ['session.execution.started', 'session.step.started', 'session.step.first-token', 'session.reasoning.started', 'session.reasoning.delta', 'session.reasoning.ended', 'session.text.started', 'session.text.delta', 'session.text.ended', 'session.step.ended', 'session.usage.updated', 'session.execution.succeeded']) {
    assert.ok(idx(t) >= 0, 'falta el evento ' + t);
  }
  assert.ok(idx('session.execution.started') < idx('session.text.delta'));
  assert.ok(idx('session.text.delta') < idx('session.execution.succeeded'));
  const deltas = l.events.filter((e) => e.type === 'session.text.delta' && e.data.sessionID === id).map((e) => e.data.delta).join('');
  assert.equal(deltas, 'Hola, eco: di hola');
  const d0 = l.events.find((e) => e.type === 'session.text.delta' && e.data.sessionID === id);
  assert.equal(typeof d0.data.assistantMessageID, 'string');
  assert.equal(d0.data.ordinal, 0);

  const m = await M.api('GET', `/api/session/${id}/message?order=asc`);
  const [u, a, idle] = m.json.data;
  assert.equal(u.type, 'user');
  assert.equal(u.text, 'di hola');
  assert.equal(a.type, 'assistant');
  assert.equal(a.agent, 'build');
  assert.equal(a.model.providerID, 'nvidia');
  assert.deepEqual(a.content.map((x) => x.type), ['reasoning', 'text']);
  assert.equal(a.content[0].text, 'pienso un poco');
  assert.equal(a.content[1].text, 'Hola, eco: di hola');
  assert.equal(a.finish, 'stop');
  assert.ok(a.time.created <= a.time.firstToken && a.time.firstToken <= a.time.streamed && a.time.streamed <= a.time.completed);
  assert.deepEqual(a.tokens, { input: 100, output: 12, reasoning: 8, cache: { read: 20, write: 0 } });
  assert.equal(a.cost, 0);
  assert.equal(idle.type, 'idle');
  assert.equal(idle.outcome, 'succeeded');

  // La paginación en orden descendente y con cursor.
  const d = await M.api('GET', `/api/session/${id}/message?order=desc&limit=2`);
  assert.deepEqual(d.json.data.map((x) => x.type), ['idle', 'assistant']);
  const d2 = await M.api('GET', `/api/session/${id}/message?cursor=${d.json.cursor.next}&limit=5`);
  assert.deepEqual(d2.json.data.map((x) => x.type), ['user']);

  // La sesión acumula tokens y ya no está activa.
  await l.waitFor((e) => e.type === 'session.renamed' && e.data.sessionID === id);
  const s = (await M.api('GET', `/api/session/${id}`)).json.data;
  assert.deepEqual(s.tokens, { input: 110, output: 15, reasoning: 8, cache: { read: 20, write: 0 } }); // incluye la llamada del título, como OpenCode
  assert.equal(s.outcome, 'succeeded');
  assert.ok(s.time.busy && s.time.idle >= s.time.busy);
  assert.deepEqual((await M.api('GET', '/api/session/active')).json.data, {});

  // El título llega solo.
  const ren = await l.waitFor((e) => e.type === 'session.renamed' && e.data.sessionID === id);
  assert.equal(ren.data.title, 'Título de prueba');
  assert.equal((await M.api('GET', `/api/session/${id}`)).json.data.title, 'Título de prueba');

  // El modelo recibió la clave del entorno y el historial.
  const llamada = fm.seen.filter((x) => x.body.stream).at(-1);
  assert.equal(llamada.auth, 'Bearer clave-falsa');
  assert.equal(llamada.body.model, 'nvidia/nemotron-3.5-lightning-30b-a3b');
  assert.equal(llamada.body.messages[0].role, 'system');
  assert.deepEqual(llamada.body.messages.at(-1), { role: 'user', content: 'di hola' });

  // Segundo turno: el historial incluye la respuesta anterior.
  await M.api('POST', `/api/session/${id}/prompt`, { text: 'otra vez' });
  await l.waitFor((e) => e.type === 'session.execution.succeeded' && e.data.sessionID === id && e.created > a.time.completed + 1 && l.events.filter((x) => x.type === 'session.execution.succeeded' && x.data.sessionID === id).length === 2);
  const l2 = fm.seen.filter((x) => x.body.stream).at(-1).body.messages.map((x) => x.role);
  assert.deepEqual(l2, ['system', 'user', 'assistant', 'user']);
  assert.equal((await M.api('GET', `/api/session/${id}`)).json.data.tokens.input, 210);
  l.close();
  await M.api('DELETE', `/api/session/${id}`);
});

test('interrupt: corta la respuesta, guarda lo recibido y marca interrupted', async () => {
  const l = await M.listen();
  const id = (await M.api('POST', '/api/session', {})).json.data.id;
  await M.api('POST', `/api/session/${id}/prompt`, { text: 'LENTO por favor' });
  await l.waitFor((e) => e.type === 'session.text.delta' && e.data.sessionID === id);
  const act = await M.api('GET', '/api/session/active');
  assert.deepEqual(act.json.data[id], { type: 'running' });
  const r = await M.api('POST', `/api/session/${id}/interrupt`);
  assert.deepEqual(r.json, { interrupted: true });
  await l.waitFor((e) => e.type === 'session.execution.interrupted' && e.data.sessionID === id);
  const msgs = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
  assert.equal(msgs.at(-1).outcome, 'interrupted');
  assert.equal(msgs.at(-2).finish, 'interrupted');
  assert.ok(msgs.at(-2).content[0].text.startsWith('empiezo'));
  assert.deepEqual((await M.api('POST', `/api/session/${id}/interrupt`)).json, { interrupted: false });
  assert.equal((await M.api('GET', `/api/session/${id}`)).json.data.outcome, 'interrupted');
  l.close();
});

test('error del modelo: execution.failed y mensaje idle con el error', async () => {
  const l = await M.listen();
  const id = (await M.api('POST', '/api/session', {})).json.data.id;
  await M.api('POST', `/api/session/${id}/prompt`, { text: 'ROTO' });
  const ev = await l.waitFor((e) => e.type === 'session.execution.failed' && e.data.sessionID === id);
  assert.match(ev.data.error.message, /modelo caído/);
  const msgs = (await M.api('GET', `/api/session/${id}/message?order=desc&limit=1`)).json.data;
  assert.equal(msgs[0].type, 'idle');
  assert.equal(msgs[0].outcome, 'failed');
  assert.match(msgs[0].error.message, /modelo caído/);
  l.close();
});

test('prompt mientras corre: se encola y se responde después', async () => {
  const l = await M.listen();
  const id = (await M.api('POST', '/api/session', {})).json.data.id;
  await M.api('POST', `/api/session/${id}/prompt`, { text: 'LENTO' });
  await l.waitFor((e) => e.type === 'session.text.delta' && e.data.sessionID === id);
  const r = await M.api('POST', `/api/session/${id}/prompt`, { text: 'segundo' });
  assert.equal(r.status, 200);
  await M.api('POST', `/api/session/${id}/interrupt`); // al interrumpir se descarta lo pendiente
  await l.waitFor((e) => e.type === 'session.execution.interrupted' && e.data.sessionID === id);
  l.close();
});

test('modelo: cambiar el de la sesión (204) y listas de modelos/proveedores', async () => {
  const id = (await M.api('POST', '/api/session', {})).json.data.id;
  const r = await M.api('POST', `/api/session/${id}/model`, { model: { id: 'meta/muse-glimmer-30b', providerID: 'nvidia' } });
  assert.equal(r.status, 204);
  assert.deepEqual((await M.api('GET', `/api/session/${id}`)).json.data.model, { id: 'meta/muse-glimmer-30b', providerID: 'nvidia', variant: 'default' });
  const mm = await M.api('POST', '/api/session', { model: { id: 'x/y', providerID: 'nvidia', variant: 'thinking' } });
  assert.equal(mm.json.data.model.variant, 'thinking');

  const lm = await M.api('GET', '/api/model?types=chat');
  assert.ok(lm.json.data.length >= 10);
  assert.ok(lm.json.data.every((m) => m.providerID === 'nvidia' && m.type === 'chat' && m.enabled !== false));
  const pr = await M.api('GET', '/api/provider');
  assert.deepEqual(pr.json.data.map((p) => [p.id, p.activation]), [['nvidia', 'enabled']]);
  const ig = await M.api('GET', '/api/integration/nvidia');
  assert.equal(ig.json.data.id, 'nvidia');
  assert.ok(Array.isArray(ig.json.data.connections));
  assert.equal((await M.api('POST', `/api/session/${id}/model`, { nada: 1 })).status, 400);
  assert.equal((await M.api('POST', `/api/session/ses_noexiste/model`, { model: { id: 'a', providerID: 'b' } })).status, 404);
});

test('clave: connect/key la guarda en disco (sin mostrarla) y el proveedor pasa a enabled', async () => {
  const m2 = await startMotor({ nimBase: fm.url, env: {} });
  try {
    assert.equal((await m2.api('GET', '/api/provider')).json.data[0].activation, 'auto');
    assert.deepEqual((await m2.api('GET', '/api/integration/nvidia')).json.data.connections, []);
    const r = await m2.api('POST', '/api/integration/nvidia/connect/key', { key: 'nvapi-secreta-de-prueba', label: 'Wichi VS Code' });
    assert.equal(r.status, 204);
    assert.equal((await m2.api('GET', '/api/provider')).json.data[0].activation, 'enabled');
    const conn = (await m2.api('GET', '/api/integration/nvidia')).json.data.connections;
    assert.equal(conn.length, 1);
    assert.equal(conn[0].label, 'Wichi VS Code');
    assert.ok(!JSON.stringify(conn).includes('secreta'), 'la clave nunca se devuelve');
    // Se usa en la siguiente llamada al modelo
    const l = await m2.listen();
    const id = (await m2.api('POST', '/api/session', {})).json.data.id;
    await m2.api('POST', `/api/session/${id}/prompt`, { text: 'hola' });
    await l.waitFor((e) => e.type === 'session.execution.succeeded');
    assert.equal(fm.seen.filter((x) => x.body.stream).at(-1).auth, 'Bearer nvapi-secreta-de-prueba');
    l.close();
  } finally { await m2.close(); }
});

test('los datos sobreviven a un reinicio', async () => {
  const id = (await M.api('POST', '/api/session', {})).json.data.id;
  const l = await M.listen();
  await M.api('POST', `/api/session/${id}/prompt`, { text: 'guarda esto' });
  await l.waitFor((e) => e.type === 'session.execution.succeeded' && e.data.sessionID === id);
  l.close();
  M.motor.store.flush();
  const { Store } = await import('../src/store.js');
  const otra = new Store(M.motor.cfg.dataDir);
  assert.equal(otra.get(id).messages.length, 3);
  assert.equal(otra.get(id).messages[0].text, 'guarda esto');
});

test('archivos: escribir, listar y leer; no sale de la carpeta de trabajo', async () => {
  const w = await M.api('POST', `/api/experimental/fs/write?path=${encodeURIComponent('subidas/hola.txt')}`, undefined, 'hola mundo');
  assert.equal(w.status, 200);
  const ls = await M.api('GET', '/api/fs/list?path=subidas');
  assert.deepEqual(ls.json.data, [{ path: 'subidas/hola.txt', type: 'file' }]);
  const rd = await M.api('GET', '/api/fs/read/subidas/hola.txt');
  assert.equal(rd.text, 'hola mundo');
  assert.equal((await M.api('GET', '/api/fs/read/..%2F..%2Fetc%2Fpasswd')).status, 400);
  assert.equal((await M.api('GET', '/api/fs/read/nada.txt')).status, 404);
});
