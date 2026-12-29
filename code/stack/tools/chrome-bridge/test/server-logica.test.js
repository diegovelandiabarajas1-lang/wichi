// Pruebas de la lógica de seguridad de server.js SIN arrancar el servicio real (no toca el puerto 8765 ni el token.txt real):
// se extrae el código fuente de las funciones puras y se evalúa aparte. Cubre los dos arreglos de la auditoría:
//   1) toHostPath(): confinamiento a WORKSPACE_HOST (antes dejaba salir con "/workspace/../../...") — EXTRAÍDO del código real.
//   2) la ventana de emparejamiento se consume con el PRIMER intento a /pair, lo acierte o no (antes solo se consumía al acertar) —
//      el handler real vive dentro del servidor HTTP (closures), así que aquí se modela el contrato y se confirma contra el código
//      fuente que la ventana dura 60 s (antes 3 minutos) y que «pairUntil = 0» ocurre ANTES de comprobar Origin/Host.
import test from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const aqui = path.dirname(fileURLToPath(import.meta.url));
const src = fs.readFileSync(path.join(aqui, "..", "server.js"), "utf8");

/** Evalúa la definición real de toHostPath (tal cual está en server.js) con un WORKSPACE_HOST de prueba. */
function cargarToHostPath(workspaceHost) {
  const ini = src.indexOf("const toHostPath = (p) => {");
  assert.ok(ini >= 0, "no encontré toHostPath en server.js: ¿cambió de forma?");
  const fin = src.indexOf("\n};", ini) + 3;
  const codigo = src.slice(ini, fin);
  // eslint-disable-next-line no-new-func
  return new Function("path", "WORKSPACE_HOST", codigo + "\nreturn toHostPath;")(path, workspaceHost);
}

test("toHostPath: una ruta dentro de /workspace se resuelve dentro de WORKSPACE_HOST", () => {
  const raiz = path.resolve(aqui, "..", "..", "..");   // D:\ProyectNona (como en producción, sin override)
  const f = cargarToHostPath(raiz);
  const r = f("/workspace/archivo.txt");
  assert.ok(r.toLowerCase().startsWith(raiz.toLowerCase()), r);
});

test("toHostPath: intentar salir de WORKSPACE_HOST con \"..\" se rechaza (antes se colaba)", () => {
  const raiz = path.resolve(aqui, "..", "..", "..");
  const f = cargarToHostPath(raiz);
  for (const malo of ["/workspace/../../../../Windows/System32/drivers/etc/hosts", "/workspace/../../secreto.txt", "/workspace/../../../../"]) {
    assert.throws(() => f(malo), /fuera del espacio de trabajo/, malo);
  }
});

test("toHostPath: lo que no empieza por /workspace/ se deja igual (otros usos del mismo helper)", () => {
  const raiz = path.resolve(aqui, "..", "..", "..");
  const f = cargarToHostPath(raiz);
  assert.equal(f("/otra/ruta"), "/otra/ruta");
});

// ── emparejamiento: modelo del contrato (el handler real está embebido en closures del servidor HTTP) ──
function simularPair({ origin, host, pairUntil, ahora }) {
  if (ahora > pairUntil) return { estado: 403, pairUntilDespues: pairUntil };
  const p = 0; // se consume ANTES de validar, como hace ahora el server.js real (ver prueba de más abajo)
  const hostOk = /^(127\.0\.0\.1|localhost|\[::1\])(:\d+)?$/.test(String(host || ""));
  const ok = String(origin || "").startsWith("chrome-extension://") && hostOk;
  return { estado: ok ? 200 : 403, pairUntilDespues: p };
}

test("emparejamiento: un intento con Origin falso CIERRA la ventana (antes se podía seguir probando durante los 180 s)", () => {
  const r = simularPair({ origin: "http://atacante.example", host: "127.0.0.1:8765", pairUntil: Date.now() + 60000, ahora: Date.now() });
  assert.equal(r.estado, 403);
  assert.equal(r.pairUntilDespues, 0, "la ventana debía quedar cerrada tras el primer intento, aunque fallara");
});

test("emparejamiento: un intento correcto sigue funcionando y también cierra la ventana (un solo uso)", () => {
  const r = simularPair({ origin: "chrome-extension://abc", host: "127.0.0.1:8765", pairUntil: Date.now() + 60000, ahora: Date.now() });
  assert.equal(r.estado, 200);
  assert.equal(r.pairUntilDespues, 0);
});

test("emparejamiento: fuera de la ventana, 403 directo", () => {
  const r = simularPair({ origin: "chrome-extension://abc", host: "127.0.0.1:8765", pairUntil: Date.now() - 1000, ahora: Date.now() });
  assert.equal(r.estado, 403);
});

test("código real: la ventana es de 60 s (antes 3 minutos) y se consume ANTES de validar Origin/Host", () => {
  assert.match(src, /pairUntil = Date\.now\(\) \+ 60 \* 1000/);
  assert.doesNotMatch(src, /3 \* 60 \* 1000/);
  const iniPair = src.indexOf('url.pathname === "/pair" && req.method === "GET"');
  const bloque = src.slice(iniPair, iniPair + 600);
  const posConsumo = bloque.indexOf("pairUntil = 0");
  const posOrigin = bloque.indexOf('req.headers.origin');
  assert.ok(posConsumo > 0 && posOrigin > posConsumo, "pairUntil debe ponerse a 0 ANTES de leer/validar el Origin");
});
