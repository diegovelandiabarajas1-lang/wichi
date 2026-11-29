---
name: pc-sin-gcc
description: Windows no tiene gcc, pero el WSL Ubuntu SÍ (gcc 15.2 desde el 4-nov-2026); el WSL no tiene node ni koffi. Cómo verificar C/CUDA de C1EÑ con el arnés de verif-c.
metadata:
  type: project
---

El PC de Diego (Windows 11) no tiene `gcc`/`clang`, así que las suites de `motor-exp/pruebas` que compilan C con koffi salen «saltadas» al correrlas con node de Windows. Desde el 4-nov-2026 el WSL (Ubuntu) tiene `gcc 15.2`, `g++` y `make` (Diego lo autorizó; instalado con `wsl -d Ubuntu -u root -- apt-get install gcc g++ make`), pero **no tiene node ni koffi**: no se puede correr ahí `pruebas/exp-*.js`.

**Why:** Para verificar el C y el CUDA generados por C1EÑ se usa un arnés a mano (`D:\Inteligente\cofre-bots\verif-c\`, README dentro): node de Windows saca el texto con `codigoC`/`codigoCuda` y las salidas de jit en binario; WSL compila (`gcc -O2 -fopenmp -ffp-contract=off -Werror`; el CUDA con `g++` + `motor-exp/pruebas/c1en-sim/cuda-falsa.h`) y compara bytes. Ojo: `texto(x)` en Ñ solo imprime 15 cifras; para comparar bits hay que volcar con `escribirArregloBinario`.

**How to apply:** al tocar el compilador de C1EÑ o el AOT, verifica con ese arnés y di qué sigue sin probar (NVRTC y el rendimiento en una GPU real, y las suites con koffi). Desde Git Bash, `wsl` necesita `MSYS_NO_PATHCONV=1` y rutas `/mnt/d/...`. Instalar node/npm en el WSL sería otra autorización de Diego. Ver [[kaggle-n-verificacion]] para la GPU real.
