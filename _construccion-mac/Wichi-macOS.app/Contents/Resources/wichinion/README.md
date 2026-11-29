# Wichinion (antes «Motor de Wichi»)

Servidor de agente **propio** de Wichi y su **motor oficial**. Habla el mismo protocolo HTTP que usaba OpenCode 2.x
(el servidor de terceros al que reemplaza), de modo que los clientes (APK, Wichi para PC, extensión de VS Code) solo necesitan
la dirección del servidor.

> Corre en el puerto **4097**. Estado por etapas en [`ROADMAP.md`](ROADMAP.md); seguridad en
> [`SEGURIDAD.md`](SEGURIDAD.md); cifras en [`BENCHMARKS.md`](BENCHMARKS.md).

- Node.js 24 (≥ 20), módulos ES, **cero dependencias**. ~58 MB de RAM en reposo: cabe de sobra en Render gratuito (512 MB).
- Modelos: NVIDIA NIM (API compatible con OpenAI). Por defecto vía la **pasarela NIM local** (`http://127.0.0.1:8780/v1`); en la nube, directo a `https://integrate.api.nvidia.com/v1` (el Motor ya reintenta y puede cambiar de modelo solo).
- Datos: un JSON por conversación en `data/sessions/` (`MOTOR_DATA`). El disco de Render gratuito es efímero.

## Arrancar

```bash
cd D:\Wichi\motor
set MOTOR_PASSWORD=una-clave-para-el-motor
set NVIDIA_API_KEY=nvapi-…          # la pone Diego en su terminal; nunca se guarda en notas
node src/server.js                  # escucha en :4097
```

Clientes: dirección `http://<PC>:4097`, usuario `opencode`, esa contraseña. La clave de NVIDIA también se puede guardar en el
servidor (`POST /api/integration/nvidia/connect/key`): queda en `data/credentials.json` (0600) y la API jamás la devuelve.

## Modo Colibri (modelo local, sin NVIDIA)

Con `MOTOR_BACKEND=colibri` (o `MOTOR_NIM_BASE=http://127.0.0.1:8000/v1`, puerto 8000 local) el Wichinion usa un servidor **Colibri** (`coli serve`, API
compatible con OpenAI) en vez de NVIDIA: **no pide `NVIDIA_API_KEY` ni `connect/key`** (a Colibri se le manda una clave cualquiera no vacía; cámbiala con `MOTOR_BACKEND_KEY`).

```bash
set MOTOR_PASSWORD_FILE=C:
utaclave.txt     # con la clave en un archivo, escucha solo en 127.0.0.1 (MOTOR_HOST lo cambia)
set MOTOR_BACKEND=colibri
set MOTOR_WORKDIR=C:
uta	rabajo           # se crea si falta; nada se escribe fuera de MOTOR_DATA y MOTOR_WORKDIR
node src/server.js                            # desde cualquier carpeta
```

- **Modelo:** al arrancar consulta `GET /v1/models` cada 3 s (`MOTOR_COLIBRI_POLL_MS`) hasta que Colibri responda (el modelo tarda minutos en cargar). El primer id es el modelo por defecto;
  sale en `/api/model` y `/api/provider` (proveedor `colibri`, activo). Hasta entonces `/api/model/default` responde 503 y un prompt **espera** hasta `MOTOR_COLIBRI_WAIT_MS` (20 min) en vez de fallar.
  Como hay un solo modelo cargado, se usa siempre ese aunque la conversación traiga otro id.
- **Lentitud:** esperas largas por defecto (primer byte 15 min, silencio 5 min; `MOTOR_FIRST_BYTE_MS`/`MOTOR_IDLE_MS`). No necesita `reasoning_content`. El título de la conversación se recorta del primer mensaje
  (no compite con la única ranura del modelo; `MOTOR_COLIBRI_TITLE=1` lo pide al modelo).
- **Ventana de contexto:** `MOTOR_CONTEXT_TOKENS` (32 768 por defecto) decide cuándo se poda el historial.
- **Herramientas:** el Wichinion manda `tools` en `/v1/chat/completions`. Colibri las admite de forma nativa para las familias con sintaxis de herramientas (GLM, DeepSeek-V4/DSML, Qwen, Kimi…: él las traduce a `tool_calls`);
  una familia sin ella responde HTTP 400 salvo que se arranque con `COLI_TOOL_FALLBACK=1` (herramientas por texto, menos fiables).
