# Corre las 20 pruebas del escritorio virtual con el modelo real. Tarda unos 30-90 minutos y gasta tokens de tu cuenta de NVIDIA.
# Requisitos: Docker encendido, la VM encendida (..\pantalla.ps1 iniciar) y el contenedor wichi-motor (de ahí toma tu clave de NVIDIA; no se escribe en ningún archivo).
# Uso:  powershell -File correr-20.ps1 [-Modelo nvidia/nemotron-3.5-super-vl-120b-a12b] [-Tareas 1,2,3]
param([string]$Modelo = 'nvidia/nemotron-3.5-super-vl-120b-a12b', [string]$Tareas = '')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$linea = docker inspect wichi-motor --format '{{range .Config.Env}}{{println .}}{{end}}' | Where-Object { $_ -like 'NVIDIA_API_KEY=*' } | Select-Object -First 1
if (-not $linea) { throw 'No encuentro NVIDIA_API_KEY en el contenedor wichi-motor. Pon la variable de entorno NVIDIA_API_KEY y vuelve a correr node run-20.mjs.' }
$env:NVIDIA_API_KEY = $linea.Substring('NVIDIA_API_KEY='.Length)
try { node run-20.mjs $Modelo $Tareas 2>&1 | Tee-Object -FilePath (Join-Path $PSScriptRoot 'salida-20.log') }
finally { Remove-Item Env:\NVIDIA_API_KEY -ErrorAction SilentlyContinue }
