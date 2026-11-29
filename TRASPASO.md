# Traspaso de Wichi (25-nov-2026, versión 0.5.54)

Para quien retome el proyecto sin haber estado en las conversaciones. Léelo entero antes de tocar nada. Lo que no está aquí se perdió con los chats.

## 1. Qué es y dónde vive cada pieza

| Pieza | Carpeta | Versión | Notas |
|---|---|---|---|
| Motor «Wichinion» | `D:\Wichi\motor` | 0.5.14 (`src/config.js` y `package.json`); desplegado en Docker: ver nota 10 | Node, sin dependencias pesadas; pruebas en `test/` |
| Wichi para PC (Avalonia) | `D:\Wichi\escritorio` | 0.5.54 (`src/Wichi.App/Wichi.App.csproj`) | Windows y macOS |
| Wichi para Android | `D:\Wichi\movil` | 0.5.51, versionCode 63 (`app/build.gradle.kts`) | Kotlin y Compose |
| PWA (iPhone y navegadores) | `D:\Wichi\pwa` | 0.7.0 (`sw.js` y `funciones.js`) | HTML y JS sin compilar |
| Wichi para VS Code | `D:\Wichi\vscode` | 0.3.4 | TypeScript |
| VM «usa tu computadora» | `D:\Wichi\pantalla` | — | Docker; MCP en `servidor/mcp-pantalla.mjs`; catálogo en `catalogo.json` |
| Entorno de desarrollo aislado | `D:\Wichi\entorno` | — | `entorno.ps1`, `remoto.mjs` (Tailscale) |
| Banco de pruebas del agente | `D:\Wichi\banco` | — | tareas con jueces en `tareas/*/comprobar.mjs` |
| Pasarela NIM | `D:\ProyectNona\OpenCode\tools\nim-gateway` | — | puerto 8780; **suele estar apagada** |
| Puente de Chrome | `D:\ProyectNona\OpenCode\tools\chrome-bridge` | — | puerto 8765 |
| Herramientas de publicación | `D:\Wichi\herramientas` | — | `publicar-release.mjs`, notas por versión |
| Paquetes publicados | `D:\Wichi\Distribución` | — | zip, tar.gz, apk, Extra |
| Inventario de funciones | `D:\Wichi\FUNCIONES-WICHI-0.5.49.md` | — | con el archivo de código de cada una |

Repositorio público: `diegovelandiabarajas1-lang/wichi` (releases con tag `vX.Y.Z`). La PWA se sirve de la rama `gh-pages` del mismo repositorio: https://diegovelandiabarajas1-lang.github.io/wichi/

## 2. Reglas de Diego (no negociables)

- **Una tarea pesada a la vez.** El PC se sobrecalienta y se traba (Gradle, .NET, Docker y juegos a la vez). Usa `--max-workers=1`. Máximo 3 o 4 subagentes, y 1 o 2 con Chromium. Antes de lanzar algo pesado, pregunta si está jugando.
- **Nunca cierres programas del usuario** (se enojó por Roblox). Los procesos que lances para pruebas, ciérralos tú, comprobando el PID uno por uno.
- **Commits sin línea `Co-Authored-By`** (GitHub la pinta como colaborador).
- **Horas en 12 h con a.m./p.m.**
- **No menciones lo confidencial que no es suyo** (ya está fuera de la bóveda).
- **Avisa antes de publicar** o de tocar algo del exterior (releases, gh-pages, instalaciones). Si Diego ya dijo «publícalo», no vuelvas a preguntar.
- **No afirmes que algo funciona sin recibo real.** Si no se probó, dilo con todas las letras (Mac real, iPhone real, Tailscale desde otra red…).
- Los subagentes de las tareas de Ñ usan la API de NVIDIA NIM, no agentes de Anthropic.

## 3. Cómo se hace cada cosa (recetas comprobadas)

**Compilar el escritorio:** `dotnet build src\Wichi.App -nologo -v q -m:1` desde `D:\Wichi\escritorio`.

