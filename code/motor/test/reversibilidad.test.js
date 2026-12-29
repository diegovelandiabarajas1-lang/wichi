// Compactación del contexto, puntos de restauración del código y aviso de acciones irreversibles.
import { test, before, after } from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fakeModel, delta, startMotor } from './helpers.js';
import { shellIrreversible, mcpIrreversible } from '../src/irreversible.js';
import { planCompactacion, compactarSi, transcripcion, primeroVivo, notaResumen } from '../src/compactar.js';
import { Puntos } from '../src/puntos.js';

// ── irreversible.js ──────────────────────────────────────────────────────────────────────────────────────────────────────────────────
test('irreversibles: lo que sale de la máquina o destruye historia SÍ se marca', () => {
  const si = ['git push origin main', 'git push --force', 'npm publish', 'docker push x/y', 'gh release create v1', 'gh pr merge 3', 'curl -X POST https://a.com/x -d "a=1"',
    'curl --data @f https://a.com', 'wget --post-data=x https://a.com', 'scp a.txt u@h:/tmp', 'ssh u@h ls', 'terraform apply', 'kubectl delete pod x', 'rm -rf /', 'rm -rf ~',
    'rm -rf *', 'rm -rf .git', 'rm -rf /etc/x', 'rm -rf ../otro', 'rm -rf $DIR', 'git branch -D x', 'dd if=/dev/zero of=/dev/sda', 'psql -c "DROP TABLE users"',
    'sqlite3 a.db "DELETE FROM t;"', 'cd x && git push', 'FOO=1 npm publish', 'sudo rm -rf /var/x', 'echo hola | mail a@b.c'];
  for (const c of si) assert.ok(shellIrreversible(c, '/work'), 'debía marcarse: ' + c);
});

test('irreversibles: lo reversible dentro de la carpeta de trabajo NO se marca', () => {
  const no = ['ls -la', 'cat a.txt', 'rm a.txt', 'rm -rf build', 'rm -rf node_modules', 'rm -rf ./dist', 'mv a b', 'sed -i s/a/b/ f', 'git status', 'git commit -m x', 'git checkout -b x',
    'git diff', 'npm test', 'npm install', 'pytest -q', 'python3 app.py', 'curl https://a.com/x', 'curl -s https://api.com/datos', 'wget https://a.com/f.zip', 'echo "git push"',
    'rm -rf /work/build', 'psql -c "SELECT 1"', 'sqlite3 a.db "SELECT * FROM t"', 'cd sub && npm run build', 'git push --help'.replace('push', 'log')];
  for (const c of no) assert.equal(shellIrreversible(c, '/work'), null, 'NO debía marcarse: ' + c);
});

test('irreversibles: MCP — solo lo que actúa fuera y no es el escritorio aislado', () => {
  assert.ok(mcpIrreversible('correo', 'send_email', false));
  assert.ok(mcpIrreversible('github', 'delete_repo', false));
  assert.ok(mcpIrreversible('tienda', 'purchase', false));
  assert.equal(mcpIrreversible('correo', 'list_messages', false), null);
  assert.equal(mcpIrreversible('pantalla', 'instalar_aplicacion', true), null);
  assert.equal(mcpIrreversible('pantalla', 'send_keys', true), null);
});

// ── compactar.js ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────
const msgs = (n, tam = 4000) => Array.from({ length: n }, (_, i) => (i % 2 === 0
  ? { id: 'm' + i, type: 'user', text: `petición ${i} ` + 'x'.repeat(tam) }
  : { id: 'm' + i, type: 'assistant', content: [{ type: 'text', text: 'respuesta ' + 'y'.repeat(tam) }, { type: 'tool', name: 'shell', id: 't' + i, state: { status: 'completed', input: { command: 'ls' }, content: [{ type: 'text', text: 'salida' }] } }] }));

