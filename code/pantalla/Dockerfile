# Escritorio virtual de Wichi («Wichi usa tu computadora» en una máquina ligera y desechable).
# Xvfb (pantalla virtual) + Openbox (gestor de ventanas mínimo) + Firefox + xterm, con un servidor MCP que Wichi usa para ver y manejar la pantalla.
# Usuario sin privilegios. OJO: /workspace SÍ es una carpeta real del equipo, montada en lectura y escritura para que el escritorio
# (Firefox, terminal) comparta archivos con la carpeta de trabajo del agente — no es un sandbox aislado de tus archivos de proyecto.
# Un exploit en Firefox dentro de la VM podría escribir ahí. La única carpeta realmente aislada es /priv/datos (la app Wichi interna).
FROM debian:bookworm-slim

ENV DEBIAN_FRONTEND=noninteractive \
    DISPLAY=:99 \
    PANTALLA_ANCHO=1280 \
    PANTALLA_ALTO=800 \
    PANTALLA_PUERTO=8931 \
    PANTALLA_VNC_PUERTO=8932 \
    LANG=C.UTF-8

RUN apt-get update && apt-get install -y --no-install-recommends \
      xvfb openbox xdotool xclip imagemagick x11-utils xterm \
      firefox-esr fonts-dejavu-core fonts-noto-color-emoji \
      nodejs ca-certificates dbus-x11 xz-utils unzip curl \
      x11vnc python3 python3-websockify \
    && rm -rf /var/lib/apt/lists/* \
    && useradd -m -u 1000 -s /bin/bash wichi \
    && useradd -m -u 1001 -s /usr/sbin/nologin wichiapp

# noVNC: cliente web (HTML/JS) que traduce VNC a algo que cualquier navegador entiende — así la PWA, la app de
# escritorio y la de Android pueden mostrar/manejar la VM con solo un iframe/webview, sin instalar nada aparte.
# Esto es un camino PARALELO al MCP de arriba: el agente nunca pasa por aquí, así que lo que el usuario escriba
# en esta pantalla (contraseñas, etc.) nunca le llega al modelo.
RUN curl -fsSL https://github.com/novnc/noVNC/archive/refs/tags/v1.5.0.tar.gz | tar -xz -C /opt && mv /opt/noVNC-1.5.0 /opt/noVNC

# Firefox sin páginas de bienvenida, avisos ni telemetría, sin cerrar la ventana al cerrar la última pestaña, sin aviso de «restaurar pestañas»,
# con rechazo automático de banners de cookies y bloqueador de anuncios (uBlock Origin): la captura queda limpia y no se pierden pasos.
RUN mkdir -p /etc/firefox/policies && printf '%s' '{"policies":{"DisableTelemetry":true,"DisableFirefoxStudies":true,"OverrideFirstRunPage":"","OverridePostUpdatePage":"","DontCheckDefaultBrowser":true,"DisableProfileImport":true,"NoDefaultBookmarks":true,"DisableFirefoxAccounts":true,"PasswordManagerEnabled":false,"OfferToSaveLogins":false,"Preferences":{"browser.tabs.closeWindowWithLastTab":{"Value":false,"Status":"default"},"browser.sessionstore.resume_from_crash":{"Value":false,"Status":"default"},"browser.startup.page":{"Value":0,"Status":"default"},"media.webspeech.synth.enabled":{"Value":false,"Status":"default"},"cookiebanners.service.mode":{"Value":1,"Status":"default"},"permissions.default.desktop-notification":{"Value":2,"Status":"default"},"browser.aboutwelcome.enabled":{"Value":false,"Status":"default"},"browser.shell.checkDefaultBrowser":{"Value":false,"Status":"default"}},"ExtensionSettings":{"uBlock0@raymondhill.net":{"installation_mode":"force_installed","install_url":"https://addons.mozilla.org/firefox/downloads/latest/ublock-origin/latest.xpi"}}}}' > /etc/firefox/policies/policies.json

COPY servidor/mcp-pantalla.mjs /opt/pantalla/mcp-pantalla.mjs
# Catálogo cerrado de apps instalables (URL https + SHA-256 por entrada); el modelo solo puede pedir un «id» de aquí
COPY catalogo.json /opt/pantalla/catalogo.json
# El juego Carros (cliente Linux exportado de Godot): se abre con abrir_aplicacion «juego» y escribe su registro en /tmp/juego.log
COPY juego/ /opt/juego/
# La app Wichi de escritorio (build Linux): corre aquí dentro y guarda sus datos en /datos (una carpeta del equipo, montada al encender la VM)
COPY app/ /opt/wichi-app/
COPY entrada.sh /opt/pantalla/entrada.sh
RUN chmod 0755 /opt/pantalla/entrada.sh && chmod 0755 /opt/juego/Carro.x86_64 /opt/wichi-app/Wichi 2>/dev/null || true

# Carpeta privada de la app Wichi: /priv es del usuario 1001 con permiso 0700, así que el usuario del escritorio (1000) no puede entrar,
# aunque la carpeta del equipo montada en /priv/datos tenga permisos laxos (Docker Desktop en Windows).
RUN mkdir -p /priv/datos && chown -R 1001:1001 /priv && chmod 700 /priv
VOLUME ["/priv/datos"]
# Arranca como root solo para bajar de privilegios cada aplicación (ver entrada.sh y servidor/mcp-pantalla.mjs)
WORKDIR /
EXPOSE 8931 8932
HEALTHCHECK --interval=15s --timeout=3s --start-period=10s CMD node -e "fetch('http://127.0.0.1:'+(process.env.PANTALLA_PUERTO||8931)+'/health').then(r=>process.exit(r.ok?0:1)).catch(()=>process.exit(1))"
ENTRYPOINT ["/opt/pantalla/entrada.sh"]
