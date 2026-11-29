# Hoja de ruta del Wichinion

Objetivo: que Wichinion sea el motor de Wichi (APK, Wichi para PC y extensión de VS Code) en lugar de OpenCode 2.x, el servidor
de terceros que se usaba antes: los clientes solo cambian la dirección del servidor. Wichinion corre en el puerto 4097.
Fecha que motiva esto: Claude deja de usarse el 26-nov-2026.

Estados: ✅ hecha y probada · 🟡 parcial · ⬜ pendiente (necesita decisión o permiso de Diego).

## Etapa 0 — Esqueleto ✅ (19-nov-2026)
Servidor HTTP sin dependencias, auth Basic, `/api/info`, sesiones en disco (JSON atómico), SSE con latido, cursores del protocolo heredado de OpenCode 2.x.

## Etapa 1 — Chat real ✅ (19-nov-2026)
`prompt` con streaming (texto, razonamiento), mensajes con la forma del protocolo heredado (tokens, caché, costo), `interrupt`, `model`,
cola de prompts, `connect/key`, título automático (sus tokens se suman a la sesión), mensaje `idle` con error.

## Etapa 2 — Herramientas con permisos ✅ (19-nov-2026)
`read`, `write`, `edit`, `shell`, `glob`, `grep`, `webfetch`, `websearch` con permisos `once/always/reject`, reglas por sesión,
`permission/saved`, eventos `permission.*` y `session.tool.*`, partes `tool` con la forma del protocolo heredado. Confinamiento de rutas,
secretos, entorno limpio, SSRF. Probado con modelo falso (31 pruebas), con el cliente de VS Code y con **modelos reales** (agente que
arregla un bug en 3 s).

## Etapa 3 — Contexto y extensiones ✅ (19-nov-2026)
`AGENTS.md`/`CLAUDE.md`, `.opencode/commands` y `.opencode/skills` (formato heredado compatible),
herramienta `skill`, `POST …/command`, comandos `init` y `review`, cliente MCP **local (stdio)** y **remoto (HTTP JSON/SSE)** con
herramientas disponibles para el agente, `fs/*`, `export`/`import` (ida y vuelta entre dos Motores), `session/stats`.
✅ MCP reales conectados y probados con el modelo: `alu` (perl) y `navegador` (puente de Chrome). La imagen Docker ahora incluye `perl`; el script de la ALU está copiado en `workspace-docker/herramientas`.

## Etapa 4 — Batería de compatibilidad 🟡
✅ `bench/compat.mjs`: mismas peticiones a OpenCode 2.x real (referencia histórica) y al Motor, compara formas de respuesta y eventos: **29/29**.
✅ Cliente real de la extensión (`test/humo-vscode.mjs`) contra el Motor y contra el contenedor.
⬜ Probar con los clientes **de verdad**: la extensión instalada en VS Code, el APK (emulador) y Wichi para PC apuntando a
`http://<PC>:4097`. Requiere tocar solo la configuración de dirección en cada app (no su código); lo hace Diego o con su permiso.
⬜ Comparar también contra el Cowork de Render (hoy solo se comparó con el OpenCode 2.x del Docker local, referencia histórica).

## Etapa 5 — Despliegue 🟡
✅ `Dockerfile` (alpine, no-root, raíz de solo lectura) y contenedor local `wichi-motor` en `127.0.0.1:4097`.
⬜ Servicio **Render nuevo** (no `opencode-movil` ni `cerby-carros`): plan gratuito, 512 MB; hay que decidir: repositorio de
GitHub (nuevo), variables `MOTOR_PASSWORD`, `NVIDIA_API_KEY`, `MOTOR_TRUST_PROXY=1`, `MOTOR_NIM_BASE=https://integrate.api.nvidia.com/v1`,
`MOTOR_FALLBACK_MODELS`, y el guardián anti-sueño y restauración de conversaciones que ya usa la app móvil. **No se hará sin tu confirmación.**
⬜ Persistencia en Render (disco efímero): copia de respaldo de `data/` hacia un almacén externo o restauración desde la app.

