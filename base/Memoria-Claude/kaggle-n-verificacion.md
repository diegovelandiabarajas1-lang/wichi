---
name: kaggle-n-verificacion
description: Cómo verificar Ñ/C1EÑ en Kaggle desde el PC de Diego (CLI, dataset n-motor-exp, kernels etapas-n4-en-las-t4 para GPU y a1-ejecutable-con-tipos-linux para CPU/Linux)
metadata:
  type: reference
---

Diego tiene el **Kaggle CLI 2.2.4** configurado (`~/.kaggle/kaggle.json`, usuario
`diegovelandiabarajas`). Funciona desde **PowerShell** (el Bash de Claude Code no tiene red).

Montaje hecho el 21-oct-2026 (GPU) y 25-oct-2026 (Linux CPU):
- **Dataset privado** `diegovelandiabarajas/n-motor-exp`: el árbol de la rama `motor-exp`
  (`git ls-files` → carpeta → `kaggle datasets version -p <dir> --dir-mode zip`; sirve para subir
  trabajo SIN commit, porque copia el árbol de trabajo). v3 = A1; v6 = A2 con dos arreglos; v7 (26-oct) = A2 con el arreglo de los hilos (`n_hilo.profundidad = 0` en `nrt_biblioteca.inc`). Los cuadernos
  buscan el proyecto con `glob('/kaggle/input/**/motor/rutas.js')`; si no hay dataset hacen
  `git clone` de `main` (público), que NO trae `motor-exp` nuevo. Kaggle tarda ~1 min en procesar
  una versión nueva: el cuaderno de A1 comprueba con un `assert` que no le llegó la vieja.
- **Kernel GPU** `diegovelandiabarajas/etapas-n4-en-las-t4` (`c1en/kaggle-etapas-t4.ipynb` +
  `.kernel-metadata.json`; T4 x2): las 11 suites de GPU con `--gpu` + `exp-aot --rapida` +
  `exp-lengua-franca`; 5–8 min.
- **Kernel CPU/Linux** `diegovelandiabarajas/a1-ejecutable-con-tipos-linux`
  (`D:\ProyectosJS\c1en\kaggle-a1-linux.ipynb` —la carpeta `c1en/` de la raíz del proyecto, no `motor-exp/c1en`— + `kernel-metadata.json` en la carpeta que se empuja; sin GPU; el cuaderno lleva un `assert` que busca un texto del arreglo más reciente para no dar por buena una versión vieja del dataset): `exp-aot` completa con
  `N_AOT_COMPROBAR=1`, lengua franca, sinComprobar, interop, y `velocidad/bench.esl` VM/ejecutable/C;
  ~8 min. Es la forma de confirmar en Linux lo que se cambia en `aot/`.
- Ciclo: reconstruir carpeta → `kaggle datasets version` → `kaggle kernels push -p <carpeta con
  kernel-metadata.json>` → `kaggle kernels status <slug>` cada 60 s → `kaggle kernels output`.
  El log es JSON (`<slug>.log`, entradas con `stream_name`/`data`): leerlo con Python y
  `PYTHONUTF8=1`. `datasets status` da 403: usar `datasets files`. `Get-Content` muestra mal la
  UTF-8: leer con `[IO.File]::ReadAllText(..., UTF8)` o desde Bash.

Ver [[contexto-proyecto-n]] y [[dos-sesiones-cowork-y-code]].
