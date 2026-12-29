// Emparejamiento del celular por QR con un código de un solo uso que caduca.
// El QR nunca lleva la contraseña: el celular canjea el código y recibe las credenciales una sola vez.
// Los códigos viven solo en memoria (al reiniciar el motor, todos quedan anulados).

import { randomBytes } from 'node:crypto';

export const VIDA_MS = 120_000;

export class Emparejador {
  constructor({ vidaMs = VIDA_MS, ahora = () => Date.now() } = {}) {
    this.vidaMs = vidaMs;
    this.ahora = ahora;
    this.actual = null; // { codigo, vence, canjeado, dispositivo }
  }

  /** Crea un código nuevo y anula el anterior: solo hay un QR válido a la vez. */
  crear() {
    this.actual = { codigo: randomBytes(18).toString('base64url'), vence: this.ahora() + this.vidaMs, canjeado: false, dispositivo: '' };
    return { codigo: this.actual.codigo, vence: this.actual.vence, segundos: Math.round(this.vidaMs / 1000) };
  }

  /** @returns {'ok'|'invalido'|'vencido'|'usado'} */
  canjear(codigo, dispositivo = '') {
    const a = this.actual;
    if (!a || typeof codigo !== 'string' || codigo !== a.codigo) return 'invalido';
    if (a.canjeado) return 'usado';
    if (this.ahora() > a.vence) return 'vencido';
    a.canjeado = true;
    a.dispositivo = String(dispositivo).replace(/[^\p{L}\p{N} ._-]/gu, '').slice(0, 60);
    return 'ok';
  }

  estado() {
    const a = this.actual;
    if (!a) return { pendiente: false, canjeado: false, dispositivo: '' };
    return { pendiente: !a.canjeado && this.ahora() <= a.vence, canjeado: a.canjeado, dispositivo: a.dispositivo };
  }
}
