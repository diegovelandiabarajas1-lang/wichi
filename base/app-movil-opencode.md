---
name: app-movil-opencode
description: App Android de Wichi (antes «OpenCode Móvil»): dónde está, cómo compilarla, emulador y qué falta
metadata:
  type: project
---

App Kotlin + Compose en D:\Wichi\movil (APK OpenCodeMovil-0.1.4-debug.apk). HTTP Basic (usuario opencode + contraseña de D:\ProyectNona\OpenCode\docker\opencode-password.txt) contra la API v2 del puerto 4096; eventos SSE en /api/event. Toolchain en D:\Android: JDK 17, SDK 36 y 37 (las librerías exigen compileSdk 37), Gradle 9.9.1, GRADLE_USER_HOME=D:\Android\gradle-home, emulador en D:\Android\Emulador (AVD g75, iniciar-emulador.bat; desde él el PC es 10.0.2.2). Probada en el emulador: conexión, sesiones, chat en directo, herramientas, permisos y reanudación del agente. NO probada en el Motorola real.

**Why:** Diego pidió una app móvil para su agente (entonces basado en OpenCode) para su Motorola g75 (Android 16) y que se mejorara la UX con emulador.
**How to apply:** Capturas del emulador: adb exec-out screencap con cmd /c (PowerShell corrompe binarios). Para probar permisos crear la sesión con permissions=[{action:shell,resource:*,effect:ask}]. (con el servidor anterior) los códigos de emparejamiento no se generaban en el puerto del servidor: se usaba la contraseña. Pendiente: QR de emparejamiento, notificaciones, túnel privado para salir de casa.

Relacionado: [[boveda-obsidian]] [[pasarela-nim]] [[api-opencode-mensajes-paginacion]]
