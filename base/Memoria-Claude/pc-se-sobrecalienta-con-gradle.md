---
name: pc-se-sobrecalienta-con-gradle
description: "El PC de Diego (i3 11ª gen, 16 GB) llegó al 99 % de RAM y 89 % de CPU con la compilación de Gradle/ForgeGradle en paralelo con otra tarea; tuvo que interrumpir la sesión."
metadata:
  node_type: memory
  type: feedback
  originSessionId: 05f4defb-1a51-4df1-87b3-5571c4939fc1
  modified: 2026-11-07T22:26:25.794Z
---

El 7 nov 2026, al compilar el mod de Forge 1.20.1 (ForgeGradle decompila el juego con -Xmx3G) mientras corría un `find` de disco, el PC se sobrecalentó (RAM 99 %, CPU 89 %) y Diego tuvo que interrumpir.

**Why:** el equipo es un Lenovo todo-en-uno con i3 de 11ª gen y 16 GB en un solo canal; no aguanta Gradle pesado más otros procesos.

**How to apply:** en el proyecto nucleo-forge (D:\Inteligente\nucleo-forge) correr las tareas pesadas de una en una, nunca Gradle en paralelo con otra cosa; limitar Gradle (`org.gradle.jvmargs=-Xmx2G`, `--max-workers=1`, sin daemon); avisar a Diego antes de lanzar runClient o una decompilación. Relacionado: [[pocos-agentes-en-paralelo]].
