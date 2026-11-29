# Wichi para PC

App de escritorio de **Wichi** (la app móvil `com.diegovelandia.opencodemovil`) hecha en **C# con Avalonia 11** (.NET 8):
corre en Windows, Linux y macOS con el mismo código. Se conecta a un servidor de agente (Wichinion, el motor de Wichi, en tu PC o en Render; también acepta el servidor OpenCode 2.3.0 heredado, con el mismo protocolo)
con usuario fijo `opencode` (heredado) + contraseña, igual que el teléfono.

## Qué hace (paridad con la app móvil)

| Función | Estado |
|---|---|
| Servidores guardados (Cowork en la nube y Local), conexión con un clic | ✅ |
| Primer uso guiado: crear tu servidor en Render (contraseña generada y copiada, dirección detectada del portapapeles) + clave de NVIDIA | ✅ |
| Enlace `opencodemovil://conectar?u=…&p=…&n=…&k=…` (el mismo del QR móvil): se pega en «Conectar»; **mostrar QR** de un servidor para el teléfono | ✅ (escanear con cámara: no, en PC se pega el enlace) |
| Panel lateral: nueva conversación, historial completo, espacios, recientes por día, búsqueda, renombrar / archivar / eliminar (clic derecho) | ✅ |
| Chat en directo (SSE `/api/event`), razonamiento y herramientas plegables y agrupadas, Markdown (títulos, listas, tablas, código con «Copiar», citas, enlaces), botón copiar | ✅ |
| Permisos del agente (Una vez / Siempre / Rechazar) desde cualquier pantalla | ✅ |
| Selector de modelo con buscador; NVIDIA se cuenta como activo si el servidor tiene la clave (aunque figure «auto»); si una conversación quedó con el modelo gratuito se pasa sola a NVIDIA antes de enviar | ✅ |
| Menú «/» de skills y comandos (filtra al escribir, ↑↓, Tab/Enter) | ✅ |
| Adjuntar archivos e imágenes (botón 📎 o arrastrar a la ventana): fotos reducidas a JPEG ≤ 2000 px, texto dentro del mensaje, otros hasta 6 MB | ✅ |
| Copia de conversaciones y clave de NVIDIA: si Render reinicia, se restauran solas | ✅ |
| Interruptor ON/OFF del servidor Cowork (despierta con `/api/info`; «Encendiendo…») | ✅ |
| Avisos de escritorio cuando el agente termina o pide permiso (ventana sin foco) | ✅ (Windows: notificación del sistema; macOS: `osascript`; Linux: `notify-send`) |
| **Mi PC**: Docker, contenedor `wichi-motor` (Wichinion), puente de Chrome y pasarela NIM, con guía de instalación | ✅ escrito y visto en capturas; **sin probar de verdad** (ver abajo) |
| Dictado | ➖ No hay botón propio: usa el dictado del sistema (Windows: **Win + H**; macOS: **Fn Fn**) sobre el cuadro de texto |
| Registrar `opencodemovil://` como protocolo del sistema | ❌ no hecho |

## Mi PC (Docker con Wichinion)

> El motor de Wichi es **Wichinion**. Con Docker corre en el contenedor `wichi-motor` (puerto 4097); sin Docker lo lanza directamente la ruta de más abajo.

Entrada «🖥 Mi PC (Docker y más)» en el panel lateral. Muestra una luz por pieza y botones para encender/apagar cada una (o todas):

| Pieza | Cómo se comprueba | Encender / apagar |
|---|---|---|
| Docker | `docker --version` / `docker info` | abre Docker Desktop y espera hasta 90 s (Linux: indica `sudo systemctl start docker`) |
| Contenedor Wichinion (:4097) | `docker ps -a` + `GET /api/info` | `docker start/stop wichi-motor`; si no existe, **Crear contenedor** (construye la imagen `wichi-motor` con la carpeta de Wichinion, carpeta de trabajo propia, contraseña generada y guardada en el almacén seguro) |
| Puente de Chrome (:8765, opcional) | `GET /health` | `node server.js` en `tools/chrome-bridge` (hace `npm install` si falta); apagar mata solo el proceso **node** que escucha ese puerto |
| Pasarela NIM (:8780, opcional) | `GET /health` | `node gateway.js` en `tools/nim-gateway`, igual |
| Node.js (opcional) | `node --version` | — |

