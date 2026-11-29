# Wichinion vs OpenCode — tarea «simulador de rondas» (19-nov-2026)

Misma tarea (texto idéntico), mismo modelo (`nvidia/nemotron-3.5-lightning-30b-a3b` por la misma pasarela), mismas herramientas
(las dos tienen conectados la ALU real y el puente del navegador). Los permisos que pidió el servidor se respondieron «una vez» (la tarea los autoriza).
**OpenCode: 1 corrida. Wichinion: 2 corridas** (la 2.ª, tras marcar la ALU local como MCP «de confianza»). Muestra pequeña: léelo como indicio, no como estadística.

## Respuesta de referencia (calculada aparte, sin modelo)
La regla de daño dice «ataque − defensa/2» sin aclarar de quién es la defensa. Lo natural es la del **objetivo**; con eso:
daño infligido **472,75** (bruto, contando el exceso sobre unidades ya caídas; 451,75 si solo cuenta el aplicado), vida restante **18,25** (solo Bram vive),
promedio **59,0938**, diferencia **+2,75** (472,75 − 470). Con la defensa del **atacante** salen 537,5 / 5,25 / 67,1875 / +67,5.

## Resultados
| | OpenCode | Wichinion corrida 1 | Wichinion corrida 2 |
|---|---|---|---|
| Terminó | sí | sí | sí |
| Archivos | 3 (`unidades.json`, `simulador.js`, `reporte.txt`) | 3 | 3 |
| Daño total / vida restante / promedio / diferencia | 537,5 / 5,25 / 67,1875 / +67,5 | **472,75 / 18,25 / 59,0938 / +2,75** | 472,75 / 18,25 / 59,0938 / **−2,75** |
| ¿Coincide con la referencia? | no: usó la defensa del **atacante** | **sí, todo** | casi: el signo de la diferencia salió invertido |
| Script, informe y ALU coinciden entre sí | sí (internamente coherente) | sí | sí (pero el signo contradice lo pedido) |
| Usó la ALU | 5 llamadas | 5 llamadas | 10 llamadas |
| Tiempo | **103,6 s** | 118,3 s | 194,3 s |
| Pasos del agente / llamadas a herramientas | **14 / 13** | 19 / 18 | 28 / 27 |
| Errores de herramienta | **0** | 3 | 1 |
| Permisos pedidos | 0 | 15 | 26 |

## Tokens (el servidor no cobra: NVIDIA gratis; se comparan como medida de trabajo)
| | OpenCode | Wichinion 1 | Wichinion 2 |
|---|---:|---:|---:|
| Entrada nueva (sin caché) | **70 761** | 93 223 | 78 892 |
| Entrada leída de caché | 277 408 | 301 472 | 492 480 |
| **Entrada total procesada** | **348 169** | 394 695 (+13 %) | 571 372 (+64 %) |
| Entrada media por paso | 24 869 | 20 764 (−17 %) | 20 406 (−18 %) |
| Salida visible | **3 136** | 7 097 | 10 192 |
| Razonamiento | **2 533** | 3 018 | 4 649 |

## Análisis
1. **Por paso, el Wichinion manda menos texto** (~20,5 k contra ~24,9 k tokens: −17 %), pero **en esta tarea larga gastó más tokens en total**
   porque dio más pasos (19 y 28 contra 14). La ventaja de «14 veces menos tokens» que medimos era para una pregunta corta; en un bucle largo de agente
   domina cuántos pasos da el modelo, no el tamaño del prompt base (las dos plataformas pasan a depender de la caché de NVIDIA).
2. **Por qué más pasos:** el Wichinion tuvo 3 errores de herramienta en la corrida 1 (rutas/escrituras reintentadas) y en la 2 ejecutó el script y la ALU más veces para
   verificar. OpenCode hizo menos intentos y 0 errores. Esto apunta a mejorar los mensajes de error y las descripciones de herramientas del Wichinion
   (p. ej. aceptar rutas absolutas dentro de `/workspace` con mensaje claro, ya hecho) — no es un fallo de la API.
3. **Corrección:** ninguna salió perfecta de forma consistente. OpenCode entendió «defensa» como la del atacante (lectura menos natural, pero coherente de principio a fin);
   el Wichinion acertó la lectura natural las dos veces y en la corrida 2 invirtió el signo de la diferencia (error del modelo al redactar, no de cálculo).
   Con un modelo de 30 B la variación entre corridas es normal; repetir ×5 por lado daría una conclusión firme.
4. **Permisos:** el Wichinion pidió 15 y 26 permisos; OpenCode 0. No es un fallo: por defecto el Wichinion **pregunta** antes de escribir, ejecutar o usar un MCP
   (y «siempre» guarda comandos exactos), OpenCode en `/workspace` lo permite sin preguntar. Es el compromiso seguridad ↔ comodidad que se eligió. Hallazgo útil:
   en la corrida 1 la ALU (MCP local) «manchaba» la sesión y todo pasaba a modo estricto; se añadió `trusted: true` por servidor MCP (la corrida 2 ya no tuvo permisos estrictos por la ALU).
5. **Se arregló en el camino:** los MCP guardados ahora se reconectan solos al arrancar (antes quedaban «desconectados» tras reiniciar el contenedor).

## Dónde quedó cada cosa
- OpenCode: `D:\ProyectNona\OpenCode\pruebas\simulador-rondas\` (creada por la tarea en su espacio de trabajo; bórrala si no la quieres).
- Wichinion (corrida 2): `D:\Wichi\motor\workspace-docker\pruebas\simulador-rondas\`; corrida 1 guardada en `%TEMP%\pruebas-wichinion-1`.
- Cifras en bruto: `D:\Wichi\motor\bench\resultados\simulador-*.json`; referencia: `bench\simulador-referencia.cjs`; script de la prueba: `bench\tarea-simulador.mjs`.

## Corrida 3 del Wichinion: v0.3.1 con reducción de contexto (contenedor reconstruido, 20-nov-2026)
| | OpenCode | Wichinion 1 | Wichinion 2 | **Wichinion 3 (v0.3.1)** |
|---|---:|---:|---:|---:|
| Entrada total (nueva + caché) | 348 169 | 394 695 | 571 372 | **145 818** |
| Entrada media por paso | 24 869 | 20 764 | 20 406 | **7 291** |
| Pasos / llamadas | 14 / 13 | 19 / 18 | 28 / 27 | 20 / 19 |
| Tiempo | 103,6 s | 118,3 s | 194,3 s | **98,0 s** |
| Salida visible | 3 136 | 7 097 | 10 192 | 4 246 |
| Usó la ALU | 5 | 5 | 10 | 5 |
| Resultado (daño / vida / promedio / dif.) | 537,5 / 5,25 / 67,1875 / +67,5 | 472,75 / 18,25 / 59,0938 / +2,75 | 472,75 / 18,25 / 59,0938 / −2,75 | 537,5 / 5,25 / 67,1875 / +67,5 |

La entrada total bajó **−63 %** frente a la corrida 1 y **−74 %** frente a la 2, y quedó **−58 % por debajo de OpenCode**; por paso, 3,4 veces menos que OpenCode.
Tiempo total 98 s (la más rápida). **Corrección:** esta vez el modelo usó la defensa del atacante, igual que OpenCode (537,5 / 5,25 / …), no la lectura natural; es variación del modelo, no de la reducción.
Permisos: 15 (5 de ellos de MCP; 1 estricto). Las 3 corridas del Wichinion y la de OpenCode confirman que el resultado depende más de la interpretación del modelo que del servidor.
