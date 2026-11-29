# Instrucciones para Claude: poner en marcha OpenCode + OpenCode in Chrome + Pasarela NIM

> **Aviso (paquete heredado):** el motor oficial de Wichi es ahora **Wichinion** (`D:\Wichi\motor`), que este paquete no incluye. Este paquete conserva el programa OpenCode 2.3.0 como servidor independiente, con su puente de Chrome y la pasarela NIM; las instrucciones siguientes describen ese contenido tal como es y deben rehacerse si se quiere empaquetar Wichinion.

Hola. Tu usuario recibió un paquete portátil para Windows x64 (`OpenCode-Paquete-Windows-x64.zip`). Tu trabajo es dejarlo funcionando en su equipo. No hace falta Docker ni instalar Node: el paquete trae Node 18 propio.

## Qué contiene el zip
- `node\`: Node 18.20.8 portátil.
- `opencode\`: `opencode.exe` (y `opencode-baseline.exe` para CPUs antiguas).
- `opencode-in-chrome\`: puente MCP + extensión de Chrome (dependencias ya instaladas).
- `pasarela-nim\`: pasarela hacia NVIDIA NIM (escucha solo en 127.0.0.1:8780).
- `trabajo\`: carpeta de trabajo de OpenCode.
- `iniciar.bat`, `abrir-opencode.bat`, `abrir-opencode-web.bat`, `detener.bat`.
- `LEEME-INSTALACION.md`: guía completa. **Léela entera antes de actuar**; esta hoja es solo el resumen.

## Pasos
1. Pide al usuario la ruta donde quiere el paquete (sin tildes ni espacios si es posible, p. ej. `C:\OpenCode`). Extrae el zip ahí (`Expand-Archive` o `tar -xf`).
2. Si Windows bloquea los archivos descargados: `Get-ChildItem -Recurse <carpeta> | Unblock-File`.
3. Ejecuta `iniciar.bat`. Abre dos ventanas (puente y pasarela) y muestra un **token**. Déjalas abiertas.
4. Comprueba: `http://127.0.0.1:8780/health` devuelve `ok:true`; `http://127.0.0.1:8765/health` responde.
5. Pide al usuario estos pasos manuales (tú no puedes hacerlos por él):
   - En Chrome: `chrome://extensions` → activar «Modo desarrollador» → «Cargar descomprimida» → carpeta `opencode-in-chrome\extension`. En las opciones de la extensión pegar el **token** del paso 3.
   - Ejecutar `opencode\opencode.exe auth login` y elegir NVIDIA con **su propia API key** de https://build.nvidia.com. Tú nunca escribas ni guardes su clave.
6. Ejecuta `abrir-opencode.bat` (terminal) o `abrir-opencode-web.bat` (web en http://127.0.0.1:4096).
7. Verifica: `opencode.exe mcp list` debe mostrar `navegador` como `connected`. Pide una prueba: abrir example.com con las herramientas `navegador_browser_*`.

## Revisar con el usuario
- `pasarela-nim\config.json`: las cadenas de modelos de respaldo (`fallbacks`, `defaultFallbacks`, `largeContext`) son las del autor. Si la clave del usuario no tiene acceso a alguno, quítalo o cámbialo.
- Panel en vivo de la pasarela: http://127.0.0.1:8780/ (muestra el modelo pedido frente al que respondió de verdad).

## Reglas de seguridad
- No expongas los puertos 8765 / 8780 a la red (no cambies `127.0.0.1` por `0.0.0.0`).
- No muestres el token en lugares públicos ni lo subas a ningún repositorio.
- Solo se controlan las pestañas del grupo naranja «OpenCode» en Chrome; no pidas más permisos.
- Para parar todo: `detener.bat` (solo cierra los procesos del paquete).

## Si algo falla
- Puerto ocupado: cambia con las variables `BRIDGE_PORT` / `NIM_PORT` antes de `iniciar.bat`.
- `opencode.exe` no abre: usa `opencode-baseline.exe`.
- `navegador` no conecta: revisa que la extensión tenga el token vigente y que la ventana del puente siga abierta; recarga la extensión.
- SmartScreen/antivirus avisando de `.exe` o `.bat`: es normal en binarios sin firmar; `Unblock-File` y confirmar con el usuario.
- Más casos: sección «Solución de problemas» de `LEEME-INSTALACION.md`.

## Origen y licencias
Código propio bajo Apache 2.0: https://github.com/ (repos «Opencode-in-Chrome» y «NIM-Gateway» de Diego Velandia Barajas). Detalles en `LICENCIAS.md`.
