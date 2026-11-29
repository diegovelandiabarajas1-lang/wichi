# Entorno de desarrollo aislado de Wichi

Un contenedor Docker donde el agente **compila y prueba de verdad** los proyectos de la carpeta de trabajo, sin tocar nada más del PC.
(No es para armar el APK ni la app de Wichi: eso es «Meta-Wichi» y se hace fuera.)

## Qué trae
`wichi-dev`: git, Node 24 + npm, Python 3, .NET 8 SDK, JDK 17, g++/make. Usuario `dev` sin privilegios (uid 1000), sistema de archivos de **solo lectura** (escribe solo en `/workspace`, su carpeta personal `~` —un volumen de caché— y `/tmp`), `cap-drop ALL`, sin `sudo`, sin socket de Docker, **3 GB de RAM y 3 CPU** (configurable), 1024 procesos como máximo.

## Cómo se aísla
- **Red:** `wichi-dev` está en una red Docker *interna* (`wichi-dev-net`, sin salida). Lo único con salida es `wichi-proxy`, un proxy que **solo deja pasar a registros de paquetes** (npm, PyPI, NuGet, Maven, Gradle, Debian), solo puertos 80/443, nunca a IP directas ni a direcciones privadas (comprueba la IP ya resuelta, así que no sirve engañar con nombres). `github.com`, `curl` a un sitio cualquiera, `git push`, la nube de metadatos, `host.docker.internal`: todo bloqueado. Publicar nunca lo hace el agente a solas.
- **Archivos:** solo ve `/workspace` (la misma carpeta de trabajo del motor). No ve discos, usuarios ni claves del PC.
- **Motor ↔ entorno:** el motor (`wichi-motor`) está en la misma red interna y manda los comandos por HTTP a un servidor de ejecución (`:8940`, con clave) que los corre dentro del contenedor. Si el cliente se desconecta (detienes al agente), el comando y sus hijos se matan.
- **Política de shell:** con el entorno encendido, el código en línea, las variables y la red por el proxy dejan de ser «estrictos» (el agente puede correr `npm test`, `python3 -c …`, `dotnet run` sin que cada uno pida permiso exacto); siguen denegados `sudo`, `curl | sh`, `docker`, claves, etc., y siguen siendo estrictos tocar archivos de configuración del agente/proyecto y subir de carpeta.
- **Entorno apagado:** el comando cae al shell mínimo del motor (Node, git, perl) y el resultado lo avisa.

## Uso
```powershell
powershell -File D:\Wichi\entorno\entorno.ps1 iniciar     # construye si falta, enciende y conecta el motor (la primera vez lo recrea con MOTOR_SHELL_URL)
powershell -File D:\Wichi\entorno\entorno.ps1 estado
powershell -File D:\Wichi\entorno\entorno.ps1 detener
```
- Se **apaga solo tras 30 min sin comandos** y no arranca con Docker: se enciende cuando hace falta. Memoria: `-Memoria 4g`, CPU: `-Cpus 4`, inactividad: `-InactividadMin 60`.
- WSL tiene ahora **5 GB** (`~/.wslconfig`; copia del anterior en `.wslconfig.antes-5gb`). Si quieres volver a 1,75 GB: copia la antigua y `wsl --shutdown`.

## Pruebas
- `node --test pruebas/proxy.test.js` — lista permitida, DNS rebinding, IP privadas.
- `node pruebas/aislamiento.mjs` — con el entorno encendido: herramientas, usuario sin privilegios, sistema de archivos, red (npm sí; example.com, github.com, el host, la nube no), y compilar de verdad un proyecto .NET (NuGet por el proxy) y correr `node --test`.
- Motor: `D:\Wichi\motor\test\entorno.test.js` (servidor falso).

## Límites conocidos
- El motor y el entorno comparten red, así que el agente puede *alcanzar* la API del motor (`wichi-motor:4097`), que exige contraseña y bloquea tras intentos fallidos (verificado: 401 sin clave).
- La carpeta `/workspace` es la carpeta real del proyecto: el agente puede dañarla (por eso Build pregunta y Auto no; usa git en tus proyectos).
- Imagen de 2,1 GB. Para una más liviana: `docker build --build-arg CON_DOTNET=0 --build-arg CON_JDK=0 -t wichi-dev .`

## Acceso desde fuera de casa (Tailscale)
`node remoto.mjs estado | iniciar-sesion | publicar | detener [--puerto 4097]` (imprime JSON). Con Tailscale en el PC y en el celular (misma cuenta), el celular o la PWA llegan al Motor por una dirección https privada (`https://<equipo>.<red>.ts.net`) sin abrir puertos ni exponerlo a internet.
- No publica un Motor sin contraseña ni uno apagado; nunca usa `funnel` (y avisa si la publicación quedó abierta a todo internet).
- Hace falta HTTPS activado en la cuenta de Tailscale (una vez): https://login.tailscale.com/admin/dns
- La PWA pide además `MOTOR_CORS`: `powershell -File entorno.ps1 conectar-motor -Forzar -Cors https://diegovelandiabarajas1-lang.github.io`.
- La app de escritorio lo maneja en Ajustes → «Acceso desde fuera de casa» (estado, entrar, activar, QR, desactivar).
- Pruebas (con un tailscale falso, sin instalarlo): `node --test pruebas/remoto.test.js`.
