---
name: wichinion-render-prueba
description: Wichinion corre en Render (servicio wichinion-prueba) en paralelo al Cowork de OpenCode; repo wichinion-render; falta probarlo con clientes reales
metadata:
  type: project
---

Desde el 20-nov-2026 hay un segundo servicio gratuito en Render: **wichinion-prueba** (https://wichinion-prueba.onrender.com), creado por Blueprint desde el repo público `diegovelandiabarajas1-lang/wichinion-render` (código en `D:\Wichi\render\wichinion-render`). El Cowork de OpenCode (`opencode-movil`) NO se tocó.

Verificado: 401 sin clave, API 2.3.0 con engine wichinion 0.3.2, CORS abierto para la PWA (`https://diegovelandiabarajas1-lang.github.io`), 7 skills y ALU conectada. La contraseña la generó Render y está en `D:\Wichi\equipo\claves.json` (clave `wichinion-prueba`) y en `wichinion-prueba-conexion.txt` (enlace de la PWA incluido; SECRETO).

**Why:** Diego quiere cambiar el Cowork a Wichinion cuando demuestre ser igual de fiable; se prueba unos días con APK/PWA reales antes de reemplazar.

**How to apply:** falta (1) que Diego guarde su clave de NVIDIA en ese servidor y pruebe chat, adjuntos, archivos, copia/restauración tras reinicio y el guardián con una tarea de >15 min; (2) generación de imágenes (imagen.sh lee la clave de /root/.wichi/nvidia.key, que Wichinion no deja escribir: probablemente fallará); (3) al decidir el cambio, apuntar los APK del equipo al nuevo servicio. Ver [[wichi-motor]] y [[wichi-pwa-ios]].
