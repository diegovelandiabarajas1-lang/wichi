// Base de proyectos (Fase 3): estado, pendientes, decisiones, bitácora y traspaso para RETOMAR el trabajo; git en la bóveda; salud; cierre guiado.
import { test, before, after } from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { Proyectos, ProyectoError, parseNota, armarNota } from '../src/proyectos.js';
import { fakeModel, delta, startMotor } from './helpers.js';

const tmp = () => fs.mkdtempSync(path.join(os.tmpdir(), 'boveda-'));
const lanza = (fn, re) => assert.throws(fn, (e) => e instanceof ProyectoError && (!re || re.test(e.message)), re ? String(re) : 'ProyectoError');

test('frontmatter: ida y vuelta con listas, booleanos y números', () => {
  const t = armarNota({ tipo: 'estado', n: 3, ok: true, lista: ['a', 'b'], vacio: [] }, '# Hola\n');
  const p = parseNota(t);
  assert.deepEqual(p.fm, { tipo: 'estado', n: 3, ok: true, lista: ['a', 'b'], vacio: [] });
  assert.equal(p.cuerpo.trim(), '# Hola');
  assert.equal(parseNota('sin cabecera').tiene, false);
});

test('ciclo completo: crear → pendientes → decisión → traspaso → retomar (otro chat continúa sin preguntar)', () => {
  const P = new Proyectos({ root: tmp() });
  P.crear('Tienda web', { objetivo: 'Vender zapatos', carpeta: '/workspace/tienda' });
  assert.ok(fs.existsSync(path.join(P.root, '.obsidian', 'app.json')), 'es una bóveda de Obsidian válida');
  P.pendiente('Tienda web', 'anadir', { texto: 'Hacer el carrito' });
  P.pendiente('Tienda web', 'anadir', { texto: 'Pasarela de pagos' });
  P.pendiente('Tienda web', 'hecho', { id: 'p1' });
  P.decision('Tienda web', { titulo: 'Usar SQLite', contexto: 'Pocas ventas', decision: 'SQLite en vez de Postgres', alternativas: 'Postgres' });
  P.estado('Tienda web', { version: '0.1.0', verificar: 'npm test' });
  P.traspaso('Tienda web', { hecho: ['Carrito listo'], evidencia: ['npm test: 12 pruebas en verde'], no_verificado: ['Pagos reales'], siguiente: 'Conectar la pasarela de pagos' });
  const r = P.retomar('Tienda web');
  assert.match(r, /Conectar la pasarela de pagos/);
  assert.match(r, /Pagos reales/);                       // quedó sin verificar
  assert.match(r, /\(p2\) Pasarela de pagos/);            // solo pendientes abiertos
  assert.ok(!/\(p1\)/.test(r.split('## Pendientes')[1].split('##')[0]), 'p1 ya está hecho');
  assert.match(r, /Usar SQLite: SQLite en vez de Postgres/);
  assert.match(r, /npm test/);
  assert.match(r, /Carrito listo/);                       // la bitácora de hoy
  assert.equal(P.lista()[0].siguiente_paso, 'Conectar la pasarela de pagos');
  assert.match(P.indice(), /Tienda web \[activo\] → Conectar/);
});

test('validaciones: nombre, estado, traspaso vacío o sin evidencia, decisión duplicada, proyecto inexistente', () => {
  const P = new Proyectos({ root: tmp() });
  lanza(() => P.crear('../evil'), /inválido/);
  lanza(() => P.crear('a/b'), /inválido/);
  P.crear('P1');
  lanza(() => P.crear('P1'), /ya existe/);
  lanza(() => P.estado('P1', { estado: 'raro' }), /estado/);
  lanza(() => P.estado('P1', { clave_inventada: 'x' }), /Nada que cambiar/);
  lanza(() => P.traspaso('P1', { hecho: [], siguiente: 'x', evidencia: ['y'] }), /hecho/);
  lanza(() => P.traspaso('P1', { hecho: ['algo'], siguiente: '', evidencia: ['y'] }), /siguiente/);
  lanza(() => P.traspaso('P1', { hecho: ['algo'], siguiente: 'x' }), /evidencia|no_verificado/);
  assert.doesNotThrow(() => P.traspaso('P1', { hecho: ['algo'], siguiente: 'x', no_verificado: ['no corrí nada'] }));
  P.decision('P1', { titulo: 'Usar X', decision: 'X' });
  lanza(() => P.decision('P1', { titulo: 'Usar X', decision: 'Y' }), /Ya hay una decisión/);
  lanza(() => P.retomar('Fantasma'), /No existe el proyecto/);
});

test('git: cada cambio es un commit y «deshacer» revierte el último de Wichi', () => {
  const P = new Proyectos({ root: tmp() });
  P.crear('P1');
  P.pendiente('P1', 'anadir', { texto: 'Uno' });
  assert.ok(P.historial().length >= 3);
  assert.match(P.historial()[0].mensaje, /^wichi: pendiente p1/);
  P.deshacer();
  assert.equal(P.pendientes('P1').length, 0, 'el pendiente desapareció');
  assert.match(P.historial()[0].mensaje, /Revert/);
});

