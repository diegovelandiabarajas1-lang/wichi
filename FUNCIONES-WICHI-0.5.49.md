# Wichi 0.5.49: todas las funciones, comprobadas en el código

**Cómo se hizo.** Cada función de esta lista se buscó en el código fuente (archivo y nombre entre paréntesis). Esto prueba que la función **existe y está cableada**; no prueba que se haya ejecutado de verdad en esta revisión. Cuando una función existe pero no se ha probado en la práctica, está marcado con ⚠.

Rutas: motor = `D:\Wichi\motor\src`, escritorio = `D:\Wichi\escritorio\src`, Android = `D:\Wichi\movil\app\src\main\kotlin\com\diegovelandia\opencodemovil`, PWA = `D:\Wichi\pwa`, VS Code = `D:\Wichi\vscode`, VM = `D:\Wichi\pantalla`, entorno = `D:\Wichi\entorno`.

---

## 1. Clientes

| Cliente | Evidencia |
|---|---|
| **Wichi para PC** (Windows y macOS) | Avalonia: `Wichi.App/*.cs` (MainWindow, ChatView, Ajustes…) y `Wichi.Core/*.cs`; paquetes por `empaquetar.ps1` y `armar_macos.py` |
| **Wichi para Android** | 22 archivos `.kt` (Home, Ui, Drawer, Voz, Musica…) |
| **Wichi PWA** (iPhone y navegadores) | `pwa/` (app.js, funciones.js, shell.js, actividad.js, voz.js, qr.js, spotify.js, acciones.js, guias.js) |
| **Wichi para VS Code** | `vscode/package.json`, 22 comandos (sección 11) |
| **Wichi in Chrome** | extensión + puente (`chrome-bridge/server.js`, `tools.js`), sección 7 |

---

## 2. Dónde corre el motor (Wichinion)

- **Sin Docker, en tu PC**, puerto **4099**: `Wichi.Core/AppController.cs:105,268`.
- **Docker local**, contenedor `wichi-motor`, puerto **4097**: `AppController.cs:257,270`.
- **Cowork (Render)** y **VPS propio**: tipos de cuenta `cowork` y `vps` (`Servers.kt`, `Cuentas.kt`, `Wichi.Core/OwnStack.cs`, `VpsGuide.cs`).
- **Modo Colibri** (modelo local en lugar de NVIDIA): `motor/colibri.js`, variables `MOTOR_COLIBRI_*`.
- **Varios servidores guardados**, cambio entre ellos y copia de conversaciones de uno a otro: `Servers.kt`; VS Code `copyChat`.
- **API compatible con OpenCode 2.x**: `server.js` (rutas `/api/session`, `/api/model`, `/api/provider`…).
- **Acceso desde fuera de casa con Tailscale** (0.5.49): `entorno/remoto.mjs` (`estado | iniciar-sesion | publicar | detener`), `Wichi.Core/Remoto.cs`, sección «Acceso desde fuera de casa» en `Wichi.App/Ajustes.cs`. Probado con Tailscale real el 24-nov (HTTPS privado, sin `funnel`, CORS de la PWA). ⚠ Falta probar desde una red distinta a la de casa.
- **CORS** configurable: `MOTOR_CORS`.

---

## 3. Conversación

| Función | Evidencia |
|---|---|
| Respuesta en directo (streaming) con razonamiento y herramientas | `motor/llm.js` (`streamChat`), `run.js` |
| Crear, listar, renombrar, archivar y borrar conversaciones; buscar | `POST/GET/PATCH/DELETE /api/session`, `?search=` (`server.js`) |
| Enviar mensaje y detener al agente | `POST /api/session/{id}/prompt`, `/interrupt` |
| Revertir un mensaje y confirmar (con archivos) | `POST /revert/stage`, `/revert/commit`, `DELETE /revert` |
| Ramas (fork) | `POST /api/session/{id}/fork` |
| Elegir modelo por conversación y modelo por defecto | `POST /session/{id}/model`, `GET /api/model`, `/api/model/default` |
| Modelos de respaldo si uno falla | `MOTOR_FALLBACK_MODELS`; en la pasarela, `fallbacks` (`gateway.js`) |
| Imágenes a modelos con visión | `MOTOR_VISION` (`run.js`) |
| Comandos con «/» y skills | `POST /session/{id}/command`, `GET /api/command`, `GET /api/skill` (`routes2.js`) |
| Lee `AGENTS.md` / `CLAUDE.md` | `motor/instructions.js` |
| Permisos: una vez, siempre, rechazar; permisos guardados | `perm.js`; `/api/permission/*`, `/api/permission/saved` |
| Exportar e importar conversaciones | `GET /experimental/session/{id}/export`, `POST /experimental/session/import` |
| Estadísticas y consumo de tokens | `GET /experimental/session/stats`; `Wichi.Core/Usage.cs`, `Consumo.kt`, VS Code `usage` |
| Copia de seguridad local de conversaciones | Android `Respaldo.kt`; escritorio `Storage.cs` |
| Avisos al terminar o pedir permiso | Android `Avisos.kt`; escritorio `Platform.cs`, `MainWindow.cs`, `AppController.cs` y pantalla «Notificaciones» de `Ajustes.cs` ⚠ (existencia comprobada, no cada aviso) |
| Archivos que dejó el agente («entregas») | Android `Archivos.kt`; PWA y VS Code `agentFiles`; `GET /api/fs/list`, `/api/fs/read/*` |
| Subir archivos al servidor | `POST /experimental/fs/write`; VS Code `uploadFile` |

