# Wichi usa tu computadora — en una máquina virtual ligera

Un escritorio Linux aislado (Docker: Xvfb + Openbox + Firefox + terminal) que Wichi ve por capturas y maneja con ratón y teclado. **No es tu computadora**: no tiene tus carpetas, corre sin privilegios y se borra al apagarlo.

## Piezas
- `Dockerfile`, `entrada.sh`: la imagen (≈1,3 GB) y su arranque.
- `servidor/mcp-pantalla.mjs`: servidor MCP (HTTP «streamable», sin dependencias). Herramientas: `captura`, `clic`, `mover`, `arrastrar`, `escribir`, `tecla`, `mantener_tecla` (teclas pulsadas 0,1–10 s, siempre las suelta), `scroll`, `esperar`, `abrir_aplicacion`. Cada acción devuelve una captura nueva con un círculo rojo donde fue el último clic. Pide `Authorization: Bearer <token>`; sin token no arranca.
- `pantalla.ps1`: iniciar, detener, reiniciar, estado, token, entorno.

## Usarlo con Wichinion
1. `powershell -File pantalla.ps1 iniciar` y `... entorno` (da las dos variables).
2. Arranca Wichinion con `MOTOR_PANTALLA_URL` y `MOTOR_PANTALLA_TOKEN`. Si Wichinion corre en Docker, la dirección es `http://host.docker.internal:8931/mcp`.
3. El modelo debe ver imágenes (Wichinion detecta por nombre los «vl», «vision», etc.; `MOTOR_VISION=1` lo fuerza, `0` lo apaga). Recibe solo las 2 últimas capturas.
4. Pide algo: «Abre Firefox y busca el clima de Bogotá».

## Probar tu juego de Godot (Carros)
- La carpeta `juego/` (no se sube a git) es una copia del cliente Linux de Carros (`Carro.x86_64`, `Carro.pck` y `data_Vortice_linuxbsd_x86_64`, exportado con el preset «Linux»). Para actualizarlo, exporta de nuevo, copia esos archivos a `juego/` y reconstruye la imagen (`docker build -t wichi-pantalla .`).
- `abrir_aplicacion juego` lo abre con el renderizador de compatibilidad (OpenGL por CPU, sin tarjeta gráfica); `leer_registro juego` devuelve los FPS y errores; `mantener_tecla` conduce (por ejemplo `w d` 2 s) y `cerrar_aplicacion juego` lo cierra.
- Medido el 22-nov-2026 en este PC (4 CPU, contenedor con 4 CPU y 3 GB): Lobby ≈ 4–9 FPS, Arena ≈ 2–6 FPS. Sirve para comprobar que cargan las escenas, el HUD y que el carro se mueve; **no para jugar en tiempo real**: la física avanza a pocos cuadros por segundo y cada acción del modelo tarda segundos.

## Instalar aplicaciones (catálogo cerrado)
Herramientas `catalogo_aplicaciones` e `instalar_aplicacion`. **El modelo no elige de dónde se descarga nada:** solo puede pedir el `id` de una entrada de `catalogo.json` (dentro de la imagen) o de tu propio archivo (`pantalla.ps1 iniciar -Catalogo mis-apps.json`, montado de solo lectura). Cada entrada lleva `url` https, `sha256`, `tipo` (zip, tar.xz, tar.gz), `ejecutable` y `maxMB`; sin huella o con una URL que no sea https se descarta al arrancar. Si el SHA-256 no coincide, no se instala. Se instala como el usuario sin privilegios en `/home/wichi/apps` (se borra con la VM) y se abre con `abrir_aplicacion`. Incluidas: Thunderbird 161 y el editor Godot 4.7.2 (probadas: instalar, abrir, cerrar y rechazo por huella mala).

## Zoom y lotes
- `zoom` amplía una región (x1,y1,x2,y2) para leer texto pequeño; las coordenadas para actuar siguen siendo las de la pantalla completa.
- `lote` ejecuta hasta 10 acciones seguidas (clic, escribir, tecla, esperar…) y devuelve UNA captura al final; si una falla, se detiene.

## Conectar mi App (la app Wichi dentro de la VM)
`abrir_aplicacion wichi` abre la app Wichi de escritorio (build Linux) dentro de la VM. Sus datos se guardan **físicamente en tu equipo**, en la carpeta `-DatosApp` (por defecto `%APPDATA%\Wichi\vm-datos`), y puedes copiarlos con `pantalla.ps1 exportar-datos -Destino <carpeta>`.
Para que arranque conectada a un servidor: `pantalla.ps1 iniciar -AppUrl http://host.docker.internal:4097 -AppClave <contraseña>`.

### Seguridad de esto (medido, no supuesto)
- **Dos usuarios sin privilegios dentro de la VM:** el escritorio (Firefox, terminal, juego) corre como `wichi` (1000); la app Wichi como `wichiapp` (1001). Los datos y la conexión de la app viven en `/priv` (0700 de `wichiapp`): `wichi` no puede entrar ni leer su `/proc/<pid>/environ` ni el del proceso 1 (probado: «Permission denied»).
- **La contraseña no se escribe en disco:** la app usa un almacén en memoria en Linux; en la carpeta del equipo solo quedan ajustes y la dirección del servidor (probado: 0 coincidencias de la contraseña).
- **Sin terminal si hay credenciales dentro:** con `-AppClave` la herramienta `terminal` queda desactivada.
- **El contenedor:** sin capacidades salvo SETUID, SETGID, SETPCAP y DAC_OVERRIDE; solo escucha en 127.0.0.1.
- **Dos carpetas del equipo montadas, no una:** `/priv/datos` (los datos de la app Wichi interna, aislados, uid 1001, ilegibles para el escritorio) y **`/workspace`, en lectura y escritura para el usuario `wichi` del escritorio** — la misma carpeta de trabajo que ve el motor. Es a propósito (compartir archivos entre el escritorio y el agente), pero significa que un exploit de Firefox dentro de la VM SÍ podría leer o escribir tus archivos de proyecto reales. No es un sandbox aislado de tus archivos; sí lo es de tu sistema operativo y del resto de tu disco.
- **Lo que NO impide:** el modelo VE la pantalla, y la app puede hacer lo que su cuenta permita. Usa una conexión **dedicada y con permisos mínimos** (otro servidor o contraseña distinta, y una clave de NVIDIA aparte con tope), no tus credenciales principales. Aún no hay lista de sitios permitidos: la VM puede llegar a internet.

## Seguridad
- Solo escucha en `127.0.0.1`; en un VPS no abras el puerto a internet: Wichinion está en la misma máquina o en la misma red de Docker.
- Lo que sale en pantalla son datos, no órdenes (la guía del prompt lo dice y Wichinion marca la sesión como «manchada»: shell y edición piden permiso exacto).
- La red de la máquina virtual es la del contenedor: para dejarla sin internet, arráncala con `--network none` (entonces Firefox no cargará páginas).
- No escribe contraseñas ni datos reales; para pagos o cuentas se pide confirmación.

## Límites
Es lenta (una acción = un paso del modelo) y cada captura gasta ≈1 000–1 800 tokens. Máx. 120 pasos por tarea (`MOTOR_MAX_STEPS_PANTALLA`). No es para Render gratuito (512 MB).