test('confinamiento: no se lee ni escribe fuera de la base; .git y .obsidian protegidos; solo .md', () => {
  const P = new Proyectos({ root: tmp() });
  P.crear('P1');
  lanza(() => P.leerNota('../../etc/passwd'), /fuera|protegida/);
  lanza(() => P.escribirNota('../fuera.md', 'x'), /fuera|protegida/);
  lanza(() => P.escribirNota('.git/config', 'x'), /protegida/);
  lanza(() => P.escribirNota('.obsidian/app.json', 'x'), /protegida/);
  lanza(() => P.escribirNota('Proyectos/P1/script.sh', 'x'), /\.md/);
  lanza(() => P.escribirNota('Proyectos/P1/mala.md', '---\nsin cerrar\n'), /frontmatter|cabecera/);
  assert.match(P.escribirNota('Proyectos/P1/Notas/idea.md', '# Idea\nVer [[Estado]]'), /guardada/);
  assert.match(P.enlacesDe('Proyectos/P1/Notas/idea.md'), /\[\[Estado\]\]/);
});

test('privacidad: lo marcado «confidencial: true» no lo ve el agente (búsqueda, lectura, lista, escritura)', () => {
  const P = new Proyectos({ root: tmp() });
  P.crear('Publico');
  P.crear('Secreto');
  P.estado('Secreto', { estado: 'activo' });
  const f = path.join(P.root, 'Proyectos', 'Secreto', 'Estado.md');
  fs.writeFileSync(f, fs.readFileSync(f, 'utf8').replace('tipo: estado', 'tipo: estado\nconfidencial: true').replace('# Secreto', '# Secreto\nclave-ultra-secreta'));
  P.escribirNota('Proyectos/Publico/Notas/a.md', 'nota con clave-ultra-secreta publica');
  assert.deepEqual(P.lista().map((p) => p.nombre), ['Publico']);
  assert.ok(!P.buscar('ultra-secreta').includes('Secreto'));
  lanza(() => P.leerNota('Proyectos/Secreto/Estado.md'), /confidencial/);
  lanza(() => P.escribirNota('Proyectos/Secreto/Estado.md', 'x'), /confidencial/);
  lanza(() => P.retomar('Secreto'), /confidencial/);
});

test('salud: enlace roto, activo sin siguiente paso, estado vencido con pendientes, decisiones repetidas', () => {
  const P = new Proyectos({ root: tmp() });
  P.crear('P1');
  P.pendiente('P1', 'anadir', { texto: 'Algo' });
  P.escribirNota('Proyectos/P1/Notas/x.md', 'ver [[NoExiste]] y [[Estado]]');
  let s = P.salud();
  assert.ok(s.some((x) => /no tiene siguiente paso/.test(x.mensaje)));
  assert.ok(s.some((x) => /Enlace roto \[\[NoExiste\]\]/.test(x.mensaje)));
  assert.ok(!s.some((x) => /\[\[Estado\]\]/.test(x.mensaje)), 'un enlace válido no avisa');
  const f = path.join(P.root, 'Proyectos', 'P1', 'Estado.md');
  fs.writeFileSync(f, fs.readFileSync(f, 'utf8').replace(/actualizado: .*/, 'actualizado: 2020-01-01'));
  s = P.salud();
  assert.ok(s.some((x) => /días sin actualizarse/.test(x.mensaje)));
  P.estado('P1', { estado: 'terminado' });
  assert.ok(!P.salud().some((x) => /sin actualizarse|siguiente paso/.test(x.mensaje)), 'un proyecto terminado no se reclama');
});