---

## 4. Modos y seguridad de acciones

| Función | Evidencia |
|---|---|
| **Tres modos**: Plan (solo lectura), Build (normal), Auto (sin preguntar) | `perm.js`; `run.js:53` (`PLAN_DENEGADAS`); botón de modo en los 4 clientes |
| **Aviso de acciones irreversibles**, también en Auto salvo que se desactive (`MOTOR_AVISO_IRREVERSIBLE` o ajuste por conversación) | `irreversible.js`, `perm.js:96` |
| **Puntos de restauración** del código antes de cada cambio («volver atrás») | `puntos.js` (git sombra por conversación); `GET /session/{id}/puntos`, `/vista`, `POST /restaurar`; desactivable con `MOTOR_PUNTOS=0` ⚠ los clientes (APK, escritorio, VS Code) todavía no tienen botón propio para ellos; la PWA sí |
| **Compactar conversaciones largas** (resumen de lo antiguo, conserva los 6 mensajes recientes y la última petición) | `compactar.js` (`MANTENER=6`, `FRACCION=0.55`); `MOTOR_COMPACTAR=0` lo apaga |
| **Formato estricto pedido por el usuario** («solo dime "listo" o "falló"») | `formato.js`; hasta 2 reintentos; `MOTOR_FORMATO` |
| **Cierre guiado**: comprobaciones automáticas, afirmaciones sin respaldo, revisor | `run.js` (`verificar`, `revisar`), `verificacion.js`; `MOTOR_VERIFICAR`, `MOTOR_REVISOR` |
| Corte de llamadas idénticas repetidas (3 seguidas) | `run.js:742` |
| **Límite de gasto por conversación** (tokens de entrada + salida + razonamiento; se corta antes de llamar al modelo) | `politicas.js`, `run.js` (`errorLimite`); `PATCH /api/session/{id}` con `limiteTokens` (0 = sin límite, null = el del servidor); `MOTOR_LIMITE_TOKENS`. *Añadido en 0.5.50 (motor 0.5.10)* |
| **Modelo propio para el modo Plan** | `politicas.js` (`modeloDe`), `run.js` `step()`; `MOTOR_MODELO_PLAN`. *Añadido en 0.5.50 (motor 0.5.10)* |
| **Rechazo automático por categoría de permiso** (edit, shell, mcp, webfetch, websearch, read, grep, glob; vale también en Auto) | `perm.js`; `PATCH` con `rechazar`; `MOTOR_RECHAZAR`. *Añadido en 0.5.50 (motor 0.5.10)* |
| Sin línea de coautor en los commits | `shellpolicy.js:103`; `MOTOR_SIN_COAUTOR` |

---

## 5. Herramientas del agente

Herramientas base (`motor/tools.js`, objeto `TOOLS`):

| Herramienta | Para qué |
|---|---|
| `read`, `write`, `edit` | Archivos (con instantáneas para revertir) |
| `glob`, `grep` | Buscar archivos y texto |
| `shell` | Comandos, con análisis de seguridad y permiso (`shellpolicy.js`); puede ejecutarse en el contenedor `wichi-dev` (`entorno.js`) |
| `webfetch`, `websearch` | Páginas y búsqueda web |
| `todo` | Plan paso a paso |
| `memoria` | Notas duraderas |
| `proyecto` | Base de proyectos: listar, crear, retomar, estado, pendiente, decisión, bitácora, traspaso, salud, historial, deshacer |
| `nota` | Notas en Markdown con `[[enlaces]]`: buscar, leer, escribir, lista, enlaces |
| `verificar` | Corre las comprobaciones del proyecto y devuelve recibos reales |

