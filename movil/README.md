# AI Mobile

App Android (Kotlin + Jetpack Compose) que se conecta al servidor Wichinion de tu PC por la red local y permite
chatear con el agente, ver sus herramientas, aprobar permisos, cambiar de modelo y lanzar comandos `/`.
La clave de NVIDIA NIM no sale del PC: la app solo habla con Wichinion (que usa la pasarela NIM).

- Probada la API contra tu servidor real (autenticación, sesión, mensaje, eventos en directo).
- Probada en un **emulador Android 16 (API 36, 1080x2400)**: conexión, lista de sesiones, chat en directo, herramientas, permisos. **No probada en un teléfono real.**
- Pensada para Android 16 (Motorola g75).

## Novedades 0.5.18
- **Ajustes → Actualizaciones → «Buscar actualización»**: consulta la última *Release* de GitHub (`diegovelandiabarajas1-lang/wichi`, tag `vX.Y.Z` con el asset `AI-Mobile.apk`), compara con la versión instalada y, si hay una nueva, la descarga y abre el instalador de Android (pide una vez el permiso «instalar apps desconocidas» para Wichi). Mientras el repositorio no exista o no tenga Releases, dice «Todavía no hay versiones publicadas». La actualización solo se instala si está firmada con la misma llave que la app instalada.

## Novedades 0.5.17
- El 📊 de «Consumo de tokens» en el panel lateral se cambió por el icono nuevo de Diego.

## Novedades 0.5.16
- **Apartado «Consumo de tokens»** (panel lateral → 📊): tarjetas de esta semana (lunes a domingo), este mes y este año con entrada, salida, razonamiento y caché; barras de las últimas 12 semanas, 12 meses y los años; y desglose por modelo y por servidor. El historial se guarda en el teléfono (`consumo.json`) porque Cowork pierde sus datos al reiniciar. Se anota solo al conectar y al terminar cada respuesta; «Actualizar» vuelve a leer todo.

## Novedades 0.5.15
- El ✦ que acompañaba las respuestas y las pantallas de inicio se reemplazó por el **logo «W» de Wichi** (la flecha verdeazulada).

## Novedades 0.5.14
- **Arreglo:** «📎 archivos del agente» daba 404 al descargar un archivo (la ruta iba con `workspace/` de más). Ahora la descarga sale de `entregas` con la carpeta de la sesión.

## Novedades 0.5.13
- Botones de la barra de escritura más pequeños (clip, micrófono y enviar) y el **clip sin círculo de fondo**, más centrado.

## Novedades 0.5.12
- **Clip** de contorno en lugar del «＋» para adjuntar, y el **logo de Wichi como botón de enviar** (su flecha es la flecha de enviar).

## Novedades 0.5.11
- **Micrófono nuevo** (dibujo de contorno) en el botón de dictado, y **logo redondo**: icono redondo del launcher (`roundIcon`) y el logo circular en la cabecera del panel lateral.

## Novedades 0.5.10
- **Logo nuevo** (círculo verde con la W y la flecha) en el icono de la app.

## Novedades 0.5.9
- **Archivos por el chat, en los dos sentidos.** Lo que adjuntas (PDF, Word, ZIP… hasta 40 MB) se sube al servidor, a `subidas`, y el agente lo abre con sus herramientas. Lo que el agente crea y deja en `entregas` aparece sobre el cuadro de texto como «📎 archivos del agente»: las imágenes se ven en la app y lo demás se guarda en Descargas/Wichi.
- **Imágenes:** `/crear-imagen` (skill del servidor) genera imágenes con NVIDIA y las deja en `entregas`. Requiere el servidor nuevo (repos `opencode-render`, nombre histórico, y `ai-mobile-render`) y la clave de NVIDIA guardada desde la app, que ahora también la deja para los scripts en `/root/.wichi/nvidia.key` del servidor.
- **Conectores** (Ajustes → Conectores): agrega servidores MCP remotos (apps con API) con su dirección y llave; el agente los usa como herramientas. Se guarda una copia en el teléfono y se restauran si Render reinicia.

## Novedades 0.5.8

- **Aparecen los modelos de NVIDIA**: el servidor deja a NVIDIA como «auto» aunque tenga la clave guardada, y la app lo descartaba; ahora lo cuenta como activo cuando la clave está puesta.

