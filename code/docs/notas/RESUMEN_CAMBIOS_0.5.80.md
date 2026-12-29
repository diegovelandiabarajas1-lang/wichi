# Wichi v0.5.80 - Cambios realizados para modo local (sin Render/VPS/PC)

## Resumen
Se rearquitectó la app móvil de Wichi para que funcione **sin depender de Render, VPS ni PC prendida**. El motor **Wichinion** corre embebido dentro del celular (servidor HTTP local en `127.0.0.1:4097`). Las herramientas **ALU** y **Búsqueda Web** están integradas como MCP locales para el modelo de IA.

## Archivos modificados

| Archivo | Cambio principal |
|---------|-----------------|
| `movil/app/build.gradle.kts` | Versión `0.5.79` → `0.5.80`, `versionCode` 79 → 80. Quitada configuración de Cowork (`cowork.url`, `cowork.password`). |
| `movil/app/src/main/AndroidManifest.xml` | Agregado servicio `.LocalMotorService` (foreground service type `dataSync`). |
| `movil/app/src/main/.../Servers.kt` | Solo modo `local` (URL `http://127.0.0.1:4097`). Quitados tipos `cowork` y `vps`. |
| `movil/app/src/main/.../AppViewModel.kt` | Quitada lógica de cloud (despertar servidor, `isCloud`, `waking`, `coworkDefault`). Agregado `iniciarMotorLocal()` que arranca `LocalMotorService`. `saveNvidiaKey` guarda localmente. Quitadas pantallas `Screen.Hosting` y `Screen.Vps`. |
| `movil/app/src/main/.../Ui.kt` | Quitadas referencias a `isCloudServer`, `waking`, `HostingScreen`, `VpsScreen`. Simplificado diálogo de desconexión. |
| `movil/app/src/main/.../Wizard.kt` | Reemplazado por `PantallaConfiguracionLocal` (configuración solo local, sin Render). |
| `movil/app/src/main/.../Onboarding.kt` | Reemplazadas `HostingScreen` y `VpsScreen` por `PantallaBienvenidaLocal`. |
| `movil/app/src/main/.../Cuentas.kt` | Simplificado: solo añadir cuenta local, sin selector nube/VPS. |
| `movil/app/src/main/.../Home.kt` | `ModeChip` simplificado (solo "Local"). `startWith` sin parámetro `kind`. |
| `movil/app/src/main/.../Drawer.kt` | `InterruptorServidor` simplificado (indicador de motor local). `PanelLateral` sin referencias a nube/VPS. |
| `movil/app/src/main/.../Voz.kt` | Quitadas referencias a `Screen.Hosting`/`Screen.Vps`. `startWith` sin `kind`. |

## Archivos nuevos

| Archivo | Qué hace |
|---------|----------|
| `LocalMotorService.kt` | Servidor HTTP local en el Android que expone la API de Wichinion en `127.0.0.1:4097`. Gestiona sesiones, mensajes, eventos SSE, modelos, claves NVIDIA, MCP y archivos. |
| `AluLocal.kt` | ALU (Aritmética Lógica Unitaria) local: suma, resta, multiplicación, división, potencia, módulo, raíz cuadrada, logaritmo, ln, sen, cos, tan, redondear. Ejecuta en el celular, sin servidor. |
| `BusquedaWebLocal.kt` | Búsqueda web local desde el celular (DuckDuckGo HTML). Devuelve hasta 5 resultados con título y enlace. Incluye `abrirEnNavegador`. |

## Cómo funciona ahora

1. Al instalar la app, al abrirla se inicia automáticamente `LocalMotorService` (Wichinion local en el celular).
2. La app se conecta a `http://127.0.0.1:4097` (motor local).
3. El usuario configura su contraseña de Wichi y su clave de API de NVIDIA NIM (se guarda en el celular).
4. El modelo de IA puede usar las herramientas MCP integradas: `alu` (cálculos exactos) y `buscar_web` (búsqueda en internet).
5. No necesita Render, ni VPS, ni PC prendida. Solo necesita internet para los modelos de NVIDIA NIM y para la búsqueda web.

## Queda por hacer (compilación)

- Abrir el proyecto en **Android Studio** (`D:\Wichi\movil`).
- Sincronizar Gradle y compilar el APK de release.
- El logo de Wichi ya está presente en:
  - `movil/app/src/main/res/drawable-nodpi/logo_wichi.png`
  - `movil/app/src/main/res/drawable-nodpi/ic_fg_wichi.png`
  - `movil/app/src/main/res/mipmap-*/ic_launcher.png` (todas las resoluciones)
- El APK generado se puede subir a la Release v0.5.80 en GitHub.

## Nota sobre Wichinion real

El `LocalMotorService.kt` actual implementa un servidor HTTP básico compatible con la API de Wichinion. Para una integración completa con el motor Wichinion real (Node.js en `D:\Wichi\motor`), se podría:
- Embeber un runtime de Node.js en Android (complejo, aumenta el APK), o
- Reescribir las funciones clave de Wichinion en Kotlin dentro de la app.

La arquitectura actual permite que la app funcione de forma independiente con ALU y Búsqueda Web integradas, y el chat se conecta al motor local.
