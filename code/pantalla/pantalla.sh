#!/usr/bin/env bash
# Escritorio virtual de Wichi (Docker) para Linux y macOS. Equivale a pantalla.ps1 (Windows), con los mismos argumentos.
# Uso:  bash pantalla.sh iniciar | detener | reiniciar | estado | token | vnc [-Sesion id] | entorno | exportar-datos -Destino carpeta
set -euo pipefail

accion="${1:-estado}"; [ $# -gt 0 ] && shift
nombre=wichi-pantalla; puerto=8931; puerto_vnc=8932
if [ "$(uname -s)" = Darwin ]; then carpeta="$HOME/Library/Application Support/Wichi"
else carpeta="${XDG_CONFIG_HOME:-$HOME/.config}/Wichi"; fi

cpus=4; memoria=1200m; datos="$carpeta/vm-datos"; app_url=''; app_clave=''; app_nombre=Wichinion
destino=''; catalogo=''; trabajo=''; sesion=''
while [ $# -gt 0 ]; do
  [ $# -ge 2 ] || { echo "Falta el valor de $1" >&2; exit 2; }
  case "$1" in
    -Cpus) cpus=$2 ;; -Memoria) memoria=$2 ;; -DatosApp) datos=$2 ;; -AppUrl) app_url=$2 ;; -AppClave) app_clave=$2 ;;
    -AppNombre) app_nombre=$2 ;; -Destino) destino=$2 ;; -Catalogo) catalogo=$2 ;; -Trabajo) trabajo=$2 ;; -Sesion) sesion=$2 ;;
    *) echo "Argumento no reconocido: $1" >&2; exit 2 ;;
  esac
  shift 2
done

mkdir -p "$carpeta"

# Devuelve el secreto guardado en el archivo, creándolo la primera vez (solo lo lee tu usuario).
secreto() { # archivo bytes
  if [ ! -s "$1" ]; then (umask 077; head -c "$2" /dev/urandom | base64 | tr '+/' '-_' | tr -d '=\n' >"$1"); fi
  tr -d '\r\n' <"$1"
}
token() { secreto "$carpeta/pantalla.token" 24; }
clave_vnc() { secreto "$carpeta/pantalla-vnc.password" 18; }

iniciar() {
  [ -n "$(docker image ls -q "$nombre")" ] || docker build -t "$nombre" "$(cd "$(dirname "$0")" && pwd)"
  docker rm -f "$nombre" >/dev/null 2>&1 || true
  mkdir -p "$datos"
  # Misma carpeta de trabajo que el motor: así la VM ve y edita los mismos archivos (en /workspace)
  if [ -z "$trabajo" ]; then
    trabajo=$(docker inspect wichi-motor --format '{{range .Mounts}}{{if eq .Destination "/workspace"}}{{.Source}}{{end}}{{end}}' 2>/dev/null || true)
  fi
  [ -n "$trabajo" ] || trabajo="$HOME/Documents/Wichi-trabajo"
  mkdir -p "$trabajo"

  # Los secretos viajan por variables de entorno: no quedan en la lista de procesos.
  PANTALLA_TOKEN=$(token); PANTALLA_VNC_PASSWORD=$(clave_vnc); export PANTALLA_TOKEN PANTALLA_VNC_PASSWORD
  # Seguridad: solo escucha en este equipo; sin capacidades salvo las justas para bajar de privilegios cada aplicación
  args=(run -d --name "$nombre" --shm-size=512m "--memory=$memoria" "--cpus=$cpus" --restart unless-stopped
    --cap-drop=ALL --cap-add=SETUID --cap-add=SETGID --cap-add=SETPCAP --cap-add=DAC_OVERRIDE
    --add-host host.docker.internal:host-gateway)
  for p in 8931 8932 8933 8934 8935 8936 8937 8938 8939 8940; do args+=(-p "127.0.0.1:$p:$p"); done
  args+=(-v "$datos:/priv/datos" -v "$trabajo:/workspace" -e PANTALLA_TOKEN -e PANTALLA_VNC_PASSWORD)
  if [ -n "$app_url" ] && [ -n "$app_clave" ]; then
    export VM_WICHI_PASSWORD="$app_clave"
    args+=(-e VM_WICHI_PASSWORD -e "VM_WICHI_URL=$app_url" -e "VM_WICHI_NOMBRE=$app_nombre")
  fi
  [ -z "$catalogo" ] || args+=(-v "$(cd "$(dirname "$catalogo")" && pwd)/$(basename "$catalogo"):/opt/pantalla/catalogo-usuario.json:ro")
  docker "${args[@]}" "$nombre" >/dev/null
  echo "Escritorio virtual encendido en http://127.0.0.1:$puerto  (datos de la app: $datos; carpeta de trabajo: $trabajo -> /workspace)"
}

detener() {
  docker rm -f "$nombre" >/dev/null
  echo 'Apagado y borrado (la próxima vez arranca limpio). Los datos de la app siguen en tu equipo.'
}

vnc() {
  ruta=/vnc-url; [ -z "$sesion" ] || ruta="/vnc-url?sesion=${sesion//[^A-Za-z0-9_-]/}"
  # El token va por la entrada estándar de curl, no en sus argumentos.
  printf 'header = "Authorization: Bearer %s"\n' "$(token)" | curl -fsS --max-time 8 -K - "http://127.0.0.1:$puerto$ruta" 2>/dev/null ||
    printf '{"url":"http://127.0.0.1:%s/vnc.html","password":"%s"}\n' "$puerto_vnc" "$(clave_vnc)"
}

case "$accion" in
  iniciar) iniciar ;;
  detener) detener ;;
  reiniciar) detener; iniciar ;;
  estado)
    docker ps -a --filter "name=$nombre" --format '{{.Names}}  {{.Status}}'
    curl -fsS --max-time 5 "http://127.0.0.1:$puerto/health" 2>/dev/null || echo 'No responde.'
    echo; echo "Datos de la app: $datos" ;;
  token) token; echo ;;
  vnc) vnc ;;
  entorno) echo "MOTOR_PANTALLA_URL=http://127.0.0.1:$puerto/mcp"; echo "MOTOR_PANTALLA_TOKEN=$(token)" ;;
  exportar-datos)
    [ -n "$destino" ] || { echo 'Indica -Destino con la carpeta donde copiar los datos.' >&2; exit 2; }
    mkdir -p "$destino"; cp -R "$datos/." "$destino/"; echo "Datos copiados a $destino" ;;
  *) echo "Acción no reconocida: $accion" >&2; exit 2 ;;
esac
