#!/bin/sh
# Arranca la pantalla virtual y el gestor de ventanas como usuario sin privilegios (1000) y el servidor MCP como root,
# que solo lo usa para lanzar cada aplicación con el usuario que le toca (sin capacidades y sin poder subir privilegios).
set -e
rm -f /tmp/.X99-lock
BAJAR="setpriv --reuid=1000 --regid=1000 --clear-groups --inh-caps=-all --bounding-set=-all --no-new-privs env HOME=/home/wichi"
# -ac: las aplicaciones de los dos usuarios se dibujan en la misma pantalla
$BAJAR Xvfb "$DISPLAY" -ac -screen 0 "${PANTALLA_ANCHO}x${PANTALLA_ALTO}x24" -nolisten tcp >/dev/null 2>&1 &
i=0; while ! xdpyinfo -display "$DISPLAY" >/dev/null 2>&1; do i=$((i+1)); [ $i -gt 50 ] && { echo "Xvfb no arrancó" >&2; exit 1; }; sleep 0.2; done
$BAJAR openbox >/dev/null 2>&1 &
$BAJAR xsetroot -solid '#2b2f36' 2>/dev/null || true

# VNC directo (camino PARALELO al MCP, sin que el modelo vea nada): PANTALLA_VNC_PASSWORD la pone quien enciende
# la VM (la app de Wichi), nunca el agente. Sin contraseña, no se levanta VNC (mejor cerrado que abierto sin clave).
if [ -n "$PANTALLA_VNC_PASSWORD" ]; then
  mkdir -p /tmp/vnc
  x11vnc -storepasswd "$PANTALLA_VNC_PASSWORD" /tmp/vnc/passwd >/dev/null 2>&1
  x11vnc -display "$DISPLAY" -forever -shared -noxdamage -noshm -rfbauth /tmp/vnc/passwd -rfbport 5900 -quiet >/tmp/x11vnc.log 2>&1 &
  websockify --web /opt/noVNC "0.0.0.0:${PANTALLA_VNC_PUERTO}" localhost:5900 >/tmp/websockify.log 2>&1 &
else
  echo "PANTALLA_VNC_PASSWORD no definido: VNC directo deshabilitado (seguro por defecto)" >&2
fi

exec node /opt/pantalla/mcp-pantalla.mjs
