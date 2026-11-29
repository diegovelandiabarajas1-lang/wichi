---
name: cowork-backend-24-7
description: Diseño del modo «Cowork»: un backend de agente encendido 24/7 que no sea el PC de Diego, para usarlo desde fuera de casa y con compañeras
metadata:
  type: conocimiento
---

# Modo «Cowork»: backend 24/7 (diseño, sin construir todavía)

> **Nota histórica.** Esta nota se escribió cuando Wichi usaba un servidor de agente de terceros (OpenCode). Hoy el motor de Wichi es **Wichinion**; las menciones de abajo describen cómo era entonces y los nombres que Wichinion conserva por compatibilidad (`opencode.json`, `.opencode/`, `OPENCODE_SERVER_PASSWORD`, `opencodemovil://`).

Proyecto: [[listproyects/opencode]] · Parte de [[conocimiento/opencode/00-LEEME]]

## Qué pidió Diego (17-nov-2026)
Un backend que **no sea su PC**, encendido 24/7, que pueda ejecutar el servidor de agente, la pasarela, las herramientas de navegador y la bóveda de Obsidian, para cuando esté fuera y para que lo usen sus compañeras. Cada usuario puede poner **su propia clave de API**.

## Qué ya está listo en la app 0.2.0
- Varios servidores guardados y conexión por **QR / enlace** `opencodemovil://conectar?u=…&p=…&n=…` (un servidor 24/7 sería solo otra fila).
- **Clave propia**: Ajustes → «Mi clave de NVIDIA» la guarda en el servidor al que estás conectado.
- Notificaciones, adjuntos y gestión de sesiones.

## Qué hay que montar en el servidor
| pieza | en el PC hoy | en un servidor 24/7 |
|---|---|---|
| Servidor de agente | contenedor `opencode` | el mismo contenedor (`opencode-dev`), con contraseña fuerte |
| Pasarela NIM | `tools/nim-gateway` (Node) | proceso Node junto al contenedor; la clave sale de la clave propia del usuario |
| Navegador | extensión de **tu** Chrome por el puente | **no se puede**: el puente usa tu Chrome real. Alternativa: Chromium sin pantalla + un servidor MCP de navegador dentro del servidor (otras herramientas, no la sesión de Diego) |
| Bóveda | `D:\ProyectoPersonal` montada | carpeta en el servidor sincronizada con el PC (git privado, Syncthing o rclone). Obsidian no hace falta en el servidor: son `.md` |
| Acceso | HTTP en el Wi-Fi de casa | **HTTPS** obligatorio (Caddy o un túnel) + contraseña; la app ya acepta `https://` |

## Dónde alojarlo (búsqueda del 17-nov-2026; precios y condiciones cambian)
Requisito de Diego: **sin tarjeta** (vale 2FA o teléfono). Medido: el servidor de entonces (OpenCode) en reposo usaba unos 310–370 MB de RAM; la imagen actual pesa 1,84 GB (hay que adelgazarla).
- **No sirven (piden tarjeta, no tienen capa gratis de cómputo o prohíben el uso):** Oracle, Google Cloud (e2-micro y Cloud Run), AWS, Azure, Fly.io (solo 7 días de prueba), Koyeb (sin cómputo gratis), Cloudflare Containers (de pago), Hugging Face Spaces con Docker (exige plan de pago), Google Colab (sus normas prohíben servir servicios web y proxies), Firebase Studio (cerrado a nuevos usuarios).
- **GitHub Codespaces:** sin tarjeta, pero solo unas 60 h/mes en la máquina más pequeña y el puerto hay que hacerlo público a mano o con `gh`. Descartado por Diego como base (poco tiempo).
- **Candidatos a probar:** Render (web service gratis: 750 h/mes, 512 MB, se duerme a los 15 min sin tráfico y tarda ~1 min en despertar, disco que se borra al dormir; su propio artículo dice que no pide tarjeta pero otra fuente dice que sí: verificar al registrarse) y Zeabur (sin tarjeta; se duerme por inactividad; RAM y CPU sin verificar).
- **Trampas:** disco efímero (las sesiones del servidor se perderían: hace falta copia periódica), 512 MB muy justos, y los túneles rápidos de Cloudflare no admiten SSE (que usa la app).
- **24/7 real y gratis sin tarjeta:** no encontré ninguno verificado. Render podría aproximarlo con 750 h ≥ un mes seguido más un «ping» externo cada pocos minutos, pero no está probado.

