---
name: wichi-escritorio
description: App de escritorio de Wichi (C#/Avalonia 11, net8) en D:\Wichi\escritorio: qué hace, dónde está, qué falta probar.
metadata:
  type: project
---

Wichi para PC vive en `D:\Wichi\escritorio` (Core + App Avalonia sin XAML + tests Smoke/Shots; README con compilar/publicar). Paridad con la app móvil 0.5.8; `dist/win-x64/Wichi.exe` publicado (17-18-nov-2026).

**Why:** Diego quiere lo mismo que Wichi móvil pero multiplataforma; contraseñas/claves van al almacén del sistema (DPAPI/Llavero/libsecret), nunca en texto plano.

**How to apply:** pruebas con `dotnet run --project tests/Wichi.Smoke` (servidor real) y `tests/Wichi.Shots` (capturas headless). Falta: ver una respuesta real del agente (el Render perdió la clave de NVIDIA), probar Linux/macOS, registrar el protocolo `opencodemovil://`. Relacionado: [[enviar-apk-por-whatsapp]].

**Abrir la app (19-nov-2026):** el PC de Diego tiene Smart App Control activo: bloquea el .exe sin firma. Se abre con `D:\Wichi\escritorio\dist\Wichi-win-x64\Wichi.cmd` (usa el .NET 8 portátil de la carpeta; acceso directo «Wichi» en el menú Inicio). Paquete: `powershell -File empaquetar.ps1` → `dist\Wichi-win-x64.zip`. Usa Avalonia 11.2.8 (la 11.3.23 tenía una DLL bloqueada). No firmar con certificado propio: no sirve.

**20-nov-2026 — Base de conocimiento (tipo Obsidian)** en Wichi PC: Core/Vault.cs, VaultImporter.cs, VaultAgent.cs + App/VaultView.cs. Pruebas `Wichi.Shots --boveda | --boveda-agente | --boveda-ui`. NUNCA usar D:\ProyectoPersonal (bóveda real, confidencial) en pruebas ni capturas; `Vault.TestObsidianJson/TestRoots` evitan leer bóvedas reales. Sin Docker: la bóveda pasa a ser MOTOR_WORKDIR de Wichinion (su confinamiento sigue symlinks y no admite carpetas extra). Con Docker: solo se muestra el `-v`; no se recrea el contenedor. No probado con un modelo real (falta Colibri cargado o clave NVIDIA). WICHI_OWN_PORT/WICHI_OWN_DATA solo para pruebas (el Wichinion de Diego suele estar en :4099).
