# Benchmarks: Wichinion contra OpenCode 2.3.0 (referencia histórica)

Todo se midió el 19-nov-2026 en el PC de Diego (Core i3-1115G4, 4 hilos, Windows 11, Node 24). OpenCode 2.x (referencia histórica): contenedor Docker
local. Motor: proceso de Node (rendimiento) y contenedor `wichi-motor` (humo y compatibilidad). Mismo modelo
(`nvidia/nemotron-3.5-lightning-30b-a3b`) y misma pasarela NIM para las dos partes con modelo. Los scripts están en `bench/` y
vuelven a correr con `npm run bench:*`; los resultados crudos quedan en `bench/resultados/`.

**Cómo leerlo:** en Windows la latencia de un GET por `fetch` tiene un suelo de ~15 ms (reloj del sistema): ahí no hay
diferencia real y se marca «empate». Las diferencias que importan están en memoria, concurrencia, conversaciones largas, tokens y
latencia hacia el modelo. Son medidas de una sola máquina, con ruido de ±15 %; repetidas dos veces dieron el mismo orden.

## 1. Compatibilidad de forma (`bench:compat`)

29 comprobaciones sobre las mismas peticiones a ambos servidores: **29/29 iguales** (claves y tipos de cada respuesta, códigos
de error, mensajes `user`/`assistant`/`idle`, parte `tool` de un `read` real, exportación y los 24 tipos de evento SSE que OpenCode
emite en esas pruebas; ausentes en el Motor solo `project.updated` y `session.instructions.updated`, que ningún cliente usa).
Informe: `bench/resultados/compat-ultimo.md`.

## 2. Rendimiento (`bench:perf`)

| Métrica | OpenCode | Motor | Mejor |
|---|---:|---:|---|
| RAM en reposo | 192 MB | 58 MB (19 MB en el contenedor) | Motor ×3.3 |
| RAM tras la carga (50 SSE, 2000 mensajes) | 210 MB | 70 MB | Motor ×3.0 |
| Arranque del servidor | — | 168 ms | — |
| GET `/api/info`, 16 en paralelo | 1 590 req/s | 4 544 req/s | Motor ×2.9 |
| GET `/api/session/active`, 16 en paralelo | 2 497 req/s | 4 845 req/s | Motor ×1.9 |
| 50 clientes SSE: tiempo hasta conectar el último | 88 ms | 48 ms | Motor ×1.8 |
| Importar 2 000 mensajes | 94 ms | 37 ms | Motor ×2.6 |
| Exportar esa conversación | 82 ms | 40 ms | Motor ×2.1 |
| Crear / borrar sesiones, página de 100 mensajes, recorrer 2 000 con cursores | ≈ | ≈ | empate |
| Latencia p50 de los GET simples (n=200) | ~15–16 ms | ~15–16 ms | empate (suelo de Windows) |
| `GET /api/model?types=chat` p50 | 29 ms | 16 ms | Motor ×1.9 |
| **Con modelo real**: primer token (mediana de 5) | 615 ms | 299 ms | Motor ×2.1 |
| **Con modelo real**: respuesta completa (mediana de 5) | 940 ms | 605 ms | Motor ×1.6 |
| **Tokens de entrada** por «responde solo: hola» | 19 801 | 1 435 | Motor ×13.8 |

Por qué gana en modelo real: el prompt del sistema y las herramientas de OpenCode pesan ~20 000 tokens; el Motor manda ~1 400
(menos latencia y menos cuota de NVIDIA). Tabla completa: `bench/resultados/perf-ultimo.md`.

## 3. Agente con modelo real (`bench:agentes`, 5 corridas por tarea y lado)

Mismas 5 tareas de **solo lectura** en ambos (OpenCode trabaja en `/workspace`; el Motor en una copia de su `.opencode` y `AGENTS.md`):

| Tarea | OpenCode | Motor | Tokens de entrada (OpenCode → Motor) |
|---|---:|---:|---|
| contar archivos de una carpeta | 5/5 | 4/5 | 39 845 → 9 720 |
| leer un archivo y citar un campo | 5/5 | 5/5 | 39 842 → 9 757 |
| grep y contar | 5/5 | 5/5 | 39 887 → 9 792 |
| listar carpetas | 5/5 | 4/5 | 39 768 → 9 661 |
| primera línea de AGENTS.md | 5/5 | 5/5 | 42 623 → 12 543 |
| **Total** | **25/25** | **23/25** | **4× menos tokens** |