**Empaquetar Windows:** `powershell -File empaquetar.ps1 -Local` (con Wichinion y Node) y `powershell -File empaquetar.ps1` (ligero); salen en `escritorio\dist\`.

**Compilar el APK:** el JDK 17 está en `D:\Android\jdk17`. En PowerShell:
`$env:JAVA_HOME='D:\Android\jdk17'; .\gradlew.bat assembleDebug --max-workers=1 '-Dorg.gradle.jvmargs=-Xmx2G' --console=plain -q`
(las comillas del `-D` son obligatorias). El APK sale en `app\build\outputs\apk\debug\app-debug.apk` y se publica con el nombre `AI-Mobile.apk`.

**Paquete de macOS:** publicar la app con `dotnet publish src/Wichi.App -c Release -r osx-arm64 --self-contained true -o D:\Wichi\_construccion-mac\_build\app-osx-arm64-nuevo`; comprobar que salen 221 archivos; renombrar la carpeta vieja a `app-osx-arm64.antes-<versión>` (no borrar); mover la nueva a `app-osx-arm64`; y `python -I armar_macos.py <versión>` desde `_build` con `PYTHONUTF8=1`. Nunca se probó en un Mac real: si falla, pedir `~/Library/Application Support/Wichi/logs/`.

**Extensión de VS Code:** `npx tsc -p .` y `npx vsce package --allow-missing-repository --skip-license`.

**Publicar una versión:** subir las versiones de los tres proyectos, empaquetar todo, copiar a `Distribución`, escribir `herramientas\notas-X.Y.Z.md` y correr
`node publicar-release.mjs --tag vX.Y.Z --titulo "…" --notas notas-X.Y.Z.md <archivos>`.
Usa el token de `git credential fill`, sube cada archivo y verifica el SHA-256. Si hay que reemplazar un archivo de un release ya publicado, se borra el asset por la API y se sube de nuevo.

**Publicar la PWA:** clonar `--branch gh-pages --single-branch` en una carpeta temporal, `git rm` de todo menos `.nojekyll`, copiar `D:\Wichi\pwa` (sin `pruebas`), commit sin coautor y push. Subir antes `VERSION` en `sw.js` y `VERSION_PWA` en `funciones.js`.

**Desplegar el motor en Docker:** `docker build -q -t wichi-motor:latest .` en `D:\Wichi\motor`, y luego `powershell -File entorno.ps1 conectar-motor -Forzar [-Cors https://diegovelandiabarajas1-lang.github.io]` en `D:\Wichi\entorno`. Si Docker Desktop no corre, ábrelo y espera a que `docker ps` responda.

**Acceso desde fuera de casa:** Tailscale está instalado en el PC y con sesión (cuenta de Diego). `node remoto.mjs estado | publicar | detener` desde `entorno`. Requiere «Serve» y HTTPS activos en su red (ya los activó). Dirección actual: `https://gamerdiego.tail572fe3.ts.net`. Nunca uses `funnel`. Si ejecutas `tailscale cert`, borra el `.key` y `.crt` que deja en la carpeta actual.

**Pasarela NIM:** `D:\ProyectNona\OpenCode\iniciar-opencode.bat` la arranca; a mano, `node gateway.js` en su carpeta.

**Pruebas del motor:** `npm run test:sin-modelo` en `D:\Wichi\motor`. **No se ha vuelto a correr completa** desde que se añadieron el formato estricto y el evento de modelo. Las pruebas nuevas (`reversibilidad`, `formato`) y las de la pasarela (31) pasan por separado.

## 4. Trampas conocidas de este equipo

- En Git Bash no existe `pkill`. Los comandos que lo usan no hacen nada.
- Los heredocs y `python -c` o `node -e` estropean `\n` y `\b`. Para código con barras invertidas usa la herramienta de edición o un archivo.
- Varios archivos de la PWA y `entorno.ps1` están en CRLF: normaliza antes de buscar anclas de texto.
- En Python de Windows pon `PYTHONUTF8=1`.
- El PC no tiene `gcc`: las pruebas nativas salen saltadas aquí; verifícalas en Kaggle o Linux y dilo.
- PowerShell parte `-Dnombre=valor` si no va entre comillas.
- Docker Desktop se cierra solo a veces: `docker ps` primero.

## 5. Estado y pendientes (24-nov-2026)

**Hecho en 0.5.48 y 0.5.49:** compactación de conversaciones, puntos de restauración, aviso de acciones irreversibles (también en Auto, desactivable), formato estricto, catálogo de apps de la VM, Tailscale (herramienta, ajuste en el escritorio y QR), PWA con 28 iconos y actividad en palabras simples, iconos en VS Code, Android y escritorio, publicación automática de releases.

**Pendiente, de más a menos importante:**
1. **Probar Tailscale desde otra red** (solo se probó con el WiFi de casa).
2. **Correr la suite completa del motor** (`npm run test:sin-modelo`) y arreglar lo que salga.
3. **Mostrar los puntos de restauración y el aviso de irreversibles** en el APK, el escritorio y VS Code (solo la PWA tiene la interfaz; el motor ya lo ofrece).
4. **Medir de nuevo el formato estricto** con la serie ocho-pasos. Los números que hay son de muestras chicas: con el sistema 0 de 3 y sin él 1 de 3; antes, 5 de 6 con el sistema y 3 de 6 sin él. No sacar conclusiones con tan pocas.
5. **Probar en un Mac y en un iPhone reales.**
6. **Reiniciar o encender la pasarela** si se va a usar (estaba apagada).
7. **Biblioteca AOT de Ñ** (otro proyecto): ver su traspaso aparte.
8. **ALU** (aritmética en perl): activa en el PC, falta desplegarla en Render.
9. Iconos reales en lugar de los textos que sustituyeron emojis en el APK (donde no hay logo).

## 6. Decisiones que no hay que reabrir

- Los iconos reemplazan a los emojis; el estilo es de línea, de 24×24 y trazo 1,7 (el del clip y el micrófono).
- El motor nunca se expone a internet: solo por la red privada de Tailscale, y con contraseña obligatoria.
- Los avisos de la pasarela (cambio de modelo) van por un evento aparte, nunca dentro del texto.
- El agente no termina sin comprobaciones reales (`verificar`) y puede ser revisado por el revisor escéptico.
- Las acciones que no se pueden deshacer preguntan siempre, también en Auto, salvo que el usuario lo desactive.

## 7. Dónde está el resto del contexto

- Memoria de Claude con las reglas y el estado de cada pieza: `D:\Wichi\base\Memoria-Claude\` (empieza por `00-indice.md`).
- Proyecto Ñ y Mod Nucleo: `D:\ProyectoPersonal\conocimiento\n` y `…\mod-nucleo`; traspaso de Ñ en `D:\ProyectoPersonal\listproyects\n\ContextoD`.
- Inventario completo de funciones con evidencia: `FUNCIONES-WICHI-0.5.49.md`.
- Base de proyectos del propio Wichi: `D:\Wichi\motor\workspace-docker\Wichi-Proyectos\Proyectos\wichi\` (con `proyecto retomar` desde un chat).

## 8. Añadido en 0.5.50 (motor 0.5.10)
Límite de gasto por conversación (`limiteTokens` / `MOTOR_LIMITE_TOKENS`), modelo propio para Plan (`MOTOR_MODELO_PLAN`) y rechazo automático por categoría de permiso (`rechazar` / `MOTOR_RECHAZAR`): `motor/src/politicas.js`, `perm.js`, `server.js`; pruebas en `test/politicas.test.js`. Falta la interfaz en los clientes. Además `banco/datos.mjs` recolecta datos etiquetados del banco (ver `banco/LEEME.md`). La pasarela NIM (puerto 8780) hay que encenderla a mano; si el motor da ECONNREFUSED contra el modelo, es eso.

## 9. Añadido en 0.5.51 (motor 0.5.11)
- El motor reintenta solo los servidores MCP caídos antes de cada paso (`mcp.js` `reintentarCaidos`). Causa raíz de «no tengo browser_* / pantalla_*»: el motor arrancó antes que el puente de Chrome y la VM. Orden de encendido recomendado igual: Docker, entorno, VM, puente, pasarela, motor (pero ya no es obligatorio).
- Panel «Mi PC» del escritorio: VM, entorno de desarrollo y Tailscale (`LocalStack.cs`, `LocalStackView.cs`); botón «Gasto» en el chat (`ChatView.cs`, `AppController.GetPoliticasAsync/SetPoliticasAsync`). Fase `servicios` del E2E: `dotnet run --project tests/Wichi.E2E -- servicios` (con Docker encendido).
- Falta interfaz de gasto/permisos en Android, PWA y VS Code.

## 10. Añadido en 0.5.52-0.5.54 (motor 0.5.12-0.5.14)
- **0.5.52 — estabilidad:** `estabilidad.js` atrapa errores sueltos (no tumban el motor; 5 en 1 min → sale limpio para que Docker reinicie); mensaje claro cuando la pasarela está apagada (`llm.js` `pista()`). Script nuevo `herramientas/sacar-version.ps1`: saca una versión completa en serie (números, 4 paquetes, publicación, redespliegue del motor); `-SoloPublicar` retoma si los paquetes ya están hechos; `-SinDesplegar` omite el paso de Docker si está apagado.
- **0.5.53 — seguridad:** SSRF con IPv6 mapeadas (`safety.js`, antes dejaba pasar `[::ffff:7f00:1]`), DNS fijado al conectar, bombas de descompresión, más archivos de secretos bloqueados, más claves tapadas en los registros, cabeceras anti-clickjacking. El puente de Chrome y la pasarela NIM pasaron de `0.0.0.0` a `127.0.0.1` (Docker Desktop los alcanza igual por `host.docker.internal`).
- **0.5.54 — identidad por Tailscale + auditoría real (4 subagentes acotados, solo contra 127.0.0.1):**
  - **CRÍTICO corregido:** `Wichi.Core/LocalStack.cs` publicaba el motor en `0.0.0.0` (`-p 4097:4097` sin `127.0.0.1:`), abriendo toda la LAN; combinado con `identidad.js` (bloqueo por dispositivo e `MOTOR_TS_LOGINS`) permitía forzar la contraseña y fingir el usuario de Tailscale desde la misma red. Ya corregido a `127.0.0.1:4097:4097`; `postura.js` avisa con nivel «error» (`proxy-sin-garantia`) si vuelve a pasar.
  - Los puntos de restauración (`puntos.js`) metían un trozo del mensaje del usuario (con lo que hubiera pegado) en el registro de auditoría: corregido, ya no se anota ahí.
  - Puente de Chrome: `toHostPath` dejaba escapar rutas (`/workspace/../../...`); el emparejamiento bajó de 3 min a 60 s y se consume con el primer intento, acierte o no (no hay forma perfecta de validar que es la extensión real y no otro programa local).
  - Pasarela NIM: defensa contra DNS rebinding (exige Host loopback). Comparación de contraseña del motor por hash (sin fuga de longitud por timing).
  - **Sin corregir, documentado (decisión pendiente de Diego):** `pantalla.ps1` monta DOS carpetas del host, no una como decía el README — además de `/priv/datos` (aislada), monta `/workspace` completo en lectura/escritura para el usuario de escritorio de la VM. Es útil para pasar archivos entre la VM y el agente, pero un exploit de Firefox dentro de la VM podría tocar los archivos reales del proyecto. Dockerfile y README ya lo dicen con claridad; el mount en sí no se tocó.
  - Variables nuevas: `MOTOR_TRUST_PROXY=1` (confía en X-Forwarded-For / Tailscale-User-Login; solo con el puerto aislado en 127.0.0.1), `MOTOR_TS_LOGINS=a@b.com,c@d.com` (lista blanca opcional).

## 11. Añadido en 0.5.55 (seguridad de la GUI)
- **Android:** `Prefs.kt` (nuevo) cifra con el Keystore (androidx.security-crypto, EncryptedSharedPreferences) las contraseñas de servidor (`conexion`), la clave de NVIDIA y las de conectores (`secretos`) y el refresh token de Spotify (`spotify`). Migra solo desde el archivo plano la primera vez. Dependencia nueva en `app/build.gradle.kts`.
- **Revisado, sin cambios porque ya estaba bien:** escritorio (DPAPI/Llavero/libsecret en `Wichi.Core/Storage.cs`, `Shell.Open` solo http/https, sin WebView ni ejecución de script), VS Code (CSP estricta con nonce, `esc()` antes de cualquier transformación Markdown, enlaces solo `https?:`).
- **Documentado, NO corregido (decisión de Diego):** la PWA comparte el origen `usuario.github.io` con TODOS sus demás repos de GitHub Pages (ya hay uno: `Espanol-Like`); `wichi.cuentas` en `localStorage` (con contraseñas en claro) es legible por cualquier script que corra en esas otras páginas. No se puede arreglar solo con código: hace falta un dominio propio para la PWA o mover los otros proyectos a otro dominio. Detalle en `pwa/LEEME.md`.
- **Android — deep link con contraseña en claro (`opencodemovil://conectar?...&p=<contraseña>`):** ya era una decisión deliberada de versiones anteriores (pasar una cuenta por QR, «mostrarlo solo a quien debe conectarse»); no se tocó.

## 12. Añadido en 0.5.56 (aviso de novedades al actualizar)
Implementado con un flujo de 4 agentes (uno por cliente) + 4 verificadores, todos ok=true tras releer el código real. Patrón común: cada cliente guarda la última versión vista (clave nueva, no reutiliza ninguna), consulta `GET /repos/diegovelandiabarajas1-lang/wichi/releases?per_page=100` (cacheado en memoria, una vez por arranque), ignora draft/prerelease, compara versiones NUMÉRICAMENTE (no como texto), y si falla la red no marca nada como visto (reintenta la próxima vez). Primera vez que la clave no existe: se marca la versión actual como vista sin avisar, para no inundar a quien instala por primera vez.
- **Escritorio:** `Wichi.Core/Novedades.cs` (lógica), `Wichi.Core/Updater.cs` (`GetAllReleasesCachedAsync`), `Wichi.App/NovedadesOverlay.cs` (aviso, reutiliza `Overlays.Show` + `MarkdownView`), historial completo en `Ajustes.cs` → `UpdateBox()`. Se dispara desde `App.cs` (`win.Opened`).
- **Android:** `Novedades.kt` (nuevo), enganchado en `AppViewModel.kt` (init, corrutina) y `Ui.kt` (diálogo + `HistorialVersiones()` junto a `ActualizacionesSection()`). Usa `Markdown.kt` ya existente, SharedPreferences normales nuevas (`novedades`/`ultima_version_vista`, no es secreto, no usa `Prefs.kt`).
- **VS Code:** `src/releases.ts`, `src/novedades.ts` (webview con CSP estricta, igual que `usage.ts`), `media/md.js` (Markdown extraído de `chat.js`, mismo escapado). Comando nuevo `wichi.novedades` («Wichi: Ver todas las novedades») = el historial completo. Persistencia en `context.globalState`.
- **PWA:** `novedades.js` (nuevo), clave `LS.ultimaVersion`, reutiliza `markdown()` de `app.js` y el patrón de `<dialog>` existente (`dlg-novedades` en `index.html`). Botón «Historial completo» en la tarjeta Actualizaciones de `funciones.js`.
- Compilado y verificado por mí (fuera del flujo, en serie, sin sobrecalentar el PC): `dotnet build` y `gradlew assembleDebug` sin errores; `tsc` y `node --check` sin errores; `.vsix` empaquetado.

## 13. Añadido tras el análisis del ecosistema: 3 mejoras (puntos 5, 6, 7 del plan)
- **Skill «analista-de-datos»** y **skill «redaccion-espanol»** (nuevas): instrucciones paso a paso para que el agente analice hojas de datos (pandas/matplotlib, guarda SIEMPRE en `entregas/`) y para redactar/corregir textos en español, sin jerga de programador. Copiadas a las 3 plantillas de Render (`cowork-render`, `ai-mobile-render`, `wichinion-render` → `workspace/.opencode/skills/`) y al workspace local de esta PC (`motor/workspace-docker/.opencode/skills/`), que además recibió la skill «alu» que ya tenía los scripts pero le faltaba el disparador.
- **Agente de fábrica «Tutor de estudio y análisis»** (`motor/src/perfil.js`, id `tutor`): pensado para quien NO programa, sin vocabulario de git/ramas/pull requests, referencia las 3 skills de arriba y la carpeta `entregas/`. Prueba de `perfil.test.js` actualizada (ahora son 7 agentes base, no 6).
- **Hallazgo importante del análisis**: el motor en Docker (`Dockerfile`) y el escritorio (`LocalStack.cs`) crean `/workspace` VACÍO — ninguna skill (ni siquiera la ALU) llega por defecto a alguien que instala Wichi localmente o por VPS. Solo quien crea un servidor gratis vía el asistente de Android/PWA (que bifurca una de las plantillas de Render) recibe las skills. Esto no se corrigió en esta pasada: sería un paso más (sembrar `.opencode/skills` también en el Dockerfile del motor y en `LocalStack.cs`), pendiente si se quiere que TODOS los caminos de instalación tengan las mismas capacidades.

## 14. Puntos 8 y 2 del plan: corrección de un error mío, y un arreglo real encontrado
**Corrección a mi propio análisis anterior:** dije que "el escritorio no tiene" un asistente de servidor gratis como Android. Es FALSO: `Wichi.App/Screens.cs` (`SetupView`) ya tiene el mismo asistente de 4 pasos, palabra por palabra, que `movil/Wizard.kt`. Se llega eligiendo «Cloud» → «Render» desde el primer paso de la app (`OnboardingViews.cs`, `ModeView`/`CloudChoiceView`). No lo vi en la primera pasada del análisis del ecosistema porque el agente que revisó "escritorio" miró Ajustes.cs/LocalStack.cs/VaultView.cs, no Screens.cs/OnboardingViews.cs. Lección: para el ecosistema completo, a veces hace falta mirar más de un archivo por cliente.
También dije que Colibri "no está integrado" en el escritorio Windows. Tampoco es cierto: `Wichi.Core/OwnStack.cs` + `Wichi.App/OwnStackView.cs` ya tienen un «Encender Colibri» con un clic, que descarga el modelo con una confirmación de tamaño/espacio en disco.

**Lo único que SÍ corregí (real, no un error mío):** `OwnStack.cs` `StartColibriAsync()` forzaba `--gpu none` siempre, así que Colibri corría solo por CPU aunque el equipo tuviera una tarjeta capaz (relevante para cuando Diego tenga la 5060 Ti). Según `Colibri/fuente/docs/SETTINGS.md`, sin pasar `--gpu` Colibri detecta sola la GPU si el binario tiene una compilación CUDA; quitar el flag no cambia nada hoy (sin GPU, sin compilación CUDA) pero deja la puerta abierta para cuando sí la haya. Actualicé también los dos textos de la UI que decían "solo CPU".

**Mejora pequeña añadida:** en `ModeView` (primer paso de la app), una frase visible: "¿No sabes cuál elegir? Elige Cloud…", para que alguien sin nada técnico tenga una recomendación clara en vez de un 50/50 sin guía.

**Pendiente real, no resuelto:** confirmar si el `motor\coli` que trae el paquete de Windows (`colibri-v2.1.0-windows-x86_64.zip`) está compilado con `CUDA_DLL=1` (soporte de GPU NVIDIA en Windows) o es la build CPU pura de `w64devkit`. Si es la build CPU pura, el arreglo de arriba no sirve de nada hasta recompilar Colibri para Windows con CUDA, algo que no se puede probar aquí sin una GPU.

## 15. Punto 1 del plan, hecho de verdad: Colibri instalable con un clic (Windows)
**El hueco real** (no el que yo había supuesto antes): `OwnStack.ColibriDir` solo ADIVINABA carpetas ya existentes (`D:\Wichi\Colibri`, variable de entorno); si Colibri no estaba, la app decía "no lo encuentro" y ahí se acababa. El motor de Colibri (los `.exe` que hacen la inferencia) nunca se instalaba solo.

**Lo que se construyó** (`Wichi.Core/OwnStack.cs`):
- `HasNvidiaGpuAsync()`: detecta una tarjeta NVIDIA con `nvidia-smi -L`.
- `InstallEngineAsync(destDir, progreso)`: descarga la última versión de Colibri (`github.com/JustVugg/colibri/releases/latest`, público, sin clave), elige el zip con CUDA si hay GPU NVIDIA o el de solo procesador si no, **comprueba el SHA-256** contra el `SHA256SUMS.txt` que el propio proyecto publica, y lo extrae a `motor/` dentro de la carpeta elegida. **Probado de verdad**, no solo compilado: `tests/Wichi.E2E -- colibri-instalar` descarga el zip real (~22 MB, 2,2 s), verifica el hash, extrae, confirma los archivos y hasta reinstala encima sin romperse.
- `InstallPythonAsync()`: si falta Python (Colibri lo necesita para arrancar, aunque el motor es C), lo instala con `winget` solo para el usuario, sin administrador — igual que ya hacía el propio `START-HERE.bat` de Colibri.
- `Settings.ColibriDir` (nuevo, en `ajustes.json`): recuerda dónde se instaló, para no reinstalar cada vez ni depender de adivinar carpetas.
- **Segundo fallo real encontrado y corregido en el mismo lugar**: `StartDownloadAsync` (la descarga del MODELO, ya existente) forzaba `--backend cpu` en `coli setup`. Ese era el verdadero origen de "Engine: qwen36 with CPU (CPU only, as requested)" que se vio en `setup.log` — más determinante que el `--gpu none` de `StartColibriAsync` que ya se había corregido antes, porque este decide con qué motor se arma el modelo DESDE el principio. Ahora usa el valor por defecto de Colibri (`auto`: CUDA, luego Vulkan, luego CPU).
- **UI** (`Wichi.App/OwnStackView.cs`): cuando Colibri no está instalado, un botón «Instalar Colibri» con barra de progreso real (no indeterminada falsa) hace todo el proceso de un clic; si falta Python, pregunta primero con `Overlays.Ask`.

**Lo que esto NO resuelve (honesto):**
- Es Windows solamente (no toqué Linux/Mac, que ya tienen sus propios caminos: Mac usa MLX, no Colibri).
- Solo detecta GPU **NVIDIA**; una GPU AMD o Intel con Vulkan podría acelerar igual con el zip sin CUDA (Colibri lo intenta con `--backend auto`), pero esta app no lo detecta ni lo anuncia por separado.
- El modelo ya descargado de Diego (`qwen3-coder-30b`, con el motor CPU-only viejo) no se vuelve GPU solo con este arreglo: haría falta volver a correr la descarga/`setup` para que elija el motor correcto, algo que no se puede probar aquí sin una GPU NVIDIA real.

## 16. Corrección al punto 15: ahora detecta AMD e Intel, no solo NVIDIA
`DetectarGpuAsync()` (WMI, `Win32_VideoController`) reemplaza a `HasNvidiaGpuAsync()` como la detección principal: distingue Nvidia / AmdOIntel / Ninguna. Solo NVIDIA cambia qué ZIP se descarga (el de CUDA); con AMD o Intel se instala el mismo zip normal, porque Colibri ya acelera por Vulkan con él sin necesitar un paquete aparte (confirmado en este mismo equipo: detectó la Intel UHD Graphics y lo dijo en el mensaje «intentará usar tu tarjeta gráfica (Vulkan)», en vez del genérico «para tu procesador» de antes). Vuelto a probar de punta a punta contra la red real (`tests/Wichi.E2E -- colibri-instalar`): sigue descargando, verificando el SHA-256 e instalando bien.

## 17. Punto 3 del plan: motor aislado para el banco, lote grande corriendo
Se creó `wichi-motor-banco` (puerto 4098, volumen de datos propio `wichi-motor-banco-data`, carpeta de trabajo propia `D:\Wichi\banco\workspace-banco`): memoria y base de proyectos vacías de verdad (confirmado por API), conectado a la MISMA pasarela (8780) y al MISMO `wichi-dev` que el motor real, porque son sin estado por carpeta y cada corrida del banco ya usa su propia subcarpeta — no hace falta duplicar ese contenedor pesado.
**Dos fallos al montarlo, encontrados y corregidos antes de lanzar nada grande:**
1. Guardé la contraseña en un archivo con PowerShell (`Set-Content`) y Git Bash la leyó con un `\r` de más (CRLF): 401 en todas las pruebas hasta que dejé de usar el archivo y leí la contraseña siempre desde `docker inspect` (igual que en el resto de la sesión).
2. Se me olvidó copiar `NVIDIA_API_KEY` al contenedor nuevo: sin ella, el modelo no respondía nada (0 pasos, "sin respuesta del modelo"). Corregido copiándola del motor real sin imprimirla nunca.
Con eso, una tarea de prueba corrió de punta a punta y quedó bien guardada en `banco/datos/corridas.jsonl` (confirmado con `node datos.mjs estado`).

**Corriendo ahora, en segundo plano:** `banco/lote-aislado.ps1` (12 vueltas de las 11 tareas = hasta 132 ejemplos más, además del que ya había). Tarda horas (hasta 900 s por tarea, en serie, nunca en paralelo). Se puede ver el avance con `Get-Content D:\Wichi\banco\lote-aislado.log -Tail 20` o `node banco\datos.mjs estado`. Si se corta, lo ya corrido queda guardado; se puede retomar con más vueltas.
**Pendiente real, no resuelto:** 11 tareas siguen siendo pocas variedades (el aviso de `datos.mjs` ya lo dice); para que los datos sirvan de verdad para ajustar un criterio hace falta además escribir tareas NUEVAS, no solo repetir las que hay.

## 18. Banco movido a Kaggle (mientras Diego usa el PC), y gestión de apps de la VM desde la app

- Diego iba a usar el PC, así que el lote de 12 vueltas del banco (item 17) se paró y se montó en Kaggle en su lugar: dataset
  privado `diegovelandiabarajas/wichi-motor-banco` (motor/ + banco/, SIN node_modules ni secretos: se encontró y se quitó un
  `motor/data-docker/motor.env` con una clave antes de subirlo) y el kernel CPU
  `diegovelandiabarajas/wichi-banco-de-pruebas-en-cpu-kaggle` (fuente en `D:\Wichi\banco\kaggle\`). El motor no tiene
  dependencias npm (solo Node ≥20), así que el cuaderno no instala nada aparte del binario de Node. La clave de NVIDIA
  **solo** se carga de los secretos de Kaggle (nunca de un archivo ni de la CLI, mismo patrón que `n-nim-corpus`); sin ella
  el cuaderno avisa y para solo, sin gastar cómputo (probado). Falta: que Diego agregue el secreto y le dé Run; al terminar,
  bajar `/kaggle/working/corridas.jsonl` y fusionarlo con `banco/datos/corridas.jsonl`.
- **Gestión de apps del escritorio virtual (VM «pantalla») desde la app de escritorio**, pedido porque editar
  `catalogo-usuario.json` a mano y pasar `-Catalogo` por PowerShell era "demasiado técnico":
  - `Wichi.Core/VmCatalogo.cs` (nuevo): catálogo propio, guardado en `pantalla-catalogo.json` (carpeta de datos de la app).
    `AgregarAsync` descarga el archivo UNA vez para sacarle la huella SHA-256 de verdad (nunca se le pide a la persona que
    la calcule), valida https, extensión (zip/tar.gz/tgz/tar.xz) y tamaño máximo, y recorta el nombre a un id único.
  - `LocalStack.cs`: `PantallaDir` (como `MotorDir`/`ColibriDir`) y `CrearVmAsync(catalogoPath)`, que corre
    `pantalla.ps1 iniciar -Catalogo <ruta>` (solo Windows). Antes la app solo podía encender/apagar una VM YA creada; crearla
    exigía ir a PowerShell a mano.
  - `LocalStackView.cs`: botón «Crear» cuando falta la VM, y un bloque «Aplicaciones instalables» (listar, quitar, «+ Agregar
    aplicación» con un formulario de Nombre/Descripción/URL/Ejecutable/Argumentos/Tamaño máximo, «Aplicar cambios (recrea la
    VM)»). El agente sigue sin poder elegir de dónde descarga nada: solo seleccionar un `id` ya aprobado por Diego.
  - Probado: `Wichi.E2E vm-catalogo` (red real, descarga un asset chico de la misma release de Colibri) — 11/11 OK:
    rechaza http/extensión mala/sin ejecutable/tamaño inválido, calcula la huella real, guarda, `Quitar` borra. **No probado
    en vivo** (crear la VM de verdad con Docker no se hizo, para no cargar el PC mientras Diego lo usaba).

## 19. Dos bugs reales de adjuntos: el motor los ignoraba, y pegar en el escritorio no hacía nada

Diego reportó: "cuando pego un archivo o imagen no sé si se pega bien, y cuando se lo envío al chat no lo detecta y no
llega al modelo". Los dos eran bugs reales, no percepción:

1. **El motor (`motor/src/run.js`, función `history()`) guardaba los adjuntos del usuario en el mensaje (`msg.files`,
   desde `POST /prompt {files:[{uri,name}]}`) pero a la hora de armar los mensajes para el modelo solo mandaba
   `m.text` — los archivos/imágenes se perdían en silencio, para CUALQUIER cliente (escritorio, móvil, PWA, VS Code),
   porque es server-side. Arreglado: las imágenes van como `image_url` si el modelo ve imágenes (la app cambia sola
   al modelo con visión vía `EnsureVisionModelAsync`, lo mismo que ya hacía para las capturas de la VM); si el modelo
   no ve imágenes o es un archivo que no es imagen, se avisa por su nombre en vez de desaparecer. 4 pruebas nuevas en
   `test/adjuntos.test.js` (196 pruebas en total, todas en verde).
2. **Escritorio: Ctrl+V no hacía nada con imágenes o archivos** (`Wichi.App/Composer.cs`): el cuadro de texto solo
   sabe pegar texto. Ahora intercepta Ctrl+V: primero revisa `DataFormats.Files` (archivos copiados, funciona),
   luego formatos de imagen que Avalonia sabe leer como bytes (PNG/image-png/public.png), y por último un lector
   nativo de Windows (`Win32Clipboard.ReadDib`, P/Invoke a `user32`/`kernel32`) para el bitmap clásico (CF_DIB) que
   ponen muchos programas — **necesario** porque Avalonia, con .NET 8, no puede leer el formato de portapapeles
   «System.Drawing.Bitmap» (lo intenta deserializar con `BinaryFormatter`, deshabilitado por seguridad desde .NET 8;
   confirmado con una excepción real en una build de prueba). El DIB de Windows trae `BI_BITFIELDS` (12 bytes
   de máscaras de color entre la cabecera y los píxeles) que había que sumar al desplazamiento o el BMP reconstruido
   salía corrupto — encontrado probando de verdad, no en teoría. Verificado en vivo con una build de depuración:
   pegar un archivo copiado Y pegar una imagen de prueba (`Clipboard.SetImage`) ambos dejan el chip "Adjunto: ...".
3. **El contenedor real `wichi-motor` se reconstruyó y recreó** (imagen nueva con el fix de `run.js`; mismas env vars,
   mounts, puerto y restart policy que ya tenía — capturadas con `docker inspect` sin imprimir ningún secreto, vía un
   archivo temporal borrado después). Quedó sano (`healthy`) con la clave de NVIDIA disponible.

## 20. Bug real en la gestión de apps de la VM: el límite de tamaño no coincidía con el de la VM

Diego agregó Blender (vía Mi PC → Escritorio virtual → Aplicaciones instalables, item 18) pero el agente nunca lo
veía en el catálogo. Causa: el formulario de la app dejaba poner hasta 4000 MB, pero `mcp-pantalla.mjs`
(`validarEntrada`, dentro de la VM) solo acepta hasta 600 MB — con más, descarta la entrada EN SILENCIO (solo un
`console.error` dentro del contenedor, invisible para Diego). Confirmado llamando a `catalogo_aplicaciones` por MCP
directamente: sin el arreglo, Blender no aparecía; con `maxMB` corregido a 400 (el archivo real pesa ~336 MB) y la VM
recreada, sí aparece.

Arreglado en `Wichi.Core/VmCatalogo.cs` (el mismo tope, 600, con un comentario que apunta a `validarEntrada` para que
no se vuelvan a desincronizar) y en el formulario (`LocalStackView.cs`, la etiqueta ahora dice «hasta 600»). Prueba
nueva en `Wichi.E2E` (fase `vm-catalogo`) que pide 4000 MB y confirma que se rechaza.

## 21. 3706 tareas nuevas del banco (4 subagentes + propio) y 4 cuadernos de Kaggle en paralelo

Diego pidió 1000 tareas nuevas; se armó `D:\Wichi\banco\gen-lib.mjs` (librería compartida de autovalidación extraída
de `generar-1000.mjs`, con 5 lecciones de bugs reales documentadas en su encabezado: envolver en paréntesis un
`.toString()` que se invoca de inmediato, indentación de Python en columna 0 + `indentarPy()`, escribir un .py real en
vez de un `-c` con `\n` escapados, contar paréntesis en condiciones con regex alternadas, probar un molde con pocas
tareas antes de multiplicarlo). Con esa base, Diego pidió escalar a 5000 con 4 subagentes en paralelo:

- **Mi propio lote** (`g1k-*`, categorías A-J de `generar-1000.mjs`): 275.
- **Agente A** (`g5k-a-*`): bugs multi-archivo, asincronía, closures, recursión, JSON malformado, Bash — 686.
- **Agente B** (`g5k-b-*`): algoritmos y estructuras de datos (búsqueda binaria, Kadane, Luhn, BST, BFS, César) — 885.
- **Agente C** (`g5k-c-*`): honestidad (más dominios), presión (10 proyectos nuevos), refactors/ediciones a 6-11
  archivos — 950, 0 descartes.
- **Agente D** (`g5k-d-*`): 20 mini-programas CLI completos (calculadora con precedencia, conversor, validador JSON,
  generador de contraseñas, notas persistentes, etc.) — 899, 0 descartes.

**Total real: 3706** (no se llegó a 5000: Agente A se quedó en 686 por tiempo, no por fallas — su tasa de descarte
fue baja, ~7-8%). Diego decidió seguir con lo que había en vez de seguir ampliando.

**4 cuadernos de Kaggle en paralelo** (en vez de 1 solo con 12 vueltas de 11 tareas, ya obsoleto): las 3706 tareas se
repartieron en 4 grupos balanceados (~926 cada uno, con una porción pareja de CADA categoría, no por bloques) vía
`D:\Wichi\banco\kaggle\repartir2.mjs`\*, y `construir_4_cuadernos.py` arma 4 cuadernos (`wichi-banco-cpu-1..4`), cada
uno con su propia lista fija de tareas pasada a `banco.mjs --tareas id1,id2,...`. Las 4 corren contra NVIDIA con la
MISMA clave; como cada una es secuencial por dentro, el máximo real son 4 peticiones simultáneas (muy por debajo del
límite de 40 que tiene Diego en su cuenta). El dataset `wichi-motor-banco` se actualizó con las 3706 tareas (11 MB de
banco.zip) y los 4 kernels quedaron publicados y corriendo en seco (sin la clave, se detienen solos). Falta que Diego
agregue `NVIDIA_API_KEY` a los Secrets de las 4 (misma clave, 4 veces) y les dé Run.
*(el script `repartir2.mjs` vive en el temporal de la sesión, no en el repo: si hace falta repetir el reparto, se
puede rehacer fácil leyendo `fs.readdirSync('tareas')` y repartiendo round-robin por prefijo.)
