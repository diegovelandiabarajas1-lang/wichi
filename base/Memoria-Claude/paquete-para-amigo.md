---
name: paquete-para-amigo
description: Zip portátil Windows x64 con OpenCode 2.3.0 + puente de Chrome + pasarela NIM + Node 18, para pasar a un amigo; construido el 16 nov 2026
metadata:
  type: project
---

`D:\Wichi\paquete-amigo\OpenCode-Paquete-Windows-x64.zip` (267 MB): Node 18.20.8 portátil, `@opencode/cli` 2.3.0 (exe normal + baseline), puente (commit bdc903b) y pasarela (0d9c825) sin Docker, todo en 127.0.0.1, con `iniciar.bat`, `abrir-opencode(.web).bat`, `detener.bat`, `configurar.mjs` (genera opencode.json con el token real) y `LEEME-INSTALACION.md` pensado para el Claude del amigo. No lleva ninguna clave ni token. El amigo conecta su propia clave con `opencode.exe auth login` y carga la extensión a mano en Chrome.

**Why:** Diego quiere pasar a un amigo todas sus funciones de OpenCode; Docker y los puertos 5000-5010 son innecesarios sin contenedor.
**How to apply:** si cambia el código del puente o la pasarela, hay que reconstruir el zip (staging en `D:\Wichi\paquete-amigo\paquete\build`, se rehace con git archive + npm ci con el npm de Node 18). Verificado: Node 18 pasa las 27 pruebas de la pasarela; el exe de OpenCode lee la config y conecta con el puente. NO probado en otro PC. Al probar OpenCode aquí usar HOME/USERPROFILE aislados para no tocar los datos reales. Relacionado: [[puente-opencode-chrome]], [[pasarela-nim]].