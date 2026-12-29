# Código de Wichi 0.5.83

| Carpeta | Qué es |
|---|---|
| `escritorio/` | App de PC (.NET 8 + Avalonia): Windows, Linux y macOS |
| `movil/` | App de Android (Kotlin + Compose) |
| `motor/` | Wichinion, el motor de Wichi (Node.js) |
| `cli/` | Wichi CLI |
| `vscode/` | Extensión de VS Code |
| `pantalla/` | Máquina virtual y pantalla remota |
| `stack/tools/` | Puente de Chrome y pasarela NIM que van en los paquetes |
| `web/`, `wichi-web-verde/` | Sitio web |
| `render/` | Despliegues en la nube |
| `_construccion-mac/` | Script que arma el paquete de macOS |
| `Wichi.VisualDemo/` | Prototipo visual |
| `docs/` | Diseño y documentación |

Las carpetas de la raíz del repositorio son anteriores; el código actual es este.

## Para compilar falta, a propósito

- `movil/app/libs/sherpa-onnx-static-link-onnxruntime-2.0.4.aar`: se descarga de las releases de k2-fsa/sherpa-onnx.
- La llave de firma de Android (no se publica).
- Compilados, dependencias (`node_modules`, NuGet), modelos y datos locales.
- Los scripts de empaquetado esperan el puente de Chrome y la pasarela NIM en `../../ProyectNona/OpenCode/tools`; aquí están en `stack/tools/`.
