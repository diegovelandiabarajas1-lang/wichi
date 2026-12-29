// Ramas (fork) y reversión (revert/stage, DELETE revert, revert/commit): conversación y archivos.
import { test, before, after } from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fakeModel, delta, startMotor } from './helpers.js';

const ALLOW = [{ action: '*', resource: '*', effect: 'allow' }];
const toolCall = (send, id, name, args) => {
  send(delta({ tool_calls: [{ index: 0, id, type: 'function', function: { name, arguments: JSON.stringify(args).slice(0, 8) } }] }));
  send(delta({ tool_calls: [{ index: 0, function: { arguments: JSON.stringify(args).slice(8) } }] }));
  send(delta({}, 'tool_calls'));
};
const lastUser = (b) => [...b.messages].reverse().find((m) => m.role === 'user')?.content ?? '';
const lastTool = (b) => (b.messages.at(-1).role === 'tool' ? b.messages.at(-1).content : null);

let fm, M;
before(async () => {
  fm = await fakeModel(async ({ body, send }) => {
    const u = lastUser(body);
    if (lastTool(body) !== null) { send(delta({ content: 'hecho' })); send(delta({}, 'stop')); return; }
    const m = u.match(/^PLAN (\w+) (.*)$/s);
    if (m) return toolCall(send, 'call-' + Math.random().toString(36).slice(2), m[1], JSON.parse(m[2]));
    send(delta({ content: 'ok: ' + u.slice(0, 30) })); send(delta({}, 'stop'));
  });
  M = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: 'clave-falsa' } });
});
after(async () => { await M.close(); await fm.close(); });