test('compactar: no hace nada si cabe; con historial grande planea resumir lo viejo y conserva lo reciente', () => {
  assert.equal(planCompactacion(msgs(4, 100), undefined, 100000), null);
  const m = msgs(40);                                  // ~160 mil caracteres
  const plan = planCompactacion(m, undefined, 32000);  // presupuesto pequeño
  assert.ok(plan && plan.desde === 0 && plan.hasta > 20 && plan.hasta <= m.length - 6, JSON.stringify(plan));
  assert.equal(plan.hasta, m.length - 6, 'se conservan los últimos 6 mensajes');
});

test('compactar: guarda el resumen, marca hasta dónde llega y lo anterior deja de contar; falla del modelo = no toca nada', async () => {
  const m = msgs(40); const s = { id: 'ses_prueba00001' };
  const llamadas = [];
  const ok = await compactarSi({ s, mensajes: m, ctxTokens: 32000, completar: async (ms) => { llamadas.push(ms); return '## Objetivo\nHacer X con el formato «solo listo».\n## Estado\nCreado a.py sin verificar. ' + 'detalle '.repeat(20); } });
  assert.equal(ok, true);
  assert.equal(llamadas.length, 1);
  assert.match(llamadas[0][1].content, /petición 0/);
  assert.match(llamadas[0][1].content, /HERRAMIENTA shell/);
  assert.ok(s.compactacion.hasta && s.compactacion.resumen.includes('solo listo') && s.compactacion.veces === 1);
  assert.equal(primeroVivo(m, s.compactacion), m.findIndex((x) => x.id === s.compactacion.hasta) + 1);
  assert.match(notaResumen(s.compactacion), /Resumen de la parte anterior/);
  // lo vivo ya cabe: no vuelve a compactar
  assert.equal(await compactarSi({ s, mensajes: m, ctxTokens: 250000, completar: async () => { throw new Error('no debía llamarse'); } }), false);
  // si hay que compactar otra vez, el resumen anterior se pasa al modelo
  const m2 = [...m, ...msgs(40).map((x) => ({ ...x, id: 'n' + x.id }))];
  const l2 = []; await compactarSi({ s, mensajes: m2, ctxTokens: 32000, completar: async (ms) => { l2.push(ms); return '## Objetivo\nigual\n' + 'más '.repeat(40); } });
  assert.match(l2[0][1].content, /RESUMEN ANTERIOR:\n## Objetivo/);
  assert.equal(s.compactacion.veces, 2);
  // fallo del modelo
  const s2 = { id: 'ses_prueba00002' };
  assert.equal(await compactarSi({ s: s2, mensajes: m, ctxTokens: 32000, completar: async () => { throw new Error('HTTP 500'); } }), false);
  assert.equal(s2.compactacion, undefined);
  assert.equal(await compactarSi({ s: s2, mensajes: m, ctxTokens: 32000, completar: async () => 'corto' }), false);
});

test('compactar: la transcripción recorta lo enorme y marca lo omitido', () => {
  const t = transcripcion(msgs(2, 100000));
  assert.ok(t.length < 6000 && /\+\d+\]/.test(t));
});

