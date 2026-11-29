# Integración con Slack

## Qué hace

Lleva las respuestas de Wichi a un canal o mensaje directo de Slack, permitiendo que tu equipo reciba asistencia de IA directamente en Slack.

## Requisitos

- Un workspace de Slack
- Permisos para crear aplicaciones o instalar bots en el workspace
- Un token de bot de Slack (`xoxb-…`)

## Cómo configurarlo

1. Ve a [api.slack.com/apps](https://api.slack.com/apps)
2. Pulsa **Create New App** y elige **From scratch**
3. Dale un nombre (ej. «Wichi») y selecciona tu workspace
4. En **OAuth & Permissions**, añade estos scopes de bot:
   - `chat:write`
   - `channels:read`
   - `groups:read`
   - `im:read`
   - `im:write`
5. Pulsa **Install App to Workspace** y autoriza
6. Copia el **Bot User OAuth Token** (empieza por `xoxb-…`)
7. Abre **Wichi para PC** o **Wichi Móvil**
8. Ve a **Ajustes → Integraciones**
9. Busca la tarjeta **Slack** y pulsa **Configurar**
10. Escribe el token y el canal (ej. `#general` o `@usuario`)
11. Pulsa **Guardar Slack**

## Qué puedes hacer

- Enviar respuestas de Wichi a canales de Slack
- Recibir notificaciones de Wichi en mensajes directos
- Consultar el estado de proyectos desde Slack
- Integrar Wichi en flujos de trabajo del equipo

## Seguridad

- El token de bot se guarda cifrado en el servidor Wichi
- Solo tienes acceso a los canales donde el bot es miembro
- Puedes revocar el token en cualquier momento desde api.slack.com/apps
