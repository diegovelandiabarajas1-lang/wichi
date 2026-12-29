# Wichi — Capacidades y Funcionalidades (Operación Máxima)

> **Estado:** v0.5.79 · **Motor:** Wichinion (Node.js 24, cero dependencias) · **Clientes:** Android «Wichi» (Kotlin + Compose), Windows/Linux/macOS (C# + Avalonia 11), VS Code (TypeScript) · **Modelos:** Gateway multi-proveedor (NVIDIA NIM, Colibri/MLX local, OpenAI, Anthropic, Ollama) · **Autenticación:** Basic HTTP + SSE en tiempo real

---

## 1. Resumen Ejecutivo

Wichi es un ecosistema de asistente de IA personal autónomo compuesto de tres capas:

| Capa | Piezas |
|------|--------|
| **Clientes** | App Android «Wichi» (Kotlin + Compose), Wichi para PC (C# + Avalonia), Extensión de VS Code (TypeScript) |
| **Servidor (agente)** | Wichinion (motor propio Node.js), local en Docker o en modo local sin Docker, o en Cowork (Render, uno por persona) |
| **Servicios de apoyo** | Gateway multi-proveedor (NVIDIA NIM, Colibri/MLX local, OpenAI, Anthropic, Ollama), Puente de Chrome (MCP del navegador), ALU (aritmética exacta en Perl), Skills y Comandos, Bóveda de Obsidian (memoria), Escritorio Virtual (VM Linux) |

Todas las apps hablan el **mismo protocolo** (API HTTP de Wichinion + eventos SSE), por lo que cualquier cliente puede conectarse a cualquier servidor (local o Cowork) cambiando solo la dirección y la contraseña.

---

## 2. Arquitectura y Puertos

| Puerto | Servicio |
|--------|----------|
| `4097` | Wichinion (motor principal, solo `127.0.0.1` por defecto) |
| `8765` | Puente de Chrome (servidor MCP del navegador real) |
| `8780` | Pasarela NIM (proxy hacia NVIDIA NIM) |
| `8931` | Escritorio virtual (pantalla, VM Linux aislada) |
| `5000–5010` | Servidores de desarrollo aislados (`servir.sh`) |
| `10000` | Servidor de Cowork dentro de Render |

**Importante:** El servidor Wichinion es **opcional** para usar la aplicación como cliente. Puedes usar Wichi para leer conversaciones guardadas localmente, editar archivos y usar funciones locales sin conectar a ningún servidor. El servidor solo es necesario para: conectar a Cowork, usar el escritorio virtual, usar Wichi Nocturno, o usar integraciones de terceros (que están como mocks sin implementación real).

---

## 3. Clientes y sus Capacidades

### 3.1 App Android «Wichi» (Kotlin + Jetpack Compose, Material 3)

**Pantallas y flujos:**
- **Conectar:** despierta servidor (hasta 4 intentos de 70 s), `GET /api/info`, carga sesiones, comprueba clave de NVIDIA, restaura conectores, restaura conversaciones y clave desde copia local si el servidor reinició
- **Sin servidor:** puedes usar la app para leer conversaciones guardadas localmente, editar archivos y usar funciones locales sin conectar a ningún servidor
- **Enviar:** detecta claves `nvapi-…` pegadas en el chat y las guarda sin enviarlas al modelo; sube archivos; asegura modelo NVIDIA; `POST prompt` (requiere servidor conectado)
- **Servidores guardados:** Cowork (nube) y Local (VPS propio)
- **Cuentas:** añadir cuenta (nombre, tipo nube/VPS, dirección, contraseña), escanear QR de conexión, renombrar cuenta
- **Chat al estilo Gemini:** menú «/», dictado por voz, panel lateral deslizable, Markdown con tablas y código
- **Archivos:** adjuntos hasta 40 MB, imágenes y textos pequeños viajan dentro del mensaje; archivos del agente en `/workspace/entregas/`
- **Consumo de tokens:** tarjetas de esta semana, mes y año con barras y tablas por modelo y servidor
- **Actualizaciones:** consulta GitHub Releases, descarga e instala APK firmado con la misma llave
- **Avisos:** notificación cuando el agente termina o pide permiso (servicio en primer plano)
- **Modo Cowork vs Local:** Cowork no mantiene eventos con app cerrada (para dejar dormir a Render); Local tiene servicio en primer plano
- **Compilación por persona:** `-Pcowork.url=… -Pcowork.password=…` incrusta servidor de esa persona en `BuildConfig`

**Acciones por voz (ejecutadas localmente en el teléfono, no en el servidor):**
- Música: reproducir, pausar, continuar, siguiente, anterior, subir/bajar volumen, qué suena (Spotify y app de música nativa)
- Alarmas y temporizadores
- Navegación/mapas: «llévame a…», «busca X en Google Maps»
- Abrir apps instaladas: «abre WhatsApp», «pon Spotify», etc.
- Búsqueda web: «busca X en internet»
- Acciones genéricas pedidas por el modelo: `ver` (enlace), `llamar`, `sms`, `whatsapp`, `correo`, `compartir`, `mapa` (la app deja todo listo, el usuario pulsa enviar/llamar)

**Permisos de Android:** INTERNET, ACCESS_LOCAL_NETWORK, POST_NOTIFICATIONS, REQUEST_INSTALL_PACKAGES, FOREGROUND_SERVICE, RECORD_AUDIO, SET_ALARM, BIND_QUICK_SETTINGS_TILE, BIND_NOTIFICATION_LISTENER_SERVICE, además de queries para reconocimiento de voz y TTS.

### 3.2 Wichi para PC (C# + Avalonia 11, .NET 8)

**Mismo código para Windows, Linux y macOS.** Dos proyectos:
- **Wichi.Core:** lógica (`AppController`, `Api`, `Storage` con DPAPI/Llavero/libsecret, `Usage`, `Updater`, `LocalStack`, `Markdown`)
- **Wichi.App:** interfaz construida en código (`MainWindow`, `Sidebar`, `Screens`, `ChatView`, `Composer`, `UsageView`, `LocalStackView`, etc.)

**Paridad con la móvil** más funciones específicas de PC:
- **Mi PC:** panel con una luz por pieza (Docker, contenedor del servidor, puente de Chrome, pasarela NIM, Node) y botones para encenderlas
- **Guía de instalación:** pasos para arrancar el stack local
- **Bóveda (Vault):** importar notas de Obsidian, gestor de claves seguro del sistema
- **Colibri:** instalación de motor local, cupos simultáneos para equipo
- **Distribución:** carpeta con `Wichi.cmd` y runtime .NET 8 portátil (`empaquetar.ps1` → `dist\Wichi-win-x64.zip`, ~42 MB). No se publica `.exe` suelto por Smart App Control de Windows.

**Importante:** El servidor Wichinion es opcional. Puedes usar Wichi para PC para leer conversaciones guardadas localmente, editar archivos y usar funciones locales sin conectar a ningún servidor. El servidor solo es necesario para: conectar a Cowork, usar el escritorio virtual, usar Wichi Nocturno, o usar integraciones de terceros (que están como mocks).

### 3.3 Extensión de VS Code (TypeScript, sin dependencias de ejecución)

**Arquitectura:** `extension.ts` · `wichi.ts` (controlador) · `api.ts` (cliente fetch) · `model.ts` (lectura de mensajes) · `servers.ts` (servidores y contraseñas en `SecretStorage`) · `usage.ts` (libro de consumo y página) · `media\chat.js|css` (chat en webview sin librerías)

**Funciones:**
- Chat en directo en barra lateral con Markdown y bloques de código (Copiar / Insertar / Archivo nuevo)
- Contexto del editor: archivo abierto o selección con cada mensaje
- Acciones sobre la selección: preguntar, explicar, arreglar, pruebas, documentar (`Ctrl+Alt+W`)
- Menú «/»
- Permisos
- Selector de modelo (funciona también sin conversación)
- Historial que junta **todos los servidores**
- Copiar chats entre servidores
- Consumo de tokens
- Subida de archivos y «archivos del agente»
- Conectores MCP
- Docker local con traducción de carpetas (`wichi.pathMappings`)
- Lectura de contraseña desde `wichi.localPasswordFile`

**Importante:** La extensión de VS Code puede usarse sin servidor conectado para leer chats y editar archivos locales. El servidor solo es necesario para conectar a Cowork, usar el escritorio virtual, usar Wichi Nocturno, o usar conectores MCP (que están como mocks sin implementación real).

---

## 4. Herramientas del Agente (Wichinion)

Todas requieren permiso (`permission.asked`) excepto las de solo lectura. El agente puede usar hasta 40 pasos por conversación (configurable).

### 4.1 Sistema de archivos
| Herramienta | Qué hace |
|-------------|----------|
| `read` | Lee un archivo o lista una carpeta (líneas numeradas, offset/limit) |
| `write` | Crea o reemplaza un archivo (máx. 10 MB) |
| `edit` | Reemplaza texto exacto en un archivo (oldString único o replaceAll) |
| `shell` | Ejecuta comando de shell en la carpeta de trabajo (timeout configurable, hasta 600 s) |
| `glob` | Busca archivos por patrón (hasta 100 resultados) |
| `grep` | Busca expresión regular en contenido de archivos (hasta 100 coincidencias) |

### 4.2 Web y búsqueda
| Herramienta | Qué hace |
|-------------|----------|
| `webfetch` | Descarga una página web (texto o HTML), no accede a direcciones internas (SSRF protegido) |
| `websearch` | Busca en DuckDuckGo y devuelve títulos, enlaces y resúmenes (hasta 8 resultados) |

### 4.3 Organización y memoria
| Herramienta | Qué hace |
|-------------|----------|
| `todo` | Lista de pasos de la tarea (pendiente/en_curso/hecho) |
| `memoria` | Notas que duran entre conversaciones (guardar/leer/borrar), no guarda secretos |
| `proyecto` | Base de proyectos tipo Obsidian: crear, retomar, estado, pendientes, decisiones, bitácora, traspaso, salud, historial, deshacer |
| `nota` | Notas sueltas Markdown con enlaces `[[así]]`: buscar, leer, escribir, lista, enlaces |

### 4.4 Verificación y calidad
| Herramienta | Qué hace |
|-------------|----------|
| `verificar` | Corre comprobaciones del proyecto (`.wichi/verificar.json` o inferidas: npm test, dotnet build, python unittest) y devuelve **recibos reales** (comando, código de salida, salida) |

### 4.5 Integraciones de terceros

Actualmente **no hay integraciones de terceros disponibles** para usuarios comunes sin configuración compleja o pago.

Las integraciones con servicios externos (Slack, Discord, Kaggle, Google Maps, GitHub Copilot, Gmail, Outlook, WhatsApp) requieren:
- Crear bots o aplicaciones en plataformas externas
- Obtener y configurar claves de API (tokens, PAT, etc.)
- En algunos casos, planes de pago

Wichi no incluye integraciones preconfiguradas para servicios externos que requieran configuración compleja o pago por parte del usuario final.

### 4.6 Terminal persistente (nuevo en v0.5.75)

| Herramienta | Qué hace |
|-------------|----------|
| `terminal_start` | Inicia una terminal persistente con id, workdir y variables de entorno |
| `terminal_send` | Envía un comando a una terminal persistente (estado conservado entre llamadas) |
| `terminal_read` | Lee salida acumulada sin enviar comando (sondeo) |
| `terminal_close` | Cierra la terminal y libera recursos |
| `terminal_list` | Lista todas las terminales activas |

### 4.7 Wichi Nocturno (nuevo en v0.5.75) ✅ IMPLEMENTADO

| Herramienta | Qué hace | Estado |
|-------------|----------|--------|
| `nocturno_activar` | Despliega Wichi efímero (Docker o modo local) para trabajo autónomo hasta 8 horas, notifica al terminar | ✅ Implementado |
| `nocturno_estado` | Consulta progreso de un despliegue nocturno | ✅ Implementado |
| `nocturno_listar` | Lista todos los despliegues nocturnos | ✅ Implementado |
| `nocturno_destruir` | Detiene y destruye un despliegue, libera recursos | ✅ Implementado |

**Detalles de implementación:**
- Máximo **500 pasos** por conversación nocturna (no 8 horas ilimitadas)
- **Compactación de contexto forzada** cuando se acerca al límite del modelo
- **Revisor escéptico siempre activado** durante el despliegue
- **Limpieza automática:** los despliegues se borran automáticamente después de 24 horas si terminan, fallan o se detienen
- **Notificación al terminar:** usa conectores MCP de integración (que están como mocks, por lo que la notificación real no se envía a servicios externos)
- **Configurable:** permite definir tarea, canal de notificación e integración de notificación

**Nota:** La clave de NVIDIA necesaria para el motor Wichinion durante el despliegue nocturno se almacena en `D:\Wichi\Colibri\datos\clave-wichinion.txt` y no está en el repositorio público por motivos de seguridad.

### 4.8 MCP y subagentes

**IMPORTANTE:** El comando `mcp_activar` **NO está en `HERRAMIENTAS`** del agente Wichinion. Es un comando especial del servidor que se ejecuta como parte del protocolo MCP, no como herramienta ejecutable del agente.

| Herramienta | Qué hace | Estado |
|-------------|----------|--------|
| `mcp_activar` | Activa un servidor MCP para usar sus herramientas | ⚠️ Comando especial, no herramienta del agente |
| `tarea` | Delega investigación a un subagente de solo lectura | ✅ Implementado |
| `tareas` | Lanza hasta 8 subagentes en paralelo (con `aislada: true` pueden editar en worktree propio) | ✅ Implementado |
| `skill` | Carga instrucciones de una skill por su id | ✅ Implementado |
| `revisar` | Pide a un revisor escéptico de solo lectura que juzgue el trabajo | ✅ Implementado |

### 4.9 Escritorio virtual (VM Linux, herramientas `pantalla_*`)

**IMPORTANTE:** Las herramientas de pantalla **NO están en `HERRAMIENTAS`** del agente Wichinion. Se ejecutan como un **servidor MCP remoto** (`D:\Wichi\pantalla\servidor\mcp-pantalla.mjs`) que se activa mediante el comando `mcp_activar pantalla`.

| Herramienta | Qué hace | Estado |
|-------------|----------|--------|
| `pantalla_captura` | Captura de pantalla de la VM | ✅ Implementado (servidor MCP) |
| `pantalla_leer_pagina` | Extrae todo el texto de una página web abierta | ✅ Implementado (servidor MCP) |
| `pantalla_escribir` | Escribe en un campo de la VM | ✅ Implementado (servidor MCP) |
| `pantalla_tecla` | Pulsa una tecla en la VM | ✅ Implementado (servidor MCP) |
| `pantalla_clic` | Clic en coordenadas de la VM | ✅ Implementado (servidor MCP) |
| `pantalla_zoom` | Zoom en texto pequeño | ✅ Implementado (servidor MCP) |
| `pantalla_esperar` / `pantalla_esperar_pagina` | Espera a que cambie algo o cargue una página | ✅ Implementado (servidor MCP) |
| `pantalla_pestana` | Gestiona pestañas del navegador en la VM | ✅ Implementado (servidor MCP) |
| `pantalla_instalar_aplicacion` | Instala una app del catálogo en la VM | ✅ Implementado (servidor MCP) |
| `pantalla_abrir_aplicacion` | Abre una app instalada en la VM | ✅ Implementado (servidor MCP) |
| `pantalla_catalogo_aplicaciones` | Lista apps disponibles en la VM | ✅ Implementado (servidor MCP) |
| `pantalla_mantener_tecla` | Mantiene teclas pulsadas (juegos, movimiento continuo) | ✅ Implementado (servidor MCP) |
| `pantalla_lote` | Varias acciones con una sola captura final | ✅ Implementado (servidor MCP) |
| `pantalla_leer_registro` | Lee FPS y errores de la VM | ✅ Implementado (servidor MCP) |

**Nota:** Para usar estas herramientas, el servidor MCP de pantalla debe estar ejecutándose y accesible en `127.0.0.1:8931` (puerto `8931`).

---

## 5. Agentes Base (perfil del servidor)

| Agente | Descripción | Permisos |
|--------|-------------|----------|
| `wichi` | Asistente general: lee, edita y ejecuta | Preguntar |
| `tutor` | Tutor de estudio y análisis (estadística, biología, redacción en español) | Preguntar (sin tarea/tareas) |
| `planificar` | Modo plan: investiga y propone plan, sin modificar nada | Solo lectura |
| `explorar` | Subagente de solo lectura para investigar | Solo lectura |
| `trabajador` | Subagente que edita en worktree aislado (git) | Preguntar (sin shell) |
| `revisor` | Revisa trabajo de otro agente, busca trampas | Solo lectura |
| `publicar` | Lleva cambios a rama, commit y pull request | Preguntar (sin write/edit) |

El usuario puede crear sus propios agentes encima de estos base, con herramientas permitidas/denegadas y conectores permitidos.

---

## 6. Sistema de Permisos y Seguridad

### 6.1 Modelo de permisos
- `permission.asked`: el cliente muestra «Una vez / Siempre / Rechazar»
- `permission.always`: se guarda solo comandos EXACTOS (nunca comodines)
- Modos de sesión: `plan` (solo lectura), `build` (pregunta lo no permitido), `auto` (ejecuta todo sin preguntar)
- `MOTOR_RECHAZAR`: categorías de permiso que se rechazan solas (edit, shell, mcp, webfetch, websearch, read, grep, glob)
- `MOTOR_DISABLE_TOOLS`: herramientas apagadas por el dueño

### 6.2 Protecciones de seguridad
- **Confinamiento de rutas:** los comandos no pueden tocar datos protegidos del motor
- **Bloqueo de secretos:** comandos que intentan leer `credentials.json`, `.git-credentials`, `/proc/*/environ`, `printenv`, etc. son bloqueados
- **Entorno limpio:** `cleanEnv()` para procesos hijos
- **Protección SSRF:** `webfetch` no accede a direcciones internas
- **Fuerza bruta:** bloqueo tras intentos fallidos de autenticación
- **Monitor de trampas:** detecta pruebas modificadas, borradas, mocks, datos falsos, pruebas saltadas, tokens fijados a mano
- **Afirmaciones sin respaldo:** detecta cuando el agente cita como salida algo que ninguna ejecución mostró
- **Revisor escéptico:** subagente de solo lectura que juzga el trabajo, busca trampas y cosas que faltan

### 6.3 Gestión de secretos
| Secreto | Dónde vive |
|---------|------------|
| Contraseña del servidor local | `docker\opencode-password.txt` |
| Contraseñas de Cowork | Panel de Render + `D:\Wichi\equipo\claves.json` (no subir) |
| Clave de NVIDIA | Servidor (credencial guardada) y `/root/.wichi/nvidia.key` para scripts |
| Token puente de Chrome | `tools\chrome-bridge\token.txt` y `opencode.json` |
| Almacén de cada cliente | Android: almacenamiento privado · PC: DPAPI/Llavero/libsecret · VS Code: SecretStorage |

---

## 7. Compactación de Contexto (v0.5.75)

Cuando la conversación se acerca al límite del modelo, lo **viejo se resume en una nota estructurada** en vez de descartarse:

- **Resumen jerárquico:** Objetivo, Decisiones, Estado, Archivos y datos, Pendiente
- **Extracción automática de entidades:** archivos, funciones, errores, puertos, comandos, URLs, decisiones, pendientes
- **Niveles de compresión:** L1 (resumen corto), L2 (detallado), L3 (transcripción)
- **Búsqueda en resúmenes archivados:** el agente puede consultar su propia memoria compactada
- **Poda destructiva de red de seguridad:** si el resumen falla, la poda por recorte sigue actuando
- **Umbral:** se compacta al 55% del límite de contexto del modelo (antes del 70% de poda destructiva)

---

## 8. API HTTP del Servidor

### 8.1 Sesiones
- `GET /api/session` — listar sesiones (paginación por cursor)
- `POST /api/session` — crear sesión (modelo, directorio, modo, permisos)
- `GET/DELETE /api/session/{id}` — obtener/borrar sesión
- `GET /api/session/active` — sesiones en ejecución
- `PATCH /api/session/{id}` — cambiar título, agente, modo, límite de tokens, rechazar, equipo, archivar
- `POST /api/session/{id}/prompt` — enviar mensaje al agente
- `POST /api/session/{id}/command` — enviar comando
- `POST /api/session/{id}/model` — cambiar modelo
- `POST /api/session/{id}/interrupt` — interrumpir ejecución

### 8.2 Mensajes y eventos
- `GET /api/session/{id}/message` — mensajes paginados (cursor)
- `GET /api/event` — SSE en tiempo real (execution.started, text.delta, tool.called, permission.asked, etc.)

### 8.3 Modelos y proveedores
- `GET /api/model` — lista de modelos
- `GET /api/provider` — proveedores disponibles
- `GET/POST /api/integration/nvidia` y `/connect/key` — configurar clave de NVIDIA

### 8.4 Conectores MCP
- `GET /api/mcp` — listar servidores MCP
- `PUT/DELETE /api/experimental/mcp/{nombre}` — agregar/quitar conector
- `POST …/connect` — conectar

### 8.5 Archivos
- `GET /api/fs/list` — listar carpeta
- `GET /api/fs/read/*` — leer archivo
- `POST /api/experimental/fs/write` — escribir archivo (hasta 64 MB)

### 8.6 Transferencia
- `GET /api/experimental/session/{id}/export` — exportar conversación
- `POST /api/experimental/session/import` — importar conversación

### 8.7 Consumo
- `GET /api/experimental/session/stats` — consumo de tokens (requiere milisegundos)

### 8.8 Extensiones propias de Wichinion (`/api/wichi/`)
- `GET/PUT /api/wichi/perfil` — perfil de cuenta (voz, personalidad, agentes, integraciones)
- `GET/PUT /api/wichi/conectores` — interruptores de conectores (navegador, pantalla)
- `GET/PUT/DELETE /api/wichi/integraciones` y `/api/wichi/integracion/{nombre}` — integraciones de terceros
- `POST/GET/DELETE /api/wichi/terminal/*` — terminales persistentes
- `POST/GET/DELETE /api/wichi/nocturno/*` — Wichi Nocturno (despliegue autónomo)
- `GET/POST/DELETE /api/wichi/memoria` — notas de memoria del servidor

---

## 9. Wichi Nocturno — Trabajo Autónomo Prolongado (v0.5.79)

Permite que Wichi trabaje de forma **totalmente autónoma durante hasta 8 horas** mientras el usuario duerme:

1. **Despliegue:** clona Wichinion a un contenedor Docker efímero o usa modo local (fallback si no hay socket de Docker)
2. **Transferencia de contexto:** la sesión actual (mensajes, resumen compactado, archivos del agente) se transfiere al contenedor
3. **Ejecución autónoma:** hasta 500 pasos, compactación de contexto forzada, revisor escéptico siempre encendido
4. **Notificación:** al terminar (o al llegar al tope), **no envía notificaciones externas** (no hay integraciones de terceros configuradas para usuarios comunes sin configuración compleja o pago).
5. **Autodestrucción:** el contenedor se borra tras 8 horas o al finalizar

**Endpoints:**
- `POST /api/wichi/nocturno/activar`
- `GET /api/wichi/nocturno/{sessionId}/estado`
- `GET /api/wichi/nocturno/listar`
- `DELETE /api/wichi/nocturno/{id}/destruir`

**⚠️ Limitación:** Wichi Nocturno requiere un entorno con socket de Docker accesible (PC local, VPS propio). **No funciona en Render/Cowork** porque Render no expone el socket de Docker, tiene 512 MB RAM compartido y el disco es efímero.

---

## 10. Equipo de Agentes (Modo Equipo)

Un **orquestador** lanza hasta 5 miembros en paralelo:
- Cada miembro tiene nombre, rol, tarea completa, zona de archivos propia (no se pisan), personalidad opcional, y escritorio virtual opcional (máximo 3)
- Los miembros **no se hablan entre sí**; todo pasa por el orquestador
- `equipo_lanzar`: crear y arrancar miembros (3 trabajando a la vez, otros en cola)
- `equipo_esperar`: esperar novedades, evaluar peticiones entre miembros con `equipo_responder`
- `equipo_enviar`: mandar instrucción nueva a un miembro
- `pedir_a_equipo`: miembro pide algo a otro o al orquestador
- Límites: 5 miembros, 3 concurrentes, tope de rondas de mediación, tope de tokens del equipo (600,000 por defecto)

---

## 11. Base de Proyectos y Bóveda (Obsidian)

- **Base de proyectos:** archivos Markdown normales con frontmatter (wikilinks, etiquetas, Entidades/Dataview compatibles)
  - `<bóveda>/Proyectos/<Nombre>/Estado.md`, `Pendientes.md`, `Decisiones/NNN-titulo.md`, `Bitacora/AAAA-MM-DD.md`
  - Cada escritura es un commit de git en la bóveda (deshacible)
  - Notas con `confidencial: true` no las ve el agente
- **Bóveda de Obsidian:** `Memoria` (notas con formato fijo), `Diario`, `chats`, `skills`, `listproyects`, `conocimiento`
- **Memoria del servidor:** notas persistentes entre conversaciones (como Knowledge de Devin)

---

## 12. Escritorio Virtual (VM Linux)

- VM Linux aislada (1280×800) con Firefox y terminal
- El agente ve por capturas y maneja con ratón y teclado
- Máximo 3 pestañas, 2 capturas recientes en contexto
- No puede descargar ni instalar nada fuera del catálogo
- `pantalla_leer_pagina` extrae texto completo de páginas (no depende de OCR)

---

## 13. Capacidades por Cliente (Matriz Comparativa)

| Capacidad | Móvil (Android) | PC (C# + Avalonia) | VS Code |
|-----------|-----------------|--------------------|---------|
| Chat con agente | ✅ | ✅ | ✅ |
| Múltiples servidores | ✅ | ✅ | ✅ |
| Historial compartido | ✅ (respaldo local) | ✅ (respaldo local) | ✅ (todos los servidores) |
| Consumo de tokens | ✅ | ✅ | ✅ |
| Archivos del agente | ✅ | ✅ | ✅ |
| Conectores MCP | ✅ | ✅ | ✅ |
| Integraciones de terceros | ❌ (ninguna disponible sin configuración compleja o pago) | ❌ (ninguna disponible sin configuración compleja o pago) | ❌ (ninguna disponible sin configuración compleja o pago) |
| Terminal persistente | ❌ (solo servidor) | ❌ (solo servidor) | ❌ (solo servidor) |
| Wichi Nocturno | ❌ (solo servidor) | ❌ (solo servidor) | ❌ (solo servidor) |
| Escritorio virtual (VM) | ❌ | ✅ (Mi PC) | ❌ |
| Acciones por voz del teléfono | ✅ | ❌ | ❌ |
| Contexto del editor (archivo/selección) | ❌ | ❌ | ✅ |
| Dictado por voz | ✅ | ❌ | ❌ |
| QR de conexión | ✅ | ❌ | ❌ |
| Notificaciones de escritorio | ❌ | ✅ | ❌ |
| Actualización desde GitHub | ✅ | ✅ | ✅ (.vsix) |

---

## 14. Flujos de Trabajo Completos

### 14.1 Desarrollo de software
1. Usuario pide: «crea una API REST con endpoint de usuarios»
2. Wichi explora el proyecto (read, glob, grep)
3. Crea un plan (todo) y pregunta al usuario (modo plan)
4. Usuario aprueba → Wichi escribe código (write, edit)
5. Wichi compila y corre pruebas (shell, verificar)
6. Si falla, el monitor de trampas y el revisor escéptico detectan el error
7. Wichi corrige hasta que todo pase
8. Wichi publica en rama y PR (agente `publicar`, con permiso del usuario)

### 14.2 Análisis de datos
1. Usuario sube CSV/Excel
2. Wichi usa ALU para aritmética exacta (no falla en cuentas)
3. Wichi analiza con skill `analista-de-datos` si está disponible
4. Wichi guarda gráficas y documentos en `entregas/`
5. Wichi resume en 2-3 frases sin jerga técnica

### 14.3 Trabajo autónomo nocturno
1. Usuario activa `nocturno_activar` con tarea y canal de notificación
2. Wichi despliega contenedor efímero (o modo local)
3. Wichi trabaja autónomamente hasta 8 horas
4. Wichi notifica al finalizar **vía integración de terceros** (no hay integraciones de terceros configuradas para usuarios comunes sin configuración compleja o pago).
5. Usuario revisa archivos entregados y recibos

---

## 15. Limitaciones Conocidas

- **Solo proveedor NVIDIA** (o Colibri/MLX local en macOS)
- **Un solo agente** (`build`), sin subagentes persistentes más allá de `tarea`/`tareas`
- **Compactación por recorte** como red de seguridad (resumen es lo primario)
- **`websearch` usa DuckDuckGo**
- **No hay terminal persistente nativa en el motor anterior** (añadida en v0.5.75)
- **Render/Cowork:** disco efímero (se pierden conversaciones al reiniciar), 512 MB RAM, se duerme a los 15 min sin tráfico
- **WhatsApp normal (no Business):** no hay API oficial de envío automático; solo enlace `wa.me/` para abrir chat en el teléfono

---

## 16. Versiones y Publicación

| Componente | Versión | Formato |
|------------|---------|---------|
| App móvil Android | 0.5.79 | `app-debug.apk` |
| Wichi para PC | 0.5.79 | `Wichi-win-x64.zip` (.NET 8 portátil) |
| Extensión VS Code | 0.2.2 | `.vsix` |
| Wichinion (motor) | 0.5.79 | `Wichi-win-x64.zip` (incluye motor Wichinion) |
| Wichi para macOS | 0.5.79 | `Wichi-macOS.tar.gz` (MLX, generado por GitHub Actions) |

**Publicación:** Release en GitHub con tag `vX.Y.Z` y assets `app-debug.apk` + `Wichi-win-x64.zip`. El `.tar.gz` de macOS se genera automáticamente por GitHub Actions.

---

## 17. Repositorio y Licencia

- **Repositorio:** `https://github.com/diegovelandiabarajas1-lang/wichi`
- **Rama:** `main`
- **Contacto:** diegovelandiabarajas1-lang

---

*Documento generado a partir del análisis exhaustivo del código fuente de Wichi (motor Wichinion, clientes móvil/PC/VS Code, documentación y configuración). Última actualización: v0.5.79.*