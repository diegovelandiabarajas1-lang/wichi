## Volver atrás, memoria larga y acceso desde fuera de casa

- **Wichinion 0.5.9: compactar conversaciones largas.** Cuando la conversación se acerca al límite del modelo, el motor resume lo antiguo y conserva lo reciente y tu última petición, en vez de fallar.
- **Volver atrás en el código.** Antes de cada cambio el motor guarda un punto de restauración del proyecto (sin tocar tu git). Puedes volver a cualquiera desde la conversación.
- **Aviso de acciones irreversibles.** Si el agente va a hacer algo que no se puede deshacer (borrar, forzar un push, vaciar una base de datos…), te avisa y pregunta, incluso en modo Auto. Se puede desactivar en Auto (`MOTOR_AVISO_IRREVERSIBLE`).
- **Formato pedido por ti.** Si dices «solo dime "listo" o "falló"», la respuesta final tiene que ser exactamente eso; si el agente escribe un informe, el motor le obliga a responder de nuevo (hasta 2 veces).
- **Pasarela:** el aviso de cambio de modelo ya no se mete dentro del texto de la respuesta; el motor lo recibe aparte.
- **La VM puede instalar apps de un catálogo cerrado** (con comprobación de hash); el modelo solo elige el id.
- **Acceso desde fuera de casa con Tailscale** (privado, nunca público): `entorno remoto` y ajuste «Acceso desde fuera de casa» en el escritorio, con código QR. Requiere activar HTTPS en tu red de Tailscale y, para la PWA, el origen permitido (`-Cors`).
- **Sin emojis:** la PWA usa 28 iconos de línea propios; el escritorio, VS Code y Android usan iconos o texto en su lugar. El escritorio ya muestra iconos vectoriales en Detener, Renombrar, Aprobar plan y Copiar.

Nota: el paquete de macOS lleva el motor nuevo, pero su aplicación visual es la de la 0.5.47 (aún sin recompilar para Mac).

Archivos: AI-Mobile.apk (Android), Wichi-win-x64.zip, Wichi-win-x64-local.zip (con Wichinion y la pasarela, sin Docker) y Wichi-macOS.tar.gz.
