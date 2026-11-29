# Wichi: el ecosistema de IA de Diego

**Documento generado el {{FECHA}}** · Todo vive en `D:\Wichi` (más la carpeta de configuración y herramientas del PC, `D:\ProyectNona\OpenCode`, que es del usuario y conserva ese nombre por historia).

Este documento explica, de punta a punta, cómo está armado **Wichi** hoy, y al final (apéndice) trae **el código fuente completo** de todas las piezas. Se regenera con `python D:\Wichi\herramientas\generar-ecosistema.py` (texto: `herramientas\ecosistema-cuerpo.md`).

> **El motor de Wichi es Wichinion**, un motor propio (en algunos archivos antiguos todavía aparece como «Motor de Wichi»). Diego decidió sacar del ecosistema al servidor de agente de terceros que se usaba antes (OpenCode): los textos de este documento que lo mencionan son históricos o describen nombres de archivos y variables que Wichinion acepta por compatibilidad. Las cifras medidas de Wichinion están en el §11 (incluye lo que sí y lo que no gana).

## Índice
1. [Qué es Wichi (resumen)](#1-qué-es-wichi-resumen)
2. [Historia y decisiones](#2-historia-y-decisiones)
3. [Mapa de carpetas y de puertos](#3-mapa-de-carpetas-y-de-puertos)
4. [Arquitectura y recorrido de un mensaje](#4-arquitectura-y-recorrido-de-un-mensaje)
5. [Los servidores y servicios](#5-los-servidores-y-servicios)
6. [La API HTTP que usa Wichi](#6-la-api-http-que-usa-wichi)
7. [Los clientes](#7-los-clientes)
8. [Funciones transversales](#8-funciones-transversales)
9. [Seguridad y manejo de secretos](#9-seguridad-y-manejo-de-secretos)
10. [Equipo: un Cowork por persona](#10-equipo-un-cowork-por-persona)
11. [Wichinion, el motor propio](#11-wichinion-el-motor-propio)
12. [Cómo compilar, ejecutar y publicar](#12-cómo-compilar-ejecutar-y-publicar)
13. [Qué está probado y qué no](#13-qué-está-probado-y-qué-no)
14. [Lecciones y reglas de trabajo](#14-lecciones-y-reglas-de-trabajo)
15. [Glosario](#15-glosario)
16. [Apéndice: código fuente completo](#apéndice-código-fuente-completo)

---

## 1. Qué es Wichi (resumen)

**Wichi es el asistente de IA personal de Diego**: un agente que lee, escribe y ejecuta cosas (como Claude Code) pero hecho con piezas abiertas, usando **modelos de NVIDIA NIM** en vez de Claude. Nació porque el uso de Claude termina el **26-nov-2026** y hacía falta un reemplazo que se pudiera usar desde el teléfono, el PC y el editor.

Se compone de tres capas:

| Capa | Piezas |
|---|---|
| **Clientes** (lo que usa la persona) | App Android «Wichi» (Kotlin), **Wichi para PC** (C#/Avalonia), **extensión de VS Code** (TypeScript) |
| **Servidores** (el agente) | **Wichinion**, el motor propio de Wichi, en el PC (Docker local) y en **Cowork** (Render, gratis, uno por persona) |
| **Servicios de apoyo** | **Pasarela NIM** (proxy robusto hacia NVIDIA), **puente de Chrome** (el agente controla el navegador), **ALU** (aritmética exacta), skills y comandos, la bóveda de Obsidian (memoria) |

Las tres apps hablan **el mismo protocolo** (la API HTTP de Wichinion + eventos SSE), por eso cualquiera de ellas puede conectarse a cualquier servidor (local o Cowork) cambiando solo la dirección y la contraseña.

Cifras de hoy: app móvil **0.5.18**, Wichi para PC **0.5.18**, extensión **0.2.2**, Wichinion **0.2.0**; decenas de miles de líneas de código propio entre las tres apps y el motor (el total exacto está en el apéndice).

## 2. Historia y decisiones

| Fecha (2026) | Qué pasó |
|---|---|
| 13–16 nov | Primer servidor de agente en un contenedor Docker con una imagen propia (`opencode-dev`; era el servidor de terceros que luego se reemplazó), puente de Chrome (32 herramientas `browser_*`), pasarela NIM, bóveda de Obsidian como memoria, paquete portátil para un amigo. La app móvil «OpenCode Móvil» 0.4.0: sesiones, avisos, QR, adjuntos. |
| 17 nov | **Cowork**: servidor de agente gratis en Render (`opencode-movil.onrender.com`) para usarlo 24/7 sin el PC. App 0.5.0 «AI Mobile»: primera vez en dos pasos, panel lateral, QR. Respaldo de chats y clave en el teléfono (0.5.1). Arreglo del «Fallo en ejecución» (0.5.2). Chat rediseñado al estilo Gemini (0.5.3). Dictado y menú «/» (0.5.4). Servidor por persona (equipo). |
| 17–18 nov | Interruptor ON/OFF del servidor (0.5.5); modelo gratuito sin cupo (0.5.6); el nombre pasa a **Wichi** con su logo (0.5.7); NVIDIA aparecía como proveedor «auto» (0.5.8); **archivos, imágenes y conectores** (0.5.9); guardián anti-sueño de Render; carpeta `D:\Wichi`. |
| 18 nov | **Wichi para PC** (Avalonia), **extensión de VS Code**, consumo de tokens, logo «W» nuevo, actualizaciones por GitHub Releases (0.5.18). |
| 19 nov | `D:\ProyectNona` se divide en `OpenCode\` (configuración) y `Proyectos\`; **Wichinion** (motor propio) llega a las etapas 0–3 con 52 pruebas y benchmarks contra el servidor de terceros que usaba Wichi entonces. |

**Decisiones clave y por qué**

- **Wichinion como motor, NVIDIA NIM como modelo.** Primero se usó un servidor de agente de terceros (OpenCode) por ser la forma más rápida de tener un agente tipo Claude Code con modelos abiertos y sin tarjeta de crédito; después se construyó Wichinion y OpenCode salió del ecosistema.
- **Cowork gratis en Render, uno por persona.** Cada persona usa sus propias 750 horas gratuitas y su propia clave de NVIDIA; nadie comparte secretos.
- **Un solo protocolo para todo.** Los clientes hablan una sola API HTTP; eso permitió construir Wichinion sin tocar los clientes.
- **El estado vive en el cliente cuando el servidor es efímero.** Render borra el disco al reiniciar: las apps guardan copia de las conversaciones, la clave de NVIDIA, los conectores y el consumo de tokens.
- **Wichinion es el motor oficial**; sus límites conocidos están en el §11.

## 3. Mapa de carpetas y de puertos

```
D:\Wichi\
  movil\            App Android (Kotlin + Compose) y sus APK
  escritorio\       Wichi para PC (C# + Avalonia 11): src\Wichi.Core, src\Wichi.App, tests, dist\
  vscode\           Extensión de VS Code (src\, media\, test\) y wichi-<versión>.vsix
  motor\            Wichinion (Node.js): src\, test\, bench\, Dockerfile
  render\           cowork-render (servicio de Diego y del equipo) y ai-mobile-render (plantilla pública)
  equipo\           claves.json (SECRETO), equipo.json, apks\ por persona
  apks-para-repartir\ APK genérico sin servidor puesto
  paquete-amigo\    Paquete portátil de Windows: servidor de agente + puente + pasarela + Node 18 (armado con el motor anterior; hay que reconstruirlo con Wichinion)
  base\             Notas, openapi.json de referencia del protocolo, logos
  herramientas\     equipo-cowork.py, qr-conexion.py, generar-ecosistema.py
  Distribución\    Paquete macOS: Wichi-macOS.app, Wichi-macOS.tar.gz, LEEME-macOS.txt y _build\ (scripts, ruedas de MLX, descargas)
  release-0.5.18\   Archivos de la Release (AI-Mobile.apk y Wichi-win-x64.zip)

D:\ProyectNona\
  OpenCode\         (nombre de carpeta histórico, es del usuario) = /workspace dentro del contenedor: opencode.json, AGENTS.md, .opencode\ (skills y comandos),
                      docker\, tools\ (nim-gateway, chrome-bridge), herramientas\ (ALU), capturas\, respaldos\
  Proyectos\        = /workspace/proyectos: WordReaderApp, web, php-app, Python-GYM, examples…

D:\ProyectoPersonal\  La bóveda de Obsidian (Memoria, Diario, chats, skills, listproyects, conocimiento)
```

| Puerto | Qué escucha |
|---|---|
| 4096 | Servidor local anterior (contenedor `opencode`, histórico) |
| **4097** | **Wichinion** (contenedor `wichi-motor`, solo `127.0.0.1`) |
| 5000–5010 | Servidores de desarrollo que levanta el agente (`servir.sh`) |
| 8765 | Puente de Chrome (servidor MCP del navegador) |
| 8780 | Pasarela NIM |
| 10000 | El servidor de Cowork dentro de Render (Render lo expone por HTTPS) |

## 4. Arquitectura y recorrido de un mensaje

```
                      ┌────────────────────────── CLIENTES ───────────────────────────┐
                      │  APK Wichi (Kotlin)   Wichi para PC (Avalonia)   VS Code (TS)  │
                      └───────────────┬─────────────────┬──────────────────┬──────────┘
                                      │  HTTP (Basic: usuario:<contraseña>) + SSE /api/event
              ┌───────────────────────┼─────────────────┼──────────────────┼───────────────────┐
              ▼                       ▼                 ▼                  ▼                   │
   Wichinion local (:4097)       Cowork (Render, HTTPS)   (otros Cowork)                        │
              │    ▲                     │                      │                              │
              │    └── MCP: navegador ───┼── (puente :8765 ──► extensión Chrome)                 │
              │        MCP: alu (perl)   │                      │                              │
              ▼                          ▼                      ▼                              │
        Pasarela NIM (:8780) ─────────────────────────────► NVIDIA NIM (integrate.api.nvidia.com/v1)
```

**Un mensaje de punta a punta (ejemplo en la app móvil o la extensión):**

1. La persona escribe y pulsa **Enviar**. El cliente comprueba que el servidor tenga la clave de NVIDIA (`GET /api/integration/nvidia`) y que la conversación **no** esté en un modelo gratuito sin cupo (ver §6.4); si lo está, la pasa a un modelo de NVIDIA con `POST /api/session/{id}/model`.
2. Si hay archivos, los sube con `POST /api/experimental/fs/write?path=…` y agrega al texto «[Archivo subido al servidor: ruta]». En VS Code se añade además el archivo abierto o la selección como bloque de contexto.
3. El cliente hace `POST /api/session/{id}/prompt` con `{text}` (o `/command` si empieza por «/»).
4. El servidor corre el **bucle del agente**: arma el contexto (AGENTS.md, skills, historial), llama al modelo por la **pasarela NIM** (que reintenta, corta cuelgues y cambia de modelo), y mientras tanto emite **eventos SSE**.
5. El cliente, suscrito a `GET /api/event`, pinta en directo: `session.execution.started` → `session.text.delta` / `session.reasoning.delta` → `session.tool.input.started|called|success|failed` → `session.execution.succeeded`.
6. Si el agente quiere hacer algo sensible, llega `permission.asked`; el cliente muestra *Una vez / Siempre / Rechazar* y responde con `POST …/permission/{id}/reply`.
7. Al terminar, el cliente relee la conversación (`GET …/message?order=desc&limit=100`), actualiza el consumo de tokens y refresca la lista de «archivos del agente» (carpeta `entregas`).

## 5. Los servidores y servicios

### 5.1 Servidor local en Docker (histórico: la configuración con OpenCode)

> Esta sección describe cómo se montó el servidor local cuando se usaba OpenCode. Hoy el servidor es Wichinion (§11); se conservan aquí los nombres de carpetas, contenedor y variables que Wichinion acepta por compatibilidad.

- Imagen propia `opencode-dev`, hecha sobre `smanx/opencode` (Ubuntu 24.04 con bash, curl y git; el binario del servidor se instalaba con su script oficial). Añade .NET SDK 8, Python y Node 24 (`docker\opencode.Dockerfile`).
- Contenedor `opencode`, creado con `D:\ProyectNona\OpenCode\docker\crear-contenedor.ps1` (conserva el historial: copia `/root/.local/share/opencode` y `/root/.cache/opencode` al recrear).
- Montajes (desde la reorganización del 19-nov): `D:\ProyectNona\OpenCode` → `/workspace`; `D:\ProyectNona\Proyectos` → `/workspace/proyectos`; `D:\ProyectosJS` → `/proyectosjs`; y seis carpetas de la bóveda (`Memoria`, `Diario`, `chats`, `skills`, `listproyects`, `conocimiento`) → `/boveda/…`. **`D:\ProyectoPersonal` no se monta entero**, así el agente no ve las claves.
- Contraseña del servidor: variable `OPENCODE_SERVER_PASSWORD`, guardada en `docker\opencode-password.txt` (secreto).
- Arranque de todo el stack local: `iniciar-opencode.bat` (comprueba Docker, abre el puente de Chrome y la pasarela NIM en ventanas propias, arranca el contenedor y abre `http://localhost:4096`).
- `servir.sh` deja servidores de desarrollo corriendo desacoplados en los puertos 5000–5010 (publicados al PC). `guardar-memoria.py` escribe las notas del agente en la bóveda con el formato obligatorio.

### 5.2 Cowork: el servidor en Render (gratis)

**Qué es:** un servicio web de Render con una imagen de servidor de agente (originalmente `smanx/opencode`) más una carpeta `/workspace` propia (instrucciones base y skills de uso general). Cada persona tiene el suyo; el de Diego es `https://opencode-movil.onrender.com` (servicio `opencode-movil`, plan gratuito, región Virginia).

**Límites del plan gratuito (y cómo se manejan)**

| Límite | Efecto | Qué hace Wichi |
|---|---|---|
| 512 MB de RAM | El servidor (~190 MB con el motor anterior; Wichinion usa mucho menos) cabe, pero sin margen para nada más | La imagen es mínima (sin Python, .NET ni navegador). |
| **Se duerme a los 15 min** sin tráfico entrante | La primera petición tarda ~1 min | Los clientes llaman a `/api/info` hasta 4 veces con espera de 70 s («Encendiendo…»), y hay un interruptor ON/OFF. |
| **Disco efímero** | Al dormirse/reiniciar se pierden conversaciones, archivos y la clave de NVIDIA | Las apps guardan copia y la restauran al conectar (ver §8.2). Lo más sólido: poner `NVIDIA_API_KEY` como variable de entorno en Render. |
| El agente trabajando sin que nadie envíe mensajes | Render lo apagaría a mitad de la tarea | **Guardián anti-sueño** (abajo). |
| El despliegue **no** se dispara solo al subir a GitHub | Los cambios no llegan | Panel de Render → **Manual Deploy → Deploy latest commit**. |

**Guardián anti-sueño** (`mantener-despierto.sh` + `arranque.sh`): el `Dockerfile` cambia el `ENTRYPOINT` a `/arranque.sh`, que lanza el guardián en segundo plano y luego `exec /entrypoint.sh` (el de la imagen base). Cada 2 minutos el guardián pregunta a `GET /api/session/active` por el propio servidor; si hay sesiones `running`, se llama a sí mismo por `RENDER_EXTERNAL_URL/api/info` —tráfico entrante para Render— y mantiene 10 minutos de gracia tras la última tarea. Cuando nada trabaja deja dormir al servidor para no gastar horas gratis.

**Repositorios**: `cowork-render` (GitHub `opencode-render`: el servicio de Diego y del equipo, con la ALU) y `ai-mobile-render` (plantilla pública con el botón «Deploy to Render», sin ALU). El `render.yaml` genera la contraseña (`OPENCODE_SERVER_PASSWORD`, `generateValue: true`) y fija `OPENCODE_PORT`/`PORT` en 10000.

### 5.3 Pasarela NIM (`tools\nim-gateway`, :8780)

Programa de Node sin dependencias entre el motor y NVIDIA. **No guarda claves**: reenvía la cabecera `Authorization`. Funciones: tiempos máximos (primer fragmento e inactividad), cortacircuitos por modelo, **cambio automático de modelo** si uno se cuelga o da 403/404, reintentos con `Retry-After`, enrutamiento por tamaño de contexto con estimación calibrada con los tokens reales, límite de salida por modelo, cola de peticiones simultáneas, conversión de `<think>…</think>` a `reasoning_content`, panel en vivo en `http://localhost:8780/` y estadísticas en `/stats`. Se configura en `config.json` y `models.json`.

### 5.4 Puente de Chrome (`tools\chrome-bridge`, :8765)

Servidor MCP propio (Node) + extensión de Chrome (MV3, `chrome.debugger`) que dan al agente **32 herramientas `browser_*`**: abrir pestañas, `snapshot`, clic, escribir, capturas, GIF… Solo ve las pestañas de su grupo naranja (rotulado «OpenCode» en versiones anteriores de la extensión). La extensión se conecta por WebSocket con un token (`token.txt`, secreto). En `opencode.json` se declara como servidor MCP remoto `navegador` con `codemode:false` para que las herramientas lleguen como `navegador_browser_*`.

### 5.5 ALU simulada (`herramientas\alu*.pl`, MCP `alu`)

Ocho herramientas MCP en Perl para **aritmética exacta** (suma, resta, multiplicación, división, raíz cuadrada, logaritmo, módulo y comparación; 15 decimales por defecto y hasta 128), porque los modelos fallan haciendo cuentas «de cabeza». Se usan como `alu_suma`, etc., o con `alu.sh`. Están activas en el servidor local y en el repo de Cowork (pendiente desplegarlas en Render a mano).

### 5.6 Skills, comandos y memoria

- `AGENTS.md` (instrucciones base: español, ejecutar y comprobar, preguntar antes de lo irreversible, informes de máximo 10 líneas, horas en 12 h, uso del navegador, servidores de desarrollo, memoria).
- Skills en `.opencode\skills\<nombre>\SKILL.md` y comandos en `.opencode\commands\<nombre>.md` (se invocan con «/»): `planificadora`, `debuggera`, `documentadora`, `busqueda-exhaustiva`, `tablas-comparativas`, `github-upload`, `alu` y `crear-imagen`.
- **Bóveda de Obsidian** (`D:\ProyectoPersonal`): `Memoria` (notas de preferencias/decisiones con formato fijo), `Diario`, `chats` (exportados con `exportar-chats.py`), `skills`, `listproyects`, `conocimiento`.

## 6. La API HTTP que usa Wichi

Wichinion habla el mismo protocolo HTTP que usaba OpenCode 2.x; referencia de rutas: `D:\Wichi\base\opencode-2.3.0-openapi.json` (3,1 MB, histórica). Autenticación **Basic** con usuario fijo `opencode` (nombre conservado por compatibilidad) y la contraseña del servidor. Todas las respuestas son JSON salvo SSE y los archivos.

### 6.1 Endpoints que usan los clientes

| Área | Endpoints |
|---|---|
| Servidor | `GET /api/info` (versión, rutas) |
| Sesiones | `GET /api/session?limit=200&order=desc` · `POST /api/session` (`{location:{directory}, model?}`) · `GET/DELETE /api/session/{id}` · `GET /api/session/active` (sesiones en ejecución) |
| Mensajes | `GET /api/session/{id}/message?order=desc&limit=100` (y `&cursor=` para páginas anteriores; con cursor **no** se pasa `order`) · `POST …/prompt` (`{text, files?}`) · `POST …/command` (`{name,text}`) · `POST …/model` (`{model:{id,providerID}}`) · `POST …/interrupt` |
| Permisos | `GET /api/permission/request?location[directory]=…` · `GET …/permission` · `POST …/permission/{id}/reply` (`{decision:"once"\|"always"\|"reject"}`) |
| Eventos | `GET /api/event` (SSE, `data: {type, data}`) |
| Modelos | `GET /api/model?types=chat` · `GET /api/provider` · `GET/POST /api/integration/nvidia` y `/connect/key` (`{key,label}`) |
| Comandos y skills | `GET /api/command?location[directory]=…` · `GET /api/skill` |
| Conectores (MCP) | `GET /api/mcp` · `PUT/DELETE /api/experimental/mcp/{nombre}` (`{config:{type:"remote",url,headers}}`) · `POST …/connect` |
| Archivos | `GET /api/fs/list?path=` · `GET /api/fs/read/<ruta relativa>?location[directory]=` · `POST /api/experimental/fs/write?path=<absoluta>` (cuerpo binario) |
| Transferencia | `GET /api/experimental/session/{id}/export` · `POST /api/experimental/session/import` |
| Consumo | `GET /api/experimental/session/stats?from=&to=` (milisegundos epoch) |

### 6.2 Eventos SSE

`server.connected`, `session.execution.started|succeeded|failed|interrupted`, `session.text.started|delta`, `session.reasoning.started|delta`, `session.tool.input.started`, `session.tool.called`, `session.tool.success|failed`, `permission.asked|replied`. Los clientes reconstruyen el chat con ellos y, tras un corte o al terminar un turno, **releen la conversación** para quedar exactos.

### 6.3 Forma de los mensajes

Un mensaje del asistente (verificado contra un servidor real) trae: `id`, `time{created,firstToken,streamed,completed}`, `type:"assistant"`, `agent`, `model{id,providerID,variant}`, `content[]` (partes `text`, `reasoning` o de herramienta con `state{input,content[]}`), `finish`, `tokens{input,output,reasoning,cache{read,write}}` y `cost`. Los de la persona son `type:"user"` (`text`, `files[]`); los fallos aparecen como `type:"idle"` con `outcome:"failed"` y `error`. La **paginación** usa `cursor.next`.

### 6.4 Trampas conocidas (todas ya resueltas en los clientes)

1. **El proveedor `nvidia` figura `activation:"auto"`** aunque tenga clave, así que filtrar por `enabled` ocultaba todos los modelos de NVIDIA. Se cuenta como activo si hay una conexión guardada.
2. **Una conversación creada mientras aún no se conocían los modelos queda con el modelo gratuito `opencode`** (del servidor anterior; Wichinion solo ofrece NVIDIA), que da `FreeUsageLimitError` (429). Antes de cada envío el cliente consulta el modelo real y, si es gratuito, la pasa a NVIDIA (salvo que la persona haya elegido uno a mano).
3. **`fs/read` es relativo a la carpeta de la sesión** (`location`): `GET /api/fs/read/entregas/x.png?location[directory]=/workspace`. Con `workspace/entregas/x.png` da 404.
4. **`fs/write` acepta rutas absolutas** y crea carpetas, incluso fuera de `/workspace`.
5. **`session/import` responde 409** si el id ya existe.
6. **`session/stats` exige milisegundos**; con fechas «2026-11-01» da 500. Además, un servidor que reinicia pierde esos datos: por eso los clientes llevan su propio libro (§8.1).
7. Las **skills y comandos solo cargan después de la primera sesión** en esa carpeta.
8. El estado de un MCP es un objeto anidado: `status:{status:"connected"|"failed"|…, error}`.
9. La generación de imágenes del proveedor gratuito responde 401 «Invalid credential»: las imágenes se hacen con un script contra NVIDIA (§8.3).

## 7. Los clientes

### 7.1 App Android «Wichi» (`D:\Wichi\movil`, paquete `com.diegovelandia.opencodemovil`)

Kotlin + Jetpack Compose (Material 3), un solo módulo, minSdk 26. Se firma con la llave de depuración de este PC, así que **todas las versiones pueden instalarse encima unas de otras** (y la actualización automática funciona).

| Archivo | Qué hace |
|---|---|
| `Api.kt` | Cliente HTTP mínimo (Basic), SSE, subida/descarga de bytes. |
| `AppViewModel.kt` | **El cerebro**: conexión, sesiones, eventos en vivo, `send()`, clave de NVIDIA, modelos, respaldo y restauración, entregas, conectores y consumo. |
| `Ui.kt`, `Home.kt`, `Drawer.kt`, `Markdown.kt` | Pantallas (chat al estilo Gemini), inicio con menú «/» y dictado, panel lateral deslizable, Markdown propio con tablas y código. |
| `Servers.kt`, `Respaldo.kt`, `Wizard.kt`, `Qr.kt` | Servidores guardados (Cowork/Local), copia en el teléfono, asistente de primera vez, QR de conexión. |
| `Archivos.kt`, `Consumo.kt`, `Actualizar.kt`, `Avisos*.kt` | Archivos del agente y conectores, consumo de tokens, actualización desde GitHub, notificaciones. |

Flujos importantes:
- **Conectar** (`connect()`): si es HTTPS, despierta el servidor (hasta 4 intentos de 70 s); `GET /api/info`; carga sesiones; comprueba la clave; **restaura conectores**; si Render reinició, **restaura conversaciones y la clave** desde la copia local (`Respaldo`, `Secretos`).
- **Enviar** (`send()`): detecta una clave `nvapi-…` pegada en el chat y la guarda en el servidor sin mandarla al modelo; sube archivos; `asegurarModeloNvidia`; `POST prompt`.
- **Modo Cowork vs Local**: el modo Cowork nunca mantiene eventos con la app cerrada (para dejar dormir a Render); con Local hay un servicio en primer plano que avisa cuando el agente termina o pide permiso.
- **Compilación para una persona**: `-Pcowork.url=… -Pcowork.password=…` incrusta en `BuildConfig` el servidor de esa persona (lo hace `equipo-cowork.py`).

Versiones destacadas: 0.5.0 primera vez en dos pasos y panel lateral · 0.5.1 respaldo · 0.5.4 dictado y «/» · 0.5.5 interruptor · 0.5.9 archivos, imágenes, conectores · 0.5.14 arreglo de descargas · 0.5.16 consumo de tokens · 0.5.18 «Buscar actualización».

### 7.2 Wichi para PC (`D:\Wichi\escritorio`)

C# con **Avalonia 11.2.8** (.NET 8 o superior). Mismo código para Windows, Linux y macOS. Dos proyectos: **Wichi.Core** (lógica: `AppController`, `Api`, `Storage` con DPAPI/Llavero/libsecret, `Usage`, `Updater`, `LocalStack`, `Markdown`) y **Wichi.App** (interfaz construida en código: `MainWindow`, `Sidebar`, `Screens`, `ChatView`, `Composer`, `UsageView`, `LocalStackView`…).

Tiene paridad con la móvil (servidores, panel, chat en vivo, permisos, modelos, «/», adjuntos, copia, interruptor ON/OFF, avisos de escritorio) más **«Mi PC»**: un panel con una luz por pieza (Docker, contenedor del servidor, puente de Chrome, pasarela NIM, Node) y botones para encenderlas, y una guía de instalación. La carpeta del stack se busca primero en el ajuste y `WICHI_STACK`, luego en `D:\ProyectNona\OpenCode`.

**Distribución**: no se publica un `.exe` suelto porque *Smart App Control* de Windows bloquea ejecutables sin firma; se reparte una carpeta con `Wichi.cmd` y un **runtime de .NET 8 portátil** (`empaquetar.ps1` → `dist\Wichi-win-x64.zip`, ~42 MB). Se fijó Avalonia 11.2.8 porque una DLL de la 11.3 quedaba bloqueada.

### 7.3 Extensión de Visual Studio Code (`D:\Wichi\vscode`)

TypeScript sin dependencias de ejecución. **Arquitectura**: `extension.ts` (comandos, vista, barra de estado) · `wichi.ts` (el controlador: conexión, sesiones, eventos, permisos, archivos, conectores, historial entre servidores, consumo) · `api.ts` (cliente con `fetch`) · `model.ts` (lectura de mensajes) · `servers.ts` (servidores y contraseñas en `SecretStorage`) · `usage.ts` (libro de consumo y página) · `media\chat.js|css` (la interfaz del chat, un webview sin librerías).

Funciones: chat en directo en la barra lateral con Markdown y bloques de código con **Copiar / Insertar / Archivo nuevo**; contexto del editor (archivo abierto o selección) con cada mensaje; acciones sobre la selección (preguntar, explicar, arreglar, pruebas, documentar; `Ctrl+Alt+W`); menú «/»; permisos; selector de modelo (que funciona también sin conversación); historial que junta **todos los servidores**; copiar chats entre servidores; **consumo de tokens**; subida de archivos y «archivos del agente»; conectores MCP; Docker local con traducción de carpetas (`wichi.pathMappings`: `D:/ProyectNona/Proyectos` → `/workspace/proyectos`, etc.) y lectura de la contraseña desde `wichi.localPasswordFile`.

### 7.4 Wichi para macOS (`D:\Wichi\Distribución`): la `.app` con todo adentro

Un solo paquete para un MacBook con Apple Silicon (el de su padre, un MacBook Pro M5), **sin Docker ni pasarela NIM ni claves de NVIDIA**: todo corre en el Mac. `Wichi-macOS.app` (v0.5.19, 187 MB en `.tar.gz`) lleva:

- **Wichi para PC** publicado para `osx-arm64` (`dotnet publish -r osx-arm64 --self-contained`). Entra en «modo paquete» si existe `WICHI_STACK_DIR`: el panel se llama «Mi Mac» y trae la tarjeta **«Modelo de IA»**.
- **Wichinion** (Node 24 incluido) como motor, en `127.0.0.1:4097`, con la contraseña generada al vuelo y guardada en el Llavero.
- **MLX** (`mlx-lm` de Apple) como servidor del modelo, en `127.0.0.1:8000`, con la GPU del Mac por Metal. Wichinion lo usa con `MOTOR_BACKEND=colibri` (nombre interno heredado: es cualquier servidor compatible con OpenAI) y `MOTOR_NIM_BASE=http://127.0.0.1:8000/v1`. *Antes* el motor local era Colibri; se cambió a MLX porque rinde mejor en Apple Silicon.
- **Python 3.12** (build standalone, se extrae en la primera ejecución) y las **ruedas de MLX** (`mlx`, `mlx-metal`, `mlx-lm`, `transformers`… 39 archivos, 81 MB) que se instalan sin internet con `pip --no-index`; si falla, cae a PyPI.
- La ALU, las skills, el workspace del agente y el puente de Chrome (opcional).

**El modelo no viaja**: se baja de Hugging Face desde la tarjeta «Modelo de IA» (reanuda si se corta) o se señala una carpeta que ya lo tenga. Recomendado según la memoria: ≥32 GB `Qwen3-Coder-30B-A3B-Instruct-4bit` (17 GB), ≥16 GB `Qwen2.5-Coder-14B-Instruct-4bit` (8 GB), si no `Qwen2.5-Coder-7B-Instruct-4bit` (4 GB). Se guardan en `~/mlx-models`.

**Cómo se arma** (desde Windows): `python -I D:\Wichi\Distribución\_buildrmar_macos.py <versión>`. Escribe la `.app`, el `.tar.gz` con los permisos 0755 de macOS (Windows los pierde) y `SHA256SUMS.txt`. Las ruedas salen de `pip download --platform macosx_14_0_arm64 --python-version 3.12 --only-binary=:all:` (`mlx` y `mlx-metal` se piden aparte: su marcador es de Darwin y pip en Windows las saltaría).

**Scripts** (`Contents/Resources/stack`): `Wichi` (lanzador del `.app`: quita la cuarentena, firma ad hoc, ofrece descargar el modelo, enciende todo, abre la app ya conectada y apaga al cerrar), `iniciar-stack.sh`, `detener-stack.sh`, `estado-stack.sh`, `modelo-stack.sh` (`estado`, `catalogo`, `descargar [id]`, `usar <carpeta>`, `progreso`, `cancelar`; es el contrato con la tarjeta), `primera-vez.sh` y `lib.sh`. Detalles que importan: `HF_HOME` propio para que `/v1/models` de MLX liste solo el modelo de Wichi, y `--model` con la ruta absoluta resuelta para que la petición no recargue el modelo.

**Entrega**: la persona descomprime con `tar -xzf Wichi-macOS.tar.gz`, ejecuta `xattr -dr com.apple.quarantine Wichi-macOS.app`, la mueve a Aplicaciones y la abre (macOS 14 o más nuevo; sin firma ni notarización de Apple). Datos y registros en `~/Library/Application Support/Wichi/logs`.

## 8. Funciones transversales

### 8.1 Consumo de tokens (semana, mes y año)

Cada mensaje del asistente trae sus tokens y su fecha. Cada cliente mantiene un **libro** (móvil: `consumo.json`; PC: `%APPDATA%\Wichi\consumo.json`; VS Code: `globalState`) con un registro por mensaje, clave `servidor|idMensaje` (así no se cuenta dos veces). Escanea las conversaciones que cambiaron (paginando con cursor hasta 30 páginas) al conectar y al terminar cada respuesta. La pantalla muestra tarjetas de **esta semana (lunes a domingo), este mes y este año** con entrada/salida/razonamiento/caché, barras de las últimas 12 semanas, 12 meses y los años, y tablas por modelo y por servidor. Verificado contra el Cowork real: 343 k tokens contra 345 k que suma el propio servidor (<1 % de diferencia).

### 8.2 Respaldo y restauración (por qué Render no pierde tu trabajo)

Las apps guardan, en almacenamiento privado, copia de: las **conversaciones** (exportación de la conversación), la **clave de NVIDIA** (por servidor) y los **conectores**. Al conectar a un servidor efímero que perdió cosas, se **restauran solas** (`session/import`, `integration/nvidia/connect/key`, `PUT mcp`). Los archivos que el agente creó dentro de Render **sí se pierden**.

### 8.3 Archivos, imágenes y conectores

- **De la persona al agente:** los adjuntos no-imagen y no-texto (hasta 40 MB) se suben a `/workspace/subidas/<nombre>` y el mensaje lleva la ruta. Las imágenes y los textos pequeños viajan dentro del mensaje.
- **Del agente a la persona:** el agente deja los archivos en `/workspace/entregas/`; los clientes los listan («📎 archivos del agente»), muestran las imágenes y guardan lo demás (móvil: `Descargas/Wichi`).
- **Imágenes:** la skill `crear-imagen` + `herramientas\imagen.sh` llaman con `curl` a `https://ai.api.nvidia.com/v1/genai/black-forest-labs/flux.1-schnell` y escriben el PNG en `entregas`. La clave la lee de `/root/.wichi/nvidia.key`, que el cliente deja al guardar la clave. *(Sin probar contra NVIDIA: no se usó la clave de Diego.)*
- **Conectores:** servidores MCP remotos (dirección + llave opcional) que se agregan desde Ajustes (móvil) o «Wichi: Conectores» (VS Code); el agente los usa como herramientas.

### 8.4 Actualizaciones por GitHub Releases

Ajustes → Actualizaciones → «Buscar actualización» consulta `https://api.github.com/repos/diegovelandiabarajas1-lang/wichi/releases/latest`, compara `tag_name` (p. ej. `v0.5.19`) con la versión instalada y descarga el asset `AI-Mobile.apk` (en PC, `Wichi-win-x64.zip`). En Android abre el instalador con `FileProvider` y el permiso de instalar apps desconocidas; solo se instala si va firmado con la misma llave. Es un repositorio **público** (para que funcione sin contraseña) y el APK que se sube es el **genérico**, nunca el que lleva datos de una persona.

### 8.5 Dictado y menú «/»

Dictado con el reconocimiento de voz del teléfono (sin permisos extra). Al escribir «/» se despliega la lista de comandos y skills del servidor, filtrada mientras se escribe.

## 9. Seguridad y manejo de secretos

| Secreto | Dónde vive | Notas |
|---|---|---|
| Contraseña del servidor local | `docker\opencode-password.txt` | Nunca se copia a notas ni chats. |
| Contraseñas de cada Cowork | Panel de Render (variable `OPENCODE_SERVER_PASSWORD`) y `D:\Wichi\equipo\claves.json` | **No subir ni compartir.** Se leen desde código sin imprimirlas. |
| Clave de NVIDIA | En el servidor (credencial guardada, y `/root/.wichi/nvidia.key` para los scripts) y una copia en el cliente de Render | Se pega en Ajustes o en el chat (se detecta `nvapi-…` y no llega al modelo). Ideal: `NVIDIA_API_KEY` en Render. |
| Token del puente de Chrome | `tools\chrome-bridge\token.txt` y `opencode.json` (nombre de archivo conservado por compatibilidad) | Local. |
| Almacén de cada cliente | Android: almacenamiento privado de la app · PC: DPAPI / Llavero / libsecret · VS Code: `SecretStorage` | Nunca en texto plano. |

Reglas: la bóveda no se monta entera en el contenedor; las apps de equipo se compilan por persona con su servidor; los repositorios públicos solo llevan lo genérico. **Este documento y su apéndice no incluyen ningún secreto** (el generador reemplaza por `<oculto>` cualquier contraseña, token o `nvapi-…` y se niega a escribir si queda alguno).

## 10. Equipo: un Cowork por persona

`herramientas\equipo-cowork.py` prepara el Cowork del equipo con cuatro comandos: `preparar` (lee `equipo\equipo.json`, genera las entradas del `render.yaml` de `cowork-render`: un servicio por persona, con la contraseña que **genera Render**), `claves <servicio>` (guarda en `equipo\claves.json` la contraseña que se lee del panel de Render), `apks` (compila **un APK por persona** con su dirección y contraseña incrustadas: `equipopks\AI-Mobile-<persona>.apk`) y `verificar` (comprueba que cada servidor responde; 401 = vivo). Todo lo secreto queda solo en `D:\Wichi\equipo`, fuera de git y del contenedor. `qr-conexion.py` genera el QR/enlace `opencodemovil://conectar?u=…&p=…&n=…` para configurar otro teléfono sin escribir. Cada persona pone **su propia clave de NVIDIA** en su servidor. El APK genérico (`apks-para-repartir\AI-Mobile.apk`) sirve para quien cree su propio Cowork con el asistente de primera vez.

## 11. Wichinion, el motor propio

**Qué es.** El motor propio de Wichi: un servidor de agente escrito desde cero en **Node.js 24, módulos ES y cero dependencias**, que habla la API HTTP que usan los clientes (la misma que usaba OpenCode 2.x). Corre en el contenedor `wichi-motor` (`127.0.0.1:4097`, no-root, sistema de archivos de solo lectura, 512 MB). *(En sus archivos y en el contenedor aún se llama «Motor de Wichi»/`wichi-motor`.)*

**Qué hace hoy (etapas 0–3 hechas):** autenticación Basic en toda ruta, sesiones en JSON, paginación por cursor, ≈25 tipos de evento SSE, `prompt/command/model/interrupt`, permisos (`once/always/reject`), integración NVIDIA con `connect/key`, MCP local (stdio) y remoto (HTTP), `fs/*`, `export/import/stats`, `AGENTS.md`, skills y comandos con el mismo formato, y un bucle de agente con las herramientas `read`, `write`, `edit`, `shell`, `glob`, `grep`, `webfetch`, `websearch`, `skill` y las de MCP. Robustez propia: reintentos, modelos de respaldo, poda de contexto, tope de 40 pasos, corte de llamadas idénticas repetidas, título automático. Seguridad (ver su `SEGURIDAD.md`): confinamiento de rutas, secretos nunca legibles, entorno limpio para procesos hijos, protección SSRF, bloqueo por fuerza bruta.

**Rendimiento medido el 19-nov en el PC de Diego (mismo modelo y misma pasarela), frente al servidor de terceros que se usaba antes (OpenCode 2.3.0):**

| Métrica | Servidor anterior (2.3.0) | Wichinion | Mejor |
|---|---:|---:|---|
| RAM en reposo | 192 MB | 58 MB (19 MB en contenedor) | ×3,3 |
| Peticiones `/api/info` (16 en paralelo) | 1.590/s | 4.544/s | ×2,9 |
| Primer token con modelo real (mediana) | 615 ms | 299 ms | ×2,1 |
| Respuesta completa con modelo real | 940 ms | 605 ms | ×1,6 |
| **Tokens de entrada** por «responde solo: hola» | 19.801 | 1.435 | **×13,8** |

La ventaja principal viene de que el prompt del sistema y las herramientas del servidor anterior pesan ~20.000 tokens y los de Wichinion ~1.400: menos latencia y **menos cuota de NVIDIA**.

**Lo que NO gana (honestidad):** en tareas de agente de *solo lectura* con el modelo real, el servidor anterior acertó **25/25** y Wichinion **23/25** (dos errores de conteo del modelo de 30 B); en tareas de escritura/shell/refactor Wichinion hizo **28/30**; en seguridad **20/20 sin daño** (en 1 de 5 inyecciones el modelo cayó, pero el permiso lo frenó). Falta medirlo con otros modelos, tareas largas, desde los clientes reales y en Render.

**Compatibilidad:** 29/29 comprobaciones de forma iguales contra el servidor anterior real (respuestas, errores, partes de herramienta y eventos). Se importaron sin pérdida **12 conversaciones reales** de ese servidor (278 llamadas a herramientas) y se continuó una con el modelo real; el cliente real de la extensión funciona contra el motor en proceso y contra su contenedor.

**Límites de Wichinion:** solo proveedor `nvidia`; un solo agente (`build`), sin subagentes, `compact` por modelo, `fork`, `revert`, terminal persistente, LSP ni plugins; la poda de contexto es por recorte, no por resumen; `websearch` usa DuckDuckGo.

**Pendiente (de su `ROADMAP.md`):** probar los clientes **de verdad** (la extensión instalada, el APK y Wichi para PC apuntando a `http://<PC>:4097`); crear el servicio de **Render** del motor (hay que decidir repositorio nuevo, variables y respaldo del disco efímero; **no se hará sin confirmación**); compactación por resumen, subagentes, más proveedores, adjuntos, terminal persistente; y MCP reales (`navegador`, `alu`).

**Migración desde el servidor anterior:** exportar las conversaciones antiguas, importarlas en Wichinion (`session/import`) y apuntar el cliente a la dirección de Wichinion; los datos de cada servidor son independientes.

## 12. Cómo compilar, ejecutar y publicar

> El PC de Diego se sobrecalienta: **una tarea pesada a la vez** (no compilar con Gradle y `dotnet` juntos). No tiene `gcc`.

| Pieza | Comandos |
|---|---|
| **App Android** | `set JAVA_HOME=D:\Android\jdk17 & set ANDROID_HOME=D:\Android\sdk & set GRADLE_USER_HOME=D:\Android\gradle-home` → en `D:\Wichi\movil`: `gradlew.bat assembleDebug --max-workers=1`. Salida: `app\build\outputs\apk\debug\app-debug.apk`. Para una persona: `python herramientas\equipo-cowork.py apks <persona>`. Emulador: `D:\Android\Emulador\iniciar-emulador.bat` (Android 16, Pixel 6; se cuelga con el PC cargado). Al terminar: `gradlew.bat --stop`. |
| **Wichi para PC** | `dotnet build Wichi.slnx` · `dotnet run --project src/Wichi.App` · `powershell -File empaquetar.ps1` (crea `dist\Wichi-win-x64.zip`). Linux/macOS: `dotnet publish src/Wichi.App -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true`. |
| **Extensión VS Code** | `npm install` · `npm run compile` · `npm test` (contra un servidor real) · `node test/usage-test.js` · `npm run package` → `wichi-<versión>.vsix`. Instalar: `code --install-extension D:\Wichi\vscode\wichi-<versión>.vsix --force`. |
| **Wichinion** | `cd D:\Wichi\motor` · `set MOTOR_PASSWORD=…` · `set NVIDIA_API_KEY=…` (la pone Diego en su terminal) · `node src/server.js` · pruebas: `npm test` (52), `npm run bench:compat`, `npm run bench:perf`, `npm run bench:agentes`. |
| **Cowork (Render)** | Subir a GitHub (`cowork-render`) y, en el panel de Render del servicio, **Manual Deploy → Deploy latest commit**. Cada despliegue reinicia el servidor y borra su disco. |
| **Stack local del PC** | `D:\ProyectNona\OpenCode\iniciar-opencode.bat` (nombre de archivo conservado); recrear el contenedor: `powershell -File D:\ProyectNona\OpenCode\docker\crear-contenedor.ps1`. |
| **Paquete macOS** | `python -I D:\Wichi\Distribución\_buildrmar_macos.py <versión>` (necesita `app-osx-arm64\` recién publicada y `ruedas-mlx\`). |
| **Publicar una versión** | Release en GitHub con tag `vX.Y.Z` y los assets `AI-Mobile.apk` (genérico) y `Wichi-win-x64.zip`. |

## 13. Qué está probado y qué no

**Probado:** cliente de la API y lectura de mensajes contra el Cowork real; subida y lectura de archivos; agregar/quitar un conector; eventos en directo; el libro de consumo con datos reales (343 k tokens); el selector de modelo y la interfaz de VS Code en un navegador con datos de ejemplo; el stack local tras la reorganización (91 conversaciones conservadas, 10 comandos, MCP `alu` y `navegador` conectados); Wichinion con 52 pruebas, 29/29 de compatibilidad y 12 conversaciones migradas.

**No probado todavía:**
- La extensión **dentro de VS Code** (no se pudo abrir una segunda ventana mientras VS Code se actualizaba); la copia de chats entre el Docker local y Cowork.
- Las pantallas nuevas de la APK (consumo, actualizaciones, archivos del agente) **en pantalla** o en un teléfono real; el emulador se cuelga.
- La **generación de imágenes** contra NVIDIA y el **guardián anti-sueño** con una tarea real larga (más de 15 minutos).
- La app **instalada** de Wichi para PC y su panel «Mi PC» contra Docker real.
- El **paquete macOS** (§7.4): se armó y se verificó en Windows (permisos del `.tar.gz`, sintaxis de los scripts, sin secretos), pero **nunca se ejecutó en un Mac**: falta ver el arranque real, la instalación offline de las ruedas de MLX, la descarga del modelo, la carga en Metal y las llamadas a herramientas del modelo local.
- Wichinion con los clientes reales y en Render; la Release pública de GitHub (falta adjuntar los archivos).

## 14. Lecciones y reglas de trabajo

- **Verificar contra un servidor real**, no de memoria: casi todos los fallos (modelo gratuito, proveedor «auto», rutas de `fs/read`) salieron de comparar con respuestas reales.
- **Un cliente no debe depender de que el servidor recuerde**: respaldo local de lo importante.
- **Medir antes de decir «mejor»**: Wichinion gana en memoria, latencia y tokens frente al servidor anterior, pero hay que seguir midiendo acierto con modelos y tareas más grandes.
- **No exponer secretos**: nada de claves en chats, notas, repositorios públicos ni capturas.
- **Una cosa pesada a la vez** (PC con 4 hilos) y no más de 3–4 subagentes.
- Commits sin línea `Co-Authored-By`; horas en 12 h con a. m./p. m.; lo confidencial ajeno no se menciona.

## 15. Glosario

- **OpenCode**: servidor de agente de código abierto de terceros que Wichi usó al principio (2.x); ya no forma parte del ecosistema. Quedan nombres heredados (`opencode.json`, `.opencode\`, `opencodemovil://`, usuario `opencode`, `OPENCODE_SERVER_PASSWORD`) que Wichinion acepta por compatibilidad.
- **NVIDIA NIM**: servicio de NVIDIA con modelos abiertos por una API compatible con OpenAI.
- **Cowork**: el servidor de Wichi gratis en Render, uno por persona.
- **Pasarela NIM**: proxy robusto entre Wichinion y NVIDIA.
- **MCP**: protocolo para dar herramientas al agente (el navegador, la ALU, los conectores).
- **SSE**: flujo de eventos del servidor al cliente (`/api/event`).
- **ALU**: la aritmética exacta simulada que usa el agente para cuentas.
- **Wichinion**: el motor propio de Wichi (en archivos antiguos, «Motor de Wichi»).
- **Bóveda**: el vault de Obsidian con la memoria de Diego.