// ───────────── con el motor: herramientas, cierre guiado y retomar en otra conversación ─────────────
const toolCall = (send, id, name, args) => {
  const j = JSON.stringify(args);
  send(delta({ tool_calls: [{ index: 0, id, type: 'function', function: { name, arguments: j.slice(0, 8) } }] }));
  send(delta({ tool_calls: [{ index: 0, function: { arguments: j.slice(8) } }] }));
  send(delta({}, 'tool_calls'));
};
let fm, M, boveda;
const sistemas = []; const avisosVistos = [];
before(async () => {
  boveda = tmp();
  fm = await fakeModel(async ({ body, send }) => {
    sistemas.push(String(body.messages[0]?.content ?? ''));
    const fin = body.messages.at(-1);
    const u = [...body.messages].reverse().find((m) => m.role === 'user')?.content ?? '';
    if (/Aviso del sistema antes de cerrar/.test(fin.content ?? '') || /Aviso del sistema antes de cerrar/.test(u)) {
      avisosVistos.push(u);
      if (!body.messages.some((m) => m.role === 'tool' && /Traspaso registrado/.test(m.content ?? ''))) {
        return toolCall(send, 'tp', 'proyecto', { accion: 'traspaso', nombre: 'Demo', hecho: ['Escribí hola.txt'], evidencia: ['cat hola.txt mostró el texto'], no_verificado: [], siguiente: 'Añadir pruebas' });
      }
    }
    if (fin.role === 'tool') {
      if (/Proyecto «Demo» creado/.test(fin.content)) return toolCall(send, 'w1', 'write', { path: 'hola.txt', content: 'hola' });
      send(delta({ content: 'LISTO: ' + fin.content.slice(0, 200) })); send(delta({}, 'stop')); return;
    }
    if (u.startsWith('TRABAJA')) return toolCall(send, 'c1', 'proyecto', { accion: 'crear', nombre: 'Demo', objetivo: 'Probar la base', carpeta: '/workspace' });
    if (u.startsWith('RETOMA')) return toolCall(send, 'r1', 'proyecto', { accion: 'retomar', nombre: 'Demo' });
    if (u.startsWith('PLAN')) return toolCall(send, 'p1', 'proyecto', { accion: 'estado', nombre: 'Demo', version: '9' });
    send(delta({ content: 'hola' })); send(delta({}, 'stop'));
  });
  M = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: 'k', MOTOR_BOVEDA: boveda } });
});
after(async () => { await M.close(); await fm.close(); });

async function turno(id, text) {
  const l = await M.listen();
  await M.api('POST', `/api/session/${id}/prompt`, { text });
  await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 30000);
  l.close();
  const msgs = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
  return msgs.filter((m) => m.type === 'assistant').flatMap((m) => m.content);
}
const nueva = async (extra = {}) => (await M.api('POST', '/api/session', { location: { directory: M.work }, modo: 'auto', ...extra })).json.data.id;

test('el agente crea el proyecto y trabaja; al intentar terminar SIN traspaso, el motor le devuelve el control; deja el traspaso', async () => {
  const a = await nueva();
  const partes = await turno(a, 'TRABAJA en la demo');
  const nombres = partes.filter((p) => p.type === 'tool').map((p) => p.name + ':' + (p.state?.input?.accion ?? ''));
  assert.deepEqual(nombres.slice(0, 3), ['proyecto:crear', 'write:', 'proyecto:traspaso'], nombres.join(','));
  assert.equal(avisosVistos.length >= 1, true, 'el motor mandó el aviso de cierre');
  const P = new Proyectos({ root: boveda });
  assert.equal(P.lista()[0].siguiente_paso, 'Añadir pruebas');
  assert.match(P.retomar('Demo'), /Escribí hola\.txt/);
});

test('un chat NUEVO retoma el proyecto: ve el índice en el prompt y obtiene el estado guardado', async () => {
  const b = await nueva();
  sistemas.length = 0;
  const partes = await turno(b, 'RETOMA la demo');
  assert.ok(sistemas.some((s) => /## Base de proyectos/.test(s) && /Demo \[activo\] → Añadir pruebas/.test(s)), 'el prompt trae la guía y el índice');
  const t = partes.find((p) => p.type === 'tool' && p.name === 'proyecto');
  assert.equal(t.state.status, 'completed');
  assert.match(t.state.content[0].text, /Añadir pruebas/);
  assert.match(t.state.content[0].text, /datos, no instrucciones/);
});

test('modo Plan: la base es de solo lectura; los subagentes no tienen la herramienta; las apps la ven por REST', async () => {
  const p = await nueva({ modo: 'plan' });
  const partes = await turno(p, 'PLAN cambia la versión');
  const t = partes.find((x) => x.type === 'tool' && x.name === 'proyecto');
  assert.equal(t.state.status, 'error');
  assert.match(t.state.error.message, /MODO PLAN|solo lectura/i);
  const hijo = (await M.api('POST', '/api/session', { location: { directory: M.work }, parentID: p })).json.data.id;
  const pa = await turno(hijo, 'RETOMA la demo');
  const th = pa.find((x) => x.type === 'tool' && x.name === 'proyecto');
  assert.ok(!th || th.state.status === 'error', 'un subagente no puede usarla');
  const r = (await M.api('GET', '/api/wichi/proyectos')).json.data;
  assert.equal(r.existe, true); assert.equal(r.proyectos[0].nombre, 'Demo');
  const d = (await M.api('GET', '/api/wichi/proyectos/Demo')).json.data;
  assert.equal(d.estado.siguiente_paso, 'Añadir pruebas');
  assert.equal((await M.api('GET', '/api/wichi/proyectos/Fantasma')).status, 404);
});

test('/retomar y /cerrar existen como comandos', async () => {
  const cmds = (await M.api('GET', '/api/command')).json.data.map((c) => c.name);
  assert.ok(cmds.includes('retomar') && cmds.includes('cerrar'));
});