* **Conectar a Mi PC** lee la contraseña del propio contenedor (`docker inspect`, variable `MOTOR_PASSWORD`) o la generada por la app, y conecta a `http://localhost:4097`.
* Si falta algo, la tarjeta abre sola una **guía de instalación** con botones (abrir la descarga, copiar el comando `winget`/`brew`/`wsl --install`): Docker Desktop (Windows, macOS, Linux), Node.js, la carpeta del stack y la extensión de Chrome.
* La carpeta del stack se busca sola (ajuste, variable `WICHI_STACK`, `D:\ProyectNona\OpenCode`, `C:\ProyectNona\OpenCode`, `~/ProyectNona/OpenCode` y, como alternativa, la carpeta antigua `D:\ProyectNona`, `C:\ProyectNona`, `~/ProyectNona`) o se elige en la propia pantalla.
* **No reinstala lo que ya tienes:** antes de decir «falta», busca Docker y Node en el PATH, en las carpetas habituales, en los programas instalados de Windows y en las rutas que tú indiques en «Carpetas». Si Docker Desktop está instalado pero cerrado, solo pide encenderlo. Si ya existe un contenedor de OpenCode (se llame `opencode` o use una imagen de OpenCode) lo usa en vez de crear otro, y antes de crear uno nuevo o de ejecutar `npm install` pregunta, diciendo si ya tienes la imagen (no se vuelve a descargar) o si se va a descargar algo.
* **Estado de las pruebas:** compila y se ve bien en capturas con datos de ejemplo. **No se ha ejecutado contra Docker, el puente ni la pasarela reales** (a propósito, para no cargar el PC); prueba primero «Encender» pieza por pieza.

## Seguridad: contraseñas y claves

Nunca se guardan en texto plano. `servidores.json` solo lleva nombre, dirección y tipo; la contraseña de cada servidor y la clave de NVIDIA van al
almacén del sistema:

* **Windows**: DPAPI (`ProtectedData`, ligado a tu usuario de Windows).
* **macOS**: Llavero (`security`).
* **Linux**: libsecret (`secret-tool`); si no está instalado, los secretos se quedan solo en memoria y la app te lo dice en Ajustes.

Datos de la app: `%APPDATA%\Wichi` (Windows), `~/.config/Wichi` (Linux), `~/Library/Application Support/Wichi` (macOS):
`servidores.json`, `ajustes.json`, `respaldo/` (copias de conversaciones) y `secretos/` (solo Windows: blobs DPAPI).

## Compilar y ejecutar

Requisitos: SDK de .NET 8 o superior (probado con 10.0.401). Avalonia llega por NuGet.

```bash
dotnet run --project src/Wichi.App            # ejecutar
dotnet build Wichi.slnx                        # compilar todo
```

## Publicar / repartir (Windows): `Wichi.cmd` + .NET 8 incluido

```powershell
powershell -File empaquetar.ps1      # crea dist\Wichi-win-x64\ y dist\Wichi-win-x64.zip (≈ 41 MB)
```

