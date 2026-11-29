## «Mi PC» maneja todo, botón «Gasto» y el motor ya no pierde el puente ni la VM

- **Wichinion 0.5.11: reconexión automática de herramientas.** Si el puente de Chrome (`browser_*`) o la VM (`pantalla_*`) se encendían después que el motor, quedaban marcados como caídos y el agente decía «no tengo esas herramientas». Ahora el motor reintenta los servidores caídos antes de cada paso (como mucho cada 15 s, sin frenar el turno más de 4 s). Pruebas nuevas: `test/mcp-reintento.test.js`.
- **Panel «Mi PC» (escritorio de Windows):** además de Docker, Wichinion, el puente de Chrome y la pasarela NIM, ahora enciende y apaga el **escritorio virtual (VM)**, el **entorno de desarrollo** y el **acceso desde fuera de casa (Tailscale)**, con su estado en vivo. «Encender todo» y «Apagar todo» los incluyen.
- **Botón «Gasto» en el chat (escritorio):** cuánto ha gastado la conversación, un límite de gasto con atajos (sin límite, 100 mil, 500 mil, 1 millón, 5 millones) y casillas para lo que el agente no podrá hacer ni en modo Auto (comandos, archivos, internet, conectores).
- Incluye todo lo de la 0.5.50: límite de gasto, modelo propio para Plan (`MOTOR_MODELO_PLAN`) y rechazo automático por categoría de permiso en el motor.
- Banco de pruebas: guarda cada corrida con su conversación y el veredicto del juez (`banco/datos.mjs`), para un posible fine-tuning futuro.

Pendiente: los ajustes de gasto y permisos aún no están en Android, PWA ni VS Code; el modelo de Plan se configura con `MOTOR_MODELO_PLAN` en el servidor.

Archivos: AI-Mobile.apk (Android), Wichi-win-x64.zip, Wichi-win-x64-local.zip (con Wichinion y la pasarela, sin Docker) y Wichi-macOS.tar.gz.
