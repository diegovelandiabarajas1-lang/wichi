---
name: curso-cuda-estado
description: "Curso de CUDA en D:\\Inteligente\\curso-cuda — 205 lecciones planeadas, 18 escritas y verificadas en T4; página curso-cuda.html con tutor en ventanita; qué falta"
metadata:
  node_type: memory
  type: project
  originSessionId: 2e6db2bd-a854-49ec-8a95-949ac5c061e1
  modified: 2026-11-13T22:40:22.340Z
---

Curso «de cero a programar CUDA» de Diego (D:\Inteligente\curso-cuda). Se abre con `curso-cuda.html` (doble clic; se reconstruye con `python curso.py web`); GPU real vía Kaggle con `python curso.py ejecutar ID --modo gpu`; tutor IA por `python curso.py tutor ID "duda"` o la ventanita de la página (pasarela ene-pasarela.wichi.workers.dev, código de acceso solo en local / navegador, nunca en el curso).

**Estado (13 nov 2026):** temario de 205 lecciones en 12 etapas A–L (`fuentes/temario.py`, ≈153 h estimadas); Diego pidió que el resto se escriba A MANO (no con NIM): hechas y verificadas en la T4 las etapas A–E = 96 lecciones (`fuentes/etapa_*.py`, ayudas en `fuentes/ayuda.py`); F (18) escrita pero SIN verificar (la comprobación se canceló para liberar RAM). Faltan por escribir: G 20, H 26, I 16, J 12, K 10, L 7. Kaggle = CUDA 13.0 con 2×T4. Detalle y hallazgos de la T4 en §56 del LEEME.

**Why:** Diego pidió 205 lecciones «calculadas» para que probablemente sepa CUDA al final; el 205 no sale de una fórmula y terminar no garantiza nada — hay que decirlo así, no vender una cifra mágica.

**How to apply:** antes de escribir lecciones nuevas, leer §54–§55 de `D:\ProyectoPersonal\listproyects\n\ContextoD\trabajo-en-curso\2026-10-26-analizador-py-y-a2-hilos\LEEME.md`. Cada lección nueva debe pasar `python curso.py verificar --modo gpu` y `python pruebas/autotest_web.py`. Trampas ya halladas: un `</script>` dentro de una cadena de JS deja la página en blanco; JSON pierde el `.0` de los reales; `[hidden]` lo pisa `display:flex`. Ver [[subagentes-con-nvidia-nim]] si se generan lecciones con NIM y [[kaggle-n-verificacion]] para la CLI de Kaggle.
