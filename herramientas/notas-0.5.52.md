## Estabilidad del motor

Wichinion 0.5.12 se vuelve más difícil de tumbar y explica mejor lo que falla:

- **Errores sueltos ya no lo tumban.** Una promesa rechazada o una excepción que nadie atrapó se registra (con los secretos tapados) y el motor sigue con todas las conversaciones. Si ocurren 5 en menos de un minuto, guarda lo pendiente y sale para que Docker (o la app) lo reinicie limpio.
- **Pasarela apagada, explicado.** Cuando el servidor de modelos local (la pasarela NIM en el puerto 8780, Colibri…) rechaza la conexión, el error ahora dice que no está encendido y cómo encenderlo, en lugar de solo `ECONNREFUSED`.
- **Suite completa del motor verde:** 169 pruebas, corridas dos veces seguidas sin ninguna inestable.
- **Automatización:** `herramientas/sacar-version.ps1` saca una versión completa (números, paquetes de Windows, Android y Mac, publicación y redespliegue del motor) en serie.

Incluye todo lo de la 0.5.51 (panel «Mi PC» con VM, entorno y Tailscale, botón «Gasto» y reconexión automática de herramientas).

Archivos: AI-Mobile.apk (Android), Wichi-win-x64.zip, Wichi-win-x64-local.zip (con Wichinion y la pasarela, sin Docker) y Wichi-macOS.tar.gz.
