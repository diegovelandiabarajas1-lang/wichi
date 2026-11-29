---
name: asistente-ide-inferencia
description: "Decisiones de Diego sobre el asistente de Ñ en el IDE (chat, no autocompletado) y dónde servir la inferencia; restricciones: nada local, escalable, sin tarjeta."
metadata:
  node_type: memory
  type: project
  originSessionId: 4de94f7d-fa93-41bf-b6bf-fe61a45b377f
  modified: 2026-11-07T00:31:20.969Z
---

Diego quiere un **asistente de chat** para Ñ dentro del IDE (estilo Copilot Chat), con el 7B ajustado por SFT. **No** es autocompletador: el corpus FIM y los modelos pequeños no hacen falta.

**Why:** el PC de Diego (i3-1115G4, 16 GB, sin GPU dedicada) no mueve un 7B, y quiere poder pasar el IDE a otras personas sin que dependan de su PC. Escalable, servidor central, la clave del proveedor solo en una pasarela con cuotas por usuario. Descartó Lightning AI (no acepta registros nuevos) y descartó Modal porque pide tarjeta/método de pago (confirmado por él el 6 nov).

**How to apply:** la investigación y las opciones están en `D:\ProyectoPersonal\conocimiento\n\07-hoja-de-ruta.md` (sección «Asistente de Ñ en el IDE» y su corrección). Cloudflare Workers AI: LoRA gratis en beta; lista de bases con LoRA (gemma-2b/7b, llama-2-7b, mistral-7b-v0.2) y la página de Qwen2.5-Coder-32B también marca LoRA, pero la guía solo acepta `model_type` mistral/gemma/llama: sin confirmar si acepta un adaptador de Qwen. Cuota gratis 10 000 neuronas/día para todos los usuarios (hard stop). No parar el Qwen 7B en Kaggle (línea base de medición). Verificar siempre precios y condiciones antes de decidir, cambian. El verificador `n-verificar` (aprobado) es la pieza que filtra las respuestas con código; aún no existe.

El 6 nov se lanzó en Kaggle `n-qlora-mistral` (Mistral-7B-Instruct-v0.2, q_proj+v_proj, r=32) para servirlo con LoRA en Cloudflare Workers AI, junto al Qwen `n-qlora-sft`; ver 07-hoja-de-ruta.md.

Resultado 7 nov: Qwen v8 (lógica 86/46 %, web 58/47 %) supera a Mistral v1 q,v (97/33 %, web 32/37 %); adaptador Mistral listo en resultado/mistral-v1/para-cloudflare; sin subir a Cloudflare aún (cuenta de Diego). Ver ContextoD §49.

Hecho 7 nov: adaptador de Mistral subido a Cloudflare como `ene-mistral` (cuenta de Diego, sin tarjeta) y probado: funciona. wrangler quedó con sesión iniciada. Falta pasarela, panel de chat y n-verificar.