Herramientas añadidas por otros módulos:

| Herramienta | Evidencia |
|---|---|
| `tarea` (un subagente de solo lectura) | `run.js:87` |
| `tareas` (hasta **8** a la vez; con `aislada`, cada uno en su rama de git) | `run.js:93,697`, `trabajo.js` |
| `revisar` (revisor escéptico de solo lectura) | `run.js:75` |
| `skill` | `run.js` |
| `mcp_activar` y MCP a demanda | `contexto.js:55`, `mcp.js` |
| Conectores MCP de cualquier servidor | `mcp.js`; rutas `/api/mcp`, `/experimental/mcp/*`, `/api/wichi/conectores` |
| ALU simulada (8 herramientas aritméticas en perl, 15 decimales por defecto, hasta 128) | Es un servidor MCP externo al motor: `render/cowork-render/workspace/herramientas/alu-mcp.pl` (+ `alu-lib.pl`); se activa con `mcp.servers.alu` en `ProyectNona/OpenCode/opencode.json` ⚠ activa solo en el PC local |

**Modo Equipo** (`equipo.js`): un orquestador lanza hasta **5** miembros (`MAX_MIEMBROS`), 3 trabajando a la vez, 8 rondas, 600 000 tokens (configurable con `MOTOR_EQUIPO_*`). Herramientas: `equipo_lanzar`, `equipo_esperar`, `equipo_responder`, `equipo_enviar` y `pedir_a_equipo`. Estado en `GET /session/{id}/equipo`. Botón en PC, Android, PWA y VS Code (`team`).

**Reducción de coste por paso** (`contexto.js`): esquemas MCP compactos y activación a demanda.

---

## 6. Agentes, perfil y memoria

- **Agentes de fábrica** (`perfil.js`): *Wichi*, *Planificador*, *Explorador*, *Subagente de trabajo* (oculto), *Revisor escéptico* (oculto) y *Publicador (rama y PR)*.
- **Perfil en el servidor** (`GET/PUT /api/wichi/perfil`): nombre de voz, personalidad propia, agentes propios (instrucciones, base de conocimiento, herramientas permitidas, solo lectura, conectores permitidos), agente activo.
- **Memoria**: `GET/POST /api/wichi/memoria`, `DELETE /api/wichi/memoria/{id}`; pantalla «Memoria» en el escritorio.
- **Ganchos** antes y después de herramientas y al terminar: `ganchos.js`; sección «Capacidades» del escritorio.
- **Base de proyectos** con panel: `proyectos.js`, rutas `/api/wichi/proyectos*`, `Wichi.App/ProyectosView.cs`.
- **Botón «Aprobar plan y ejecutar»** con el Planificador: `ChatView.cs`, Android `Ui.kt`, VS Code `$(rocket)`.

---

## 7. Seguridad del motor

| Función | Evidencia |
|---|---|
| Confinamiento a la carpeta de trabajo, entorno limpio, SSRF, redacción de secretos | `safety.js` |
| Contraseña obligatoria; límite de intentos y bloqueo | `MOTOR_PASSWORD*`, `MOTOR_MAX_AUTH_FAILS`, `MOTOR_LOCKOUT_MS` |
| Auditoría encadenada con HMAC y verificación | `audit.js`, `audit-verify.js`; `GET /experimental/audit` |
| Autoevaluación de seguridad | `postura.js`; `GET /experimental/security` |
| Cifrado en reposo (AES-256-GCM, scrypt) | `vault.js`; `MOTOR_ENCRYPT_SESSIONS` |
| Sesiones «manchadas» tras leer contenido externo | `run.js` y `perm.js` (taint) |
| Red privada bloqueada salvo que se permita | `MOTOR_ALLOW_PRIVATE_NET` |
| Política del `shell`: segmentos aprobados por separado y denegaciones duras | `shellpolicy.js` |

---

## 8. Escritorio virtual: «Wichi usa tu computadora» (VM Docker)