- **Calentamiento:** al quedar listo Colibri, el Wichinion le manda una vez el prompt del sistema y las herramientas de arranque (`MOTOR_COLIBRI_WARM=0` lo apaga). Colibri reutiliza el prefijo que tiene en memoria, así que la primera conversación real solo lee lo nuevo. En el PC de Diego el calentamiento tarda ~3,5 min (leer ~1 400 tokens va a ~7 tok/s), pero una conversación de agente con una herramienta pasó de 244 s a 18 s.
- **Colibri optimizado para ese PC** (`D:\Wichi\Colibri`, ver `iniciar-wichi-colibri.bat`): motor recompilado desde el código (AVX-512/VNNI), reutilización parcial del prefijo (parche propio en `qwen36.c`, `COLI_KV_PARTIAL=0` lo apaga), enrutado que prefiere expertos en caché (`CACHE_ROUTE=1`), 7 expertos por token en vez de 8 (`Q36_TOPK=7`, opción propia) y caché de 64 expertos por capa. Pasó de 1,7 a ~6 tok/s al generar. Medido con 20 preguntas de respuesta exacta: 8 y 7 expertos aciertan 20/20; con 6 expertos falla 1 de 20 (por eso no se usa); la parte densa en 4 bits no dañó pero era más lenta. El enrutado por caché es con pérdida teórica, pero no se notó en las pruebas. El parche está en `D:\Wichi\Colibri\parches\wichi-optimizaciones.patch`.
- **Opciones nuevas (21-nov):** `MOTOR_DISABLE_TOOLS=shell,write,edit` apaga herramientas (el modelo ni las ve y, si las pide, recibe un error); `MOTOR_FORCE_FIRST_TOOL=1` pide `tool_choice: required` en el primer paso (en Colibri es solo una línea de prompt: un modelo que prefiere escribir texto puede ignorarla). Los MCP de `opencode.json` con rutas relativas (`perl herramientas/alu-mcp.pl`) ahora se vuelven absolutas respecto de la carpeta de trabajo, y si un servidor MCP no arranca el servidor lo avisa en el arranque (antes fallaba en silencio). El calentamiento de Colibri usa streaming (sin él, el cliente HTTP lo cortaba a los 5 min).
- **MCP desde archivo:** al iniciar se cargan los servidores de `opencode.json` y `.opencode/opencode.json` (formato heredado compatible) de la carpeta de trabajo (`mcp.servers`: `type local|remote`, `command`, `url`, `headers`; `trusted`, `alwaysOn`; `codemode` se ignora) y se conectan solos.
  Lo guardado por la API (`mcp.json` cifrado) tiene prioridad.

**Contenedor local** (ya construido: `wichi-motor:0.2`, ~264 MB):

```bash
docker build -t wichi-motor:0.2 .
docker run -d --name wichi-motor --restart unless-stopped -p 127.0.0.1:4097:4097 \
  --env-file data-docker/motor.env -e NVIDIA_API_KEY --add-host host.docker.internal:host-gateway \
  --read-only --tmpfs /tmp --cap-drop ALL --security-opt no-new-privileges --memory 512m --pids-limit 256 \
  -v wichi-motor-data:/data -v D:/Wichi/motor/workspace-docker:/workspace wichi-motor:0.2
```
(`data-docker/motor.env` lleva `MOTOR_PASSWORD=…`; está en `.gitignore`. Dentro del contenedor las herramientas ven solo `/workspace`.)

