---
name: pocos-agentes-en-paralelo
description: "No lanzar muchos subagentes a la vez ni varios Chromium: el PC de Diego se traba (lag, ratón sin respuesta) y la sesión se corta."
metadata:
  node_type: memory
  type: feedback
  originSessionId: 116c0447-7edc-4674-84ef-50256cbfdc7d
  modified: 2026-10-27T22:24:01.977Z
---

Máximo 3 o 4 subagentes a la vez, y como mucho 1 o 2 con compuerta de Chromium; el resto, sin navegador. Las compuertas del corpus
(`D:\ProyectoPersonal\fine-tuning\corpus-5k\compuerta-web.js` y `compuerta-sitio.js`) abren Edge/Chromium EN EL PC DE DIEGO, no en la nube.

**Why:** el 27-oct-2026 lancé 20 agentes de golpe (10 de interfaz y 10 de sitios, todos corriendo Chromium) y Diego sufrió tirones de lag y el
ratón dejó de responder a ratos; la sesión se cortó dos veces. Diego lo explicó así: «el modelo corre en Anthropic, pero Chromium corre en mi PC».

**How to apply:** antes de lanzar agentes que ejecuten navegador, motor o análisis pesado, cuenta cuántos habrá vivos. Lanza por tandas, espera a que
terminen y recién entonces lanza la siguiente. Evita además comandos largos en primer plano mientras haya agentes corriendo. Relacionado con
[[contexto-proyecto-n]].
