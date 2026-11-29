---
name: dos-sesiones-cowork-y-code
description: Diego alterna Claude Code (PC encendido), Cowork (VM, PC apagado) y a veces Antigravity; todo cambio debe quedar en ContextoD/trabajo-en-curso, que es la única memoria compartida (los chats se pierden)
metadata:
  type: feedback
---

Diego trabaja Ñ con **varias sesiones**: Claude Code cuando su PC está encendido (corre en su
máquina: git, node, gcc, puede hacer push), **Cowork cuando el PC está apagado** (VM en la nube,
sin credenciales de git: entrega parches, no push) y, al menos el 23-oct-2026, **Antigravity**
(otro agente en el PC; dejó archivos sueltos y movió `motor-exp/rutas.js` sin querer).

**Why:** Claude Code no tiene VM; si el PC se apaga se corta todo. Cowork no ve lo que Code hizo
salvo que esté escrito en disco. El 24-oct-2026 Diego **perdió el chat de Cowork** y con él el
contexto que no estaba en disco: la carpeta `ContextoD` es la única memoria que sobrevive.

**How to apply:** cada vez que cambie algo en `D:/ProyectosJS`, dejar en
`D:/ProyectoPersonal/listproyects/n/ContextoD/trabajo-en-curso/<fecha-o-fase>/` un `LEEME.md` con el estado
exacto más los archivos o un parche reproducible (y verificado). **Solo** ahí: Diego no quiere
que se toquen los documentos `00`–`06` de ContextoD sin pedirlo. Al retomar, leer primero
`trabajo-en-curso/` (el punto de entrada más reciente es `2026-10-24-punto-de-entrada/`),
mirar `git status` por trabajo de otros agentes sin documentar, y comprobar con `git log` si
ya se aplicó. Ver [[contexto-proyecto-n]] y [[kaggle-n-verificacion]].
