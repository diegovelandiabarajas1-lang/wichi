# Integración con GitHub Copilot

## Qué hace

Permite usar Wichi como asistente dentro de GitHub Copilot en VS Code o GitHub.com, combinando las capacidades de Wichi con el entorno de desarrollo.

## Requisitos

- Una cuenta de GitHub
- Un token de acceso personal (PAT) con permisos de repositorio

## Cómo configurarlo

1. Ve a [github.com/settings/tokens](https://github.com/settings/tokens)
2. Pulsa **Generate new token** → **Generate new token (classic)**
3. Dale un nombre (ej. «Wichi Copilot»)
4. Selecciona los permisos necesarios:
   - `repo` (acceso completo a repositorios)
   - `read:user` (leer perfil de usuario)
5. Pulsa **Generate token** y copia el valor (empieza por `ghp_…`)
6. Abre **Wichi para PC** o **Wichi Móvil**
7. Ve a **Ajustes → Integraciones**
8. Busca la tarjeta **GitHub Copilot** y pulsa **Configurar**
9. Escribe tu token de GitHub y pulsa **Guardar Copilot**

## Qué puedes hacer

- Usar Wichi como asistente de código dentro de Copilot
- Consultar explicaciones de código desde Wichi
- Generar y revisar código con asistencia de IA
- Integrar Wichi en tu flujo de desarrollo

## Seguridad

- Tu token de GitHub se guarda cifrado en el servidor Wichi
- Solo tiene los permisos que le otorgaste en GitHub
- Puedes revocar el token en cualquier momento desde github.com/settings/tokens
