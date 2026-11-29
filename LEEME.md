# Wichi

Todo lo de **Wichi** (el asistente de IA de Diego: el motor propio Wichinion + NVIDIA NIM, app móvil, app de PC y servidor Cowork) vive aquí.
Mudado el 18-nov-2026 desde `D:\ProyectNona`, `D:\Inteligente` y la bóveda de Obsidian.

| Carpeta | Qué hay |
|---|---|
| `movil\` | Código fuente de la app Android (Kotlin + Compose) y sus APK (`AI-Mobile-<versión>-debug.apk`). Se compila con Gradle (ver su `README.md`). |
| `escritorio\` | Código fuente de la app de PC (C# + Avalonia 11), pruebas (`tests\`), capturas (`docs\capturas`) y el `.exe` publicado (`dist\win-x64\Wichi.exe`). |
| `base\` | Notas tipo Obsidian de Wichi: `cowork-backend-24-7.md` (el diseño del servidor Cowork en Render, con lo aprendido hasta la 0.5.9: guardián anti-sueño, archivos, conectores e imágenes) y `app-movil-opencode.md` (la app móvil). Además: `opencode-2.3.0-openapi.json` (referencia histórica de las rutas del protocolo HTTP que Wichinion sigue hablando) y `logo-wichi-original.png` (el logo tal como lo entregó Diego, 1024 px). |
| `equipo\` | Cowork del equipo: **`claves.json` (contraseñas: no subir ni compartir)**, `equipo.json` y los APK personalizados por persona (`apks\`). |
| `apks-para-repartir\` | APK genérico sin servidor puesto, para quien cree su propio Cowork. |
| `render\` | Repositorios plantilla de Render: `cowork-render` (servicio de Diego y del equipo) y `ai-mobile-render` (plantilla pública «Deploy to Render»). |
| `vscode\` | Extensión de Visual Studio Code (TypeScript): chat de Wichi en el IDE con Docker local o Cowork. El instalable es `wichi-0.2.2.vsix` (ver su `README.md`). |
| `Distribución\` | Solo lo que se reparte (3 archivos): el .zip de Windows (con Wichinion y Node), el .tar.gz de Mac y el .apk de Android. Las recetas y la salida de `armar_macos.py` viven en `_construccion-mac\`; las versiones viejas, en `_archivo-distribucion\`. Antes: `Wichi-macOS.app` y `Wichi-macOS.tar.gz` (Wichi para PC + Wichinion + Colibri con Metal + Node + Python, sin Docker ni pasarela NIM) con su `LEEME-macOS.txt`. `_build\` guarda lo descargado (con sumas de control) y los scripts para rearmarlo (`armar_macos.py`). |
| `paquete-amigo\` | El paquete portátil de Windows para dárselo a un amigo (`OpenCode-Paquete-Windows-x64.zip`, nombre histórico: servidor de agente + puente de Chrome + pasarela NIM + Node 18, sin Docker; armado con el motor anterior, falta reconstruirlo con Wichinion), la carpeta `paquete\` donde se arma y sus `INSTRUCCIONES-PARA-CLAUDE.md`. |
| `herramientas\` | `equipo-cowork.py` (crea servicios y compila los APK del equipo) y `qr-conexion.py`. |

## Cosas útiles de saber
- **Render no despliega solo** al subir a GitHub: hay que entrar al servicio `opencode-movil` en el panel de Render → Manual Deploy → «Deploy latest commit». Cada despliegue reinicia el servidor y borra su disco; la app móvil devuelve sola la clave de NVIDIA, las conversaciones y los conectores.
- **Herramientas para compilar la app móvil** (compartidas, siguen en `D:\Android`): JDK 17 en `D:\Android\jdk17`, SDK en `D:\Android\sdk`, caché de Gradle en `D:\Android\gradle-home` y el emulador con `D:\Android\Emulador\iniciar-emulador.bat`. No compilar a la vez que `dotnet`: el PC se sobrecalienta.
- **Enviar un APK al celular:** por WhatsApp, al chat «@velandia57391 (Tú)» (copiar el archivo al portapapeles y pegarlo en el chat). Ver la nota de memoria `enviar-apk-por-whatsapp`.
- **La bóveda de Obsidian** (`D:\ProyectoPersonal\conocimiento\opencode`, nombre de carpeta histórico) conserva sus notas enlazadas; `base\` guarda la copia de trabajo junto al código.

Desde el 19-nov-2026 `D:\ProyectNona` se divide en `OpenCode\` (configuración y herramientas del PC) y `Proyectos\` (los proyectos); el contenedor monta la primera como `/workspace` y la segunda como `/workspace/proyectos`.

Lo que **no** se mudó, porque es el stack de este PC y no de Wichi: `D:\ProyectNona\OpenCode\docker`, `tools\nim-gateway` (pasarela NIM), `tools\chrome-bridge` (puente de Chrome) y `iniciar-opencode.bat` (nombres históricos que se conservan). La app de PC los controla desde «Mi PC» (los busca en `D:\ProyectNona`).
