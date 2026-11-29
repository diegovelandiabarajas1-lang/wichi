## Seguridad de la app: contraseñas y claves cifradas en el teléfono

- **Android: tus contraseñas y claves ya no se guardan en texto plano.** Las cuentas de servidor (con su contraseña), tu clave de NVIDIA, las de tus conectores MCP y el token de Spotify vivían en `SharedPreferences` normales: legibles con un teléfono rooteado, un backup de ADB, o malware con permisos elevados. Ahora se cifran en reposo con el Keystore de Android (AES-256-GCM). La migración es automática y silenciosa: tus datos guardados pasan solos al almacén cifrado la primera vez que abras la app, sin que tengas que hacer nada.
- **Revisión del escritorio (Windows/Mac), VS Code y la PWA:** sin cambios de código — ya estaban bien protegidos (contraseñas en DPAPI/Llavero/libsecret según el sistema, enlaces solo http/https, el chat escapa el HTML antes de interpretarlo).
- **Hallazgo documentado, sin corregir por código (decisión tuya):** la PWA guarda tus servidores (con su contraseña) en el `localStorage` de `usuario.github.io`, un origen que **comparten todos tus repos con GitHub Pages**. Un script en cualquiera de esos otros proyectos podría leer esas contraseñas. El arreglo real es un dominio propio para la PWA, o mover los otros proyectos a otro dominio — queda explicado en `pwa/LEEME.md`.

Incluye todo lo de la 0.5.54 (identidad por Tailscale y auditoría de seguridad).

Archivos: AI-Mobile.apk (Android), Wichi-win-x64.zip, Wichi-win-x64-local.zip (con Wichinion y la pasarela, sin Docker) y Wichi-macOS.tar.gz.
