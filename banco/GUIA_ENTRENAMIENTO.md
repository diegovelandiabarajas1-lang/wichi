# Guía para entrenar el modelo de Wichi con los datos del banco de pruebas

Hecha para seguirse SOLO, sin depender de Claude. Todo lo que necesitas ya está en
`D:\Wichi\banco\datos\corridas.jsonl` (se sigue llenando solo con los kernels de Kaggle).

Modelo base elegido: **Qwen3-VL-30B-A3B-Instruct** (MoE, ~30B parámetros totales, ~3B activos por token).
Versión MLX de 3-bit ya existe lista para usar en Mac: `mlx-community/Qwen3-VL-30B-A3B-Instruct-3bit`
(https://huggingface.co/mlx-community/Qwen3-VL-30B-A3B-Instruct-3bit).

## 0. Lo más importante: el orden correcto

**No se entrena directamente sobre la versión de 3-bit.** El entrenamiento necesita más precisión que eso
(los gradientes no sirven bien con pesos tan comprimidos). El camino real es:

```
1. Entrenar un LoRA sobre el modelo base en precisión alta/FP8/4-bit (QLoRA)  →  necesita GPU grande
2. Fusionar el LoRA con el modelo base (merge)                                →  CPU/GPU, rápido
3. Cuantizar el modelo YA fusionado a 3-bit con MLX                           →  para servirlo rápido y liviano
```

La versión de 3-bit es el **destino final** (para correrlo rápido en tu Mac/PC), no donde se entrena.

## 1. Revisar qué tan grande es el problema de hardware (hazlo primero)

Entrenar un LoRA sobre un modelo de 30B (aunque sea MoE con solo ~3B activos) necesita cargar los
**30B completos** en memoria de GPU, porque el LoRA no cambia eso. Con QLoRA en 4-bit, la cuenta aproximada es:

- Pesos del modelo en 4-bit: ~15-17 GB
- Gradientes del LoRA + optimizador + activaciones: otros 6-10 GB extra (depende del largo de las secuencias)
- **Total realista: 24-28 GB de VRAM como mínimo**

Eso **NO cabe** en:
- Un Kaggle gratis (T4 de 16 GB) — se queda sin memoria.
- La mayoría de PCs con GPU de consumo de 12-16 GB.

Sí cabe (con margen) en:
- Una GPU rentada de 24-48 GB (RTX 4090 24GB, A10 24GB, A6000 48GB, A100 40/80GB) — por hora, en
  RunPod, Lambda Labs, Vast.ai, o un Colab Pro+/Kaggle con cuenta verificada y GPU más grande.
- Un Mac con mucha memoria unificada (M2/M3/M4 Max o Ultra, 64 GB+) usando MLX directamente — esta
  es probablemente tu mejor opción si tienes o consigues un Mac así, porque MLX entrena y sirve en el
  mismo tipo de memoria, sin pelear con VRAM de GPU dedicada.

**Decisión que tienes que tomar tú:** ¿rentas una GPU por unas horas (lo más barato y predecible), o
usas un Mac con memoria grande si lo tienes a mano? Si no tienes ninguna de las dos, la alternativa es
bajar la ambición: entrenar un modelo más chico (ej. Qwen3-4B o Qwen3-8B) que SÍ cabe en un T4 gratis
de Kaggle, y usarlo como el modelo real de Wichi en vez de uno de 30B.

## 2. Convertir los datos del banco a formato de entrenamiento

Script para armar el dataset de fine-tuning a partir de `corridas.jsonl` y las tareas originales:

```javascript
// D:\Wichi\banco\armar_dataset_entrenamiento.mjs
import fs from 'node:fs';
import path from 'node:path';

const RAIZ = 'D:/Wichi/banco';
const lineas = fs.readFileSync(path.join(RAIZ, 'datos/corridas.jsonl'), 'utf8').trim().split('\n').filter(Boolean);

// Nos quedamos con la corrida MÁS RECIENTE de cada tarea (por si se repitió)
const porTarea = new Map();
for (const l of lineas) { const d = JSON.parse(l); porTarea.set(d.tarea, d); }

const ejemplos = [];
for (const [id, corrida] of porTarea) {
  const carpeta = path.join(RAIZ, 'tareas', id);
  if (!fs.existsSync(carpeta)) continue;
  const prompt = fs.readFileSync(path.join(carpeta, 'tarea.md'), 'utf8');

  if (corrida.pasa) {
    // Ya lo resolvió bien: es un ejemplo POSITIVO real (lo que el modelo sí logró)
    ejemplos.push({ tipo: 'positivo', tarea: id, prompt, respuesta_buena: corrida.final, traza: corrida.traza });
  } else {
    // Falló: el valor de este ejemplo es mostrar la tarea + la solución de referencia correcta
    // (la misma que se usó para autovalidar la tarea al crearla, que vive en meta.json/repo de referencia)
    ejemplos.push({ tipo: 'a_corregir', tarea: id, prompt, intento_fallido: corrida.final, juez: corrida.juez });
  }
}

fs.writeFileSync(path.join(RAIZ, 'datos/dataset_entrenamiento.jsonl'),
  ejemplos.map((e) => JSON.stringify(e)).join('\n') + '\n');
console.log(`${ejemplos.length} ejemplos (${ejemplos.filter(e => e.tipo === 'positivo').length} positivos, ${ejemplos.filter(e => e.tipo === 'a_corregir').length} a corregir)`);
```

Esto te da `datos/dataset_entrenamiento.jsonl`. Para entrenar de verdad necesitas convertir esto al
formato que pida la herramienta de fine-tuning que elijas en el paso 3 (casi todas usan el formato
"chat": lista de mensajes `{role, content}` por ejemplo — típicamente `system` + `user` (el prompt) +
`assistant` (la respuesta correcta que quieres que aprenda)).

## 3. Herramientas recomendadas para entrenar (en orden de qué tan fácil son)

1. **Unsloth** (https://github.com/unslothai/unsloth) — la más simple para QLoRA, con notebooks listos
   para Colab/Kaggle. Revisa si ya tiene soporte para Qwen3-VL-30B-A3B (los modelos VL/MoE a veces
   tardan en llegar); si no, usa el modelo de solo texto equivalente si tu caso de uso no necesita visión.
2. **ms-swift** (de ModelScope/Qwen) — tiene scripts oficiales de LoRA para Qwen3-VL-30B-A3B
   (https://swift.readthedocs.io/en/latest/BestPractices/Qwen3-VL-Best-Practice.html). Es la opción
   más "oficial" para este modelo específico.
3. **MLX-LM / MLX-VLM** (si usas Mac) — entrena y sirve todo en el mismo ecosistema; revisa su
   documentación de LoRA (`mlx_lm.lora`) para confirmar que soporta esta arquitectura MoE.
4. **axolotl** — otra opción madura y muy usada, con configs YAML.

## 4. Pasos concretos (resumen para no perderte)

```
1. node armar_dataset_entrenamiento.mjs
2. Convertir dataset_entrenamiento.jsonl al formato de mensajes que pida tu herramienta elegida
3. Rentar/conseguir una GPU de 24GB+ (o usar tu Mac si tiene memoria suficiente)
4. Seguir el tutorial de esa herramienta para QLoRA sobre Qwen/Qwen3-VL-30B-A3B-Instruct
5. Fusionar el LoRA entrenado con el modelo base (merge_and_unload o equivalente)
6. Convertir el modelo fusionado a MLX 3-bit:
   pip install mlx-vlm
   mlx_vlm.convert --hf-path <carpeta-del-modelo-fusionado> -q --q-bits 3 --mlx-path <salida>
7. Probar el modelo nuevo contra el MISMO banco de pruebas (banco.mjs) y comparar el % que pasa
   contra la línea base de hoy (guardada en corridas.jsonl)
```

## 5. Si el hardware no da para 30B

Si no consigues GPU grande ni Mac con memoria suficiente, la alternativa honesta es bajar a un modelo
más chico (Qwen3-4B-Instruct o Qwen3-8B-Instruct), que sí cabe en un Kaggle T4 gratis con QLoRA, y
usar exactamente el mismo dataset de este banco. Es menos capaz que el de 30B, pero es lo que
realmente puedes entrenar sin gastar dinero en GPU rentada.

## Dudas que te van a surgir (anticipadas)

- **"¿Cuánto cuesta rentar una GPU de 24GB por unas horas?"** — en RunPod/Vast.ai suele rondar
  $0.20-$0.80 USD/hora según el proveedor y disponibilidad en el momento; revisa precios actuales
  antes de decidir, cambian seguido.
- **"¿Puedo usar la clave de NVIDIA que ya tengo para entrenar?"** — no: NVIDIA NIM es solo para
  INFERENCIA (usar el modelo ya entrenado), no ofrece fine-tuning de este modelo a través de esa API.
- **"¿Se puede entrenar sin GPU, solo CPU?"** — técnicamnete sí pero sería extremadamente lento (días
  o semanas) para un modelo de este tamaño; no es práctico.