## Etapa 5b — Endurecimiento de seguridad ✅ (19-nov-2026, v0.3)
Política de shell (segmentos, denegaciones duras, modo estricto, «siempre» exacto), contenido externo no confiable + sesión manchada, archivos de configuración protegidos,
bóveda AES-256-GCM (credenciales, MCP y, opcional, conversaciones), hash scrypt y contraseña mínima, auditoría encadenada con HMAC y verificador, postura consultable,
fuzzing (halló 2 fallos reales, corregidos), análisis estático automático, imagen Docker fijada por huella. Detalle y límites en `SEGURIDAD.md`.
⬜ Pendiente de seguridad: sandbox del sistema operativo para `shell` dentro del contenedor (requiere un sidecar sin red o gVisor/Firecracker), cierre de la carrera TOCTOU en rutas, auditoría externa.

## Etapa 6 — Mejoras sobre el protocolo heredado (en curso)
Hecho: ~14× menos tokens por pregunta, ~3× menos RAM, reintentos y modelos de respaldo propios, poda de contexto,
límites de recursos, bloqueo por fuerza bruta, banco de pruebas de seguridad.
Pendiente, por prioridad:
1. Compactación por resumen con el modelo (hoy es recorte) y `compact`/`fork`/`revert` de la API.
2. Subagentes (herramienta `task`) y un agente `plan` de solo lectura.
3. Más proveedores (OpenRouter, Google) y `variant` de razonamiento; adjuntos (imágenes/PDF).
4. Herramienta `apply_patch`/diff en la parte `tool` (`metadata.diff`) para que los clientes muestren cambios.
5. Terminal persistente (PTY) y `session/{id}/shell`.
6. Más pruebas con modelos grandes y tareas largas (ver `BENCHMARKS.md`, «Qué falta medir»).

## Cambio de dirección (cuando Diego lo decida)
1. Elegir cliente(s) y probar en uno primero. 2. Exportar conversaciones de OpenCode 2.x (`export`) e importarlas al Motor
(`import`; **ya probado con 12 conversaciones reales** de OpenCode 2.x, incluidos los mensajes `model-switched`, `synthetic` y `system`, y continuando una con el modelo). 3. Cambiar la dirección en el cliente. 4. Plan de vuelta (histórico): volver a poner la dirección del servidor anterior
(los datos de cada servidor son independientes).

- v0.3.3 (21-nov-2026): MOTOR_DISABLE_TOOLS, MOTOR_FORCE_FIRST_TOOL, MCP con rutas relativas y aviso si falla, calentamiento con streaming. Colibri: kernel de atención por grupos GQA con AVX-512 (parche propio, ~15 % más rápido a 1 k de contexto; Q36_ATTN_OLD=1 lo apaga). La ALU de D:\Wichi\Colibri	rabajo tiene `alu_evaluar` y modo compacto (ALU_COMPACTO=1); no se subió a la ALU compartida.
- v0.3.2 (20-nov-2026): modo Colibri (MOTOR_BACKEND=colibri, sin NVIDIA), MCP desde opencode.json/.opencode/opencode.json, host 127.0.0.1 si la clave viene de archivo, carpetas creadas al arrancar. Probado contra un Colibri falso (formato de coli serve); falta probar con Colibri+Metal real en Mac.
- v0.3.1 (20-nov-2026): reduccion de contexto (src/contexto.js: MCP a demanda, esquemas compactos, historial recortado). Tarea simulador: 145.818 tokens de entrada vs 348.169 en OpenCode 2.x (referencia histórica, -58 %). Contenedor wichi-motor:0.3.1 reconstruido. Pendiente: servicio Render nuevo (no creado), repetir benchmark x5. Tras reiniciar: arrancar pasarela :8780 y puente :8765 a mano.