La carpeta lleva todo: `Wichi.cmd` (doble clic), `app\` (Wichi.dll y sus librerías), `dotnet\` (el runtime de .NET 8 portátil, con su licencia MIT) y `LEEME.txt`.
**No hace falta instalar .NET ni el SDK** (el SDK solo sirve para compilar; el runtime basta para ejecutar). Quien reciba el `.zip` lo descomprime y abre `Wichi.cmd`.

**Por qué no un `.exe`:** Windows con *Smart App Control* bloquea los `.exe` sin firma digital («Una directiva de Control de aplicaciones bloqueó este archivo»). `Wichi.cmd` abre la app con el `dotnet.exe` de Microsoft que va dentro de la carpeta. Una firma gratis reconocida por Windows solo existe para código abierto (SignPath Foundation).

**Por qué Avalonia 11.2.8 y no la 11.3.x:** con Smart App Control, `Avalonia.Win32.Automation.dll` de la 11.3.23 quedó bloqueada y la app se cerraba al abrir la ventana; la de la 11.2.8 se carga bien (probado, también ante peticiones de UI Automation). Hay además un guardián (`AutomationGuard`) que evita el cierre si esa DLL llegara a bloquearse en otro PC.

Linux y macOS (sin probar): `dotnet publish src/Wichi.App -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true` (o `osx-arm64`).

## Estructura

* `src/Wichi.Core` — lógica sin interfaz: `Api` (HTTP + SSE), `AppController` (equivalente de `AppViewModel.kt`), `Storage` (almacén seguro, servidores, copias), `Markdown`.
* `src/Wichi.App` — interfaz Avalonia escrita en C# (sin XAML): `MainWindow`, `Sidebar`, `ChatView`, `Composer`, `Screens`, `MarkdownView`, `Overlays`, `Platform`.
* `tests/Wichi.Smoke` — prueba contra el servidor real (lee la contraseña de `D:\Wichi\equipo\claves.json` sin imprimirla).
* `tests/Wichi.Shots` — capturas de la interfaz sin pantalla (Avalonia.Headless) y comprobación del menú «/».

```bash
dotnet run --project tests/Wichi.Smoke            # servidor real
dotnet run --project tests/Wichi.Shots -- ruta    # capturas PNG en «ruta»
```

## Qué se probó y qué no

Pruebas reales (18-nov-2026) en el PC de Diego, con `tests/Wichi.E2E` (fases `estado | encender | chat | cowork | apagar`) y `tests/Wichi.Shots -- --live`:

* ✅ **Mi PC con Docker real:** encontró Docker (que está en `AppData\Local\Programs\DockerDesktop`), abrió Docker Desktop, encendió el contenedor `opencode` existente (sin crear otro), el puente de Chrome y la pasarela NIM; después apagó pasarela, puente, contenedor y Docker. Se corrigieron en esa prueba: ruta de Docker Desktop instalado por usuario, procesos de Node que se quedaban atados a la app, y un `npm install` innecesario (la pasarela no tiene dependencias).
* ✅ **Chat real contra el servidor OpenCode local (heredado):** respuesta del agente en directo, adjunto de texto leído por el agente, herramientas visibles, comando de shell ejecutado, cambio de modelo, renombrar, archivar, borrar, botón Detener, recarga del historial.
* ✅ **Cowork (Render):** conexión, interruptor ON, copia de una conversación y restauración automática tras borrarla del servidor, enlace de conexión.
* ✅ **Interfaz:** menú «/» con 9 comandos reales, adjuntos (texto, imagen reducida a JPEG, binario), QR, aviso de escritorio lanzado, capturas de todas las pantallas.
* ⚠️ Sin ver todavía: la respuesta real del agente en **Cowork** (Render perdió la clave de NVIDIA); el diálogo de permisos con una petición real (el OpenCode local no la pidió); abrir el selector de archivos del sistema y arrastrar archivos con el ratón; el aviso de Windows visto en pantalla; Linux y macOS.

## Motor propio sin Docker (Mi PC → «Sin Docker»)

Para no depender del contenedor: la app lanza **Wichinion** (`node src/server.js` de la carpeta `D:\Wichi\motor`, o `WICHI_MOTOR_DIR`) como proceso hijo en `127.0.0.1:4099` y, si hay **Colibri** (`D:\Wichi\Colibri`, o `WICHI_COLIBRI_DIR`), lo usa como modelo (`python coli serve`, solo CPU, `127.0.0.1:8000`).

* **Descargar el modelo** (qwen3-coder-30b, ~19,4 GB): botón con confirmación de tamaño; corre en segundo plano, se puede cancelar y reanudar, y la barra sale del tamaño de la carpeta. Nunca empieza una segunda descarga si ya hay un `coli setup` corriendo.
* **Estado del modelo:** mientras carga, Wichinion contesta 503 en `/api/model/default` (la app lo muestra como «Cargando el modelo»).
* **Claves:** la contraseña de Wichinion y la clave de Colibri viven en archivos de `datos\` (se crean solas); no salen en pantalla ni en `servidores.json`.
* No toca el contenedor `wichi-motor` ni los puertos 4097 (Docker) y 4099 (Wichinion sin Docker). «Apagar» solo mata el proceso `node`/`python` que escucha en su puerto.

## Base de conocimiento (tipo Obsidian)

Entrada «📚 Base de conocimiento» en la barra lateral. Tres caminos: **usar la que ya tengo** (carpeta con `.obsidian`; ofrece las que conoce Obsidian leyendo su `obsidian.json`, solo rutas), **importar** (`.zip`, `.7z` con 7-Zip instalado, o carpeta; siempre a una carpeta NUEVA, sin sobrescribir) y **crear una nueva** (con `.obsidian` mínimo y una nota de bienvenida).

* **Formato Obsidian:** `[[Nota]]`, `[[Nota|alias]]`, `[[Nota#Título]]`, `[[Nota#^bloque]]`, `![[embed]]`, enlaces Markdown relativos, `#etiquetas`, frontmatter (`tags`, `aliases`). Los enlaces dentro de código no cuentan. Abrir una bóveda no cambia nada de ella.
* **Editor:** árbol de notas, búsqueda, crear/renombrar/mover (actualiza los enlaces que apuntan a la nota; un enlace por alias no se toca), papelera (carpeta `.trash` de la bóveda, como Obsidian), vista previa, autocompletado al escribir `[[`, enlaces entrantes, enlaces rotos con «Crear», etiquetas.
* **Importación segura:** rechaza rutas con `..`, absolutas o con unidad (zip-slip), bombas de compresión (proporción, tamaño total y número de archivos), enlaces simbólicos, y no ejecuta nada (los plugins se copian pero no se activan). Si algo falla, no deja nada a medio escribir.
* **Agente:** botón «🤖 Agente». *Sin Docker*: la bóveda pasa a ser la carpeta de trabajo de Wichinion (confinada: el agente no ve nada más); hay que apagar y encender Wichinion. *Con Docker*: la app no recrea el contenedor; muestra el `-v "<bóveda>:/workspace/boveda"` que hay que añadir al crearlo. Al dar acceso se añade a la bóveda una sección marcada en `AGENTS.md` y los comandos `/nota` y `/buscar-en-mi-base` (`.opencode/commands`); «Quitar acceso» retira solo eso.
* **Privacidad:** todo vive en el equipo; la lista de bóvedas y la activa están en `ajustes.json` (solo rutas).
* Pruebas: `Wichi.Shots --boveda` (parser, resolución, backlinks, renombrado, importación maliciosa, agente), `--boveda-agente` (Wichinion real sobre una bóveda de ejemplo) y `--boveda-ui` (capturas).
