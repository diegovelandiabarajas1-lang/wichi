// Modo Equipo: un orquestador lanza miembros (cada uno con su tarea y su zona) y TODO pasa por él (estrella). Con un modelo falso guionizado.
import { test, before, after } from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fakeModel, delta, startMotor, sleep } from './helpers.js';

const toolCall = (send, id, name, args) => {
  const j = JSON.stringify(args);
  send(delta({ tool_calls: [{ index: 0, id, type: 'function', function: { name, arguments: j.slice(0, 8) } }] }));
  send(delta({ tool_calls: [{ index: 0, function: { arguments: j.slice(8) } }] }));
  send(delta({}, 'tool_calls'));
};
const texto = (send, t) => { send(delta({ content: t })); send(delta({}, 'stop')); };
const ultimo = (b) => b.messages.at(-1);
const lastUser = (b) => [...b.messages].reverse().find((m) => m.role === 'user')?.content ?? '';

let fm, M;
const ofrecidas = { orq: [], miembro: [] };
const llamadas = [];     // todas las herramientas que pidió cada rol, para comprobar el flujo
let intentoVM = false;
let concurrenteMax = 0, enCurso = 0;

before(async () => {
  fm = await fakeModel(async ({ body, send }) => {
    const sistema = String(body.messages[0]?.content ?? '');
    const nombres = (body.tools ?? []).map((t) => t.function.name);
    const fin = ultimo(body);
    const esOrq = sistema.includes('ORQUESTADOR');
    const quien = esOrq ? 'orq' : /Eres «(\w+)», miembro de un equipo/.exec(sistema)?.[1] ?? '?';
    if (esOrq) ofrecidas.orq.push(nombres); else ofrecidas.miembro.push(nombres);
    const reg = (n) => llamadas.push(`${quien}:${n}`);

    if (esOrq) {
      const u = lastUser(body);
      if (fin.role === 'tool') {
        const c = fin.content;
        if (c.startsWith('Equipo lanzado')) { reg('esperar'); return toolCall(send, 'o-esp', 'equipo_esperar', { segundos: 30 }); }
        const p = /\[PETICIÓN (p\d+)\] (\w+) → (\w+)/.exec(c);
        if (p) { reg('responder'); return toolCall(send, 'o-res-' + p[1], 'equipo_responder', { id: p[1], decision: 'aprobar', mensaje: `${p[3]}, dime el número que usas.` }); }
        if (c.includes('Nadie está trabajando')) { reg('final'); return texto(send, 'FIN: ' + c.replace(/\s+/g, ' ').slice(0, 900)); }
        reg('esperar'); await sleep(50); return toolCall(send, 'o-esp-' + Math.random().toString(36).slice(2, 6), 'equipo_esperar', { segundos: 30 });
      }
      if (u.startsWith('EQUIPO3')) {
        reg('lanzar');
        return toolCall(send, 'o-lan', 'equipo_lanzar', { miembros: [
          { nombre: 'Ana', rol: 'Código', tarea: 'TAREA ANA: escribe a/hola.txt', zona: ['a/*'] },
          { nombre: 'Beto', rol: 'Código', tarea: 'TAREA BETO: necesitas un dato de Ana', zona: ['b/*'] },
          { nombre: 'Carla', rol: 'Diseño', tarea: 'TAREA CARLA: solo di listo', vm: true },
        ] });
      }
      if (u.startsWith('EQUIPO6')) return toolCall(send, 'o-lan6', 'equipo_lanzar', { miembros: ['a', 'b', 'c', 'd', 'e', 'f'].map((n) => ({ nombre: 'M' + n, tarea: 'x' })) });
      return texto(send, 'hecho solo');
    }
    // ───── miembros ─────
    enCurso++; concurrenteMax = Math.max(concurrenteMax, enCurso);
    try {
      if (fin.role === 'tool') {
        const c = fin.content;
        if (quien === 'Ana') { reg('final'); return texto(send, 'Ana lista: escribí a/hola.txt'); }
        if (quien === 'Beto' && c.startsWith('Error: Fuera de tu zona')) { reg('pedir'); return toolCall(send, 'b-ped', 'pedir_a_equipo', { para: 'Ana', mensaje: '¿Qué número usas?' }); }
        if (quien === 'Beto' && c.startsWith('Respuesta de Ana')) { reg('final'); return texto(send, 'Beto usa: ' + c.replace(/\s+/g, ' ').slice(0, 200)); }
        reg('final'); return texto(send, `${quien} terminó: ${c.slice(0, 120)}`);
      }
      const u = lastUser(body);
      if (u.includes('De parte de')) { reg('responde'); return texto(send, 'El número es 42'); }
      if (quien === 'Ana') {
        reg('escribe'); await sleep(700);
        return toolCall(send, 'a-wr', 'write', { path: 'a/hola.txt', content: 'hola de Ana' });
      }
      if (quien === 'Beto') { reg('intruso'); return toolCall(send, 'b-wr', 'write', { path: 'a/intruso.txt', content: 'no debería' }); }
      if (quien === 'Carla') {
        intentoVM = nombres.some((n) => n.startsWith('pantalla'));
        reg('final'); return texto(send, 'Carla: listo');
      }
      return texto(send, 'ok');
    } finally { enCurso--; }
  });
  M = await startMotor({ nimBase: fm.url, env: { NVIDIA_API_KEY: 'clave-falsa', MOTOR_EQUIPO_CONCURRENCIA: '2', MOTOR_EQUIPO_RONDAS: '3' } });
});
after(async () => { await M.close(); await fm.close(); });

