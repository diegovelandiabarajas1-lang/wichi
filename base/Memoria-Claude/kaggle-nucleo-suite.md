---
name: kaggle-nucleo-suite
description: "Kaggle para el mod Nucleo (Minecraft): dataset nucleo-forge-suite y kernel CPU nucleo-suite-de-pruebas-en-cpu-linux que corre la parte de la suite que no depende de la GPU"
metadata:
  node_type: memory
  type: reference
  originSessionId: 42902e96-84d5-40e7-bad8-e984c81dc69a
  modified: 2026-11-08T22:13:25.317Z
---

Montado el 8 nov 2026 (pedido por Diego: «lanza un notebook para probar lo que se pueda allá»).
- Dataset privado `diegovelandiabarajas/nucleo-forge-suite` (árbol del repo sin PNG/jar + mundo `Prueba` recortado, 52 MB).
- Kernel CPU `diegovelandiabarajas/nucleo-suite-de-pruebas-en-cpu-linux` (el id del metadata es `nucleo-suite-cpu`,
  pero Kaggle usa el slug del título). Fuente: `D:\Inteligente\nucleo-forge\bench\kaggle\` (generador + ipynb + metadata).
- Corre bajo Xvfb/llvmpipe los escenarios de servidor/entidades/redstone/memoria/arranque con y sin mod; **sus FPS no
  valen** (render por software), sí MSPT, montón, GC, CPU de servidor, entidades descartadas, arranque, avisos.
- Ciclo y detalles en `D:\ProyectoPersonal\conocimiento\mod-nucleo\05-banco-y-suite.md` y `09-comandos.md`.
- La CLI de Kaggle funciona también desde el Bash de Claude Code (no solo PowerShell como decía [[kaggle-n-verificacion]]).

Ver [[conocimiento-externalizado]], [[lanzador-de-diego-versiones]].

Actualizado el 10 nov 2026: el CI `nucleo-ci-desarrollo-cpu-linux` (versiones 3–5) compila Forge **y** Fabric, mide paridad
de lotes en cada cargador, paridad de BYTES del mallado nativo y escenarios cortos; se lanza con
`python -I bench/kaggle/generar_ci.py && (cd bench/kaggle/ci && kaggle kernels push)` (push desde la carpeta ci).
El dataset se refresca desde HEAD con `sh bench/kaggle/preparar_dataset.sh <carpeta preparada> "mensaje"`; la carpeta
preparada (dataset-metadata.json + nucleo-forge/ con el mundo Prueba) vive en el scratchpad de la sesión que la creó:
si se pierde hay que recrearla. Detalle en conocimiento\mod-nucleo\05 y 09.
