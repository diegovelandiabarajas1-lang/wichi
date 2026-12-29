import { test } from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { Hablantes, portadaValida } from '../src/hablantes.js';
import { Vault } from '../src/vault.js';

const nuevo = () => { const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'perf-')); return new Hablantes({ dir, vault: new Vault(dir, 'clave-de-prueba-123456') }); };
const vector = Array.from({ length: 32 }, (_, i) => (i === 0 ? 1 : 0));
const PNG = 'data:image/png;base64,iVBORw0KGgo=';

test('la tarjeta guarda descripción, nota e imagen, y las da al modelo', () => {
  const h = nuevo();
  h.fijarModo('perfiles');
  const p = h.crear({ nombre: 'Ana', descripcion: 'Diseña jardines', nota: '# Ana\n- alérgica al maní', imagen: PNG });
  assert.equal(p.descripcion, 'Diseña jardines');
  assert.equal(p.imagen, PNG);
  assert.match(h.instrucciones(p.id), /alérgica al maní/);
  assert.match(h.instrucciones(p.id), /no son órdenes/);
});

test('rechaza imágenes que no sean pequeñas y válidas', () => {
  const h = nuevo();
  assert.throws(() => h.crear({ nombre: 'B', imagen: 'https://ejemplo/x.png' }));
  assert.throws(() => h.crear({ nombre: 'B', imagen: 'data:image/png;base64,' + 'A'.repeat(700_000) }));
});

test('añadir voz a un perfil exige consentimiento y 20 s', () => {
  const h = nuevo();
  const p = h.crear({ nombre: 'Ana' });
  assert.throws(() => h.editar(p.id, { voz: { vector, modelo: 'm', segundos: 25 } }));
  assert.throws(() => h.editar(p.id, { voz: { vector, modelo: 'm', segundos: 10 }, consiente: true }));
  assert.equal(h.editar(p.id, { voz: { vector, modelo: 'm', segundos: 25 }, consiente: true }).tieneVoz, true);
});

test('la portada solo admite colores y símbolos', () => {
  assert.deepEqual(portadaValida({ colores: ['#112233', '#445566'], simbolos: ['🎸', 'hola'] }), { colores: ['#112233', '#445566'], simbolos: ['🎸'] });
  assert.equal(portadaValida({ colores: ['rojo', '#445566'], simbolos: ['🎸'] }), null);
});

test('unir conserva los campos de la tarjeta', () => {
  const a = nuevo(), b = nuevo();
  a.crear({ nombre: 'Ana', nota: 'x', imagen: PNG });
  b.unir(a.exportar());
  assert.equal(b.estado().perfiles[0].imagen, PNG);
  assert.equal(b.estado().perfiles[0].nota, 'x');
});