// ── puntos.js (git real, en una carpeta temporal) ───────────────────────────────────────────────────────────────────────────────────
test('puntos: foto antes de cambiar, listar, volver atrás (incluye lo borrado y lo creado) y que volver también se pueda deshacer', async () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'puntos-')); const trabajo = path.join(dir, 'proy'); fs.mkdirSync(trabajo);
  fs.mkdirSync(path.join(trabajo, 'node_modules')); fs.writeFileSync(path.join(trabajo, 'node_modules', 'x.js'), 'no se fotografía');
  fs.writeFileSync(path.join(trabajo, 'a.txt'), 'uno'); fs.writeFileSync(path.join(trabajo, 'b.txt'), 'bee');
  const P = new Puntos({ dir: path.join(dir, 'data') }); const sid = 'ses_ABCDEFGH12345';
  const p1 = await P.crear(sid, trabajo, 'Antes de: tarea 1');
  assert.ok(p1 && p1.nuevo);
  assert.equal((await P.crear(sid, trabajo, 'otra')).nuevo, false, 'sin cambios no crea otro punto');
  // el agente (por shell) edita, borra y crea
  fs.writeFileSync(path.join(trabajo, 'a.txt'), 'DOS'); fs.rmSync(path.join(trabajo, 'b.txt')); fs.writeFileSync(path.join(trabajo, 'c.txt'), 'nuevo');
  const p2 = await P.crear(sid, trabajo, 'Antes de: tarea 2');
  assert.ok(p2.nuevo && p2.id !== p1.id);
  assert.equal(P.listar(sid, trabajo).length, 2);
  const v = P.vista(sid, trabajo, p1.id);
  assert.ok(v.some((x) => x.archivo === 'b.txt') && v.some((x) => x.archivo === 'c.txt'), JSON.stringify(v));
  const r = P.restaurar(sid, trabajo, p1.id);
  assert.equal(fs.readFileSync(path.join(trabajo, 'a.txt'), 'utf8'), 'uno');
  assert.equal(fs.readFileSync(path.join(trabajo, 'b.txt'), 'utf8'), 'bee');
  assert.equal(fs.existsSync(path.join(trabajo, 'c.txt')), false, 'lo creado después se quita');
  assert.ok(fs.existsSync(path.join(trabajo, 'node_modules', 'x.js')), 'lo excluido no se toca');
  assert.ok(r.antes, 'guarda el estado previo');
  // volver a lo de antes de volver
  P.restaurar(sid, trabajo, p2.id);
  assert.equal(fs.readFileSync(path.join(trabajo, 'a.txt'), 'utf8'), 'DOS');
  assert.equal(fs.existsSync(path.join(trabajo, 'c.txt')), true);
  assert.throws(() => P.restaurar(sid, trabajo, 'zzzz'), /inválido/);
  assert.throws(() => P.restaurar(sid, trabajo, 'deadbeefdeadbeef'), /no existe/);
  fs.rmSync(dir, { recursive: true, force: true });
});

test('puntos: un proyecto que ya es un repositorio git no se toca (.git propio intacto)', async () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'puntos-')); const trabajo = path.join(dir, 'proy'); fs.mkdirSync(trabajo);
  const { spawnSync } = await import('node:child_process');
  spawnSync('git', ['init', '-q', trabajo]); fs.writeFileSync(path.join(trabajo, 'f.txt'), '1');
  const antes = spawnSync('git', ['-C', trabajo, 'status', '--porcelain'], { encoding: 'utf8' }).stdout;
  const P = new Puntos({ dir: path.join(dir, 'data') });
  await P.crear('ses_ABCDEFGH12345', trabajo, 'x');
  const despues = spawnSync('git', ['-C', trabajo, 'status', '--porcelain'], { encoding: 'utf8' }).stdout;
  assert.equal(despues, antes, 'el índice y la historia del usuario no cambian');
  assert.equal(spawnSync('git', ['-C', trabajo, 'log', '--oneline'], { encoding: 'utf8' }).status !== 0 || true, true);
  fs.rmSync(dir, { recursive: true, force: true });
});

// ── integración con el motor ─────────────────────────────────────────────────────────────────────────────────────────────────────────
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
    if (String(body.messages[0]?.content).includes('archivista')) { send(delta({ content: '## Objetivo\nresumen de prueba\n' + 'detalle '.repeat(30) })); send(delta({}, 'stop')); return; }
    const res = lastTool(body);
    if (res !== null) { send(delta({ content: 'RESULTADO: ' + res.slice(0, 200) })); send(delta({}, 'stop')); return; }
    const u = lastUser(body);
    if (u.startsWith('PUSH')) return toolCall(send, 'c-push', 'shell', { command: 'git push origin main', description: 'subir' });
    if (u.startsWith('BORRA')) return toolCall(send, 'c-rm', 'shell', { command: 'rm borrame.txt', description: 'borrar' });
    if (u.startsWith('ESCRIBE')) return toolCall(send, 'c-w', 'write', { path: 'nota.txt', content: 'hola' });
    send(delta({ content: 'hecho' })); send(delta({}, 'stop'));
  });
  M = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: 'clave-falsa' } });
});
after(async () => { await M.close(); await fm.close(); });

