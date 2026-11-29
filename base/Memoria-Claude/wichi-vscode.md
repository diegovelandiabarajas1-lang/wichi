---
name: wichi-vscode
description: Extensión de VS Code de Wichi en D:\Wichi\vscode (v0.2.2): chat lateral, Docker local/Cowork; falta probarla dentro de VS Code.
metadata:
  type: project
---

Extensión **Wichi para VS Code** en `D:\Wichi\vscode` (TypeScript, sin dependencias de ejecución; `wichi-0.2.2.vsix` se genera con `npm run package`). Cliente de la API probado contra Cowork; interfaz probada en navegador con datos de ejemplo (`test/harness.html`).

**Why:** Diego quiere usar Wichi dentro del IDE, conectado al Docker local o a Cowork (18-nov-2026).

**How to apply:** no está probada dentro de VS Code: el 18-nov VS Code estaba actualizándose («Code is currently being updated») y no deja abrir una segunda ventana; el Docker local estaba apagado. Para probar: `code --extensionDevelopmentPath=D:\Wichi\vscode` con una ventana nueva. Las rutas de `/api/fs/read` son relativas a la carpeta de la sesión (`location`), no absolutas. Ver [[wichi-carpeta]].
