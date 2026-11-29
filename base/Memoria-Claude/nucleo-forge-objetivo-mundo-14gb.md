---
name: nucleo-forge-objetivo-mundo-14gb
description: "Mod Forge «nucleo» (D:\\Inteligente\\nucleo-forge): el objetivo real de Diego es poder jugar un mundo que consume ~8 GB de RAM (modpack pesado con muchos mods) en su i3 con gráficos integrados; quiere trasladar el máximo de cálculo/render a código nativo sacrificando muy poca paridad."
metadata:
  node_type: memory
  type: project
  originSessionId: 5a7a697f-97fd-4620-bd8c-f36b7020576a
  modified: 2026-11-08T03:26:34.770Z
---

Proyecto en D:\Inteligente\nucleo-forge (repo git local; núcleo Rust + mod Forge 1.20.1 con mixins). El 7 nov 2026
Diego aclaró el objetivo: jugar un mundo (modpack) que usa ~8 GB de RAM (modpack pesado, muchos mods); pide «máximo rendimiento», mover la mayoría
del cálculo y renderizado a nativo («C», el núcleo es Rust) y sacrificar MUY POCO de paridad; también quiere menos
RAM y CPU por los mismos FPS, no solo más FPS. Sabe que alarga el proyecto.

**Why:** su PC (i3 11.ª gen, iGPU, 16 GB un canal) no puede con ese mundo; el mod es su solución.

**How to apply:** antes de rediseñar, medir ese mundo concreto (qué consume los 8 GB y si el techo es GPU);
priorizar lo que reduce CPU/asignaciones en el mallado y la luz, con paridad probada (bench/ y sondas del mod).
Diego pide intentarlo «lo que más se pueda» aunque no sea realista prometer todo; no quiere que le pida nada
(«hazlo tú»), y pidió apagar el PC al terminar la sesión del 7 nov. Verificado el 7–8 nov: caras 0 discrepancias
(48 M consultas); bloques encerrados 0 discrepancias; luz de bloque paridad del modelo (modo 0) sin enganchar al
motor; terreno por lotes (multidraw) +17–33 % FPS y vértices compactos de 16 bytes convertidos en Rust (d8: 137 →
179 FPS); el límite del equipo es el hilo de render (97 % de un núcleo). El 8 nov cambió la prioridad: ~200 FPS le bastan; lo que más quiere es BAJAR EL CONSUMO (CPU/RAM/energía) manteniendo esos FPS. Siguiente: medir su modpack real, consumo, capa translúcida por lotes, luz enganchada. Todo en LEEME.md y bench/ del repo. Relacionado: [[pc-se-sobrecalienta-con-gradle]], [[pc-sin-gcc]].
