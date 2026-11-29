---
name: "rubidium"
description: "Rubidium dentro del Proyecto Diego — objetivo declarado de escalabilidad y orden de trabajo acordado. Ver también los archivos de cuenta rubidium-transformer-cuda y rubidium-api."
---

- su meta con Rubidium: una estructura escalable a la que, si se le inyectan GPUs, corpus adecuado y tiempo, sí pueda competir — y no solamente competir, sino entender antes
- aceptó el orden de adopción propuesto: BF16 primero, luego arquitectura moderna (RMSNorm/RoPE/SwiGLU/GQA), benchmark contra llm.c/PyTorch, data parallelism con NCCL
- contexto técnico del proyecto en [[rubidium-transformer-cuda]] y [[rubidium-api]]
- dos vías en paralelo (oct-2026): Rubidium Core (modelo propio en JAX, TPU) y Rubidium Chat (fine-tuning sobre un modelo base, GPU)
- para Chat consideró Qwen2.5-VL + receta Video-R1 (visión/vídeo) y decidió seguir con el plan original: modelo de texto (Qwen3-4B) con SFT CoT + GRPO/RLVR
- plan para Chat: etapa 1 CoT SFT, etapa 2 GRPO con recompensas verificables (RLVR); temas: código, matemáticas, ciencia, física, algo de medicina, español gramatical y coloquial
- el corpus de resources/ en rubidium-api es casi todo generado por plantillas; Diego pidió que el corpus bueno se recolecte fuera de su máquina (ver claude/n-corpus-rubidium-auditoria.md en el proyecto)
- fuente web del corpus de Core: FineWeb-2 (spa_Latn), descartado CulturaX (cerrado, licencia doble); el corpus vive en Kaggle Datasets, recolectado por streaming en cuadernos de CPU
- prueba de humo del SFT de Chat (Qwen3-4B, QLoRA en T4) ya corrió bien en Kaggle (oct-2026); lo pendiente son los datos de SFT en español con CoT
- Chat tiene cuatro tipos de tarea con recompensa verificable: matemáticas (GSM8K), código (MBPP), ciencia/opción múltiple (Nemotron-SFT-Science-v2) y frontend; rechazó el plan "Gemma 2-9B + juez SLM" y se quedó solo con la idea de verificar el render
- frontend, Dirección 2 (código → predecir el render, verificado con Chromium) es la que más le importa; fuentes: WebSight v0.2 (Tailwind) y v0.1 (CSS clásico), mitad y mitad; sus ~50 páginas propias (19 rescatables) son el conjunto de evaluación; peso de frontend en la mezcla: 20–25 %
- el razonamiento del modelo puede ir en inglés: lo que importa es que razone bien y conteste bien en español
- modelo base de Chat: Qwen3-8B (decidido oct-2026; antes Qwen3-4B, con el que se probó el SFT); descartado DeepSeek-R1-Distill-Qwen-7B por español flojo y ser especialista de matemáticas; QLoRA sobre T4
- estado oct-2026: entregado el bucle GRPO (grpo.py + kaggle_grpo.py, modo "medir" primero); lo siguiente en su lado es correr "medir" con el 8B y repetir el SFT con el 8B
- medición real (oct-2026): Qwen3-8B en 4 bits sobre T4 genera a 25 tok/s (~6 pasos GRPO/hora) → inviable para GRPO en línea; Diego eligió sondear primero la TPU de Kaggle (v5e-8, vllm-tpu, bf16) como generadora, con la GPU solo para entrenar; plan B: Qwen3-4B con generación fp16 en la segunda T4. El SFT sigue con el 8B
- iteración 1 de GRPO generada en TPU (11-oct-2026): 4.662 tok/s, 6.000 muestras (94 % útiles), [eval iter 1] recompensa 0,277 / formato_ok 0,93 / frontend 0,258 con el SFT de 24 ejemplos; Nemotron importar ya rinde 82 % (654 ej/h); pendiente: entrenar en GPU con rubidium-muestras-01 y lanzar Nemotron a 2.000
- (17-oct-2026) cree que Rubidium Core no es viable ni siquiera para chatbot; retomó la pregunta de en qué quedó Rubidium Chat