async function newSession() {
  const r = await M.api('POST', '/api/session', { location: { directory: M.work }, permissions: ALLOW });
  return r.json.data.id;
}
async function say(id, text) {
  const l = await M.listen();
  await M.api('POST', `/api/session/${id}/prompt`, { text });
  await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 30000);
  l.close();
}
const msgs = async (id) => (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
const users = (ms) => ms.filter((m) => m.type === 'user');

test('fork antes de un mensaje: copia solo lo anterior, deja la original intacta y anota el punto de la rama', async () => {
  const id = await newSession();
  await say(id, 'primero');
  await say(id, 'segundo');
  const orig = await msgs(id);
  const [u1, u2] = users(orig);
  const r = await M.api('POST', `/api/session/${id}/fork`, { before: u2.id });
  assert.equal(r.status, 200);
  const f = r.json.data;
  assert.notEqual(f.id, id);
  assert.equal(f.fork.sessionID, id);
  assert.deepEqual(f.fork.boundary, { type: 'before', messageID: u2.id });
  const fm2 = await msgs(f.id);
  assert.deepEqual(users(fm2).map((m) => m.text), ['primero']);
  assert.ok(fm2.length < orig.length);
  assert.equal((await msgs(id)).length, orig.length, 'la original no cambia');
  assert.ok(u1.id);
  // una rama sigue su camino sin tocar a la otra
  await say(f.id, 'segundo editado');
  assert.deepEqual(users(await msgs(f.id)).map((m) => m.text), ['primero', 'segundo editado']);
  assert.deepEqual(users(await msgs(id)).map((m) => m.text), ['primero', 'segundo']);
});

test('fork sin «before»: copia toda la conversación (límite «through»)', async () => {
  const id = await newSession();
  await say(id, 'uno');
  const orig = await msgs(id);
  const f = (await M.api('POST', `/api/session/${id}/fork`, {})).json.data;
  assert.equal(f.fork.boundary.type, 'through');
  assert.equal(f.fork.boundary.messageID, orig.at(-1).id);
  assert.equal((await msgs(f.id)).length, orig.length);
});

test('fork con un mensaje que no existe → 404', async () => {
  const id = await newSession();
  const r = await M.api('POST', `/api/session/${id}/fork`, { before: 'msg_noexiste' });
  assert.equal(r.status, 404);
  assert.equal(r.json._tag, 'MessageNotFoundError');
});

test('revert/stage + commit: quita los mensajes desde el elegido y deshace los archivos que creó el agente', async () => {
  const id = await newSession();
  await say(id, 'saludo');
  await say(id, 'PLAN write {"path":"nuevo.txt","content":"hola"}');
  assert.equal(fs.readFileSync(path.join(M.work, 'nuevo.txt'), 'utf8'), 'hola');
  const [, u2] = users(await msgs(id));
  const st = await M.api('POST', `/api/session/${id}/revert/stage`, { messageID: u2.id, files: true });
  assert.equal(st.status, 200);
  assert.deepEqual(st.json.data.files, [{ file: 'nuevo.txt' }]);
  assert.equal((await M.api('GET', `/api/session/${id}`)).json.data.revert.messageID, u2.id);
  assert.equal((await M.api('POST', `/api/session/${id}/revert/commit`)).status, 204);
  assert.equal(fs.existsSync(path.join(M.work, 'nuevo.txt')), false, 'el archivo creado se borra');
  assert.deepEqual(users(await msgs(id)).map((m) => m.text), ['saludo']);
  assert.equal((await M.api('GET', `/api/session/${id}`)).json.data.revert, undefined);
});

test('revert restaura el contenido anterior de un archivo editado', async () => {
  fs.writeFileSync(path.join(M.work, 'doc.txt'), 'version A');
  const id = await newSession();
  await say(id, 'PLAN write {"path":"doc.txt","content":"version B"}');
  assert.equal(fs.readFileSync(path.join(M.work, 'doc.txt'), 'utf8'), 'version B');
  const [u1] = users(await msgs(id));
  await M.api('POST', `/api/session/${id}/revert/stage`, { messageID: u1.id });
  await M.api('POST', `/api/session/${id}/revert/commit`);
  assert.equal(fs.readFileSync(path.join(M.work, 'doc.txt'), 'utf8'), 'version A');
  assert.equal(users(await msgs(id)).length, 0);
});

test('revert con files:false solo quita mensajes; los archivos se quedan', async () => {
  const id = await newSession();
  await say(id, 'PLAN write {"path":"queda.txt","content":"x"}');
  const [u1] = users(await msgs(id));
  const st = await M.api('POST', `/api/session/${id}/revert/stage`, { messageID: u1.id, files: false });
  assert.deepEqual(st.json.data.files, []);
  await M.api('POST', `/api/session/${id}/revert/commit`);
  assert.equal(fs.existsSync(path.join(M.work, 'queda.txt')), true);
  assert.equal(users(await msgs(id)).length, 0);
});

test('DELETE revert descarta la reversión preparada sin tocar nada', async () => {
  const id = await newSession();
  await say(id, 'uno');
  const [u1] = users(await msgs(id));
  const antes = (await msgs(id)).length;
  await M.api('POST', `/api/session/${id}/revert/stage`, { messageID: u1.id });
  assert.equal((await M.api('DELETE', `/api/session/${id}/revert`)).status, 204);
  assert.equal((await M.api('GET', `/api/session/${id}`)).json.data.revert, undefined);
  assert.equal((await msgs(id)).length, antes);
  assert.equal((await M.api('POST', `/api/session/${id}/revert/commit`)).status, 400, 'ya no hay nada que aplicar');
});

test('enviar un mensaje con una reversión preparada la confirma primero', async () => {
  const id = await newSession();
  await say(id, 'viejo');
  const [u1] = users(await msgs(id));
  await M.api('POST', `/api/session/${id}/revert/stage`, { messageID: u1.id });
  await say(id, 'nuevo');
  assert.deepEqual(users(await msgs(id)).map((m) => m.text), ['nuevo']);
});

test('revert: mensaje inexistente → 404; sesión inexistente → 404', async () => {
  const id = await newSession();
  assert.equal((await M.api('POST', `/api/session/${id}/revert/stage`, { messageID: 'msg_x' })).status, 404);
  assert.equal((await M.api('POST', '/api/session/ses_noexiste00/fork', {})).status, 404);
});

test('las ramas y las instantáneas de archivos sobreviven a un reinicio del almacén', async () => {
  const id = await newSession();
  await say(id, 'PLAN write {"path":"p.txt","content":"1"}');
  M.motor.store?.flush?.();
  const f = (await M.api('POST', `/api/session/${id}/fork`, {})).json.data;
  const file = path.join(M.dir, 'data', 'sessions', f.id + '.json');
  const disco = JSON.parse(fs.readFileSync(file, 'utf8'));
  assert.equal(disco.session.fork.sessionID, id);
  const orig = JSON.parse(fs.readFileSync(path.join(M.dir, 'data', 'sessions', id + '.json'), 'utf8'));
  assert.ok(Array.isArray(orig.files) && orig.files.length >= 1);
});