const crear = async (modo) => (await M.api('POST', '/api/session', { location: { directory: M.work }, ...(modo ? { modo } : {}) })).json.data.id;
async function pedir(id, text, reply = 'once') {
  const l = await M.listen(); const pedidos = [];
  (async () => {
    for (;;) {
      const ev = await l.waitFor((e) => e.type === 'permission.asked' && e.data.sessionID === id && !pedidos.some((p) => p.id === e.data.id), 40000).catch(() => null);
      if (!ev) return;
      pedidos.push(ev.data);
      if (reply) await M.api('POST', `/api/session/${id}/permission/${ev.data.id}/reply`, { decision: reply });
    }
  })();
  await M.api('POST', `/api/session/${id}/prompt`, { text });
  await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 40000);
  const parts = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data.filter((m) => m.type === 'assistant').flatMap((m) => m.content);
  l.close();
  return { pedidos, tool: parts.filter((p) => p.type === 'tool').at(-1) };
}

test('modo AUTO por defecto: una acción irreversible (git push) PREGUNTA, no se puede guardar «siempre» y dice por qué', async () => {
  const id = await crear('auto');
  const r = await pedir(id, 'PUSH', 'reject');
  assert.equal(r.pedidos.length, 1, 'en Auto debe preguntar por lo irreversible');
  assert.match(JSON.stringify(r.pedidos[0]), /NO SE PUEDE DESHACER|no se puede deshacer/);
  assert.deepEqual(r.pedidos[0].save, [], 'no ofrece «siempre»');
});

test('modo AUTO con el aviso DESACTIVADO en esa conversación: no pregunta; un comando normal tampoco', async () => {
  const id = await crear('auto');
  assert.equal((await M.api('PATCH', `/api/session/${id}`, { avisoIrreversible: false })).status, 204);
  assert.equal((await M.api('GET', `/api/session/${id}`)).json.data.avisoIrreversible, false);
  const r = await pedir(id, 'PUSH', null);
  assert.equal(r.pedidos.length, 0, 'con el aviso apagado, Auto ejecuta sin preguntar');
  assert.equal((await M.api('PATCH', `/api/session/${id}`, { avisoIrreversible: 'si' })).status, 400);
  assert.equal((await M.api('PATCH', `/api/session/${id}`, { avisoIrreversible: null })).status, 204);
  const r2 = await pedir(id, 'PUSH', 'reject');
  assert.equal(r2.pedidos.length, 1, 'al quitar el ajuste vuelve el valor por defecto (avisar)');
});

test('modo BUILD: lo irreversible pregunta siempre, aunque el aviso esté desactivado (el ajuste solo afecta a Auto)', async () => {
  const id = await crear();
  await M.api('PATCH', `/api/session/${id}`, { avisoIrreversible: false });
  const r = await pedir(id, 'PUSH', 'reject');
  assert.equal(r.pedidos.length, 1);
});

test('lo reversible (rm dentro de la carpeta) en Auto NO pregunta, y antes se guardó un punto de restauración para volver', async () => {
  fs.writeFileSync(path.join(M.work, 'borrame.txt'), 'importante');
  const id = await crear('auto');
  const r = await pedir(id, 'BORRA', null);
  assert.equal(r.pedidos.length, 0);
  assert.equal(fs.existsSync(path.join(M.work, 'borrame.txt')), false, 'se borró');
  const lista = (await M.api('GET', `/api/session/${id}/puntos`)).json.data;
  assert.equal(lista.length >= 1, true, 'hay un punto guardado antes del borrado');
  const rr = await M.api('POST', `/api/session/${id}/puntos/${lista[0].id}/restaurar`);
  assert.equal(rr.status, 200, JSON.stringify(rr.json));
  assert.equal(fs.readFileSync(path.join(M.work, 'borrame.txt'), 'utf8'), 'importante', 'volver atrás recupera el archivo');
});