const crear = async (extra = {}) => (await M.api('POST', '/api/session', { location: { directory: M.work }, ...extra })).json.data.id;
async function turno(id, text, ms = 60000) {
  const l = await M.listen();
  await M.api('POST', `/api/session/${id}/prompt`, { text });
  await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, ms);
  l.close();
  const msgs = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
  return msgs.filter((m) => m.type === 'assistant').flatMap((m) => m.content);
}

test('apagado por defecto: sin interruptor no se ofrecen las herramientas del equipo; con él sí; en Plan no', async () => {
  const id = await crear();
  ofrecidas.orq.length = 0;
  await turno(id, 'hola');
  assert.equal(ofrecidas.orq.length, 0, 'sin equipo no hay guía de orquestador');
  assert.equal((await M.api('GET', `/api/session/${id}/equipo`)).json.data.activo, false);
  assert.equal((await M.api('PATCH', `/api/session/${id}`, { equipo: true })).status, 204);
  assert.equal((await M.api('GET', `/api/session/${id}`)).json.data.equipo, true);
  await turno(id, 'dime algo');
  assert.ok(ofrecidas.orq.at(-1).includes('equipo_lanzar') && ofrecidas.orq.at(-1).includes('equipo_esperar'), 'con equipo ofrece sus herramientas');
  await M.api('PATCH', `/api/session/${id}`, { modo: 'plan' });
  ofrecidas.orq.length = 0;
  await turno(id, 'otra cosa');
  assert.equal(ofrecidas.orq.length, 0, 'en Plan no hay orquestador (solo lectura)');
  assert.equal((await M.api('PATCH', `/api/session/${id}`, { equipo: false })).status, 204);
});

test('más de 5 miembros: error claro', async () => {
  const id = await crear({ modo: 'auto' });
  await M.api('PATCH', `/api/session/${id}`, { equipo: true });
  const partes = await turno(id, 'EQUIPO6');
  const t = partes.find((p) => p.type === 'tool' && p.name === 'equipo_lanzar');
  assert.equal(t.state.status, 'error');
  assert.match(t.state.error.message, /máximo 5 miembros/);
});

