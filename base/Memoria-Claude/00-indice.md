---
name: memoria-claude-indice
description: Índice de las memorias de Claude (proyecto Diego), exportadas el 22-nov-2026
---

# Memorias de Claude

- [[asistente-ide-inferencia]] — Decisiones de Diego sobre el asistente de Ñ en el IDE (chat, no autocompletado) y dónde servir la inferencia; restricciones: nada local, escalable, sin tarjeta.
- [[biblioteca-aot-estado]] — Qué biblioteca de Ñ ya corre en el ejecutable AOT (6 nov 2026) y qué falta; Diego quiere borrar el punto «Biblioteca» del README cuando esté todo.
- [[boveda-obsidian]] — La memoria compartida vive en la bóveda de Obsidian D:\ProyectoPersonal (Memoria/ y Diario/); en OpenCode se ve como /boveda
- [[conocimiento-externalizado]] — Todo lo aprendido sobre el AOT/nivel tipado/benchmarks de Ñ está en D:\ProyectoPersonal\conocimiento\n (00–09); léelo antes de seguir el trabajo.
- [[contexto-proyecto-n]] — El contexto completo del proyecto Ñ (lenguaje de Diego) vive en D:\ProyectoPersonal\listproyects\n\ContextoD
- [[curso-cuda-estado]] — Curso de CUDA en D:\\Inteligente\\curso-cuda — 205 lecciones planeadas, 18 escritas y verificadas en T4; página curso-cuda.html con tutor en ventanita; qué falta
- [[dos-sesiones-cowork-y-code]] — Diego alterna Claude Code (PC encendido), Cowork (VM, PC apagado) y a veces Antigravity; todo cambio debe quedar en ContextoD/trabajo-en-curso, que es la única memoria compartida (los chats se pierden)
- [[enviar-apk-por-whatsapp]] — «Envíamelo al celular» = mandar el APK por WhatsApp al chat de Diego consigo mismo (@velandia57391, con la @); receta que funciona en WhatsApp de escritorio.
- [[formato-de-horas]] — Diego quiere las horas en formato de 12 horas con a.m./p.m. y las duraciones en la unidad más cómoda (horas, minutos o segundos)
- [[kaggle-n-verificacion]] — Cómo verificar Ñ/C1EÑ en Kaggle desde el PC de Diego (CLI, dataset n-motor-exp, kernels etapas-n4-en-las-t4 para GPU y a1-ejecutable-con-tipos-linux para CPU/Linux)
- [[kaggle-nucleo-suite]] — Kaggle para el mod Nucleo (Minecraft): dataset nucleo-forge-suite y kernel CPU nucleo-suite-de-pruebas-en-cpu-linux que corre la parte de la suite que no depende de la GPU
- [[lanzador-de-diego-versiones]] — Dónde juega Diego de verdad — CurseForge, instancia «Survival Chido» 1.20.1 FABRIC con Sodium y 8 GB asignados; el mod Nucleo es Forge y no carga ahí
- [[motor-oficial-aot-y-ramas-github]] — Decisión de Diego (6 nov 2026) — el motor oficial de Ñ es el AOT; JIT y navegador son secundarios. Cómo está el repo en GitHub y cómo subir sin mezclar sesiones.
- [[n-tres-carpetas-worktree]] — Las tres ramas del Motor Ñ viven en D:\Motor-N (C1EN, LTS, experimentar), worktrees de D:\ProyectosJS; creado 19-nov-2026
- [[nucleo-forge-objetivo-mundo-14gb]] — Mod Forge «nucleo» (D:\\Inteligente\\nucleo-forge): el objetivo real de Diego es poder jugar un mundo que consume ~8 GB de RAM (modpack pesado con muchos mods) en su i3 con gráficos integrados; quiere trasladar el máximo de cálculo/render a código nativo sacrificando muy poca paridad.
- [[paquete-para-amigo]] — Zip portátil Windows x64 con OpenCode 2.3.0 + puente de Chrome + pasarela NIM + Node 18, para pasar a un amigo; construido el 16 nov 2026
- [[pasarela-nim]] — Pasarela NIM en D:\\ProyectNona\\tools\\nim-gateway (puerto 8780); OpenCode del contenedor pasa por ella; fallbacks, tiempos y limpieza de razonamiento
- [[pc-se-sobrecalienta-con-gradle]] — El PC de Diego (i3 11ª gen, 16 GB) llegó al 99 % de RAM y 89 % de CPU con la compilación de Gradle/ForgeGradle en paralelo con otra tarea; tuvo que interrumpir la sesión.
- [[pc-sin-gcc]] — Windows no tiene gcc, pero el WSL Ubuntu SÍ (gcc 15.2 desde el 4-nov-2026); el WSL no tiene node ni koffi. Cómo verificar C/CUDA de C1EÑ con el arnés de verif-c.
- [[pocos-agentes-en-paralelo]] — No lanzar muchos subagentes a la vez ni varios Chromium: el PC de Diego se traba (lag, ratón sin respuesta) y la sesión se corta.
- [[proyectnona-reorganizada]] — D:\ProyectNona se dividió el 19-nov-2026 en OpenCode\ (configuración) y Proyectos\ (proyectos); el contenedor monta /workspace en OpenCode y /workspace/proyectos en Proyectos.
- [[puente-opencode-chrome]] — Puente MCP OpenCode (Docker) <-> Chrome del host, en D:\\ProyectNona\\tools\\chrome-bridge; 26 herramientas browser_*, funcionando
- [[sin-coautor-claude]] — Diego no quiere la línea «Co-Authored-By: Claude …» en los commits de sus repos (GitHub la pinta como coautor); los commits salen solo con su identidad
- [[subagentes-con-nvidia-nim]] — Diego no quiere que lance agentes de Anthropic; «subagentes» significa usar su API de NVIDIA NIM con generar_lote_nim.py, y desde el 1-nov el juez corre en Kaggle sin GPU (cuaderno n-nim-corpus)
- [[wichi-alu]] — ALU simulada de Wichi: herramientas MCP (suma, resta, multiplicación, división, raíz cuadrada, logaritmo, módulo, comparación; perl, 15 decimales, hasta 128); dónde está y cómo se probó.
- [[wichi-carpeta]] — Dónde está cada parte de Wichi desde el 18-nov-2026 (todo en D:\Wichi)
- [[wichi-escritorio]] — App de escritorio de Wichi (C#/Avalonia 11, net8) en D:\Wichi\escritorio: qué hace, dónde está, qué falta probar.
- [[wichi-macos-mlx]] — Paquete macOS de Wichi (D:\Wichi\Distribución) ahora con MLX en vez de Colibri; cómo reconstruirlo y qué no se ha probado
- [[wichi-motor]] — Motor de Wichi (servidor propio compatible con OpenCode 2.x) en D:\\Wichi\\motor; etapas 0-3 hechas, Docker local en :4097, falta probar clientes reales y Render
- [[wichi-pwa-ios]] — PWA de Wichi para iPhone en D:\Wichi\pwa (v0.6.0, HTML/JS sin compilar), con el diseño y las funciones del APK 0.5.30; publicada en GitHub Pages con git (clonar rama gh-pages, copiar, commit, push); falta abrir CORS en los servidores y probarla en un iPhone real
- [[wichi-vscode]] — Extensión de VS Code de Wichi en D:\Wichi\vscode (v0.2.2): chat lateral, Docker local/Cowork; falta probarla dentro de VS Code.
- [[wichinion-render-prueba]] — Wichinion corre en Render (servicio wichinion-prueba) en paralelo al Cowork de OpenCode; repo wichinion-render; falta probarlo con clientes reales

**Proyecto Diego (del zip de Descargas, 22-nov-2026):** [[Diego/00-indice-diego]]