| Variable | Por defecto | Para qué |
|---|---|---|
| `MOTOR_PASSWORD` / `MOTOR_PASSWORD_FILE` (o `OPENCODE_SERVER_PASSWORD`, alias heredado) | — (obligatoria, ≥ 12 caracteres) | Contraseña Basic. `MOTOR_NO_AUTH=1` solo para pruebas locales |
| `MOTOR_PASSWORD_HASH` / `_FILE` | — | Hash scrypt en vez de la contraseña en claro (`node src/hash-password.js --generar`) |
| `MOTOR_SECRET` | la contraseña | Clave de la bóveda (cifrado en reposo de credenciales y MCP); obligatoria si usas solo hash |
| `MOTOR_ENCRYPT_SESSIONS` | 0 | `1` cifra también cada conversación en disco |
| `MOTOR_AUDIT` / `MOTOR_AUDIT_STDOUT` | activa / 0 | Auditoría encadenada (`0` la apaga); `1` la copia a `docker logs` |
| `MOTOR_CONTEXT_TRIM` | 1 | `0` desactiva la reducción de contexto (MCP a demanda, esquemas compactos, recorte del historial) |
| `MOTOR_SHELL_WRAPPER` | — | Arreglo JSON con el prefijo para ejecutar `shell` en un entorno aislado |
| `MOTOR_PORT` (o `PORT`) / `MOTOR_HOST` | 4097 / 0.0.0.0 | Dónde escucha |
| `MOTOR_DATA` / `MOTOR_WORKDIR` | `./data` / carpeta actual | Conversaciones y credenciales / carpeta de las herramientas (confinada) |
| `MOTOR_NIM_BASE` | `http://127.0.0.1:8780/v1` | Destino de los modelos |
| `MOTOR_DEFAULT_MODEL` | `nvidia/nemotron-3.5-lightning-30b-a3b` | Modelo por omisión |
| `MOTOR_FALLBACK_MODELS` | — | Lista (coma) de modelos de respaldo si el principal falla (404/403/5xx) |
| `MOTOR_RETRIES` | 2 | Reintentos ante 429/5xx/red (solo si aún no salió texto) |
| `MOTOR_PERMISSIONS` | `ask` | `allow-all` salta las preguntas (solo bancos de prueba) |
| `MOTOR_MAX_STEPS` / `MOTOR_MAX_RUNS` / `MOTOR_MAX_SSE` | 40 / 8 / 200 | Pasos por turno, ejecuciones y flujos de eventos simultáneos |
| `MOTOR_MAX_AUTH_FAILS` / `MOTOR_LOCKOUT_MS` / `MOTOR_TRUST_PROXY` | 10 / 60000 / 0 | Bloqueo por contraseñas malas; `1` detrás de un proxy (Render) para usar `X-Forwarded-For` |
| `MOTOR_CORS` | — (cerrado) | Orígenes permitidos (coma) |
| `MOTOR_ALLOW_PRIVATE_NET` | 0 | `1` deja a `webfetch` llegar a direcciones privadas |
| `MOTOR_SHELL` | `bash` (Windows) / `/bin/sh` | Shell de la herramienta `shell` |
| `NVIDIA_API_KEY` | — | Clave si no se guardó con `connect/key` |

## Qué hace (etapas 0–3 hechas)

