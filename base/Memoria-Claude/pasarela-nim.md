---
name: pasarela-nim
description: "Pasarela NIM en D:\\ProyectNona\\tools\\nim-gateway (puerto 8780); OpenCode del contenedor pasa por ella; fallbacks, tiempos y limpieza de razonamiento"
metadata:
  node_type: memory
  type: project
  originSessionId: c6ee8723-85aa-4cfb-867a-0673fe3e15ee
  modified: 2026-11-15T22:28:08.849Z
---

Programa Node sin dependencias en el PC (puerto 8780) entre OpenCode (Docker) y NVIDIA NIM. Reenvía la clave que manda OpenCode (no la guarda). Config en `config.json`; estadísticas en `http://127.0.0.1:8780/stats`; arranca desde `D:\ProyectNona\OpenCode\iniciar-opencode.bat`. OpenCode apunta a ella con `providers.nvidia.settings.baseURL` en `D:\ProyectNona\OpenCode\opencode.json` (copia previa: opencode.json.bak-antes-pasarela).

**Why:** modelos NVIDIA que se colgaban (gpt-oss-20b, deepseek-v4.1-flash) o se cortaban; Diego ya había desactivado el pensamiento nativo.
**How to apply:** si OpenCode da errores de NVIDIA, mirar /stats y logs/gateway.jsonl primero; si la pasarela no corre, OpenCode falla con NVIDIA (iniciar-opencode.bat la arranca). Cambios de config exigen reiniciar el contenedor opencode. Probada: 12 pruebas con servidor falso + modelos reales; gpt-oss colgado pasa a lightning en ~13 s. No está en ningún repositorio de GitHub todavía. Relacionado: [[puente-opencode-chrome]].
