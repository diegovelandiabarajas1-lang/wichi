# Benchmark de razonamiento con ALU (20-nov-2026)
Problema: f(1)=1, f(2n)=f(n), f(2n+1)=f(n)+f(n+1); S = suma k=1..1000 de f(k)*((-1)^k)^f(k).
Respuesta verificada con un cálculo aparte: S = 3251 (no 3250; ninguna suma parcial da 3250). El enunciado de Diego no traía el rango; se supuso 1..1000.
| Config | Tiempo | Pasos | Respuesta | Usó ALU | Nota 1-5 |
|---|---:|---:|---|---|---:|
| A referencia | 706 s | 5 | 3251 | no (Python) | 3 |
| B optimizada (6 exp + int4) | 2405 s (tope, sin terminar) | 9 | sin respuesta (intentos S=0) | no | 2 |
| C solo enrutado | 695 s | 5 | 3251 (en recuadro) | no (Python) | 4 |
| D solo int4 | 1602 s | 10 | 3251 | no (Python) | 2 |
Rúbrica (5 pts): planteamiento correcto (1), pasos mostrados/verificados (1), uso de la ALU como se pidió (1), cálculo y resultado correctos (1), claridad y honestidad sobre errores (1).
Datos crudos: razona-<config>.json
