---
name: biblioteca-aot-estado
description: Qué biblioteca de Ñ ya corre en el ejecutable AOT (6 nov 2026) y qué falta; Diego quiere borrar el punto «Biblioteca» del README cuando esté todo.
metadata:
  node_type: memory
  type: project
  originSessionId: 41a10b51-4b74-4cae-960b-a92ff83ddc8a
  modified: 2026-11-06T20:47:31.016Z
---

El 6 nov 2026 el runtime nativo pasó de 295 a 521 de 1166 nombres y de 297 a 511 de 608 ejemplos que compilan (batería: 521 de 619 iguales a la VM). A6: generadores, asíncronas, `sistema`, JSON, red, `datos`. A7: el tipo `arreglo` y `numerico` completo (Fourier, álgebra lineal, bits, E/S binaria). Falta: `estilo` 57, página/lienzo 31, `nativo` 12, NEÑ 540, y el tipo `grande` (bits enormes y arreglos i64/u64 dan hoy un error claro).

**Why:** Diego pidió «elimina el punto malo "Biblioteca" … todo lo que corre en el navegador con JIT corre en AOT». Hasta que esté todo, el punto del README se queda pero con las cifras exactas (no se borra: sería mentir). En un navegador de verdad solo se puede con WebAssembly (no hay emscripten aquí); en la consola la VM tampoco tiene página, así que la paridad es el mismo error «necesita un anfitrión con página».

**How to apply:** lo siguiente por rentabilidad es `nativo` (12) o NEÑ (540); `estilo`/página solo tienen paridad de error en consola. Leer `D:\ProyectoPersonal\conocimiento\n\07-hoja-de-ruta.md` (cuarta tanda) antes. Probar siempre contra la VM con una suite `exp-aot-*.js` por biblioteca y correr la batería completa (caza firmas `lista|arreglo` que las suites no ven). Copias de WSL `~/pjs`, `~/dev`, `~/dev3` (`verif-c/sync*.sh`); la batería lanzada con nohup muere: usar run_in_background con el wsl en primer plano.
