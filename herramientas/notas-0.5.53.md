## Seguridad del motor y del stack local

Wichinion 0.5.13 y el stack local cierran estos huecos, que encontré revisando el código (con pruebas para cada uno):

- **SSRF con direcciones IPv6 «mapeadas».** `webfetch` bloqueaba `http://[::ffff:127.0.0.1]/` pero **dejaba pasar** la misma dirección escrita en hexadecimal (`[::ffff:7f00:1]`), que llega a 127.0.0.1. Ahora todas las formas de una dirección interna se reconocen (IPv4 mapeadas e incrustadas, NAT64, 6to4, Teredo, rangos de documentación y de pruebas, `fe80::%zona`).
- **DNS fijado al conectar.** Antes el nombre se resolvía una vez para comprobar y otra para conectar: un DNS malicioso podía contestar «pública» y luego «127.0.0.1». Ahora la comprobación se hace en el mismo `lookup` que usa el socket.
- **Bombas de descompresión.** Una respuesta de pocos KB que se expande a decenas de MB se corta por el tope de tamaño después de descomprimir.
- **Archivos de secretos.** Además de `.env` y compañía, el agente ya no lee ni escribe llaves y certificados (`*.pem`, `*.key`, `*.p12`, `*.pfx`, `*.kdbx`, `id_ecdsa`…), `.pgpass`, `.htpasswd`, ni nada dentro de `.aws`, `.ssh`, `.gnupg` o `.kube`.
- **Entorno de procesos hijos.** Se quitan también `*_PASS`, cookies, `DATABASE_URL`, DSN y variables privadas.
- **Registros sin claves.** Se tapan claves de OpenAI, GitHub, AWS, Slack, Tailscale (`tskey-…`) y llaves privadas, no solo las de NVIDIA.
- **Cabeceras de la API:** `X-Frame-Options: DENY` y `Content-Security-Policy` (`frame-ancestors 'none'`).
- **El puente de Chrome y la pasarela NIM escuchaban en toda la red** (`0.0.0.0`), incluida la de Tailscale. Ahora solo en este equipo (`127.0.0.1`): el contenedor de Docker Desktop los alcanza igual por `host.docker.internal` (comprobado). Además, el emparejamiento del puente solo se acepta desde este equipo: `Origin` y `Host` los escribe quien llama y se podían fingir desde otro equipo de la red durante los 3 minutos de la ventana.

Pruebas nuevas: 12 en `test/seguridad2.test.js`. La suite completa del motor sigue verde.

Incluye todo lo de la 0.5.52 (estabilidad del motor).

Archivos: AI-Mobile.apk (Android), Wichi-win-x64.zip, Wichi-win-x64-local.zip (con Wichinion y la pasarela, sin Docker) y Wichi-macOS.tar.gz.
