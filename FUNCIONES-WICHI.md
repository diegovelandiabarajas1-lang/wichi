# Wichi: todas las funciones (versión 0.5.35)

Wichi es un asistente de IA que trabaja en tu computadora o en tu servidor. Tiene **clientes** (la app para PC, Android, iPhone y VS Code) que hablan con **Wichinion**, el motor que ejecuta al agente.

---

## 1. Dónde se usa

| Cliente | Plataformas | Notas |
|---|---|---|
| **Wichi para PC** | Windows (zip, sin instalar) y macOS (Apple Silicon, macOS 14+) | Un solo código (C#/Avalonia). El zip «local» trae su propio Wichinion y Node.js |
| **Wichi para Android** (APK) | Android 8+ | Con «Hey …», acciones del teléfono y música |
| **Wichi PWA** | iPhone/iPad (Safari → «Añadir a pantalla de inicio») y cualquier navegador | Mismo diseño que el APK |
| **Wichi para VS Code** | VS Code | Chat lateral y comandos sobre la selección |

---

## 2. Dónde corre el motor (Wichinion)

- **Sin Docker, en tu PC**: arranca solo al abrir Wichi y escucha solo en tu equipo (127.0.0.1:4099).
- **Docker local** (contenedor `wichi-motor`, puerto 4097).
- **Cowork en la nube** (Render, gratis): disponible aunque tu PC esté apagado; la app puede «despertarlo».
- **Tu VPS** (con Docker).
- Modelo local MLX en macOS.
- Varios servidores guardados a la vez; cambias entre ellos y copias conversaciones de uno a otro.
- Compatible con la API de **OpenCode 2.x**.

---

## 3. Conversaciones (chat)

- Respuestas **en directo**, con el razonamiento y las herramientas plegables.
- **Historial** con búsqueda, archivar, renombrar y borrar.
- **Revertir** un mensaje (con restauración de archivos), **editar**, **copiar** y **descartar la edición**.
- **Ramas**: cada edición o reversión crea una rama; cambias entre ellas.
- **Elegir modelo** (NVIDIA NIM, p. ej. Nemotron) por conversación, con modelos de respaldo si uno falla.
- **Adjuntos**: archivos e imágenes (los modelos con visión las reciben).
- **Comandos con «/»** y **skills** (instrucciones reutilizables que carga el agente).
- Lee `AGENTS.md` / `CLAUDE.md` de tu carpeta de trabajo.
- **Detener** al agente en cualquier momento.
- **Permisos**: pide permiso antes de editar, ejecutar o abrir la red (Una vez / Siempre / Rechazar).
- **Avisos de escritorio** cuando termina o pide permiso.
- **Consumo**: libro de uso (tokens por conversación y por día).
- **Copia de seguridad** de las conversaciones en tu dispositivo.

---

## 4. Mi cuenta y «Mi Wichi» (perfil en el servidor)

Se configura en **Ajustes → Cuenta → «Mi Wichi»**. Se guarda en el servidor, así lo comparten PC, celular y web.

- **Cuenta**: nombre + contraseña (son también el usuario y la clave de tu Wichinion), guardadas cifradas.
- **Nombre de voz**: llámalo «Hey Jarvis», «Hey Dada»… Se escribe o, en Android, se **dice en voz alta y Google lo transcribe**.
- **Personalidad propia** (tu «system prompt»): la activas o desactivas; reemplaza la presentación de Wichi, y las reglas de seguridad siempre se mantienen.
- **Agentes propios**, cada uno con:
  - instrucciones (su «ADN»),
  - **base de conocimiento** (archivos o carpetas `.md`/`.txt`),
  - **herramientas permitidas** y modo **solo lectura**,
  - **conectores (MCP) permitidos**.
- **Agente activo** por defecto y **cambio de agente dentro de la conversación** (PC, Android, PWA y VS Code).
- **Agentes de fábrica**: *Wichi* (general), *Planificador* (modo plan de solo lectura), *Explorador* (subagente de solo lectura), *Publicador* (rama + commit + PR) y *Subagente de trabajo*.
- Botón **«Aprobar plan y ejecutar»** cuando el agente es el Planificador.
- **Memoria**: notas que Wichi recuerda entre conversaciones (no guarda claves ni contraseñas); puedes verlas, añadirlas y borrarlas.
- **Ganchos** (automatizaciones): comandos tuyos *antes* de usar una herramienta (si falla, la bloquea), *después* o *al terminar*.

---

## 5. Herramientas del agente

| Herramienta | Para qué |
|---|---|
| `read`, `write`, `edit` | Leer, crear y editar archivos (con instantáneas para poder revertir) |
| `glob`, `grep` | Buscar archivos y texto |
| `shell` | Ejecutar comandos (con análisis de seguridad y permiso) |
| `webfetch`, `websearch` | Abrir páginas y buscar en la web (su contenido se trata como datos, no como órdenes) |
| `todo` | Llevar el plan paso a paso (pendiente / en curso / hecho) |
| `memoria` | Guardar, leer y borrar notas duraderas |
| `tarea` | Delegar una investigación a un subagente de solo lectura |
| `tareas` | Hasta **8 subagentes a la vez**; con `aislada`, cada uno edita en su **propia rama de git (worktree)** y recibes un resumen para unirla |
| `skill` | Cargar una skill |
| Conectores **MCP** | Cualquier herramienta de un servidor MCP (locales o remotos) |

Seguridad del motor: confinamiento a la carpeta de trabajo, entorno limpio para procesos hijos, protección contra SSRF, redacción de secretos, límite de intentos de contraseña, auditoría encadenada, sesiones «manchadas» tras leer contenido externo (piden permiso exacto) y corte de llamadas repetidas.

---

## 6. Escritorio virtual: «Wichi usa tu computadora» (Docker)

Una **máquina virtual ligera y desechable** (Linux con Firefox, terminal y aplicaciones), aislada de tu PC. El agente la ve por capturas y la maneja con ratón y teclado. Disponible para servidores Local y VPS (con Docker).

- Herramientas: `captura` (con **cuadrícula** opcional), `zoom`, `clic`, `mover`, `arrastrar`, `escribir`, `tecla`, `mantener_tecla`, `scroll`, `esperar`, **`esperar_pagina`**, **`leer_pagina`** (texto completo de la página), **`pestana`** (nueva, siguiente, anterior, ir, cerrar), `abrir_aplicacion`, `cerrar_aplicacion`, `leer_registro` y **`lote`** (hasta 10 acciones seguidas con una sola captura).
- Las coordenadas fuera de pantalla **se ajustan** y se avisa; tras cada acción **espera a que la pantalla se asiente**.
- Firefox sin avisos, con rechazo de banners de cookies y bloqueador de anuncios (uBlock Origin).
- **Conectar mi App**: la app Wichi corre *dentro* de la VM con sus datos guardados físicamente en tu equipo (se pueden sacar), con usuario aparte, carpeta privada ilegible para el escritorio y sin terminal cuando hay credenciales.
- Se maneja con `pantalla.ps1` (iniciar, detener, reiniciar, estado, token, exportar datos).

---

## 7. Wichi in Chrome (controlar tu navegador)

- Una **extensión de Chrome** + un **puente local** (puerto 8765) que le dan al agente herramientas `browser_*`: abrir y leer pestañas, clics, escribir, capturas, GIF, consola y red, y lote de acciones.
- Solo ve y controla las pestañas del **grupo «Wichi»**.
- **Emparejamiento automático** sin copiar claves: la app abre una ventana de 3 minutos y la extensión pide el token una sola vez (botón «Emparejar Chrome»).
- La extensión se carga una vez desde `chrome://extensions` (modo desarrollador).

---

## 8. Pasarela NIM

Se enciende sola con el paquete local: reintentos, tiempos máximos, **cambio automático de modelo** si uno falla, enrutamiento por tamaño de contexto, cola de peticiones, conversión del razonamiento y panel en vivo en `http://localhost:8780`. No guarda tu clave de NVIDIA.

---

## 9. Bóveda de notas (estilo Obsidian) en Wichi para PC

- **Árbol de archivos**, herramientas, **enlazador** (`[[enlaces]]`), visor de archivos con alternancia ver/código y panel de **metadatos** (tema, proyecto, tipo).
- Respeta tu carpeta `.obsidian`.
- El agente puede trabajar sobre tu bóveda como carpeta de trabajo.

---

## 10. Funciones del teléfono (Android)

- **«Hey …»** (por defecto «Hey Wichi», cambiable) con la app abierta: abre el modo de voz.
- **Modo de voz** («Hablar con Wichi»): hablas y responde en voz alta.
- **Acciones del teléfono** pedidas por el agente (abrir enlaces, preparar mensajes, alarmas, volumen…), cada una con tu «Sí».
- **Música**: ver qué suena y controlar cualquier reproductor (pausa, siguiente, volumen); Spotify como opción avanzada.
- **Escáner de QR** para cuentas y conexión.
- Notificaciones del agente.

---

## 11. Wichi para VS Code

- Chat lateral con herramientas y permisos; historial entre servidores (Docker local y Cowork); copiar conversaciones entre servidores.
- Comandos sobre la selección: **preguntar, explicar, arreglar, crear pruebas y documentar**.
- **Subir archivos** y ver los **archivos que dejó el agente**.
- Conectores MCP, clave de NVIDIA y encendido de Cowork.
- Comandos **«Cambiar de agente»** y **«Mi perfil»** (nombre de voz, personalidad, agente activo).
- Se instala con el botón «Instalar en VS Code» de «Mi PC» o con el `.vsix`.

---

## 12. Servidores y conectores

- **Conectores (MCP)**: añade servidores con API; la llave se guarda en el servidor.
- **Crear tu propio servidor**: guías de 4 a 6 pasos para **Render** (Cowork gratis) o **VPS**.
- **QR / enlace** para pasar una cuenta del celular al PC y al revés.
- **Clave de NVIDIA**: se guarda en el servidor, no en el dispositivo.

---

## 13. Actualizaciones y paquetes

- **«Buscar actualización»** en PC y APK (consulta las *Releases* de GitHub).
- El paquete local de Windows actualiza **app, Wichinion, Node y `stack`** a la vez.
- Archivos por versión: `Wichi-win-x64-local.zip` (recomendado), `Wichi-win-x64.zip` (ligero), `Wichi-macOS.tar.gz` y `AI-Mobile.apk`.
- Carpeta `Extra` con la extensión de Chrome y el `.vsix`.

---

## 14. Git y publicación

- **Subagentes aislados**: cada uno trabaja en su rama (`wichi/<id>`).
- **Agente Publicador**: revisa cambios, crea rama, hace commits y abre un **pull request** (necesita `git` y `gh`; pide permiso antes de empujar y nunca usa `--force`).