## Estado (17-nov-2026)
- **Render desplegado y probado:** https://opencode-movil.onrender.com (plan Free, Docker, región Virginia). Repositorio público con el Dockerfile y el render.yaml: github.com/diegovelandiabarajas1-lang/opencode-render. Responde 401 sin contraseña (correcto).
- Prueba local con 512 MB y 0,1 CPU: arranca en ~14 s y usa ~75 MB en reposo.
- La app 0.2.1 despierta el servidor (hasta ~1 min) al conectar o con el botón «Encender».
- Pendiente: probar una conversación real con la clave propia, copia de sesiones (disco efímero) y el ping para mantenerlo despierto.

## Decisiones de producto (17-nov-2026, app 0.3.0)
- **Cowork por defecto, Local opcional.** Al crear una sesión se elige ☁ Cowork o 🖥 Local. Local vincula el PC del propio usuario con un asistente de dos pasos (IP y contraseña). Cowork trae su dirección de fábrica (y, si Diego quiere, la contraseña) desde `local.properties` al compilar.
- **Nunca la clave de Diego.** El servidor Cowork no tiene ninguna clave de NVIDIA. Si falta, la app le pide al usuario la suya, que pega en un mensaje; se guarda solo en ese servidor y no se envía al modelo.
- **Aviso de seguridad:** el servidor de entonces devolvía las credenciales guardadas a cualquiera que tenga su contraseña. Por eso **cada persona debe tener su propio servidor Cowork** (un Blueprint por persona); si varias personas comparten uno, comparten (y se pisan) la clave.

## Cowork para el equipo (app 0.4.0)
- **Un servidor de Render por persona** y un APK por persona con su dirección y contraseña ya dentro: la persona solo instala, abre y pega su clave de NVIDIA (la pantalla de bienvenida la guía).
- Herramienta: D:\\Wichi\\herramientas\\equipo-cowork.py (preparar, pks, erificar). Contraseñas y APKs en D:\\Wichi\\equipo (no se suben a git ni se montan en el contenedor).
- Orden: nombres en equipo.json → preparar → subir el 
ender.yaml al repositorio → aplicar el Blueprint en Render (pegar las contraseñas de claves-para-render.txt) → erificar → pks → enviar cada APK con su mensaje.
- Los servicios gratis de un mismo espacio de trabajo comparten las 750 horas mensuales de Render; como se duermen sin uso, para pocas personas alcanza.

## AI Mobile: servidor propio por persona (app 0.5.0, 17-nov-2026)
- La app se llama **AI Mobile** (nombre provisional). Primera vez: Paso 1, la persona crea **su propio servidor gratuito en Render** con el botón «Deploy to Render» de la plantilla pública `diegovelandiabarajas1-lang/ai-mobile-render` (la app genera y copia la contraseña y detecta la dirección copiada); Paso 2, su clave de NVIDIA. Cada persona tiene así sus propias 750 horas.
- Cada servidor lleva en `/workspace`: `AGENTS.md` con instrucciones base y las skills `/planificadora`, `/debuggera`, `/documentadora`, `/busqueda-exhaustiva` y `/tablas-comparativas` (no `/github-upload`). Las skills se ven al crear la primera sesión en esa carpeta. **No** lleva material de Diego ni de terceros.
- Fuera del plan gratuito: Chromium para el navegador (necesita 300–600 MB) y archivos que se conserven (el disco se borra al dormir). La pasarela NIM cabría pero aporta poco.
- APK para repartir: `D:\Wichi\apks-para-repartir\AI-Mobile.apk` (sin ningún servidor dentro). Los APK del equipo salen de `tools\equipo-cowork.py apks`.

## Riesgos a tener en cuenta
- Quien tenga la contraseña ejecuta comandos en ese contenedor: **un contenedor por persona**, nunca compartir el de Diego.
- Con la clave propia en un servidor ajeno, la clave vive en ese servidor: solo en servidores de confianza.
- Material de terceros o confidencial no debe copiarse a un servidor compartido: antes de sincronizar la bóveda, revisar qué carpetas salen.

## Siguientes pasos propuestos
1. Probar Render con una imagen mínima del servidor (sin .NET ni Python) y ver si cabe en 512 MB y si despierta bien desde la app.
2. Si no cabe, probar Zeabur; si tampoco, decidir entre pagar unos pocos dólares al mes o usar un equipo propio encendido.
3. Copia periódica de las sesiones y de la bóveda fuera del disco efímero.
4. Botón «Encender» en la app: llamar a la URL hasta que responda.

