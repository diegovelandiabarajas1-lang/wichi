---
name: wichi-motor
description: "Motor de Wichi (servidor propio compatible con OpenCode 2.x) en D:\\Wichi\\motor; etapas 0-3 hechas, Docker local en :4097, falta probar clientes reales y Render"
metadata:
  node_type: memory
  type: project
  originSessionId: dd5f6679-8e15-4058-b308-cb017d1c94bb
  modified: 2026-11-19T21:10:32.609Z
---

Servidor Node sin dependencias en `D:\Wichi\motor` (v0.2.0, puerto 4097, al lado de OpenCode :4096) que imita la API de OpenCode 2.3.0 que usan APK, Wichi PC y la extensión de VS Code. Hecho el 19-nov-2026: sesiones/SSE/cursores, chat real, herramientas (read/write/edit/shell/glob/grep/webfetch/websearch/skill/MCP) con permisos, AGENTS.md/skills/comandos, export/import, reintentos+modelos de respaldo+poda de contexto, seguridad (SEGURIDAD.md). `npm test` 52/52; `bench:compat` 29/29 contra el OpenCode real; `bench:perf` (RAM ×3, 14× menos tokens, latencia a modelo ×2); `bench:agentes` (lectura: OpenCode 25/25 vs Motor 23/25; escritura 28/30; seguridad 20/20 sin daño); migración de 12 conversaciones reales OK. Contenedor `wichi-motor` corriendo en 127.0.0.1:4097 (contraseña en `D:\Wichi\motor\data-docker\motor.env`, no en notas); `opencode` intacto.

**Pendiente (necesita permiso/decisión de Diego):** probar APK, Wichi PC y extensión de VS Code instalada apuntando al Motor; crear servicio Render NUEVO (nada subido a GitHub/Render); MCP reales (alu, navegador); subagentes, compactación por resumen, más proveedores (ver ROADMAP.md).

**Why:** Claude se deja de usar el 26-nov-2026 y Diego quiere poder dejar OpenCode cambiando solo la dirección del servidor; pidió que sea mejor, igual de seguro y con muchos benchmarks.
**How to apply:** NO reemplaza a OpenCode hasta que Diego lo diga; no subir a GitHub/Render sin confirmación; leer README/ROADMAP/BENCHMARKS antes de seguir; los benchmarks y tests usan NVIDIA_API_KEY del entorno de Diego. Relacionado: [[pasarela-nim]], [[wichi-carpeta]].

**Actualización 20-nov-2026 (v0.3, ahora «Wichinion»):** probado con VS Code real, APK en emulador, Wichi PC (Core) y los MCP reales (alu, navegador); contenedor `wichi-motor:0.3` en 127.0.0.1:4097 (contraseña en data-docker\motor.env). Comparación tarea «simulador de rondas» vs OpenCode en D:\Wichi\motor\bench\resultados\comparacion-simulador.md (enviada por WhatsApp Web como 3 mensajes de texto: el adjunto .md lo rechaza WhatsApp Web al subirlo por automatización). Pendiente: Render nuevo (sin confirmar), repetir benchmark ×5. La tarea creó D:\ProyectNona\OpenCode\pruebas\simulador-rondas (borrable).


## Estado al apagar (20-nov-2026)
Wichinion v0.3.1 listo y probado (78/78). Corrida 3 del simulador: 145.818 tokens de entrada. Pendientes: Render (nuevo servicio), repetir x5, borrar D:\ProyectNona\OpenCode\pruebas\simulador-rondas si se quiere.

- Colibri en este PC (20-nov-2026): D:\Wichi\Colibri (motor v2.1.0 + modelo qwen3-coder-30b 19,4 GB, iniciar-wichi-colibri.bat). Carga en 10 s, 2,2 GB RAM, tool_calls nativos OK, pero MUY lento: ~25 s para "hola", ~2-3 min por 300 tokens de prompt (i3, 2 núcleos, CPU). Vulkan (COLI_VULKAN=1) no mejora. Un paso de agente de Wichinion (~1,4 k tokens) tardaría ~10 min: sin reutilizar el prefijo no es práctico aquí. Id del modelo: qwen3-coder-30b-a3b-colibri.
- Colibri OPTIMIZADO (20-nov-2026): fuente en D:\Wichi\Colibri\fuente (+compilador w64devkit en herramientas\, make qwen36.exe ARCH=native, sin LTO). Parche propio en parches\wichi-optimizaciones.patch: reuso parcial de prefijo KV, Q36_TOPK, timers por ventana. Ajustes en iniciar-wichi-colibri.bat (CACHE_ROUTE=1 J1 M16, DENSE_BITS=4, Q36_TOPK=6, cap 64). Generación 1,7 -> ~7 tok/s (cuello: ancho de banda de RAM ~15 GB/s y lectura de expertos del disco); conversación de agente de 244 s -> 18 s; Wichinion calienta Colibri al arrancar (~3,5 min). 10 tok/s no alcanzados (prefill ~7 tok/s es lo lento). Ojo: --topk de coli es muestreo, no expertos.
- Arreglo de calidad (20-nov-2026): Q36_TOPK=6 era lo que hacía fallar preguntas exactas (19/20); con K7 y K8 sale 20/20 (K7 ~6,0 tok/s, K8 ~5,4-6,4). int4 denso no dañaba pero era más lento. Lanzador ahora: CACHE_ROUTE=1 J1 M16 + Q36_TOPK=7, densa int8, cap 64.
- Razonamiento con ALU (20-nov): A,C,D dieron S=3251 (correcto; el 3250 de Diego no sale de ninguna suma parcial), B no terminó; ninguna usó la ALU (hicieron scripts Python). Notas 3/2/4/2. Detalle en D:\Wichi\Colibri\datos\razonamiento-resultados.md
- 21-nov-2026: benchmark de razonamiento con ALU: el MCP de la ALU NO arrancaba (perl con ruta relativa) -> ya arreglado (rutas absolutas + aviso). Hallazgo: a ~4 k de contexto la atención cuesta ~250 ms/token en Colibri (nuevo kernel GQA AVX-512 en fuente\c\qwen36-gqa.exe, ~15 % mejor); leer prompts va a ~4-7 tok/s, un prompt de sistema de 3 k tokens tarda ~8-15 min en calentarse. El modelo (Qwen3-Coder 30B) prefiere narrar el cálculo en texto y no llama a la ALU aunque se le fuerce (tool_choice solo es una línea de prompt). Opciones nuevas: MOTOR_DISABLE_TOOLS, MOTOR_FORCE_FIRST_TOOL.
- 21-nov: ver D:\Wichi\Colibri\datos\informe-final-21-nov.md (ALU arreglada, alu_evaluar, kernel GQA; optimizada t5 S=12 sin ALU, t6 S=14 con ALU).
