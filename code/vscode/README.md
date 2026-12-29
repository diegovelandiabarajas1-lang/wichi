# Wichi para Visual Studio Code

**Wichi, Tu Ecosistema de AI Favorito.** Chat en la barra lateral de VS Code, con tu **Docker local** o con **Cowork** (tu servidor gratuito en Render), sobre Wichinion (el motor de Wichi) + NVIDIA NIM.

## Instalar
```
code --install-extension D:\Wichi\vscode\wichi-0.2.2.vsix
```
(o en VS Code: Extensiones → ⋯ → «Instalar desde VSIX…»). Si VS Code dice que se está actualizando, espera a que termine y reintenta.

## Primer uso
1. Abre el icono de Wichi en la barra de actividades (o `Ctrl+Alt+I`).
2. **Docker local:** ya viene configurado (`http://localhost:4097`). La contraseña se lee del archivo `D:/ProyectNona/OpenCode/docker/opencode-password.txt` (ajuste `wichi.localPasswordFile`); no se copia a ningún lado. El servidor (contenedor local) debe estar encendido; el nombre del archivo de contraseña es histórico.
3. **Cowork:** «Wichi: Agregar servidor» → Cowork → dirección `https://…onrender.com` y la contraseña de Render (se guarda en el almacén seguro de VS Code). Al conectar, despierta el servidor (~1 minuto).
4. Si el servidor no tiene tu clave de NVIDIA: «Wichi: Guardar mi clave de NVIDIA en el servidor».

## Qué hace
- **Chat en directo** con razonamiento y herramientas plegables, Markdown, tablas y bloques de código con **Copiar / Insertar / Archivo nuevo**.
- **Contexto del editor:** incluye el archivo abierto (hasta 60 KB) o la selección en cada mensaje (casillas sobre el cuadro de texto).
- **Acciones sobre la selección** (clic derecho → Wichi, o `Ctrl+Alt+W`): preguntar, explicar, arreglar, crear pruebas, documentar.
- **Menú de «/»** con los comandos y skills del servidor.
- **Permisos** del agente (una vez / siempre / rechazar), **detener**, **historial**, **selector de modelo**.
- **Docker local:** `wichi.pathMappings` traduce tu carpeta abierta a la ruta del contenedor (`D:/ProyectNona/Proyectos` → `/workspace/proyectos`, `D:/ProyectNona/OpenCode` → `/workspace`, `D:/ProyectosJS` → `/proyectosjs`), así el agente trabaja sobre el proyecto que tienes abierto. Con Cowork el agente no ve tus carpetas: recibe el archivo o la selección como texto.
- **Archivos:** «＋» sube archivos al servidor (`subidas`, hasta 40 MB); «Archivos» lista lo que el agente dejó en `entregas` y lo abre en el editor.
- **Chats de todos los servidores:** «Historial» (botón de reloj o «Wichi: Historial») junta las conversaciones del **Docker local y de Cowork** en una sola lista; al elegir una de otro servidor, la extensión cambia sola a ese servidor. Si estás conectado al Docker local, lo que escribes aquí es el mismo chat que ves en la app de PC, y al revés. Para llevar un chat de un servidor a otro: «Wichi: Copiar una conversación a otro servidor» (local ⇄ Cowork).
- **Consumo de tokens** (botón de consumo o «Wichi: Consumo de tokens»): semana (lunes a domingo), mes y año, con gráficas de las últimas 12 semanas, 12 meses y los años, y desglose por modelo y por servidor. El historial se guarda en tu PC (los servidores gratuitos como Cowork lo pierden al reiniciar). Bajo el selector de modelo se ve el gasto de la conversación abierta.
- **Conectores (MCP):** «Wichi: Conectores» agrega apps con API al servidor.
- **Cowork:** la barra de estado muestra si está encendido; si se durmió, «Encender».
- Arregla solo la conversación que quedó con un modelo gratuito sin cupo (la pasa a NVIDIA) y vuelve a poner la clave en Cowork si Render reinicia.

## Compilar
```
npm install
npm run compile      # TypeScript → out/
npm test             # prueba de humo contra un servidor real: node test/smoke.js <url> <claves.json>
node test/usage-test.js   # prueba del libro de consumo con datos inventados
npm run package      # genera el .vsix
```
`test/harness.html` muestra la vista del chat fuera de VS Code (con un servidor estático) para revisar el diseño.

## Notas
- Probado: el cliente de la API y la lectura de mensajes contra el Cowork real (conversaciones, comandos, proveedores, eventos en directo, subir y leer archivos), y la interfaz del chat en un navegador con datos de ejemplo.
- El consumo de tokens se probó con el Cowork real: leyó 61 mensajes del agente y sumó 343 k tokens (la suma que informa el propio servidor por conversación dio 345 k; la diferencia es menor al 1 %). Copiar chats entre servidores se probó solo dentro de un mismo servidor (exportar/importar; responde 409 si ya existe), no entre el Docker local y Cowork.
- **No probado dentro de VS Code** (no se pudo abrir una segunda ventana mientras VS Code se estaba actualizando) ni contra el Docker local (apagado). Tampoco el envío real de mensajes ni de permisos desde la extensión.