## Copia de chats y clave en el teléfono (app 0.5.1, 17-nov-2026)
- Render gratis borra el disco al dormir/reiniciar. La app copia cada conversación (exportación de la conversación) en su carpeta privada `files/respaldo/` al terminar cada respuesta y al cerrar/abrir un chat; al reconectar, si el servidor no tiene una sesión copiada, la importa (`/api/experimental/session/import`). La clave de NVIDIA se guarda en el teléfono (SharedPreferences privado «secretos») y se vuelve a poner sola si el servidor la perdió; un aviso de 7 s lo cuenta.
- Probado en emulador contra un servidor vacío: volvieron 1 conversación y la clave. No probado en teléfono real.
- Límites: los archivos creados dentro del servidor sí se pierden; si se borra la app o se cambia de teléfono, la copia se va; no copia conversaciones de >20 MB.

## Versiones 0.5.2–0.5.4 (17-nov-2026)
- 0.5.2: «Fallo en ejecución» en Cowork = el chat se creó con el modelo gratuito del servidor anterior (servidor despertando, modelos aún no cargados). La app ahora pasa el chat al modelo de NVIDIA antes de enviar.
- 0.5.3: chat al estilo Gemini (burbuja de usuario a la derecha, respuesta sin burbuja con ✦, razonamiento en pastilla).
- 0.5.4: dictado por voz (🎤, RecognizerIntent del teléfono) y menú de «/» con skills y comandos, que se carga desde el inicio. Las skills solo aparecen cuando el servidor ya las cargó (tras la primera sesión en /workspace).

## 0.5.5–0.5.8 y plan siguiente (18-nov-2026)
- Interruptor ON/OFF del servidor Cowork (0.5.5); arreglo del modelo gratuito sin cupo (0.5.6); la app se llama **Wichi** con logo propio (0.5.7); NVIDIA aparece como proveedor `auto` aunque tenga clave, y la app ya lo cuenta como activo (0.5.8).
- **Render pierde la clave de NVIDIA al reiniciar** (disco efímero): `connections` vuelve vacío y solo quedan los modelos gratuitos. La app la restaura desde su copia; lo más robusto es poner `NVIDIA_API_KEY` como variable de entorno en Render (la API ofrece el método `env`).
- **Guardián anti-sueño** (preparado, sin subir): `mantener-despierto.sh` + `arranque.sh` en `cowork-render` y `ai-mobile-render`; entrypoint de la imagen base `/entrypoint.sh` (Ubuntu 24.04 con bash, curl, git; sin node ni python). Mientras `/api/session/active` tenga sesiones `running`, se llama por `RENDER_EXTERNAL_URL` para que Render no duerma; 10 min de gracia.
- API útil del servidor de entonces (OpenCode 2.3.0, `/openapi.json`; Wichinion habla el mismo protocolo): `/api/session/active`, `/api/fs/list`, `/api/fs/read/*`, `/api/experimental/fs/write` (archivos), `/api/mcp` y `/api/experimental/mcp/{server}/connect` (conectores), `/api/experimental/generate/image` (el proveedor gratuito `opencode` da 401 «Invalid credential»: no genera imágenes).
- Plan de archivos e imágenes: carpeta `/workspace/subidas` (del usuario al agente) y `/workspace/entregas` (del agente al usuario, la app las muestra); imágenes con un script `curl` a NVIDIA NIM (flux) como skill; conectores = servidores MCP remotos escritos en `opencode.json`.

## 0.5.9: archivos, imágenes y conectores (18-nov-2026)
- Subida: `POST /api/experimental/fs/write?path=<ruta absoluta>` con el binario (probado: acepta incluso `/root/.wichi/...`). Lectura: `GET /api/fs/read/<ruta relativa>`; lista: `GET /api/fs/list?path=<carpeta>`. Convención: `/workspace/subidas` (persona→agente) y `/workspace/entregas` (agente→persona).
- Conectores: `PUT /api/experimental/mcp/{nombre}` con `{config:{type:"remote",url,headers}}`, `GET /api/mcp` (cada `status` es un objeto `{status, error}`), `DELETE /api/experimental/mcp/{nombre}`. Probado con un servidor falso y borrado.
- Imágenes: skill `crear-imagen` + `workspace/herramientas/imagen.sh` (curl a `https://ai.api.nvidia.com/v1/genai/black-forest-labs/flux.1-schnell`, modelo cambiable con `WICHI_IMAGEN_MODELO`); la clave la lee de `/root/.wichi/nvidia.key`, que la app escribe al guardarla. SIN PROBAR contra NVIDIA (no se toca la clave de Diego).
- Los despliegues de Render NO se disparan solos al subir a GitHub: hay que usar Manual Deploy → «Deploy latest commit».
