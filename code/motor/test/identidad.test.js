// identidad.js (0.5.54): quién es el cliente cuando entra por un proxy de confianza (tailscale serve), y la lista de usuarios permitidos.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { ipCliente, viaProxy, parseLogins, rechazoPorUsuario } from '../src/identidad.js';

const req = (h, remoteAddress = '127.0.0.1') => ({ headers: h, socket: { remoteAddress } });

test('sin confiar en el proxy: siempre la IP del socket, aunque venga X-Forwarded-For (no se puede fingir)', () => {
  assert.equal(ipCliente(req({ 'x-forwarded-for': '6.6.6.6' }), false), '127.0.0.1');
  assert.equal(ipCliente(req({}), false), '127.0.0.1');
});

test('confiando en el proxy: se usa la ÚLTIMA entrada de X-Forwarded-For (la que puso el proxy, no la que pudo fingir el cliente)', () => {
  assert.equal(ipCliente(req({ 'x-forwarded-for': '100.1.1.1' }), true), '100.1.1.1');
  assert.equal(ipCliente(req({ 'x-forwarded-for': '6.6.6.6, 100.1.1.1' }), true), '100.1.1.1', 'el cliente puso 6.6.6.6 antes del real');
  assert.equal(ipCliente(req({}), true), '127.0.0.1', 'sin la cabecera, cae al socket');
});

test('dos dispositivos de Tailscale (misma IP de socket, distinto XFF) no comparten el contador de bloqueo', () => {
  const a = ipCliente(req({ 'x-forwarded-for': '100.1.1.1' }), true);
  const b = ipCliente(req({ 'x-forwarded-for': '100.2.2.2' }), true);
  assert.notEqual(a, b);
});

test('viaProxy: solo si trae X-Forwarded-For', () => {
  assert.equal(viaProxy(req({ 'x-forwarded-for': '1.2.3.4' })), true);
  assert.equal(viaProxy(req({})), false);
});

test('parseLogins: minúsculas, recorta espacios, sin vacíos', () => {
  assert.deepEqual(parseLogins(' A@B.com, ,c@D.COM '), ['a@b.com', 'c@d.com']);
  assert.deepEqual(parseLogins(''), []);
  assert.deepEqual(parseLogins(undefined), []);
});

test('lista de usuarios: sin lista configurada, no se exige nada', () => {
  assert.equal(rechazoPorUsuario(req({ 'x-forwarded-for': '1.1.1.1' }), [], true), null);
});

test('lista de usuarios: solo se exige a lo que pasó por el proxy, nunca a lo directo', () => {
  assert.equal(rechazoPorUsuario(req({}), ['a@b.com'], true), null, 'sin X-Forwarded-For no es tráfico de Tailscale');
});

test('lista de usuarios: sin MOTOR_TRUST_PROXY no se exige nada (evita que alguien finja la cabecera sin que el admin haya activado el proxy)', () => {
  assert.equal(rechazoPorUsuario(req({ 'x-forwarded-for': '1.1.1.1', 'tailscale-user-login': 'quien-sea@x.com' }), ['a@b.com'], false), null);
});

test('lista de usuarios: el correo permitido pasa, insensible a mayúsculas', () => {
  assert.equal(rechazoPorUsuario(req({ 'x-forwarded-for': '1.1.1.1', 'tailscale-user-login': 'A@B.COM' }), ['a@b.com'], true), null);
});

test('lista de usuarios: el correo no permitido se rechaza con un motivo', () => {
  const m = rechazoPorUsuario(req({ 'x-forwarded-for': '1.1.1.1', 'tailscale-user-login': 'otro@x.com' }), ['a@b.com'], true);
  assert.match(m, /otro@x\.com.*no está permitido/);
});

test('lista de usuarios: sin cabecera de usuario (dispositivo compartido/con etiqueta) se rechaza', () => {
  const m = rechazoPorUsuario(req({ 'x-forwarded-for': '1.1.1.1' }), ['a@b.com'], true);
  assert.match(m, /no trae usuario/);
});
