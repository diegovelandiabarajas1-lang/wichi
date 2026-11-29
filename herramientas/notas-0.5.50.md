## Límite de gasto, modelo propio para Plan y rechazo automático de permisos

Wichinion 0.5.10 añade tres controles por conversación (por ahora se manejan con la API del motor; las apps todavía no tienen ajustes para ellos):

- **Límite de gasto:** `limiteTokens` en la conversación (o `MOTOR_LIMITE_TOKENS` para todo el servidor). Cuenta tokens de entrada, salida y razonamiento; al alcanzarlo, el agente se corta antes de llamar al modelo y dice cuánto se gastó. `0` es sin límite.
- **Modelo propio para el modo Plan:** `MOTOR_MODELO_PLAN`. Plan usa ese modelo; Build y Auto usan el de la conversación.
- **Rechazo automático por categoría de permiso:** `rechazar: ["shell", …]` en la conversación o `MOTOR_RECHAZAR` en el servidor (edit, shell, mcp, webfetch, websearch, read, grep, glob). Vale también en modo Auto y no pregunta.

Pruebas nuevas: 9 (`test/politicas.test.js`).

Incluye todo lo de la 0.5.49 (iconos de línea, acceso privado con Tailscale, volver atrás, compactación y aviso de acciones irreversibles).

Archivos: AI-Mobile.apk (Android), Wichi-win-x64.zip, Wichi-win-x64-local.zip (con Wichinion y la pasarela, sin Docker) y Wichi-macOS.tar.gz.