Herramientas del servidor MCP `pantalla` (`pantalla/servidor/mcp-pantalla.mjs`): `captura` (con cuadrícula opcional), `zoom`, `clic`, `mover`, `arrastrar`, `escribir`, `tecla`, `mantener_tecla`, `scroll`, `esperar`, `esperar_pagina`, `leer_pagina`, `pestana`, `abrir_aplicacion`, `cerrar_aplicacion`, `leer_registro`, `lote` (hasta 10 acciones), y desde 0.5.48 `catalogo_aplicaciones` e `instalar_aplicacion`.

- **Catálogo cerrado de apps**: `pantalla/catalogo.json` (URL https, SHA-256, tipo, ejecutable, tamaño máximo); el modelo solo pasa el `id`.
- **uBlock Origin** y Firefox sin avisos: `pantalla/Dockerfile`.
- **Conectar mi App** dentro de la VM, datos en tu equipo: `pantalla.ps1` (iniciar, detener, reiniciar, estado, token, exportar datos, `-Catalogo`).
- **Vista en vivo** en el escritorio: `Wichi.App/VistaVm.cs`; una pantalla por conversación, hasta 3 chats a la vez.
- **Entorno de desarrollo aislado** (`wichi-dev`: git, Node 24, Python 3, JDK 17, .NET 8, C/C++, sin red libre, solo proxy con lista permitida): `entorno/Dockerfile`, `Dockerfile.proxy`, `servidor/exec-server.js`, `entorno.ps1` (`iniciar | detener | estado | reiniciar | conectar-motor | construir`).

---

## 9. Wichi in Chrome

Puente local en el puerto 8765 (`chrome-bridge/server.js`) y extensión que controla solo las pestañas del grupo «Wichi» (`extension/background.js`). Herramientas (`tools.js`): `browser_tabs`, `open_tab`, `close_tab`, `focus_tab`, `goto`, `click`, `type`, `fill`, `key`, `hover`, `drag`, `drop_files`, `upload`, `scroll`, `wait`, `find`, `query`, `snapshot`, `text`, `html`, `inspect`, `eval`, `screenshot`, `gif_start`, `gif_frame`, `gif_stop`, `console`, `network`, `dialog`, `emulate`, `viewport` y `batch`. Emparejamiento automático por token. Extensión en `Distribución/Extra/wichi-in-chrome`.

---

## 10. Pasarela NIM

`nim-gateway/gateway.js`, puerto **8780**: reintentos (`retryAfterMs`), fallbacks automáticos de modelo, enrutamiento por contexto, cola, panel en vivo, no guarda tu clave. Desde 0.5.49 respeta la cabecera `X-Sin-Aviso` (no mete avisos dentro del texto) y publica el modelo real en `x-gateway-model`. ⚠ En esta revisión **no estaba encendida** (se abre con `iniciar-opencode.bat`).

---

## 11. Clientes: funciones por cliente

### Escritorio (Windows y macOS)
- **Pantallas de Ajustes** (`Ajustes.cs`, 15): Cuenta, Uso, Apariencia, Personalización, Agentes, Memoria, Atajos de teclado, Notificaciones, Seguridad, Privacidad, Capacidades, Acceso desde fuera de casa, Servidores y claves, Actualizaciones, Acerca de.
- Chat (`ChatView.cs`): ramas, renombrar, detener, modo, equipo, agente, aprobar plan, copiar, editar y reenviar.
- **Bóveda de notas estilo Obsidian**: `Wichi.Core/Vault.cs`, `VaultAgent.cs`, `VaultImporter.cs`, `Wichi.App/VaultView.cs`, `HtmlView.cs`, `CodeView.cs`.
- **Wichinion propio** (sin Docker) y guías: `LocalStack.cs`, `LocalStackView.cs`, `OwnStack.cs`, `OwnStackView.cs`, `VpsGuide.cs`.
- Proyectos (`ProyectosView.cs`), uso (`UsageView.cs`), perfil (`PerfilView.cs`), modelos (`ModelCard.cs`), actualizaciones (`Updater.cs`).
- Iconos vectoriales en lugar de emojis (0.5.49): `Icons.cs`, `Ui.BtnIcon`.
- **Panel «Mi PC»** (`LocalStackView.cs`, `LocalStack.cs`): Docker, Wichinion, puente de Chrome, pasarela NIM, **escritorio virtual (VM)**, **entorno de desarrollo** y **acceso desde fuera de casa (Tailscale)** con estado en vivo, «Encender todo» y «Apagar todo». *VM, entorno y Tailscale: añadidos después de 0.5.50, sin publicar.*
- **Botón «Gasto»** en el chat (`ChatView.cs`): tokens gastados, límite de gasto con atajos y cosas que el agente no podrá hacer (comandos, archivos, internet, conectores). *Sin publicar.*
- Paridad Windows y macOS documentada: `escritorio/docs/paridad-win-mac.md`.

