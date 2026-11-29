---
name: proyectnona-reorganizada
description: D:\ProyectNona se dividió el 19-nov-2026 en OpenCode\ (configuración) y Proyectos\ (proyectos); el contenedor monta /workspace en OpenCode y /workspace/proyectos en Proyectos.
metadata:
  type: project
---

`D:\ProyectNona\OpenCode` = configuración y herramientas del OpenCode local (`opencode.json`, `AGENTS.md`, `.opencode`, `docker`, `tools` con chrome-bridge y nim-gateway, `herramientas` con la ALU, `capturas`, `pruebas-modelos`, `paquete` y el zip para amigo, `iniciar-opencode.bat`, `respaldos`). `D:\ProyectNona\Proyectos` = `WordReaderApp` (el Lector Universal Avalonia), `web`, `php-app`, `Python-GYM`, `examples`, `appweb`, `motorñ`.

**Why:** Diego pidió separar proyectos de configuración (19-nov-2026). El registro de lo movido está en `OpenCode\respaldos\reorganizacion-2026-11-19.txt`.

**How to apply:** el contenedor `opencode` se recreó con `OpenCode\docker\crear-contenedor.ps1` (`/workspace` = OpenCode, `/workspace/proyectos` = Proyectos; el historial se conservó). Rutas dentro del contenedor no cambian (`/workspace/docker`, `/workspace/herramientas`…). `iniciar-opencode.bat` ya usa `OpenCode\tools`. La carpeta vieja `D:\ProyectNona\opencode-movil` sigue vacía y bloqueada por un proceso. Ver [[wichi-carpeta]].
