---
name: boveda-obsidian
description: La memoria compartida vive en la bóveda de Obsidian D:\ProyectoPersonal (Memoria/ y Diario/); en OpenCode se ve como /boveda
metadata:
  type: project
---

Desde el 16-nov-2026 la información se guarda en una bóveda de Obsidian: `D:\ProyectoPersonal`. Notas de memoria en
`Memoria/` (una por hecho), una nota por sesión en `Diario/`, índice en `Memoria/00-indice.md`.

**Why:** Diego necesita que OpenCode lo sirva en lugar de Claude desde el 26-nov-2026; los archivos `.md` los leen y escriben ambos.

**How to apply:** en el contenedor de OpenCode solo se montan `Memoria`, `Diario`, `ContextoD` y `conocimiento` como `/boveda/...`
(la clave de NVIDIA en `clavenim` queda fuera). Si `/boveda` no existe, falta recrear el contenedor con `docker/crear-contenedor.ps1`.
Relacionado: [[puente-opencode-chrome]], [[pasarela-nim]], [[dos-sesiones-cowork-y-code]].