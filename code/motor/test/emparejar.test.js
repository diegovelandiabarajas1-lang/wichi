import test from 'node:test';
import assert from 'node:assert/strict';
import { Emparejador } from '../src/emparejar.js';

test('el código sirve una sola vez', () => {
  const e = new Emparejador();
  const { codigo } = e.crear();
  assert.equal(e.canjear(codigo, 'Mi celular'), 'ok');
  assert.equal(e.canjear(codigo), 'usado');
  assert.deepEqual(e.estado(), { pendiente: false, canjeado: true, dispositivo: 'Mi celular' });
});

test('el código caduca y uno nuevo anula el anterior', () => {
  let t = 1000;
  const e = new Emparejador({ vidaMs: 500, ahora: () => t });
  const viejo = e.crear().codigo;
  const nuevo = e.crear().codigo;
  assert.equal(e.canjear(viejo), 'invalido');
  t += 501;
  assert.equal(e.canjear(nuevo), 'vencido');
  assert.equal(e.estado().pendiente, false);
});

test('sin código creado no se canjea nada', () => {
  assert.equal(new Emparejador().canjear(undefined), 'invalido');
});

test('de extremo a extremo: el celular canjea el código sin contraseña y con ella entra', async () => {
  const { startMotor, fakeModel } = await import('./helpers.js');
  const modelo = await fakeModel([]);
  const m = await startMotor({ nimBase: modelo.url });
  try {
    const base = m.base;
    const creado = await m.api('POST', '/api/wichi/emparejar');
    const codigo = creado.json.data.codigo;
    const canjear = (c) => fetch(base + '/api/wichi/emparejar/canjear', { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify({ codigo: c, dispositivo: 'Pixel' }) });
    assert.equal((await canjear('falso')).status, 404);
    const r = await canjear(codigo);
    assert.equal(r.status, 200);
    const { usuario, clave } = (await r.json()).data;
    const info = await fetch(base + '/api/info', { headers: { authorization: 'Basic ' + Buffer.from(usuario + ':' + clave).toString('base64') } });
    assert.equal(info.status, 200);
    assert.equal((await canjear(codigo)).status, 410);
    assert.equal((await fetch(base + '/api/wichi/emparejar', { method: 'POST' })).status, 401);
  } finally { await m.motor.close(); await modelo.close(); }
});

test('cadena: solo vale el QR más reciente y el nombre del celular llega limpio al PC', async () => {
  const { startMotor, fakeModel } = await import('./helpers.js');
  const modelo = await fakeModel([]);
  const m = await startMotor({ nimBase: modelo.url });
  try {
    const crear = async () => (await m.api('POST', '/api/wichi/emparejar')).json.data.codigo;
    const canjear = (codigo, dispositivo) => fetch(m.base + '/api/wichi/emparejar/canjear', { method: 'POST', body: JSON.stringify({ codigo, dispositivo }) });
    const primero = await crear();
    const segundo = await crear();
    assert.equal((await canjear(primero, 'A')).status, 404);
    assert.equal((await canjear(segundo, 'Pixel <8>\n')).status, 200);
    assert.deepEqual((await m.api('GET', '/api/wichi/emparejar')).json.data, { pendiente: false, canjeado: true, dispositivo: 'Pixel 8' });
    await crear();
    assert.deepEqual((await m.api('GET', '/api/wichi/emparejar')).json.data, { pendiente: true, canjeado: false, dispositivo: '' });
  } finally { await m.motor.close(); await modelo.close(); }
});

test('cadena: tras varios códigos falsos se bloquea el intento, incluso con el bueno', async () => {
  const { startMotor, fakeModel } = await import('./helpers.js');
  const modelo = await fakeModel([]);
  const m = await startMotor({ nimBase: modelo.url, env: { MOTOR_MAX_AUTH_FAILS: '3' } });
  try {
    const codigo = (await m.api('POST', '/api/wichi/emparejar')).json.data.codigo;
    const canjear = (c) => fetch(m.base + '/api/wichi/emparejar/canjear', { method: 'POST', body: JSON.stringify({ codigo: c }) });
    for (let i = 0; i < 3; i++) assert.equal((await canjear('falso' + i)).status, 404);
    const bloqueado = await canjear(codigo);
    assert.equal(bloqueado.status, 429);
    assert.ok(Number(bloqueado.headers.get('retry-after')) > 0);
  } finally { await m.motor.close(); await modelo.close(); }
});