### Android
- «Hey …» con la app abierta: `HeyWichi.kt`; modo de voz y preguntas habladas: `Voz.kt`; mosaico «Hablar con Wichi»: `HablarTile.kt`.
- **Acciones del teléfono** (`Acciones.kt`): abrir, alarma, temporizador, hora, llamar, sms, whatsapp, correo, mapa, navegar, buscar, ver, compartir, volumen, música (pausar, seguir, siguiente, anterior) y Spotify.
- **Música**: `Musica.kt` (lee el reproductor), `Spotify.kt` (API oficial con PKCE).
- QR de conexión (mostrar y escanear): `Qr.kt`, `Cuentas.kt`.
- Cuentas y asistente de servidor gratuito: `Onboarding.kt`, `Wizard.kt`, `Cuentas.kt`.
- Conectores MCP: `Archivos.kt`; consumo: `Consumo.kt`; copia local: `Respaldo.kt`; actualización desde GitHub: `Actualizar.kt`; avisos: `Avisos.kt`.
- Botones de Equipo y modo con iconos (0.5.49): `Ui.kt`, `res/drawable/ic_*.xml`.

### PWA 0.7.0
- Diseño y funciones del APK (`funciones.js`, `shell.js`, `guias.js`), voz (`voz.js`), QR con cámara (`qr.js`), Spotify (`spotify.js`), acciones del teléfono (`acciones.js`).
- **Actividad en palabras simples** y técnica: `actividad.js` (pasos, permisos, puntos de restauración con «Volver aquí»).
- 28 iconos de línea (`icons/ico-*.svg`); modo sin conexión (`sw.js`).
- Limitaciones de iOS (sin «Hey Wichi», alarmas, volumen, avisos push): `pwa/LEEME.md`.

### VS Code 0.3.4 (22 comandos)
Abrir el chat, nueva conversación, historial, cambiar, agregar y olvidar servidor, encender Cowork, guardar la clave de NVIDIA, preguntar, explicar, arreglar, crear pruebas y documentar la selección, subir archivo, archivos del agente, conectores, consumo, copiar conversación a otro servidor, cambiar de agente, cambiar el modo, Modo Equipo y Mi perfil.

---

## 12. Actualizaciones y publicación

- Búsqueda de actualización en PC (`Updater.cs`, mira varias *Releases*) y Android (`Actualizar.kt`).
- **Publicación automática de versiones**: `herramientas/publicar-release.mjs` (borrador, subida, verificación de SHA-256, publicación).
- **Agente Publicador**: rama, commits y pull request (`perfil.js`, id `publicar`).
- Paquetes: `Wichi-win-x64.zip`, `Wichi-win-x64-local.zip`, `Wichi-macOS.tar.gz`, `AI-Mobile.apk`; extras en `Distribución/Extra`.

---

## 13. Lo que NO se pudo comprobar o está pendiente

1. **Tailscale desde otra red**: solo probado desde el WiFi de casa.
2. **macOS**: ninguna versión se ha probado en un Mac real.
3. **iPhone real** para la PWA.
4. **Puntos de restauración y aviso de irreversibles** en APK, escritorio y VS Code: el motor los tiene; solo la PWA tiene la interfaz.
5. **La suite completa de pruebas del motor** no se ejecutó después de las últimas adiciones (formato, evento de modelo).
6. **Pasarela NIM**: código al día, pero apagada en esta revisión.
7. **ALU** (aritmética): activa en el PC; falta desplegarla en Render.
8. **Medición del formato estricto**: no se volvió a medir con la serie ocho-pasos.

---

## 14. Correcciones al inventario anterior (0.5.35)

El inventario anterior seguía correcto en lo que cubre, pero le faltaban estas funciones, que ya existen en el código:

- Modos Plan, Build y Auto, y el aviso de acciones irreversibles.
- Puntos de restauración, compactación, formato estricto, cierre guiado, `verificar` y `revisar`.
- Modo Equipo y sus cinco herramientas.
- Base de proyectos (`proyecto`, `nota`) y su panel.
- Catálogo de aplicaciones de la VM.
- Acceso desde fuera de casa con Tailscale.
- Entorno de desarrollo aislado `wichi-dev`.
- Publicación automática de versiones.
