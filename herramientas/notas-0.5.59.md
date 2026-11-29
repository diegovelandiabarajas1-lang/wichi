## El límite de tamaño al agregar una app a la VM ahora es el real (600 MB, no 4000)

Bug encontrado por Diego: agregó Blender al catálogo de la VM desde Mi PC → Escritorio virtual, pero el agente nunca
lo veía. La app dejaba poner hasta 4000 MB, pero el servidor dentro de la VM solo acepta hasta 600 MB — con más, la
entrada se descarta en silencio (solo queda un aviso en un registro que nadie ve). Corregido: el formulario ahora
avisa el límite real (hasta 600 MB) y lo hace cumplir antes de guardar la entrada, para que no se pueda crear algo
que la VM va a rechazar sin decir nada.

Archivos: AI-Mobile.apk (Android, sin cambios en esta versión), Wichi-win-x64.zip, Wichi-win-x64-local.zip (con
Wichinion y la pasarela, sin Docker) y Wichi-macOS.tar.gz.