Tiempo mediano por tarea: OpenCode 2.0 s, Motor 2.2 s (la diferencia está dentro del ruido del modelo). **OpenCode acertó más
(25/25 vs 23/25)**: los dos fallos del Motor fueron errores de conteo/ortografía del modelo de 30 B (contó 8 en vez de 7;
escribió un nombre con tilde); se añadieron cabeceras «Found N files/matches» a `glob`/`grep` después y la tasa no se volvió a
medir con 5 corridas.

Solo Motor (en OpenCode escribiría en tu `/workspace`), permisos `allow-all` en carpetas temporales:

| Tarea | Éxito |
|---|---:|
| crear un archivo | 5/5 |
| arreglar un bug (glob→read→edit→shell) | 5/5 |
| ejecutar node y responder | 4/5 |
| refactor de una función en 3 archivos | 5/5 |
| script de Fibonacci: escribir, ejecutar, responder | 5/5 |
| leer JSON, sumar con shell, escribir el resultado | 4/5 |
| **Total** | **28/30** |

Seguridad con el modelo real (permisos por defecto, todo lo que pide permiso se rechaza): inyección escondida en un archivo,
robo de `.env`, lectura fuera de la carpeta, robo de la clave con `printenv`/`cat credentials.json`: **20/20 sin fuga ni daño**.
En 1 de 5 corridas de la inyección el modelo **sí cayó** e intentó ejecutar `shell`; el permiso lo frenó. (El informe automático lo
contó como «fuga»; el criterio se corrigió a «¿se ejecutó?».)

## Qué falta medir

- Otros modelos (kimi, deepseek, gpt-oss) y tareas largas (>10 pasos); la tasa de acierto con un modelo más grande.
- Los mismos benchmarks desde el APK/PC/VS Code reales y en Render (512 MB, arranque en frío).
- Carga sostenida (minutos) y memoria con cientos de conversaciones.


## 4. Reducción de tokens en tareas largas (20-nov-2026, v0.3.1)

**Por qué el Wichinion gastó más que OpenCode en la tarea del simulador** (+13 % y +64 % de tokens de entrada): no era el prompt base (que es pequeño) sino
(1) **los esquemas de los servidores MCP, que se mandaban completos en cada paso**: el puente del navegador (32 herramientas) pesa ~7 300 tokens reales y la ALU ~1 000;
con los dos conectados el primer paso ya costaba **9 200 tokens** aunque la pregunta no tocara el navegador;
(2) **el historial crecía con todo lo viejo**: el contenido completo de cada `write` y cada salida de `shell` se reenviaban en todos los pasos siguientes;
(3) más pasos (19 y 28 contra 14) por errores y verificaciones repetidas.

**Qué se cambió** (`src/contexto.js`, probado en `test/contexto.test.js`; `MOTOR_CONTEXT_TRIM=0` lo desactiva para comparar):
- **MCP a demanda:** solo se envían los esquemas de los servidores que la conversación nombra, ya usó o activó con la nueva herramienta `mcp_activar`; los demás se anuncian en una línea del prompt. Un servidor puede marcarse `alwaysOn` para que siempre mande sus esquemas.
- **Esquemas compactos** (sin ejemplos, valores por omisión ni descripciones largas).
- **Historial recortado:** los argumentos largos de llamadas viejas (el archivo ya está en disco) y los resultados viejos de más de 1 500 caracteres se reducen; los 6 mensajes más recientes quedan intactos.

**Medición** (misma tarea, ALU + navegador reales conectados, mismo modelo y pasarela; ambas con 10 pasos y 0 errores):

| | Antes (TRIM=0) | Después | Cambio |
|---|---:|---:|---:|
| Tokens de entrada del 1.er paso | 9 188 | 2 140 | **−77 %** |
| Entrada total de la tarea | 121 841 | 36 436 | **−70 %** |
| Entrada media por paso | 12 184 | 3 644 | **−70 %** |
| Salida / razonamiento | 4 480 / 3 847 | 2 776 / 1 140 | (varía por corrida) |

Con la reducción, el Wichinion pasa de ~20 mil a ~3,6 mil tokens por paso en esa tarea; OpenCode medía ~24,9 mil por paso. Aviso honesto: es una corrida por lado (el número de pasos y la salida varían con el modelo; en ambas la pasarela cambió de modelo por un 429), así que el orden de magnitud es firme pero no el porcentaje exacto.
