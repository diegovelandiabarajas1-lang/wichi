## Iconos en lugar de emojis y acceso privado con Tailscale probado

- **Iconos de línea:** la PWA 0.7.0 (28 iconos), la extensión de VS Code 0.3.4 (Equipo, Archivos, Enviar, Detener, modo Plan/Build/Auto, Copiar), el escritorio (Detener, Renombrar, Aprobar plan, Copiar) y Android (Equipo, modo, flecha de volver) usan iconos propios y no emojis.
- **Acceso desde fuera de casa (Tailscale):** probado de extremo a extremo con Tailscale real: el Motor se publica por HTTPS privado (solo dentro de tu red, sin `funnel`), la PWA queda permitida con `-Cors`, y un celular con Tailscale llegó al Motor. Pendiente de probar desde otra red distinta a la de casa.
- Incluye todo lo de la 0.5.48 (volver atrás, compactar conversaciones largas, aviso de acciones irreversibles, formato estricto, catálogo de apps de la VM).

Archivos: AI-Mobile.apk (Android), Wichi-win-x64.zip, Wichi-win-x64-local.zip (con Wichinion y la pasarela, sin Docker) y Wichi-macOS.tar.gz.