test('equipo de 3: zonas, cola (2 a la vez), petición mediada por el orquestador, rondas y VM sin escritorio', async () => {
  const id = await crear({ modo: 'auto' });
  await M.api('PATCH', `/api/session/${id}`, { equipo: true });
  llamadas.length = 0; enCurso = 0; concurrenteMax = 0; ofrecidas.miembro.length = 0;
  const l = await M.listen();
  await M.api('POST', `/api/session/${id}/prompt`, { text: 'EQUIPO3 construye el proyecto' });
  // la cola: con concurrencia 2, una de las tres espera turno
  let vistoCola = false;
  for (let i = 0; i < 40 && !vistoCola; i++) {
    const eq = (await M.api('GET', `/api/session/${id}/equipo`)).json.data;
    vistoCola = eq.miembros.some((m) => m.estado === 'en-cola');
    if (!vistoCola) await sleep(50);
  }
  assert.ok(vistoCola, 'con tope 2, el tercero debe esperar en cola');
  await l.waitFor((e) => e.type.startsWith('session.execution.') && e.type !== 'session.execution.started' && e.data.sessionID === id, 60000);
  l.close();
  const msgs = (await M.api('GET', `/api/session/${id}/message?order=asc`)).json.data;
  const partes = msgs.filter((m) => m.type === 'assistant').flatMap((m) => m.content);
  const final = partes.filter((p) => p.type === 'text').map((p) => p.text).join(' ');
  assert.match(final, /FIN:/, 'el orquestador termina con su resumen');
  // el flujo en estrella: lanzó → esperó → respondió la petición → esperó → resumió
  assert.ok(llamadas.includes('orq:lanzar') && llamadas.includes('orq:responder') && llamadas.includes('orq:final'), llamadas.join(','));
  assert.ok(llamadas.includes('Beto:pedir') && llamadas.includes('Ana:responde'), 'Beto pidió a Ana por el orquestador y Ana respondió: ' + llamadas.join(','));
  assert.ok(llamadas.indexOf('orq:responder') < llamadas.indexOf('Ana:responde'), 'Ana solo recibió el mensaje DESPUÉS de que el orquestador lo aprobó');
  assert.match(final, /Beto usa:.*El número es 42/, 'Beto recibió la respuesta de Ana: ' + final.slice(0, 600));
  // zona: Ana escribió en la suya; Beto NO pudo escribir en la de Ana
  assert.equal(fs.readFileSync(path.join(M.work, 'a', 'hola.txt'), 'utf8'), 'hola de Ana');
  assert.equal(fs.existsSync(path.join(M.work, 'a', 'intruso.txt')), false, 'Beto no pudo escribir fuera de su zona (ni en modo Auto)');
  // nunca más de 2 trabajando a la vez
  assert.ok(concurrenteMax <= 2, 'concurrencia máxima ' + concurrenteMax);
  // Carla pidió VM, pero no hay escritorio conectado en esta prueba: trabajó sin él y no tuvo herramientas pantalla_*
  assert.equal(intentoVM, false);
  const lanz = partes.find((p) => p.type === 'tool' && p.name === 'equipo_lanzar');
  assert.match(lanz.state.content[0].text, /escritorio virtual no está disponible/);
  assert.ok(ofrecidas.miembro.every((n) => !n.includes('memoria')), 'los miembros no escriben en la memoria permanente');
  // estado final del equipo y sesiones hijas guardadas
  const eq = (await M.api('GET', `/api/session/${id}/equipo`)).json.data;
  assert.equal(eq.miembros.length, 3);
  assert.ok(eq.miembros.every((m) => m.estado === 'listo'), JSON.stringify(eq.miembros.map((m) => m.estado)));
  assert.equal(eq.rondas, 1);
  assert.ok(eq.tokens >= 0);
  const hijos = (await M.api('GET', '/api/session')).json.data.filter((s) => s.parentID === id);
  assert.equal(hijos.length, 3);
  assert.ok(hijos.every((h) => h.equipoDe === id && h.sinPreguntas));
});

test('un miembro no puede encender su propio equipo', async () => {
  const id = await crear();
  const hijo = (await M.api('POST', '/api/session', { location: { directory: M.work }, parentID: id })).json.data.id;
  assert.equal((await M.api('PATCH', `/api/session/${hijo}`, { equipo: true })).status, 400);
});
