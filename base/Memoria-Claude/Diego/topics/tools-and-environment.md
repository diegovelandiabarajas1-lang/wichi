---
name: "tools-and-environment"
description: "Hardware, tiempo disponible y servicios de IA de Diego (Kaggle, Open WebUI + NVIDIA NIM, sin tarjeta) — leer antes de proponer entrenamientos, nube o cualquier cosa que dependa de GPU"
---

- NO tiene GPU dedicada: nada de CUDA/BF16/NCCL en local; el entrenamiento pesado tiene que ir a GPU en la nube
- en [[rubidium]] esto encaja con lo que hay en disco: motor CPU (`build_cpu`, ANALISIS_CPU_ENGINE.md), `kaggle_train.ipynb` y una guía para nube AMD
- dispone de toda la tarde entre semana, y los sábados medio día a veces (a veces hay salidas)
- a veces apaga el PC de escritorio por consumo; cuando no hay conexión, Claude sigue en su VM de Linux y pasa el trabajo al reconectar
- su PC de escritorio ("gamerdiego") tiene CPU Intel Core i3 de 11ª generación con gráficos integrados; va un poco lento con cosas pesadas (canvas/render), conviene tenerlo en cuenta
- ese PC es un todo-en-uno Lenovo IdeaCentre AIO (sin ranura ni puerto para GPU dedicada; ver claude/equipo-gpu-opciones.md en el proyecto); tiene 16 GB de RAM en un solo módulo con la segunda ranura vacía (un solo canal); ya tiene buen teclado y ratón
- quiere GPU dedicada o mejorar el equipo; presupuesto ~1,3 M COP (oct-2026); la necesita sobre todo para Godot/[[carros-juego]] y uso diario, no para entrenar
- se va a cambiar próximamente a un PC de torre, y tal vez tenga una RTX 3050 o 3090 (25-oct-2026); su presupuesto se calcula como **2 × su propio dinero** (corregido 25-oct-2026), en dos fases: ~9-feb-2027 tendrá 1,35 M propios (~2,7 M en total) para la torre sin GPU (Ryzen 5 5600G, 32 GB doble canal, fuente real 600 W), y ~9-feb-2028 tendrá ~1,3 M propios (~2,6 M) para la GPU; lo que prioriza es mucha VRAM, CPU que aguante y ~32 GB de RAM al mínimo precio con vendedor confiable; hay dos tareas programadas (28-ene-2027 torres, 28-ene-2028 GPU) que buscan precios antes de cada compra
- tiene cuenta de Kaggle con GPU gratis ya habilitada (teléfono verificado) y sabe correr trabajos de ~4 h ahí (Save & Run All / Commit, y descargar el Output); es su vía real para entrenamiento en GPU
- cuotas de acelerador en Kaggle, POR SEMANA y en sacos SEPARADOS: **GPU 30 h/semana** (~1.560 h/año) y **TPU 20 h/semana** (~1.040 h/año). No compiten entre sí — usar ambas cifras al dimensionar entrenamientos
- NO tiene espacio de almacenamiento sacrificable en su máquina para un corpus de entrenamiento: el corpus de [[rubidium]] tiene que vivir fuera (Kaggle/HF), no en el disco D:
- su PC tiene una directiva de Device Guard «de su organización» que bloqueó un `.exe` compilado con gcc sin firma (oct-2026), aunque sí dejó correr el ejecutable de Ñ hecho con Node SEA; tenerlo en cuenta antes de proponer binarios o DLL sin firmar
- no tiene tarjeta de crédito ni débito: cualquier servicio en la nube que proponga debe funcionar sin tarjeta (oct-2026)
- montó Open WebUI (Docker en Windows) conectado a la API gratuita de NVIDIA NIM (build.nvidia.com, sin tarjeta) como sustituto de Claude para chat y código (oct-2026); de su cuenta responden z-ai/glm-5.3 (su principal), nvidia/nemotron-3-ultra-550b-a55b, stepfun-ai/step-5-preview, nvidia/nemotron-3.5-lightning-30b-a3b, minimaxai/minimax-m3.1-flash y openai/gpt-oss-20b; kimi-k2.6, nemotron-3-super y los llama-nemotron dan 404 para su cuenta
- 27-oct-2026: planea financiar la compra con 1,3 M propios + la venta de su AIO actual (estimada en 1,2 M) y una «bonificación de compra» de 2,0; no aclaró si el 2,0 multiplica todo (≈5,0 M) o solo la venta (≈3,7 M)
- 31-oct-2026: tiene 3 M COP para la torre nueva (sin GPU) y prefiere Intel sobre AMD (actualiza el plan anterior con Ryzen 5 5600G); ya tiene monitor y periféricos aparte del AIO, así que los 3 M son solo para la torre
