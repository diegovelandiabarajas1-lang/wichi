# Compatibilidad Motor vs OpenCode (2026-11-19 20:59 UTC)

Comprobaciones: **29** · iguales: **28** · claves que faltan en el Motor: **5** · tipos distintos: **0** · estados distintos: **0** · claves extra del Motor (informativo): 0

✅ **GET /api/info**
✅ **401 sin credenciales**
✅ **404 ruta desconocida**
✅ **GET /api/session/active**
✅ **404 sesión inexistente**
✅ **400 cursor+order**
✅ **GET /api/model?types=chat (nvidia)**
✅ **GET /api/provider (nvidia)**
✅ **GET /api/integration/nvidia**
✅ **GET /api/command**
✅ **GET /api/skill**
✅ **GET /api/mcp**
✅ **GET /api/permission/request**
✅ **GET /api/permission/saved**
✅ **GET /api/fs/list**
✅ **POST /api/session**
✅ **GET /api/session/{id}**
✅ **POST …/model (204)**
✅ **POST …/interrupt (sin ejecución)**
✅ **GET …/permission**
✅ **POST …/prompt**
✅ **la ejecución termina (chat)**
✅ **GET …/message (user+assistant+idle)**
✅ **GET …/message?order=desc&limit=1**
✅ **GET /api/session/{id} tras responder**
✅ **GET /api/experimental/session/{id}/export**
✅ **la ejecución termina (agente con read)**
✅ **parte «tool» de un mensaje (read)**
✅ **mensaje assistant con herramienta**
❌ **GET /api/session (lista, con sesiones ya usadas)**
   - FALTA en Motor: $.data[].permissions (array)
   - FALTA en Motor: $.data[].permissions[] (object)
   - FALTA en Motor: $.data[].permissions[].action (string)
   - FALTA en Motor: $.data[].permissions[].resource (string)
   - FALTA en Motor: $.data[].permissions[].effect (string)
✅ **eventos SSE (24 tipos en OpenCode, 23 en el Motor)**
   - (info) OpenCode emite project.updated; el Motor no
   - (info) OpenCode emite session.instructions.updated; el Motor no
   - (info) el Motor emite session.tool.input.delta; OpenCode no en estas pruebas