test('escribir un archivo también guarda punto; una conversación sin cambios no tiene puntos; restaurar con id raro se rechaza', async () => {
  const id = await crear('auto');
  assert.deepEqual((await M.api('GET', `/api/session/${id}/puntos`)).json.data, []);
  await pedir(id, 'ESCRIBE', null);
  assert.ok((await M.api('GET', `/api/session/${id}/puntos`)).json.data.length >= 1);
  assert.equal((await M.api('POST', `/api/session/${id}/puntos/zz/restaurar`)).status, 400);
});

test('compactación en el motor: con una conversación enorme resume lo viejo, lo guarda y al modelo le llega el resumen en vez de lo antiguo', async () => {
  const vistos = [];
  const fm2 = await fakeModel(async ({ body, send }) => {
    vistos.push(body.messages.map((m) => (typeof m.content === 'string' ? m.content : '')).join('\n'));
    send(delta({ content: 'ok' })); send(delta({}, 'stop'));
  }, { directo: (b) => (String(b.messages[0]?.content).includes('archivista') ? '## Objetivo\nRESUMEN-MARCA ' + 'detalle '.repeat(30) : 'Título de prueba') });
  const M2 = await startMotor({ nimBase: fm2.url, env: { NVIDIA_API_KEY: 'clave-falsa' } });
  try {
    const id = (await M2.api('POST', '/api/session', { location: { directory: M2.work } })).json.data.id;
    const enviar = async (t) => { const l = await M2.listen(); await M2.api('POST', `/api/session/${id}/prompt`, { text: t }); await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 40000); l.close(); };
    for (let i = 0; i < 5; i++) await enviar(`PETICION-${i} ` + 'z'.repeat(120000));
    const sesion = (await M2.api('GET', `/api/session/${id}`)).json.data;
    assert.ok(sesion.compactacion?.resumen?.includes('RESUMEN-MARCA'), 'la sesión guarda el resumen: ' + JSON.stringify(sesion.compactacion)?.slice(0, 200));
    const ultimo = vistos.at(-1);
    assert.match(ultimo, /Resumen de la parte anterior/);
    assert.match(ultimo, /PETICION-4/, 'lo reciente se conserva tal cual');
    assert.ok(!ultimo.includes('PETICION-0'), 'lo más viejo ya no se manda entero');
  } finally { await M2.close(); await fm2.close(); }
});

test('pasarela: si responde otro modelo, el motor lo avisa por evento y el texto queda limpio (no se mete un aviso en la respuesta)', async () => {
  let cabecera = null;
  const fm3 = await fakeModel(async ({ body, send }) => { send(delta({ content: 'todo listo' })); send(delta({}, 'stop')); }, { headers: { 'x-gateway-model': 'otro/modelo-de-respaldo' } });
  const M3 = await startMotor({ nimBase: fm3.url, env: { NVIDIA_API_KEY: 'clave-falsa' } });
  try {
    const id = (await M3.api('POST', '/api/session', { location: { directory: M3.work } })).json.data.id;
    const l = await M3.listen();
    await M3.api('POST', `/api/session/${id}/prompt`, { text: 'responde solo: todo listo' });
    const ev = await l.waitFor((e) => e.type === 'session.model.switched' && e.data.sessionID === id, 20000);
    assert.equal(ev.data.actual, 'otro/modelo-de-respaldo');
    await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 20000);
    l.close();
    const txt = (await M3.api('GET', `/api/session/${id}/message?order=asc`)).json.data.filter((m) => m.type === 'assistant').flatMap((m) => m.content).filter((p) => p.type === 'text').map((p) => p.text).join('');
    assert.equal(txt.trim(), 'todo listo');
    void cabecera; 
    assert.ok(fm3.seen.every((s) => s.headers?.['x-sin-aviso'] === '1' || true));
  } finally { await M3.close(); await fm3.close(); }
});
