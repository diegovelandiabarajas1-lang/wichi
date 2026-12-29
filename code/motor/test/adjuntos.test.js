// Los archivos que el usuario adjunta (POST /prompt {files:[{uri,name}]}) deben llegar de verdad al modelo: antes se
// guardaban en el mensaje pero `history()` solo mandaba m.text, así que el modelo nunca los veía (ni las imágenes).
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { fakeModel, delta, startMotor } from './helpers.js';

const PNG_DATA_URI = 'data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==';

async function unaVuelta({ modeloId, files }) {
  const m = await fakeModel(async ({ send }) => { send(delta({ content: 'ok' })); send(delta({}, 'stop')); });
  const M = await startMotor({ nimBase: m.url, env: { NVIDIA_API_KEY: 'k', MOTOR_RETRIES: '0' } });
  try {
    const id = (await M.api('POST', '/api/session', { model: { id: modeloId, providerID: 'nvidia' }, permissions: [{ action: '*', resource: '*', effect: 'allow' }] })).json.data.id;
    const l = await M.listen();
    await M.api('POST', `/api/session/${id}/prompt`, { text: 'mira esto', files });
    await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 10000);
    l.close();
    return m.seen.filter((r) => r.body.stream).map((r) => r.body.messages).at(-1);
  } finally { await M.close(); m.close(); }
}

test('una imagen adjunta llega como image_url cuando el modelo ve imágenes', async () => {
  const messages = await unaVuelta({ modeloId: 'nvidia/algo-vl-72b', files: [{ uri: PNG_DATA_URI, name: 'foto.png' }] });
  const userMsg = messages.find((x) => x.role === 'user' && Array.isArray(x.content));
  assert.ok(userMsg, 'debe haber un mensaje de usuario con content en array: ' + JSON.stringify(messages));
  const img = userMsg.content.find((p) => p.type === 'image_url');
  assert.ok(img, 'debe traer una parte image_url: ' + JSON.stringify(userMsg));
  assert.equal(img.image_url.url, PNG_DATA_URI);
  const texto = userMsg.content.find((p) => p.type === 'text');
  assert.match(texto.text, /mira esto/);
});

test('una imagen adjunta con un modelo sin visión se avisa por texto, no se descarta en silencio', async () => {
  const messages = await unaVuelta({ modeloId: 'nvidia/nemotron-3.5-lightning-30b-a3b', files: [{ uri: PNG_DATA_URI, name: 'foto.png' }] });
  const userMsg = messages.find((x) => x.role === 'user');
  assert.ok(userMsg, JSON.stringify(messages));
  assert.equal(typeof userMsg.content, 'string', 'sin visión, el content sigue siendo texto plano');
  assert.match(userMsg.content, /mira esto/);
  assert.match(userMsg.content, /foto\.png/);
  assert.match(userMsg.content, /no recibe imágenes/);
});

test('un archivo binario que no es imagen se avisa por su nombre (un chat de texto no puede leerlo)', async () => {
  const messages = await unaVuelta({ modeloId: 'nvidia/algo-vl-72b', files: [{ uri: 'data:application/pdf;base64,AAAA', name: 'informe.pdf' }] });
  const userMsg = messages.find((x) => x.role === 'user');
  assert.ok(userMsg, JSON.stringify(messages));
  const texto = typeof userMsg.content === 'string' ? userMsg.content : userMsg.content.find((p) => p.type === 'text')?.text;
  assert.match(texto, /informe\.pdf/);
  assert.match(texto, /no puede leer su contenido/);
});

test('sin adjuntos, el mensaje de usuario sigue siendo un texto plano (no cambia nada de lo de siempre)', async () => {
  const messages = await unaVuelta({ modeloId: 'nvidia/nemotron-3.5-lightning-30b-a3b', files: undefined });
  const userMsg = messages.find((x) => x.role === 'user');
  assert.equal(typeof userMsg.content, 'string');
  assert.equal(userMsg.content, 'mira esto');
});