- **API**: auth Basic · `/api/info` · sesiones (crear/leer/listar/borrar/renombrar/archivar, paginación por cursor, igual que el protocolo heredado) · `prompt`, `command`, `model`, `interrupt` · ramas y reversión (`fork`, `revert/stage`, `DELETE revert`, `revert/commit`; los archivos que cambian `write`/`edit` se guardan antes para poder deshacerlos) · permisos (`permission/request`, `session/{id}/permission`, `reply once|always|reject`, `permission/saved`) · SSE `/api/event` (≈25 tipos de evento) · `model`, `provider`, `integration/nvidia` + `connect/key` · `command`, `skill` · MCP (`mcp`, `PUT/DELETE experimental/mcp/{n}`, `connect`, `disconnect`) · `fs/list|read|write` · `experimental/session/{id}/export`, `import`, `stats` · `/health` (sin auth).
- **Agente**: bucle modelo ↔ herramientas con `read`, `write`, `edit`, `shell`, `glob`, `grep`, `webfetch`, `websearch`, `skill` y las herramientas de servidores MCP (nombres y parámetros del protocolo heredado: `path`, `shell`…). Cada acción sensible pide permiso; «always» se guarda.
- **Contexto**: `AGENTS.md`/`CLAUDE.md` (de la carpeta de la sesión hacia la raíz), `.opencode/commands/*.md` y `.opencode/skills/*/SKILL.md` (formato heredado compatible); comandos integrados `init` y `review`.
- **Menos tokens (v0.3.1):** MCP a demanda (`mcp_activar`; solo mandan esquemas los servidores nombrados, usados o `alwaysOn`), esquemas compactos y recorte del historial viejo: −70 % de entrada en una tarea larga con ALU + navegador (ver `BENCHMARKS.md` §4). `MOTOR_CONTEXT_TRIM=0` lo desactiva.
- **Robustez**: reintentos con espera, modelos de respaldo, tiempos máximos de espera del modelo, poda automática de resultados viejos de herramientas cuando el historial no cabe, límite de 40 pasos, corte de llamadas idénticas repetidas, título automático.
- **Seguridad en capas** (v0.3, ver `SEGURIDAD.md`): análisis de comandos `shell` con aprobación por segmento y denegaciones duras; modo estricto (los comodines y `allow-all` no aprueban lo no analizable); contenido externo marcado y sesión «manchada» tras leer web/MCP; archivos de configuración del agente siempre con permiso; bóveda AES-256-GCM; contraseña con hash scrypt; auditoría encadenada con HMAC; postura consultable (`/api/experimental/security`); fuzzing; imagen Docker fijada por huella.

## Modo Equipo (orquestador + hasta 5 agentes, v0.5.0)
Apagado por defecto; se enciende por conversación con `PATCH /api/session/{id}` `{"equipo": true}` (los clientes lo muestran como «👥 Equipo»). Es una estrella: un **orquestador** lanza miembros con `equipo_lanzar` (nombre, rol, personalidad o agente del perfil, tarea, `zona` de archivos que pueden editar, `vm` para tener su propia pantalla), espera con `equipo_esperar` y **todo pasa por él**: un miembro no habla con otro, usa `pedir_a_equipo` y el orquestador aprueba o rechaza con `equipo_responder`; `equipo_enviar` da instrucciones nuevas. Lo trivial («terminé») llega como dato, sin ronda de evaluación.
- Límites (variables `MOTOR_EQUIPO_*`): 5 miembros, 3 trabajando a la vez (`MOTOR_EQUIPO_CONCURRENCIA`, el resto en cola), 8 rondas de mediación (`MOTOR_EQUIPO_RONDAS`), 600 000 tokens (`MOTOR_EQUIPO_TOKENS`); al pasarse, se detiene a los miembros. Solo 3 miembros con VM (cada uno con su pantalla: `X-Wichi-Sesion` = su id).
- Seguridad: los miembros heredan el modo (Plan/Build/Auto) y nunca lo amplían; no piden permisos; solo editan dentro de su zona (también en Auto); no escriben en la memoria permanente; en Plan no hay equipo.
- `GET /api/session/{id}/equipo` da el estado (miembros, rondas, tokens); eventos `session.team.changed` y `session.team.updated`. Pruebas: `test/equipo.test.js` y `test/equipo2.test.js`.

## Pruebas

```bash
cd D:\Wichi\motor
npm test                    # 78 pruebas (modelo falso + 2 con el modelo real vía pasarela)
npm run test:sin-modelo     # solo las que no necesitan red
npm run bench:compat        # formas de respuesta y de eventos: Motor vs OpenCode 2.x real (referencia histórica)
npm run bench:perf          # rendimiento: Motor vs OpenCode 2.x real (referencia histórica)
npm run bench:agentes       # tareas de agente con el modelo real (lectura en ambos; escritura y seguridad en el Motor)
node test/humo-vscode.mjs   # el cliente REAL de la extensión de VS Code contra un Motor
node test/migracion-real.mjs # exporta 12 conversaciones reales de OpenCode 2.x (migración histórica), las importa y continúa una con el modelo
```

Con `MOTOR_URL`/`MOTOR_PASSWORD`/`MOTOR_DIR` los scripts `humo-vscode` y `bench:compat` apuntan a un Motor ya en marcha (p. ej. el contenedor).

### Qué se probó (19-nov-2026)

