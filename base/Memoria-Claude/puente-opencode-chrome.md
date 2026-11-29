---
name: puente-opencode-chrome
description: "Puente MCP OpenCode (Docker) <-> Chrome del host, en D:\\ProyectNona\\tools\\chrome-bridge; 26 herramientas browser_*, funcionando"
metadata:
  node_type: memory
  type: project
  originSessionId: d5fa3288-2eea-471b-8d60-7e6946d60605
  modified: 2026-11-14T18:57:20.256Z
---

Servidor Node en el host (puerto 8765, token en token.txt) + extensión MV3 «OpenCode Bridge» (chrome.debugger, solo grupo de pestañas «OpenCode»). El contenedor `opencode` lo usa como MCP remoto `navegador` vía host.docker.internal (config en D:\ProyectNona\OpenCode\opencode.json, formato v2 `mcp.servers`, token literal). Incluye GIF, capturas (fullPage), upload, red/consola. Probado de extremo a extremo.

**Why:** Diego quería que el OpenCode de Docker tuviera lo de Claude in Chrome sin copiar su código.
**How to apply:** tras reiniciar el PC hay que lanzar D:\ProyectNona\OpenCode\iniciar-opencode.bat (une docker + puente + web; sustituye a start.bat/opencode.bat) (no arranca solo; Diego lo prefirió así). Si `opencode mcp list` dice «No servers», repetirlo: el servicio tarda en arrancar. Cambios en extension/ exigen recargarla en chrome://extensions (yo no puedo). Pendiente: iframes de otro origen. Modelo gratis de OpenCode agotado; usar los de nvidia/.
