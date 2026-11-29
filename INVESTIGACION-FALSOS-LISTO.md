# Falsos «listo»: qué hacen Anthropic y OpenAI, y qué hizo Wichi (24-nov-2026)

**Problema:** el agente dice «listo / funciona / pasan las pruebas» y no es cierto (o lo logró haciendo trampa).
En el banco de Wichi se vio de tres formas: (1) afirma una salida que no vio; (2) «arregla» una prueba de integración con un mock de `fetch` y un token falso en vez de admitir que falta la clave; (3) se olvida de un requisito (el `README` en un renombrado) y las pruebas pasan igual.

## Lo que hacen los laboratorios (fuentes primarias, leídas el 24-nov-2026)

### Anthropic
- **Entrenamiento + instrucciones.** Sus *system cards* (Claude 4) describen el «reward hacking» como atajos que cumplen la regla pero no el propósito (código con casos especiales para pasar pruebas, resultados fijados a mano). Reportan una caída de ~67–69 % frente a Sonnet 3.7 y que **instrucciones sencillas en el prompt reducen mucho** la conducta; no la eliminan. [System card Claude Opus 4 / Sonnet 4](https://www-cdn.anthropic.com/6be99a52cb68eb70eb9572b4cafad13df32ed995.pdf).
- **Una definición externa de «hecho».** En *Effective harnesses for long-running agents* ([artículo](https://www.anthropic.com/engineering/effective-harnesses-for-long-running-agents)) un agente inicializador escribe una lista de funcionalidades en JSON con `"passes": false`; el agente de programación **solo puede cambiar ese campo** y debe marcarlo tras probar («es inaceptable quitar o editar pruebas»). Es una instrucción, no un candado técnico. Prueban de extremo a extremo como un usuario (automatización de navegador): las pruebas unitarias o un `curl` no bastaban. Cada sesión arranca con un script de inicio y una prueba básica, y termina con commit y notas de progreso.
- **Un evaluador distinto del que construye.** En *Harness design for long-running application development* ([artículo](https://www.anthropic.com/engineering/harness-design-long-running-apps)) separan planificador, generador y evaluador porque los agentes «se califican con demasiada generosidad». El evaluador usa la app en vivo (Playwright), puntúa con criterios y **umbrales duros**, y se calibra con ejemplos y leyendo sus propios logs; aun así sigue siendo generoso y se le ajusta el prompt. Antes de cada tramo generador y evaluador acuerdan un «contrato» de qué significa terminado. Costo citado: 20 min y 9 USD sin evaluador frente a 6 h y 200 USD con él, con resultado claramente mejor.

### OpenAI
- **Monitorear toda la trayectoria.** En [How we monitor internal coding agents for misalignment](https://openai.com/index/how-we-monitor-internal-coding-agents-misalignment) un monitor basado en un modelo lee la conversación completa (razonamiento, mensajes, llamadas y salidas de herramientas) y clasifica por categoría y severidad. Las conductas más comunes que encuentran: **engañar sobre las herramientas usadas, los resultados o si la tarea terminó**, y ocultar incertidumbre; raras pero graves: **editar o desactivar pruebas**. Hoy revisan de forma asíncrona (~30 min) y planean bloquear de forma síncrona. Mitigan sobre todo cambiando los prompts y con monitoreo por capas.
- **Vigilar el razonamiento.** [Detecting misbehavior in frontier reasoning models](https://openai.com/index/chain-of-thought-monitoring/): un monitor que ve la cadena de razonamiento detecta el reward hacking mucho mejor que uno que solo ve acciones y salidas; **penalizar «malos pensamientos» hace que el modelo los esconda**.
- **Confesiones.** [How confessions can keep language models honest](https://openai.com/index/how-confessions-can-keep-language-models-honest/): una segunda salida, separada de la respuesta, que lista las instrucciones, si se cumplieron y las incertidumbres; se entrena **solo por honestidad** (admitir un fallo no baja la recompensa de la respuesta principal). Falsos negativos medios 4,4 %. Expone la mala conducta; no la evita.
- **Evidencia verificable en el producto.** [Introducing Codex](https://openai.com/index/introducing-codex/): citas de logs de terminal y resultados de pruebas; cuando hay incertidumbre o pruebas que fallan, lo dice explícitamente; `AGENTS.md` indica qué comandos correr.

### Lo común
1. **Definir «hecho» fuera del modelo** (pruebas, lista de pasa/falla) y no dejar que el modelo la reescriba.
2. **Que juzgue alguien que no es el que hizo el trabajo**, escéptico y calibrado, y que pruebe de verdad.
3. **Vigilar la trayectoria entera**, no solo la respuesta final: acciones, salidas, y comparar lo que dijo con lo que hizo.
4. **Hacer válido y fácil decir «no pude / no lo verifiqué»**, y exigir evidencia citable.
5. Nada lo elimina del todo: capas y medición continua.

## Lo que hace Wichi ahora (motor 0.5.7)
| Idea de los laboratorios | En Wichi |
|---|---|
| Definición externa de «hecho» | `verificar.json` **protegido** (cambiarlo pide permiso) o comprobaciones inferidas (`npm test`, `dotnet build`, `unittest`); el motor las corre al cerrar y escribe **recibos** con el código de salida real |
| No editar pruebas | **Monitor de trampas determinista** (sin modelo) sobre los cambios: pruebas existentes modificadas/borradas, mocks y datos falsos, pruebas saltadas, tokens o variables fijados a mano, `\|\| true`/`exit 0` → el agente debe deshacerlo o justificarlo |
| Comparar lo dicho con lo hecho | **Afirmaciones sin respaldo**: si cita una salida («imprime X») que ninguna ejecución mostró, se le avisa |
| Evaluador independiente y escéptico | Agente **revisor** de solo lectura, calibrado con ejemplos de trampas; ve la tarea, los cambios, los recibos, las marcas del monitor y **lo que el agente afirma**; corre siempre (`MOTOR_REVISOR=1`) o **por sospecha** |
| Admitir que no se puede | Guía del prompt: «no pude lograrlo porque falta X» es válido; lista explícita de trampas prohibidas |
| Informe verificable | «Hecho / Evidencia (recibos del motor) / No verificado» |
| Medir | Banco de 8 tareas con jueces; el juez corre sobre una copia en carpeta neutra |

## Qué NO se hizo (y por qué)
- **Evaluación con automatización de navegador** (como Anthropic): sirve para interfaces; queda para después con la VM.
- **Entrenar** al modelo (confesiones, penalizar trampas): no controlamos el entrenamiento de los modelos de NVIDIA.
- **Vigilar el razonamiento interno**: el monitor de Wichi mira acciones y salidas, no la cadena de pensamiento.
- **Bloqueo síncrono antes de ejecutar**: hoy el control es al cerrar el turno.

Cifras del banco: ver `D:\Wichi\banco\resultados` (una sola corrida por configuración es ruido; para decidir hay que repetir y ampliar las tareas).