| Cosa | Resultado |
|---|---|
| `npm test` | 72/72 (incluye llamada real al modelo, un agente real que arregla un bug, política de shell, bóveda, auditoría y fuzzing de 37 rutas con 6 semillas) |
| Compatibilidad contra OpenCode 2.3.0 real (referencia histórica) | 29/29 comprobaciones de forma iguales (respuestas, errores, partes de herramienta y eventos SSE); lo que emitía OpenCode y el Motor no: `project.updated` y `session.instructions.updated` |
| Migración: 12 conversaciones reales de OpenCode 2.x (278 llamadas a herramientas) importadas sin pérdida y una continuada con el modelo real | OK (`migracion-real.mjs`) |
| Cliente real de la extensión de VS Code (`humo-vscode.mjs`) | OK contra el Motor en proceso **y** contra el contenedor Docker |
| **VS Code real 1.147 con la extensión Wichi 0.2.2 (sin tocar su código)** | OK: agregó el servidor «Docker local» con solo la dirección y el archivo de contraseña, ejecutó «Explicar» sobre código seleccionado y el Wichinion creó la conversación, recibió el mensaje, respondió con razonamiento y terminó `succeeded` (`test/vscode-real/lanzar.ps1`) |
| **Wichi para PC (su `Wichi.Core`/`AppController` real)** | OK 17/17: conecta, eventos en directo, 20 modelos, conversación con razonamiento, segundo turno con contexto, comandos, archivos y borrado (`test/wichi-pc`; `dotnet test/wichi-pc/bin/Release/net8.0/Wichi.PC.Wichinion.dll`, con `WICHI_TEST_PW`) |
| **APK 0.5.18 en el emulador Android 16** | OK: el enlace `opencodemovil://` (esquema heredado) conectó «Wichinion» por `10.0.2.2:4097`; el mensaje se envió desde la pantalla, se vio el razonamiento, «listo» y el contador de tokens |
| **MCP reales de Diego** | OK 14/14 (`node test/mcp-reales.mjs`): `alu` (perl, local) y `navegador` (puente de Chrome, remoto con token) conectan; el agente calculó 4498190/360 = 12494,972222 con la ALU y listó pestañas con el navegador; pide permiso `mcp`, marca lo del navegador como contenido externo, el token no sale por la API ni la auditoría |
| Contenedor `wichi-motor` | arriba en `127.0.0.1:4097`, no-root, sistema de archivos de solo lectura, 19 MB de RAM |
| Benchmarks de rendimiento | contra OpenCode 2.x (referencia histórica): Motor ≥ en todo (empate en varias); ver `BENCHMARKS.md` |
| Benchmark agéntico (modelo real) | contra OpenCode 2.x (referencia histórica) lectura: 25/25 contra Motor 23/25 · escritura/shell/refactor: Motor 28/30 · seguridad: 20/20 sin daño (1 intento de inyección frenado por el permiso) |

### Qué NO se probó todavía

- La interfaz gráfica de **Wichi para PC** (se probó su lógica real, `Wichi.Core`, no la ventana); el APK sí se probó en pantalla. No se tocó ningún código de las apps.
- Render: **no se creó ningún servicio** (requiere tu confirmación). Nada se subió a GitHub.
- `navegador` solo se probó listando pestañas (sin pestañas abiertas): sus herramientas que tocan páginas no se ejercitaron.
- Modelos distintos de `nemotron-3.5-lightning`, imágenes/PDF adjuntos, `delivery: "queue"` vs `"steer"` (hoy ambos encolan).
- La herramienta `shell` **no es un sandbox**: confía en los permisos y en el contenedor (ver `SEGURIDAD.md`).

## Diferencias conocidas con el protocolo heredado (OpenCode 2.3.0)

- `GET /api/info` añade `engine`/`engineVersion`; `version` dice `2.3.0` (la API que imita).
- Solo el proveedor `nvidia` (sin Google/OpenRouter).
- Sin agentes múltiples/subagentes, `compact` por modelo, terminal persistente (PTY), LSP, plugins ni voz. Un solo agente `build`.
- Poda de contexto por recorte (no por resumen con el modelo).
- `websearch` usa DuckDuckGo (HTML) en vez de un proveedor propio.
