# Escritorio virtual de Wichi (Docker): iniciar | detener | reiniciar | estado | token | entorno | exportar-datos
# Uso:  powershell -File pantalla.ps1 iniciar
#       powershell -File pantalla.ps1 iniciar -AppUrl http://host.docker.internal:4097 -AppClave <contraseña>   (conecta la app Wichi de la VM a ese servidor)
#       powershell -File pantalla.ps1 exportar-datos -Destino D:\copia
param(
  [ValidateSet('iniciar','detener','reiniciar','estado','token','vnc','entorno','exportar-datos')][string]$Accion = 'estado',
  [int]$Cpus = 4, [string]$Memoria = '1200m',
  [string]$DatosApp = (Join-Path $env:APPDATA 'Wichi\vm-datos'),   # carpeta del equipo donde la app de la VM guarda sus datos
  [string]$AppUrl = '', [string]$AppClave = '', [string]$AppNombre = 'Wichinion',
  [string]$Destino = '',
  [string]$Catalogo = '',   # archivo JSON propio con más apps instalables (se monta de solo lectura); ver README
  [string]$Trabajo = '',   # carpeta de trabajo de Wichi (la misma que ve el motor en /workspace); vacía = se toma del contenedor wichi-motor
  [string]$Sesion = ''     # id de la conversación: devuelve el VNC de esa pantalla específica de la VM
)
$ErrorActionPreference = 'Stop'
$nombre = 'wichi-pantalla'; $puerto = 8931; $puertoVnc = 8932
$carpeta = Join-Path $env:APPDATA 'Wichi'; New-Item -ItemType Directory -Force $carpeta | Out-Null
$archivoToken = Join-Path $carpeta 'pantalla.token'
function Token {
  if (-not (Test-Path $archivoToken)) {
    $b = New-Object byte[] 24; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
    [IO.File]::WriteAllText($archivoToken, [Convert]::ToBase64String($b).Replace('+','-').Replace('/','_').TrimEnd('='))
  }
  (Get-Content $archivoToken -Raw).Trim()
}
# Clave de VNC directo: la app Wichi se la da al usuario para que entre a la VM EL MISMO, sin pasar por el modelo
# (así puede escribir contraseñas y demás ahí dentro sin que el agente las vea nunca).
$archivoVnc = Join-Path $carpeta 'pantalla-vnc.password'
function ClaveVnc {
  if (-not (Test-Path $archivoVnc)) {
    $b = New-Object byte[] 18; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
    [IO.File]::WriteAllText($archivoVnc, [Convert]::ToBase64String($b).Replace('+','-').Replace('/','_').TrimEnd('='))
  }
  (Get-Content $archivoVnc -Raw).Trim()
}
switch ($Accion) {
  'iniciar' {
    if (-not (docker image ls -q wichi-pantalla)) { docker build -t wichi-pantalla (Split-Path $PSCommandPath) }
    docker rm -f $nombre 2>$null | Out-Null
    New-Item -ItemType Directory -Force $DatosApp | Out-Null
    # Misma carpeta de trabajo que el motor: así la VM ve y edita los mismos archivos (en /workspace)
    if (-not $Trabajo) {
      $src = ''
      try {
        $m = (docker inspect wichi-motor --format '{{range .Mounts}}{{.Destination}}={{.Source}};{{end}}' 2>$null)
        if ($m -match '/workspace=([^;]+);') { $src = $Matches[1] }
      } catch { }
      if ($src -match '^/run/desktop/mnt/host/([a-z])/(.*)$') { $Trabajo = ($Matches[1].ToUpper() + ':\' + $Matches[2].Replace('/', '\')) } elseif ($src) { $Trabajo = $src }
    }
    if (-not $Trabajo) { $Trabajo = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Wichi-trabajo' }
    New-Item -ItemType Directory -Force $Trabajo | Out-Null
    # Seguridad: solo escucha en este equipo; sin capacidades salvo las justas para bajar de privilegios cada aplicación; solo UNA carpeta del equipo (los datos de la app); límites de memoria y CPU
    $args = @('run','-d','--name',$nombre,'--shm-size=512m',"--memory=$Memoria","--cpus=$Cpus",'--restart','unless-stopped',
      '--cap-drop=ALL','--cap-add=SETUID','--cap-add=SETGID','--cap-add=SETPCAP','--cap-add=DAC_OVERRIDE',
      '--add-host','host.docker.internal:host-gateway','-p',"127.0.0.1:${puerto}:8931",'-p',"127.0.0.1:${puertoVnc}:8932",'-p','127.0.0.1:8933:8933', '-p','127.0.0.1:8934:8934', '-p','127.0.0.1:8935:8935', '-p','127.0.0.1:8936:8936', '-p','127.0.0.1:8937:8937', '-p','127.0.0.1:8938:8938', '-p','127.0.0.1:8939:8939', '-p','127.0.0.1:8940:8940', '-v',"${DatosApp}:/priv/datos",'-v',"${Trabajo}:/workspace",'-e',"PANTALLA_TOKEN=$(Token)",'-e',"PANTALLA_VNC_PASSWORD=$(ClaveVnc)")
    if ($AppUrl -and $AppClave) {
      # la contraseña viaja por una variable de este proceso (no queda en la línea de comandos) y solo la ve el servidor de la VM
      $env:VM_WICHI_PASSWORD = $AppClave
      $args += @('-e','VM_WICHI_PASSWORD','-e',"VM_WICHI_URL=$AppUrl",'-e',"VM_WICHI_NOMBRE=$AppNombre")
    }
    if ($Catalogo) { $args += @('-v', "$((Resolve-Path $Catalogo).Path):/opt/pantalla/catalogo-usuario.json:ro") }
    try { & docker @args wichi-pantalla | Out-Null } finally { Remove-Item Env:\VM_WICHI_PASSWORD -ErrorAction SilentlyContinue }
    Write-Host "Escritorio virtual encendido en http://127.0.0.1:$puerto  (datos de la app: $DatosApp; carpeta de trabajo: $Trabajo -> /workspace)"
    if ($AppUrl) { Write-Host "App Wichi conectada a $AppUrl. Con credenciales dentro, la terminal de la VM queda desactivada." }
  }
  'detener'   { docker rm -f $nombre | Out-Null; Write-Host 'Apagado y borrado (la próxima vez arranca limpio). Los datos de la app siguen en tu equipo.' }
  'reiniciar' { & $PSCommandPath detener; & $PSCommandPath iniciar -Cpus $Cpus -Memoria $Memoria -DatosApp $DatosApp -AppUrl $AppUrl -AppClave $AppClave -AppNombre $AppNombre -Trabajo $Trabajo -Catalogo $Catalogo }
  'estado'    { docker ps -a --filter "name=$nombre" --format '{{.Names}}  {{.Status}}'; try { Invoke-RestMethod "http://127.0.0.1:$puerto/health" | ConvertTo-Json -Compress } catch { Write-Host 'No responde.' }; Write-Host "Datos de la app: $DatosApp" }
  'token'     { Token }
  'vnc'       { 
    try {
      if ($Sesion) {
        $r = Invoke-RestMethod "http://127.0.0.1:$puerto/vnc-url?sesion=$Sesion" -Headers @{ Authorization = "Bearer $(Token)" }
      } else {
        $r = Invoke-RestMethod "http://127.0.0.1:$puerto/vnc-url" -Headers @{ Authorization = "Bearer $(Token)" }
      }
      @{ url = $r.url; password = $r.password } | ConvertTo-Json -Compress
    } catch {
      @{ url = "http://127.0.0.1:$puertoVnc/vnc.html"; password = (ClaveVnc) } | ConvertTo-Json -Compress
    }
  }
  'entorno'   { Write-Host "MOTOR_PANTALLA_URL=http://127.0.0.1:$puerto/mcp"; Write-Host "MOTOR_PANTALLA_TOKEN=$(Token)" }
  'exportar-datos' {
    if (-not $Destino) { throw 'Indica -Destino con la carpeta donde copiar los datos.' }
    New-Item -ItemType Directory -Force $Destino | Out-Null
    Copy-Item -Path (Join-Path $DatosApp '*') -Destination $Destino -Recurse -Force
    Write-Host "Datos copiados a $Destino"
  }
}