## Novedades 0.5.7

- La app ahora se llama **Wichi** y tiene su logo (icono adaptable verde).

## Novedades 0.5.6

- **Cowork ya no falla con «La ejecución terminó con error»**: antes de enviar, la app consulta al servidor el modelo real de la conversación y, si es el gratuito del servidor anterior (sin cupo), la pasa al de NVIDIA.

## Novedades 0.5.5

- **Interruptor del servidor Cowork** (panel lateral y pantalla de conexión): muestra *Encendido (ON)*, *Apagado (OFF)* o *Encendiendo…*. Si por error se cerró el aviso sin encender, basta activar el interruptor para despertar el servidor.

## Instalar en el teléfono
1. Copia `OpenCodeMovil-0.4.0-debug.apk` al teléfono (cable USB, Drive, WhatsApp…).
2. Ábrelo y permite «instalar apps de esta fuente». Play Protect puede avisar de que es una app sin verificar: es normal (APK de depuración propia).
3. Alternativa por Wi-Fi con `adb` (depuración inalámbrica activada en el teléfono):
   `D:\Android\sdk\platform-tools\adb.exe pair IP:PUERTO` y luego `adb install -r OpenCodeMovil-0.4.0-debug.apk`.

## Conectar
- Dirección: `http://192.168.1.5:4096` (IP del PC en la red; cámbiala si el router la reasigna). PC y teléfono en el mismo Wi-Fi.
- Contraseña: el contenido de `D:\ProyectNona\OpenCode\docker\opencode-password.txt` (se genera una vez; `crear-contenedor.ps1`
  la pasa al contenedor como `OPENCODE_SERVER_PASSWORD`). Usuario fijo: `opencode` (nombre conservado por compatibilidad).
- En el PC deben estar encendidos Docker, el servidor local (contenedor), la pasarela NIM (8780) y, si quieres el navegador, el puente (8765).
  Todo lo arranca `iniciar-opencode.bat` (nombre histórico).
- Si Windows bloquea la conexión desde el teléfono, hace falta permitir el puerto 4096 de entrada en el firewall (red privada).

## Novedades 0.5.4
- Dictado por voz: el botón 🎤 (cuando el cuadro está vacío) usa el reconocimiento de voz del teléfono y agrega lo dicho al texto.
- Al escribir «/» se despliega el menú de skills y comandos, que se filtra mientras escribes; ya funciona desde el inicio, sin abrir antes una conversación.

## Novedades 0.5.3
- Chat rediseñado al estilo de Gemini: tus mensajes en burbuja a la derecha, las respuestas sin burbuja a todo el ancho con ✦, más aire entre mensajes, texto más grande, bloques de código y razonamiento más discretos, errores en tarjeta.

## Novedades 0.5.2
- Corrige «Fallo en ejecución» en Cowork: si la conversación se creó mientras el servidor despertaba y quedó con el modelo gratuito del servidor anterior, la app la pasa al modelo de NVIDIA antes de enviar.

## Novedades 0.5.1
- Copia de las conversaciones y de la clave de NVIDIA en el teléfono: si Render reinicia el servidor, la app las devuelve sola. La clave queda en el almacenamiento privado de la app. Los archivos creados dentro del servidor siguen perdiéndose.

## Novedades 0.5.0
- **Nuevo nombre: AI Mobile** (provisional). El identificador interno no cambia, así que se instala encima de las versiones anteriores.
- **Primera vez, en dos pasos y sin tecnicismos:** Paso 1, crear su propio servidor gratuito en Render (la app genera y copia la contraseña, abre el botón «Deploy to Render» de la plantilla i-mobile-render y detecta la dirección copiada); Paso 2, su clave de NVIDIA. Cada persona tiene su propio Render, con sus propias 750 horas gratis.
- **Panel lateral deslizable** (inspirado en los chatbots modernos): ☰ o deslizar el dedo desde un poco dentro del borde izquierdo (desde el borde mismo Android lo toma como «atrás»). Trae «Nueva conversación», «Historial completo», los espacios (Cowork / Local) para cambiar de servidor, las conversaciones recientes agrupadas por día con búsqueda, y abajo el servidor activo con los ajustes.
- **Compartir una conexión con un QR:** Ajustes → «Servidores guardados» → **QR** muestra el código de ese servidor (con su contraseña). En el otro teléfono: «Escanear QR de conexión». No hace falta escribir nada.

