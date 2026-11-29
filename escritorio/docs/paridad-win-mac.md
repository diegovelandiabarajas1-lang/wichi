# Paridad Windows <-> macOS de Wichi para PC (auditoría de código, 22-nov-2026)

Solo lectura: nada se ejecutó. Rutas abreviadas: Core = `src\Wichi.Core`, App = `src\Wichi.App`, Dist = `D:\Wichi\Distribución\_build`.
Clases: (A) solo C# compartido, (B) scripts/empaquetado de la plataforma, (C) imposible o no recomendable.
Tamaño P/M/G = pequeño/mediano/grande. "Mac sin probar": nada de la columna Mac se ha ejecutado jamás en un Mac (LEEME-macOS.txt, "NOTAS HONESTAS"; README "Linux y macOS (sin probar)").

## 1. Tabla de paridad

| Función | Windows | macOS modo paquete (.app) | macOS modo normal (`dotnet run`/publish suelto) | Bloqueo (archivo:línea) | Clase / tamaño / riesgo |
|---|---|---|---|---|---|
| Servidores guardados, conectar, QR, enlace `opencodemovil://` pegado | Sí | Sí (código compartido) | Sí | Ninguno (Storage.cs:182-199) | Paridad |
| Chat, Markdown, adjuntos, permisos, modelos, "/" | Sí | Sí | Sí | Ninguno (compartido) | Paridad |
| Mi PC / Mi Mac (pantalla) | "Mi PC" | "Mi Mac" con 2 tarjetas (MLX, Wichinion) + ModelCard | "Mi PC" con Docker/puente/pasarela | LocalStackView.cs:48,52 y Sidebar.cs:75 según `LocalStack.PackageDir` | Paridad por diseño |
| Docker + contenedor `opencode` | Sí (probado en real 18-nov) | NO: oculto por modo | Código existe (LocalStack.cs:106-111,482 `open -a Docker`) pero nunca probado; imagen `smanx/opencode` arm64 sin verificar | LocalStackView.cs:106,120,141,176,189 (`PackageDir != null`); LocalStack.cs:413 | C para el .app (Docker pesa y duplica a MLX). Modo normal: ya hecho, falta probar (P, riesgo bajo) |
| "Sin Docker"/OwnStack (Wichinion + Node del sistema) | Sí (probado) | NO usa OwnStack: usa scripts `iniciar-stack.sh` + Node 24 incluido | Código existe, pero busca rutas `D:\Wichi\motor`, `C:\...` y `~/Wichi/motor` (OwnStack.cs:52,62); `pgrep/lsof` en vez de PowerShell (OwnStack.cs:166,249) | Dos implementaciones paralelas de lo mismo (C# en Windows, sh en Mac) | A/M: unificar (ver recomendación 6). Riesgo medio |
| Colibri (modelo CPU, `coli serve`, 19,4 GB) | Sí (hay carpeta Colibri; modelo fijo qwen3-coder-30b) | NO (en su lugar MLX; la tarjeta aún dice "Colibri descarga el modelo", LocalStackView.cs:53) | Posible vía OwnStack, solo CPU (`--gpu none`, OwnStack.cs:268) | n/a | Texto: A/P. Colibri en Mac: C (MLX es mejor) |
| MLX (GPU de Apple) | IMPOSIBLE | Sí (mlx_lm.server, `iniciar-stack.sh:17-24`) | Solo dentro del paquete | Metal/Apple Silicon only | C: no existe en Windows. Equivalente Windows: llama.cpp/Ollama/LM Studio o Colibri CPU (ver 5) |
| Catálogo + RAM + descargar/elegir/"ya tengo uno"/cancelar/progreso del modelo | NO. Solo botón único "descargar qwen3-coder-30b" (OwnStackView; OwnStack.cs:25-26,276) | Sí: `modelo-stack.sh` (estado/catalogo/descargar/usar/progreso/cancelar) + `ModelCard.cs` | NO (ModelCard solo se monta en modo paquete, LocalStackView.cs:55) | `LocalStack.ModelScriptAsync` exige `PackageDir` y `/bin/sh` (LocalStack.cs:344-348) | A+B/G: sección 3, rec. 3. Windows no tiene `modelo-stack.sh` equivalente |
| Puente de Chrome | Sí (tarjeta, encender/apagar, guía) | Se arranca solo (`iniciar-stack.sh:51-60`) pero SIN tarjeta ni estado; extensión manual | Sí, con Node del sistema | CheckPackageAsync solo devuelve colibri+wichinion (LocalStack.cs:306-319) | A/P: añadir tarjeta "puente" al modo paquete |
| Pasarela NIM / claves NVIDIA | Sí | NO por diseño ("todo local", LEEME) | Sí (código) | n/a | C en el .app. Cowork/NIM en la nube sigue funcionando desde la app |
| Vault (editor, backlinks, renombrado, papelera) | Sí | Sí (compartido, sin probar) | Sí | Ninguno | Paridad |
| Importador Obsidian (.zip/carpeta/.7z) | Sí (7-Zip en `C:\Program Files`) | .zip y carpeta sí; .7z requiere `7zz` de Homebrew (VaultImporter.cs:109-112) | igual | Descubrir bóvedas: `obsidian.json` en `SpecialFolder.ApplicationData\obsidian` (Vault.cs:455). En macOS .NET devuelve `~/.config`, no `~/Library/Application Support` (a confirmar en un Mac) -> no encontraría las bóvedas de Obsidian | A/P: ruta específica por SO. Riesgo bajo |
| Agente sobre la bóveda (Vault Agent) | Sin Docker: sí (carpeta de trabajo de Wichinion = bóveda). Docker: muestra `-v` | ROTO por diseño: el diálogo cae en la rama Docker porque `StartMode` por defecto es "docker" (VaultView.cs:360) y `WorkDirOverride` solo lo lee OwnStack (OwnStack.cs:81); en el .app el workdir lo fija `iniciar-stack.sh` (`MOTOR_WORKDIR=$WORK`) | igual que Windows | VaultView.cs:360-371; OwnStack.cs:81; iniciar-stack.sh:43 | A+B/M: leer bóveda activa y pasarla como `WICHI_WORKDIR` al reiniciar; o apuntar `Wichi-trabajo/boveda`. Riesgo medio |
| Updater | Sí: baja `Wichi-win-x64.zip`, reemplaza `app\` con `actualizar.cmd`/robocopy y relanza (Updater.cs:16,22-26,82-96) | Solo AVISA y luego falla: `AssetName` fijo a win-x64 y `InstallRoot()` exige `Wichi.cmd` (Updater.cs:26,60) -> "no es la empaquetada, actualízala a mano". Peor: ofrece "Hay versión nueva" comparando contra releases de Windows | igual | Updater.cs entero es Windows (cmd.exe, tasklist, robocopy) | A+B/G: rec. 4. Riesgo alto (reemplazar un .app con ad hoc signing; quarantine; permisos) |
| Avisos de escritorio | Toast vía PowerShell (AUMID de PowerShell) | `osascript display notification` (sale como "Editor de Scripts"; la barra `\` no se escapa) | igual | Platform.cs:57-76 | A/P: escapar `\`; icono propio sería B (UNUserNotificationCenter exige firma real) |
| Dictado | Win+H simulado con `keybd_event` (Composer.cs:123-128) | Solo mensaje "Pulsa Fn dos veces" | igual | Composer.cs:129 | C: macOS no permite simular Fn/dictado sin permisos de Accesibilidad; el aviso es lo razonable |
| Protocolo `opencodemovil://` | NO (README: "no hecho") | NO | NO | Ningún registro en el código | Igual en ambos: A+B/M cada una. Ver rec. 5 |
| Almacén de secretos | DPAPI por archivos `secretos\*.bin` (Storage.cs:56-88) | Llavero vía `security` (Storage.cs:109-119): la clave va en argv (`-w value`, visible en `ps` un instante) | igual | n/a | A/P (riesgo bajo): pasar por `-X`/herramienta nativa. Sin probar |
| Rutas de datos | `%APPDATA%\Wichi` | Dos raíces probablemente distintas: la app usa `AppPaths.Root = ApplicationData\Wichi` (Storage.cs:12) = `~/.config/Wichi` (a confirmar), pero scripts y LEEME usan `~/Library/Application Support/Wichi` (lib.sh:4) | igual que paquete | Storage.cs:12 vs lib.sh:4; README:54 afirma lo segundo | A/P (poner `AppPaths.Root` explícito en macOS, migrar si existe `~/.config/Wichi`) |
| Autoarranque al iniciar sesión | NO | NO (el .app arranca el stack al abrir y lo apaga al cerrar: Wichi:43) | NO | No existe en ningún lado | Opcional. Win: clave `HKCU\...\Run` (A/P). Mac: LaunchAgent (A/P). Valor bajo |
| Guía VPS (VpsGuide) | Sí | Comandos con `\src`, `D:\Wichi\motor` (VpsGuide.cs:22-23) y `scp` de Windows | igual | VpsGuide.cs:22-23 | A/P: separador/ruta por SO |
| Usage (consumo) | Sí | Sí (compartido; JSON en AppPaths) | Sí | Ninguno | Paridad |
| Empaquetado | `empaquetar.ps1` -> zip con `Wichi.cmd`+.NET portátil (sin firmar por Smart App Control) | `armar_macos.py` -> `.tar.gz` con Node, Python, ruedas MLX, Wichinion, puente; sin firma ni notarización; ad hoc al primer arranque | `dotnet publish -r osx-arm64` manual | Versión incoherente: csproj 0.5.22 vs armar_macos.py default 0.5.18 vs LEEME 0.5.19 | B/P: pasar la versión del csproj al script |

## 2. Lo inalcanzable en la práctica porque nunca se probó en un Mac

Todo lo de la columna "macOS": el .app se armó desde Windows (LEEME-macOS.txt, notas honestas). Puntos con mayor probabilidad de fallo en el primer arranque real:
1. `Contents/MacOS/Wichi` es un script `sh` que lanza `app/Wichi` (apphost de .NET): si el apphost falla por firma ad hoc o Gatekeeper, no hay interfaz. La preparación (`xattr`, `codesign --sign -`) solo corre dentro de ese script.
2. Ruta de datos duplicada (ver tabla): si `AppPaths.Root` cae en `~/.config`, `servidores.json`, `ajustes.json`, `consumo.json` y respaldos quedan lejos de logs y contraseña de Wichinion; el LEEME miente.
3. `instalar_python` extrae `cpython-...aarch64...tar.gz`, firma `.so`/`.dylib` y hace `pip install --no-index` con ruedas: cadena larga con muchos puntos de fallo (mlx-instalar.log).
4. Primera vez: `dialogo` con `osascript` y `primera-vez.sh` abre Terminal con un `.command` generado: pide permisos de Automatización.
5. `mlx_lm.server` expone `/health`? `esta_vivo` lo usa (lib.sh) pero CheckPackageAsync también acepta `/v1/models` (LocalStack.cs:308-311): si `/health` no existe, el script reiniciaría MLX en bucle de ver "no vivo" (iniciar-stack.sh:12). Sin verificar.
6. Llavero (`security`) pedirá acceso a "Wichi" la primera vez; Avalonia en osx-arm64 con fuentes: `Ui.Mono` ya tiene Menlo, pero emojis en rótulos y `Cascadia`.
7. Atajos: la app solo usa Enter/Shift+Enter; no hay Cmd+C/V propios (Avalonia los maneja), bien.

## 3. Descarga y gestión de modelos: Windows vs macOS

- macOS: `modelo-stack.sh` (127 líneas) + `ModelCard.cs`: estado, catálogo según RAM, descarga en segundo plano con reanudación (`huggingface_hub.snapshot_download`), "usar carpeta", cancelar, progreso.
- Windows: solo `OwnStack.StartDownloadAsync` (`coli setup --model qwen3-coder-30b`, OwnStack.cs:276-290) con barra por tamaño de carpeta; un único modelo, sin catálogo, sin recomendación por RAM/VRAM, sin "ya tengo uno".
- Hueco (A+B, G): crear un `IModelProvider` en Core con dos implementaciones (script sh en Mac; Colibri/llama.cpp en Windows) y reutilizar `ModelCard` en ambos. Es lo mayor en esfuerzo de la lista.
- MLX en Windows: C. Un equivalente real sería `llama.cpp`/`llama-server` con GGUF (CUDA/Vulkan/CPU) y catálogo parecido; es trabajo nuevo, no portado.

## 4. Diferencias más importantes (resumen)

1. Updater de macOS inutilizable (avisa y falla).
2. Gestión de modelos solo en Mac; Windows tiene un botón fijo de 19,4 GB.
3. Ruta de datos de la app en Mac inconsistente con scripts/LEEME.
4. Agente-sobre-bóveda roto en modo paquete; Obsidian no se encuentra en Mac.
5. Protocolo `opencodemovil://`, autoarranque y tarjeta del puente: faltan en ambos o en Mac.

## 5. Recomendaciones ordenadas por valor/esfuerzo

| # | Acción | Clase | Tamaño | Riesgo | Valor |
|---|---|---|---|---|---|
| 1 | Fijar `AppPaths.Root` en macOS a `~/Library/Application Support/Wichi`, migrando `~/.config/Wichi` si existe; corregir README:54 | A | P | Bajo | Alto (evita estado partido) |
| 2 | `Vault.Candidates`: ruta de `obsidian.json` por SO (`~/Library/Application Support/obsidian/obsidian.json`); `VpsGuide` sin `\` ni `D:\` en macOS; escapar `\` en `osascript` (Platform.cs:74); corregir texto "Colibri" en LocalStackView.cs:53 | A | P | Bajo | Medio |
| 3 | Vault Agent en modo paquete: diálogo propio (sin `-v` Docker) y pasar la bóveda como `WICHI_WORKDIR`/reinicio al detener-iniciar | A + B (lib.sh/`iniciar-stack.sh`) | M | Medio | Medio |
| 4 | Tarjeta "puente de Chrome" en modo paquete (estado en `CheckPackageAsync`; botón abrir carpeta de extensión) | A | P | Bajo | Medio |
| 5 | Version coherente: csproj -> `armar_macos.py` -> LEEME; script que lea `<Version>` | B | P | Bajo | Medio (el Updater compara versiones) |
| 6 | Updater macOS: `AssetName` por SO (`Wichi-macOS.tar.gz`), `InstallRoot` = `.app`, aplicar con script sh que espera al PID, hace `tar -x`, `xattr -dr com.apple.quarantine`, `codesign` ad hoc y `open`. Probar primero solo "avisar + abrir la página de la Release" (A/P) | A + B | G (completo) / P (solo aviso) | Alto (reemplazo de .app; permisos; firma) | Alto |
| 7 | Gestión de modelos en Windows (catálogo por RAM/VRAM, "ya tengo uno", varios modelos, cancelar) con la misma `ModelCard` | A + B | G | Medio | Alto |
| 8 | Protocolo `opencodemovil://`: Windows `HKCU\Software\Classes\opencodemovil` + instancia única; macOS `CFBundleURLTypes` en `Info.plist` (armar_macos.py) + manejar `ProtocolActivated` de Avalonia (11.2 puede requerir actualizar versión; Smart App Control frena subir Avalonia) | A + B | M cada una | Medio | Bajo-medio (el enlace ya se pega) |
| 9 | Unificar OwnStack (C#) con los scripts del paquete: un solo `StackProvider` (rutas, puertos, procesos con `/bin/sh` o PowerShell) para que el modo "Sin Docker" funcione igual en ambos | A | G | Medio | Medio |
| 10 | Autoarranque (Run / LaunchAgent), opcional | A + B | P | Bajo | Bajo |
| 11 | Llavero: evitar secreto en argv | A | P | Bajo | Bajo |
| 12 | Firmar y notarizar el .app (cuenta de desarrollador de Apple, 99 USD/año) | B | M | Bajo | Alto si se reparte; hoy exige `xattr` manual |

No recomendado (C): Docker dentro del .app; pasarela NIM en el .app (contradice "todo local"); dictado simulado en macOS; MLX en Windows.

## 6. Veredicto

La app compartida cubre el 80 % por igual. Las diferencias reales son (a) Updater y ruta de datos en Mac, (b) modelos: Mac mucho mejor, Windows mínimo, (c) el modo paquete duplica en shell lo que Windows hace en C#. Antes de invertir en nada de esto, probar el .app en un Mac real: sin eso, todo lo anterior de macOS es hipótesis.

## 7. Hecho el 22-nov-2026 (después de la auditoría)

Compilado con `dotnet build Wichi.slnx` (sin errores). Lo de macOS sigue sin probarse en un Mac real: solo se comprobó que compila y que Windows no cambió.

| Rec. | Qué se hizo | Dónde |
|---|---|---|
| 1 | Ruta de datos de macOS = `~/Library/Application Support/Wichi`; si existía `~/.config/Wichi`, se copia (sin pisar) a la nueva | `Storage.cs` (`AppPaths.DefaultRoot`) |
| 2 | Bóvedas de Obsidian en macOS (`Library/Application Support/obsidian`); comando `scp` de la guía VPS sin `\` ni `D:\` fuera de Windows; `osascript` escapa `\`; la tarjeta de Mi Mac ya no nombra a Colibri | `Vault.cs`, `VpsGuide.cs`, `Platform.cs`, `LocalStackView.cs` |
| 5 | `armar_macos.py` toma la versión de `Wichi.App.csproj` si no se le pasa una | `_build/armar_macos.py`; LEEME-macOS.txt |
| 6 (primer paso) | Actualizador: mira las últimas 30 releases y elige la más nueva que traiga el archivo de SU sistema (`Wichi-win-x64.zip` o `Wichi-macOS.tar.gz`); en macOS el botón pasa a «Abrir la descarga» (abre la página de la release) en vez de fallar | `Updater.cs`, `Screens.cs` |

**Arreglo importante del actualizador:** desde la 0.5.23 las releases de GitHub eran solo del APK. El actualizador antiguo miraba solo la última y daba «La versión … no trae el archivo Wichi-win-x64.zip». Probado contra GitHub real: con la app en 0.5.20 encuentra la 0.5.22; con la 0.5.22 dice «ya tienes la última». **Para que el arreglo llegue a una copia ya instalada hay que reempaquetar (`empaquetar.ps1`) y reemplazarla.**

Pendiente (sin tocar): 3 (Vault Agent en modo paquete), 4 (tarjeta del puente en modo paquete), 7 (gestión de modelos en Windows), 8 (protocolo `opencodemovil://`), 9 (unificar OwnStack), 10-12.

**Actualización automática en macOS (22-nov-2026, 0.5.23):** `Updater.cs` ya instala sola la «.app» en Mac: baja `Wichi-macOS.tar.gz`, la extrae con `/usr/bin/tar`, comprueba que trae la app completa y lanza `actualizar.sh` (en segundo plano, con `nohup`), que espera a que se cierren la app y su lanzador, copia la nueva con `ditto` junto a la vieja, aparta la vieja, pone la nueva, quita la cuarentena y la abre; si algo falla restaura la anterior. Si la app está en una carpeta sin permiso de escritura o abierta desde una ubicación temporal (App Translocation) cae al botón «Abrir la descarga» y explica por qué. El registro queda en `~/Library/Application Support/Wichi/logs/actualizar.log`. El script se probó con `ditto/open/xattr` simulados en Linux (espera, cambio, espacios en la ruta, limpieza); **no en un Mac real**. Una app que ya estaba instalada sin esta función necesita una instalación manual una vez.
