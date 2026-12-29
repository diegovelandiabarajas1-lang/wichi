// Estabilidad: errores sueltos no tumban al Motor; mensajes claros cuando el servidor de modelos no está encendido.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import net from 'node:net';
import { EventEmitter } from 'node:events';
import { instalarManejadores } from '../src/estabilidad.js';
import { pista, streamChat, LlmError } from '../src/llm.js';

const puertoLibre = () => new Promise((res) => { const s = net.createServer(); s.listen(0, '127.0.0.1', () => { const p = s.address().port; s.close(() => res(p)); }); });

test('un error suelto se registra y el proceso SIGUE vivo', () => {
  const proc = new EventEmitter(); const logs = [], audits = []; let salio = null;
  instalarManejadores({ proc, log: (m) => logs.push(m), audit: (t, m) => audits.push([t, m]), exit: (c) => { salio = c; } });
  proc.emit('unhandledRejection', new Error('boom'));
  proc.emit('uncaughtException', new Error('bam'));
  assert.equal(salio, null);
  assert.equal(logs.length, 2);
  assert.match(logs[0], /promesa sin manejar.*boom/s);
  assert.match(logs[1], /excepción sin capturar.*bam/s);
  assert.equal(audits.length, 2);
});

test('los secretos no llegan al registro', () => {
  const proc = new EventEmitter(); const logs = [];
  instalarManejadores({ proc, log: (m) => logs.push(m), exit: () => {}, limpiar: (s) => s.replaceAll('nvapi-secreto', '[secreto]') });
  proc.emit('unhandledRejection', new Error('falló con nvapi-secreto'));
  assert.doesNotMatch(logs[0], /nvapi-secreto/);
  assert.match(logs[0], /\[secreto\]/);
});

test('5 errores en un minuto: guarda lo pendiente y sale con código 1 (una sola vez)', async () => {
  const proc = new EventEmitter(); const orden = []; let t = 0;
  instalarManejadores({ proc, log: () => {}, guardar: async () => { orden.push('guardar'); }, exit: (c) => orden.push('exit' + c), ahora: () => t });
  for (let i = 0; i < 8; i++) { t += 1000; proc.emit('unhandledRejection', new Error('x' + i)); }
  await new Promise((r) => setTimeout(r, 20));
  assert.deepEqual(orden, ['guardar', 'exit1']);
});

test('errores espaciados (más de un minuto entre ellos) NO provocan la salida', async () => {
  const proc = new EventEmitter(); let salio = null; let t = 0;
  instalarManejadores({ proc, log: () => {}, exit: (c) => { salio = c; }, ahora: () => t });
  for (let i = 0; i < 20; i++) { t += 30000; proc.emit('unhandledRejection', new Error('x')); }   // 2 por minuto
  await new Promise((r) => setTimeout(r, 20));
  assert.equal(salio, null);
});

test('pista: solo para servidores locales con la conexión rechazada', () => {
  const rechazo = { cause: { code: 'ECONNREFUSED' } };
  assert.match(pista(rechazo, 'http://host.docker.internal:8780/v1'), /puerto 8780.*no está encendido.*pasarela NIM/s);
  assert.match(pista(rechazo, 'http://127.0.0.1:8000/v1'), /puerto 8000/);
  assert.equal(pista(rechazo, 'https://integrate.api.nvidia.com/v1'), '');
  assert.equal(pista({ cause: { code: 'ETIMEDOUT' } }, 'http://127.0.0.1:8780/v1'), '');
});

test('con la pasarela apagada, el error del modelo lo explica y conserva el código', async () => {
  const puerto = await puertoLibre();   // nadie escucha ahí
  await assert.rejects(async () => { for await (const _ of streamChat({ baseURL: `http://127.0.0.1:${puerto}/v1`, key: 'k', model: 'm', messages: [] })) { /* nada */ } }, (e) => {
    assert.ok(e instanceof LlmError);
    assert.equal(e.status, 502);
    assert.match(e.message, /^No se pudo contactar al modelo: ECONNREFUSED/);
    assert.match(e.message, /no está encendido/);
    return true;
  });
});
