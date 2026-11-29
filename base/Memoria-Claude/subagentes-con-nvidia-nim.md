---
name: subagentes-con-nvidia-nim
description: Diego no quiere que lance agentes de Anthropic; «subagentes» significa usar su API de NVIDIA NIM con generar_lote_nim.py, y desde el 1-nov el juez corre en Kaggle sin GPU (cuaderno n-nim-corpus)
metadata:
  type: feedback
---

Desde el 1-nov-2026 Diego pidió NO lanzar subagentes de Anthropic (Agent tool). Cuando diga «lanza subagentes» o «agentes», hay que usar su API de NVIDIA NIM (clave en la variable de entorno `NVIDIA_API_KEY`, que yo nunca veo ni escribo) con `D:\ProyectoPersonal\fine-tuning\corpus-5k\generar_lote_nim.py` (ejemplos del corpus + validación motora con las compuertas; tipos logica2, refuerzo2, stdlib2, uic, sitiosc, corregir, multiturno). Siempre pasar `--modelo`: en su cuenta NO hay Qwen, DeepSeek ni glm. Funcionan: `nvidia/nemotron-3-ultra-550b-a55b` (el que usamos), `minimaxai/minimax-m3.1-flash`, `nvidia/nemotron-3.5-lightning-30b-a3b` (razona: ≥2.000 max_tokens); `stepfun-ai/step-5-preview` y `openai/gpt-oss-20b` tardan 1–2 min por respuesta.

**Why:** los agentes de Anthropic gastan los tokens de su plan (ya le cortaron agentes a medias por el límite de sesión), y la API de NVIDIA le sale gratis.

**How to apply:** la corrida grande va en Kaggle sin GPU (cuaderno `diegovelandiabarajas/n-nim-corpus`, construido por `corpus-5k/kaggle/n-nim/construir_cuaderno_nim.py`; datasets `n-motor-exp` v8+ y `n-corpus-nim`). El código se sube con `kaggle kernels push`, pero **el secreto `NVIDIA_API_KEY` no sobrevive a la CLI**: la corrida real la lanza Diego desde la web con Save & Run All. NVIDIA devuelve 429 en ráfagas tras ~1 h de uso sostenido: reintentos largos (ya en el script) y pocas llamadas a la vez. En el PC, solo lotes pequeños y con Chromium uno a la vez. Ver [[pocos-agentes-en-paralelo]], [[kaggle-n-verificacion]] y [[contexto-proyecto-n]].
