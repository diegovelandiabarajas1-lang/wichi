---
name: motor-oficial-aot-y-ramas-github
description: Decisión de Diego (6 nov 2026) — el motor oficial de Ñ es el AOT; JIT y navegador son secundarios. Cómo está el repo en GitHub y cómo subir sin mezclar sesiones.
metadata:
  type: project
---

Diego decidió (6 nov 2026) que el **motor oficial de Ñ es el AOT** (Ñ → C → ejecutable) y que el **JIT y el navegador son secundarios**. Quedó escrito en README.md y LEEME.md de las ramas `main` y `motor-exp` (commits fd20f3a y ff8362f/2d521e6).

**Repo** `diegovelandiabarajas1-lang/Espanol-Like`: `main` (LTS, sin motor-exp; es lo que se ve al abrir GitHub), `motor-exp` (aquí vive el AOT; es la rama de trabajo en D:\ProyectosJS) y `c1en`.

**Why:** el árbol de trabajo mezcla cambios de varias sesiones (Cowork, Python, NEÑ, el LTS motor/): ~115 archivos sin subir que NO son del AOT. Subirlo todo habría publicado trabajo ajeno y enlaces rotos (p. ej. docs/CAMBIOS-4.2.md).

**How to apply:** subir solo lo propio: `git add` de rutas concretas, y para archivos mezclados (todas.js, LEEME.md) un parche con `git apply --cached` de mis hunks. Antes de subir, exportar el índice (`git checkout-index -a --prefix=…`) y correr las suites del AOT ahí. Para tocar `main` usar `git worktree add` (nunca cambiar de rama en D:\ProyectosJS con ese árbol sucio). Sin línea Co-Authored-By ([[sin-coautor-claude]]). El README debe ser honesto: el AOT lleva 295 de 1166 nombres de biblioteca y no cubre generadores/asíncronas/hilos; el JIT cubre todo. Ver [[contexto-proyecto-n]] y `D:\ProyectoPersonal\conocimiento\n\07-hoja-de-ruta.md`.
