# Empaqueta Wichi para Windows x64 SIN instalar nada: app + .NET 8 portátil + Wichi.cmd, y lo comprime en un .zip.
# Uso (desde esta carpeta):  powershell -File empaquetar.ps1
# Por qué no un .exe: Windows con «Smart App Control» bloquea los .exe sin firma; Wichi.cmd abre la app con el dotnet.exe
# de Microsoft que viene dentro de la carpeta (no hace falta instalar .NET ni el SDK).
# Con -Local el paquete incluye además Wichinion (carpeta motor\) y Node.js portátil (node\): se usa «Sin Docker» sin instalar nada.
param([switch]$Local)
$ErrorActionPreference = 'Stop'
$raiz = $PSScriptRoot
$nombrePaquete = if ($Local) { 'Wichi-win-x64-local' } else { 'Wichi-win-x64' }
$salida = Join-Path $raiz ('dist\' + $nombrePaquete)
$dotnet = Join-Path $env:ProgramFiles 'dotnet'

# runtime de .NET 8 instalado (el más nuevo de la serie 8.0.x)
$rt = Get-ChildItem (Join-Path $dotnet 'shared\Microsoft.NETCore.App') -Directory | Where-Object Name -like '8.0.*' | Sort-Object { [version]$_.Name } | Select-Object -Last 1
if (-not $rt) { throw 'No encuentro el runtime de .NET 8 en C:\Program Files\dotnet. Instala el SDK 8 (o el runtime 8) y repite.' }
$fxr = Join-Path $dotnet ('host\fxr\' + $rt.Name)
if (-not (Test-Path $fxr)) { throw "No encuentro hostfxr $($rt.Name)." }

if (Test-Path $salida) { Remove-Item $salida -Recurse -Force }
New-Item -ItemType Directory -Force "$salida\dotnet\host\fxr", "$salida\dotnet\shared\Microsoft.NETCore.App" | Out-Null

dotnet publish (Join-Path $raiz 'src\Wichi.App') -c Release -r win-x64 --self-contained false -p:UseAppHost=false -o "$salida\app" -nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Falló la compilación.' }

Copy-Item "$dotnet\dotnet.exe", "$dotnet\LICENSE.txt", "$dotnet\ThirdPartyNotices.txt" "$salida\dotnet\"
Copy-Item $fxr "$salida\dotnet\host\fxr\" -Recurse
Copy-Item $rt.FullName "$salida\dotnet\shared\Microsoft.NETCore.App\" -Recurse
Copy-Item (Join-Path $raiz 'src\Wichi.App\Assets\wichi.ico') "$salida\Wichi.ico"

$cmd = @'
@echo off
rem Abre Wichi con el .NET 8 que viene dentro de esta carpeta (no hay que instalar nada).
set "DOTNET_ROOT=%~dp0dotnet"
set "DOTNET_MULTILEVEL_LOOKUP=0"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
start "" "%~dp0dotnet\dotnet.exe" "%~dp0app\Wichi.dll" %*
'@
if ($Local) {
  $cmd = @'
@echo off
rem Abre Wichi con el .NET 8 y el Node.js que vienen dentro de esta carpeta (no hay que instalar nada).
set "DOTNET_ROOT=%~dp0dotnet"
set "DOTNET_MULTILEVEL_LOOKUP=0"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "WICHI_MOTOR_DIR=%~dp0motor"
set "WICHI_STACK=%~dp0stack"
set "WICHI_START_MODE=propio"
set "PATH=%~dp0node;%PATH%"
start "" "%~dp0dotnet\dotnet.exe" "%~dp0app\Wichi.dll" %*
'@
}
Set-Content -Path "$salida\Wichi.cmd" -Value $cmd -Encoding ASCII

# Wichinion (carpeta motor\): lo necesario para construir su imagen de Docker. Si falta algo, no se empaqueta.
$motorOrigen = Join-Path (Split-Path $raiz) 'motor'
foreach ($f in 'src\server.js','Dockerfile','.dockerignore','package.json') { if (-not (Test-Path (Join-Path $motorOrigen $f))) { throw "Falta $f en $motorOrigen" } }
New-Item -ItemType Directory -Force "$salida\motor" | Out-Null
Copy-Item (Join-Path $motorOrigen 'src') "$salida\motor\src" -Recurse -Exclude '*.tmp'
foreach ($f in 'Dockerfile','.dockerignore','package.json') { Copy-Item (Join-Path $motorOrigen $f) "$salida\motor\" }
foreach ($f in 'README.md','SEGURIDAD.md') { if (Test-Path (Join-Path $motorOrigen $f)) { Copy-Item (Join-Path $motorOrigen $f) "$salida\motor\" } }

if ($Local) {
  # Node.js portátil; el zip de Node se verifica contra su SHASUMS256 oficial
  # «stack»: puente de Chrome (con su extensión), pasarela NIM y la extensión de VS Code. Wichi las enciende/instala desde su pantalla «Mi PC».
  $herr = 'D:\ProyectNona\OpenCode\tools'
  foreach ($c in 'chrome-bridge','nim-gateway') { if (-not (Test-Path "$herr\$c")) { throw "Falta $herr\$c" } }
  robocopy "$herr\chrome-bridge" "$salida\stack\tools\chrome-bridge" /E /XF token.txt /NFL /NDL /NJH /NJS | Out-Null
  robocopy "$herr\nim-gateway" "$salida\stack\tools\nim-gateway" /E /XD logs test /NFL /NDL /NJH /NJS | Out-Null
  # entorno de desarrollo aislado (Docker): imagen, proxy con lista permitida y script para encenderlo (opcional, necesita Docker)
  $entornoOrigen = Join-Path (Split-Path $raiz) 'entorno'
  if (Test-Path $entornoOrigen) { robocopy $entornoOrigen "$salida\entorno" /E /XD pruebas /NFL /NDL /NJH /NJS | Out-Null }
  New-Item -ItemType Directory -Force "$salida\stack\extras" | Out-Null
  Copy-Item (Get-ChildItem (Join-Path (Split-Path $raiz) 'vscode\wichi-*.vsix') | Sort-Object Name | Select-Object -Last 1).FullName "$salida\stack\extras\"
  $cache = Join-Path $raiz 'dist\_cache'; New-Item -ItemType Directory -Force $cache | Out-Null
  $base = 'https://nodejs.org/dist/latest-v24.x'
  $sumas = (Invoke-WebRequest -UseBasicParsing "$base/SHASUMS256.txt").Content -split "`n" | Where-Object { $_ -match 'node-v[\d.]+-win-x64\.zip$' } | Select-Object -First 1
  $hash, $archivo = ($sumas.Trim() -split '\s+')
  $zipNode = Join-Path $cache $archivo
  if (-not (Test-Path $zipNode)) { Invoke-WebRequest -UseBasicParsing "$base/$archivo" -OutFile $zipNode }
  if ((Get-FileHash $zipNode -Algorithm SHA256).Hash.ToLower() -ne $hash.ToLower()) { Remove-Item $zipNode -Force; throw 'El Node.js descargado no coincide con su suma SHA-256 oficial.' }
  $tmp = Join-Path $cache 'node-extraido'; if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
  Expand-Archive $zipNode $tmp
  $carpetaNode = Get-ChildItem $tmp -Directory | Select-Object -First 1
  New-Item -ItemType Directory -Force "$salida\node" | Out-Null
  Copy-Item (Join-Path $carpetaNode.FullName 'node.exe') "$salida\node\"
  foreach ($f in 'LICENSE') { if (Test-Path (Join-Path $carpetaNode.FullName $f)) { Copy-Item (Join-Path $carpetaNode.FullName $f) "$salida\node\LICENSE-node.txt" } }
  Remove-Item $tmp -Recurse -Force
}

$leeme = @'
WICHI para Windows (64 bits)

1. Descomprime TODA esta carpeta en un lugar con permiso de escritura (por ejemplo Documentos o D:\Wichi).
2. Haz doble clic en  Wichi.cmd.

No hace falta instalar .NET: viene dentro de la carpeta "dotnet".
Wichi usa Docker para funcionar; si no lo tienes, te ofrece instalarlo al pulsar «Prender Wichi».
Si Windows pregunta algo la primera vez, es normal: el programa no tiene firma digital de pago.
Tus contraseñas se guardan cifradas con tu usuario de Windows (DPAPI), no en texto plano.

.NET es de Microsoft (licencia MIT): ver dotnet\LICENSE.txt y dotnet\ThirdPartyNotices.txt.
'@
if ($Local) {
  $leeme = @'
WICHI para Windows (64 bits) - paquete local (trae su propio Wichinion y Node.js)

1. Haz clic derecho sobre el .zip > Propiedades > marca «Desbloquear» > Aceptar (si aparece).
2. Descomprime TODA la carpeta en un lugar con permiso de escritura (por ejemplo Documentos o D:\Wichi). No la abras desde dentro del zip.
3. Haz doble clic en Wichi.cmd. Si Windows avisa, pulsa «Más información > Ejecutar de todos modos»: el programa no tiene firma digital de pago.
4. La primera vez, Wichi te pide crear una cuenta, elige «Local» y te guía para pegar tu clave gratuita de NVIDIA (build.nvidia.com).

No hace falta instalar .NET ni Node.js: vienen dentro de la carpeta (dotnet\ y node\). Docker sí es necesario; Wichi ofrece instalarlo.
Extras (carpeta stack\): la pasarela NIM se enciende sola; en «Mi PC» puedes instalar la extensión de Chrome (Wichi in Chrome, se empareja sola) y la de VS Code con un clic.
Wichinion (el servidor de Wichi) corre en tu PC, solo escucha en este equipo y guarda sus datos en %APPDATA%\Wichi.
Tus contraseñas se guardan cifradas con tu usuario de Windows (DPAPI), no en texto plano.

.NET es de Microsoft (MIT): dotnet\LICENSE.txt. Node.js: node\LICENSE-node.txt.
'@
}
Set-Content -Path "$salida\LEEME.txt" -Value $leeme -Encoding UTF8

$zip = Join-Path $raiz ('dist\' + $nombrePaquete + '.zip')
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path "$salida\*" -DestinationPath $zip -CompressionLevel Optimal
'Listo: ' + $zip + ' (' + [math]::Round((Get-Item $zip).Length / 1MB) + ' MB)'