## Novedades 0.4.0
- **Sesiones:** buscador, renombrar, archivar (mantén pulsada una sesión) y borrar.
- **Avisos:** Ajustes → «Avisarme del agente»: notificación cuando termina o pide permiso, con la app cerrada (usa una notificación fija pequeña).
- **Varios servidores y QR:** lista de servidores guardados; «Escanear QR de conexión» (el módulo del escáner de Google se descarga la primera vez, hace falta internet) o enlace `opencodemovil://conectar?u=…&p=…&n=…`. En el PC: `python tools\qr-conexion.py` (requiere `pip install qrcode`).
- **Adjuntar** 📎: imágenes (se reducen a JPEG), archivos de texto/código (van dentro del mensaje) y otros hasta 6 MB. Probado con un modelo de visión.
- **Mi clave de NVIDIA** (Ajustes): la guarda en el servidor al que estás conectado. **No probada contra el servidor real** para no tocar su clave actual.
- Diseño del modo servidor 24/7 («Cowork»): en la bóveda, `conocimiento/opencode/cowork-backend-24-7.md`.

## Servidor en la nube (Render, gratis)
- Dirección: https://opencode-movil.onrender.com (repositorio: github.com/diegovelandiabarajas1-lang/opencode-render). La contraseña está en el panel de Render: servicio opencode-movil, Environment, OPENCODE_SERVER_PASSWORD.
- Se duerme a los 15 min sin tráfico; al conectar o al pulsar «Encender», la app lo despierta (~1 min). El disco es efímero: las sesiones no se conservan al dormir.

## Qué hace
- Si el PC/backend está apagado o desconectado, sale una ventana «Lo siento, la PC/Backend está apagado/desconectado» (con Reintentar), una sola vez por corte.
- Tema fijo negro grisáceo. Markdown completo: tablas (con desplazamiento lateral), negritas, cursivas, listas numeradas/anidadas, citas, código y enlaces.
- El selector de modelo muestra solo los de proveedores activos en tu servidor (NVIDIA y, si el servidor los trae, los de su proveedor gratuito), igual que la interfaz local.
- Lista, crea y borra sesiones (mantén pulsado para borrar). Carpeta de trabajo por defecto `/workspace`.
- Chat con texto en directo, razonamiento plegable y herramientas (toca para ver el detalle).
- Permisos: diálogo con *Una vez / Siempre / Rechazar*.
- Las herramientas y el razonamiento seguidos se agrupan en una línea plegable; las sesiones largas cargan lo más reciente y un botón trae los mensajes anteriores.
- Los permisos aparecen en cualquier pantalla, también si los pide otra sesión.`n- Botón **Modelo** (modelos habilitados del servidor, con buscador), botón **/** (comandos como `/debuggera`) y **Detener**.

## Compilar
```
set JAVA_HOME=D:\Android\jdk17
set ANDROID_HOME=D:\Android\sdk
set GRADLE_USER_HOME=D:\Android\gradle-home
gradlew.bat assembleDebug --max-workers=1
```
Salida: `app\build\outputs\apk\debug\app-debug.apk`. Versiones: AGP 9.5.1, Gradle 9.9.1, Kotlin 2.4.21, compileSdk 37 (lo exigen las librerías), targetSdk 36.

## Seguridad
- Tráfico en HTTP dentro de tu red local (sin cifrar). No expongas el puerto 4096 a internet; para salir de casa usa un túnel privado (por ejemplo Tailscale).
- La contraseña queda guardada en el almacenamiento privado de la app (no cifrado por hardware). «Cerrar sesión de conexión» la borra.
- Quien tenga la contraseña controla un agente que ejecuta comandos en tu contenedor: trátala como una clave.

## Emulador (para pruebas visuales)
Está en D:\Android\Emulador (teléfono virtual «g75», Android 16, 2 GB de RAM). Arranque: D:\Android\Emulador\iniciar-emulador.bat. Desde el emulador el PC se ve como http://10.0.2.2:4096. Ciérralo cuando no lo uses: gasta RAM y calienta el PC.
