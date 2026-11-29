---
name: "codeblocks-pro"
description: "CodeBlocks Pro (D:\\Bloques) — juego educativo de programación por bloques, con constructor de niveles y modo tortuga. Leer antes de tocar el intérprete, la estructura o los modos."
---

# Qué es
- está en `D:\Bloques\codeblocks-pro`; `D:\Bloques` no contiene nada más
- juego de programación por bloques: 5 cursos × 12 niveles, un robot que llega a un objetivo
- React 19 + TypeScript + Vite + zustand + Supabase, estilos SCSS Modules
- desde sept-2026 tiene tres modos: cursos, constructor de niveles y tortuga

# Estructura (documentada en docs/ESTRUCTURA.md)
- `src/domain/` reglas sin React · `src/data/` mapas y cursos · `src/services/` Supabase
- `src/stores/` zustand · `src/components/` reutilizable · `src/features/` pantallas
- regla: las dependencias van de features hacia domain, nunca al revés
- corrió `reorganizar.ps1`: la estructura vieja está en `_archivo/`

# Piezas clave
- `domain/nivel.ts` — `NivelActivo`: un nivel venga de un curso, del editor o de la tortuga
- `data/mapas/index.ts` — `resolverNivelDeCurso`, única fuente curso→mapa
- `domain/generarJS.ts` — función pura bloques→JavaScript; el código se LEE, no se ejecuta
- `domain/tortuga/` — ejecutor propio, lienzo libre; `paleta.ts` describe los parámetros de cada bloque
- el tamaño del tablero vive en `ExecutionContext` y en las props de `Board`; `GRID_SIZE` solo es el valor por defecto
- los muros dependen de si hay rejilla, no del número de curso

# Decisiones
- aprobó la propuesta de dos modos y el diseño de 20 bloques para la tortuga
- dijo que NO partiera `App.tsx` todavía
- la fase 4 (compartir niveles por Supabase) NO se hace sin su aprobación: toca la base de datos
- la tortuga tiene ejecutor propio, no comparte el de la rejilla (razones en `domain/tortuga/tipos.ts`)
- compartir niveles va por archivo JSON, no por la nube
- decidió **rehacer CodeBlocks en Ñ** (26-oct-2026): React 19/Vite/zustand/Supabase/SCSS le parecen demasiadas librerías volátiles, y sería una gran demostración de Ñ; orden que fijó: primero arrastrar y soltar en motor-exp de [[espanol-like]], después CodeBlocks en Ñ (empezando por la tortuga)
- pidió el port **completo** («todo, pero todo») a Ñ y entregó el `src/` + `docs/` para hacerlo (26-oct-2026); la versión en Ñ (carpeta `codeblocks-n`: `codeblocks.esl` + `lib/`, `codeblocks-solo.html` de doble clic, sin chat ni nube) corre sobre P6 de motor-exp
- pidió que en la versión en Ñ los perfiles se guarden en Supabase (27-oct-2026); hecho con código de clase vía `lib/nube.esl`, falta probarlo contra su base real
- en la versión en Ñ quiere bloques como fichas cuadradas (no líneas), el robot cambiado por un tanque dibujado, y emojis solo en botones y mensajes pedagógicos

FINAL WRITE

# Pendiente
- los JSON de `src/data/cursos/` siguen sin leerse; duplican datos de `domain/constants.ts` y `DUA_HINTS`
- bloques del grupo C de la tortuga (sensores, listas, azar): exigen bloques que devuelvan valor, hoy todos son instrucciones
- `styles/app.scss` usa `:global(...)` en un .scss normal: lightningcss avisa en cada build
