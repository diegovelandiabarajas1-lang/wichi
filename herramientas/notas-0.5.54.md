## Identidad por Tailscale y una auditoría real de seguridad

Para esta versión, además de lo planeado, se corrió una auditoría adversaria (4 pruebas acotadas, solo contra servicios propios en 127.0.0.1) que encontró y corrigió fallos reales:

- **Crítico, corregido:** el escritorio publicaba el motor a toda la red local (`-p 4097:4097` sin `127.0.0.1:` delante), no solo a este equipo. Combinado con la identidad por Tailscale, eso dejaba forzar la contraseña y fingir el usuario permitido desde la misma Wi-Fi, saltándose Tailscale por completo. Ahora se publica solo en `127.0.0.1`, igual que ya hacía el otro camino de arranque. El motor además avisa con nivel crítico si alguna vez vuelve a quedar mal publicado mientras confía en el proxy.
- **Bloqueo por dispositivo, no compartido:** con `MOTOR_TRUST_PROXY=1`, cada dispositivo de Tailscale tiene su propio contador de intentos fallidos (antes todos compartían uno, por `127.0.0.1`).
- **Lista de usuarios permitidos** (`MOTOR_TS_LOGINS`), opcional, solo para lo que llega por el proxy.
- **`remoto.mjs detener`** ya no borra todas tus reglas de Tailscale Serve: solo la de Wichi.
- **Auditoría sin contenido:** los puntos de restauración anotaban un trozo de tu mensaje (con lo que hubieras pegado) en el registro de seguridad. Ya no.
- **Puente de Chrome:** una ruta `/workspace/../../...` podía escapar de la carpeta de trabajo; el emparejamiento ahora dura 60 s y se cierra con el primer intento, acierte o no.
- **Pasarela NIM:** defensa contra DNS rebinding (exige Host local).
- **Comparación de contraseña:** por hash, sin fuga de longitud por temporización.
- **VM:** la documentación ya dice con claridad que monta dos carpetas del equipo, no una, y qué implica eso.

Incluye todo lo de la 0.5.53 (seguridad del motor y del stack local).

Archivos: AI-Mobile.apk (Android), Wichi-win-x64.zip, Wichi-win-x64-local.zip (con Wichinion y la pasarela, sin Docker) y Wichi-macOS.tar.gz.
