---
name: n-tres-carpetas-worktree
description: Las tres ramas del Motor Ñ viven en D:\Motor-N (C1EN, LTS, experimentar), worktrees de D:\ProyectosJS; creado 19-nov-2026
metadata:
  type: project
---

`D:\Motor-N\C1EN` = rama `c1en`; `D:\Motor-N\LTS` = rama `main` (local 3 commits tras origin); `D:\Motor-N\experimentar` = junction a `D:\ProyectosJS` (rama `motor-exp`, árbol sucio con 119 rutas, no se movió). Todas del mismo repo (`git worktree list`).

**Why:** Diego quería cada rama en su carpeta; una rama no puede estar sacada en dos worktrees y el árbol de motor-exp tiene trabajo sin commit. Respaldo en `D:\ProyectoPersonal\respaldos\n-antes-de-worktrees-2026-11-19`.

**How to apply:** tocar main/c1en desde sus carpetas, no cambiar de rama en ProyectosJS. Worktrees sin node_modules. Nota: ContextoD/trabajo-en-curso/2026-11-19-tres-carpetas-worktree. Ver [[motor-oficial-aot-y-ramas-github]].
