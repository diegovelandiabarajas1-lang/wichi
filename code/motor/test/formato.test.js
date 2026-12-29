// Formato de respuesta pedido por el usuario: detección y cierre que obliga a respetarlo.
import { test, before, after } from 'node:test';
import assert from 'node:assert/strict';
import { formatoEstricto, cumpleFormato, normalizar, avisoFormato } from '../src/formato.js';
import { fakeModel, delta, startMotor } from './helpers.js';

test('detecta cuando el usuario fija las respuestas posibles', () => {
  const f = formatoEstricto('Haz X. Requisitos: no me muestres el proceso, solo dime "todo listo" o "falló". No necesitas adjuntar nada.');
  assert.deepEqual(f.permitidas, ['todo listo', 'falló']);
  assert.deepEqual(formatoEstricto('No me muestres el código ni la salida de las pruebas, solo dime al final "listo" o "falló".').permitidas, ['listo', 'falló']);
  assert.deepEqual(formatoEstricto('Responde solo «sí» o «no».').permitidas, ['sí', 'no']);
  assert.deepEqual(formatoEstricto('Contesta únicamente con "OK".').permitidas, ['OK']);
  assert.equal(formatoEstricto('Crea un archivo llamado "DONE.md" y luego responde "listo".'), null, 'una cita suelta no fija el formato');
  assert.equal(formatoEstricto('Escribe un informe detallado'), null);
  assert.equal(formatoEstricto(''), null);
});

test('cumpleFormato: exacto, ignorando markdown, comillas, puntuación, mayúsculas y acentos', () => {
  const f = { permitidas: ['todo listo', 'falló'] };
  for (const ok of ['todo listo', 'Todo listo.', '**todo listo**', '«Todo listo»', '"falló"', 'FALLO', '  falló!  ', '`todo listo`']) assert.ok(cumpleFormato(ok, f), ok);
  for (const mal of ['Evidencia de verificación: ejecuté pytest', 'todo listo, todas las pruebas pasan', '[Pasarela: respondió x] todo listo', '', 'listo']) assert.ok(!cumpleFormato(mal, f), mal);
  assert.ok(cumpleFormato('cualquier cosa', null));
  assert.equal(normalizar('**Falló.**'), 'fallo');
  assert.match(avisoFormato(f, 2), /«todo listo» o «falló»[\s\S]*último intento/);
});

// ── en el motor ──
let fm, M, respuestas = [];
before(async () => {
  fm = await fakeModel(async ({ body, send }) => {
    const n = body.messages.filter((m) => m.role === 'user').length;
    const ultimo = String(body.messages.filter((m) => m.role === 'user').at(-1)?.content ?? '');
    const r = ultimo.includes('NO respeta el formato') ? respuestas.shift() ?? 'todo listo' : respuestas.shift() ?? 'todo listo';
    void n; send(delta({ content: r })); send(delta({}, 'stop'));
  });
  M = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: 'clave-falsa' } });
});
after(async () => { await M.close(); await fm.close(); });

async function pedir(texto) {
  const id = (await M.api('POST', '/api/session', { location: { directory: M.work } })).json.data.id;
  const l = await M.listen();
  await M.api('POST', `/api/session/${id}/prompt`, { text: texto });
  await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 30000);
  l.close();
  const textos = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data.filter((m) => m.type === 'assistant').map((m) => m.content.filter((p) => p.type === 'text').map((p) => p.text).join(''));
  return textos.filter(Boolean);
}

test('motor: si el agente responde con un informe y el usuario pidió solo «todo listo» o «falló», se le obliga a contestar de nuevo', async () => {
  respuestas = ['Evidencia de verificación: ejecuté las pruebas y pasaron.', 'todo listo'];
  const t = await pedir('Haz algo. Solo dime "todo listo" o "falló".');
  assert.equal(t.length, 2, JSON.stringify(t));
  assert.equal(t.at(-1), 'todo listo');
});

test('motor: si ya responde bien no hay segunda vuelta; sin formato pedido tampoco', async () => {
  respuestas = ['falló'];
  assert.deepEqual(await pedir('Haz algo. Solo dime "todo listo" o "falló".'), ['falló']);
  respuestas = ['Aquí tienes un informe largo con todo detalle.'];
  assert.equal((await pedir('Cuéntame cómo estás')).length, 1);
});

test('motor: tope de 2 intentos (no se cicla si el agente insiste)', async () => {
  respuestas = ['informe 1', 'informe 2', 'informe 3', 'informe 4'];
  const t = await pedir('Solo dime "listo" o "falló".');
  assert.equal(t.length, 3, JSON.stringify(t));
});
