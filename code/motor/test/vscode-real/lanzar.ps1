# Lanza VS Code real con la extensión Wichi en desarrollo y el script de prueba. No imprime la contraseña.
#   powershell -File test\vscode-real\lanzar.ps1 [-Url http://127.0.0.1:4097]
param([string]$Url = 'http://127.0.0.1:4097', [string]$EnvFile = 'D:\Wichi\motor\data-docker\motor.env', [string]$Code = 'D:\Microsoft VS Code\Code.exe')
$ErrorActionPreference = 'Stop'
$pw = ((Get-Content $EnvFile | Where-Object { $_ -like 'MOTOR_PASSWORD=*' }) -replace '^MOTOR_PASSWORD=', '').Trim()
$tmp = Join-Path $env:TEMP ('vscode-prueba-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
New-Item -ItemType Directory -Path "$tmp\user", "$tmp\ext", "$tmp\work" | Out-Null
$out = "$tmp\resultado.txt"
# La extensión lee la contraseña del «Docker local» de un archivo (ajuste wichi.localPasswordFile): solo dirección y archivo
New-Item -ItemType Directory -Path "$tmp\user\User" -Force | Out-Null
Set-Content -Path "$tmp\pw.txt" -Value $pw -NoNewline
(@{ 'wichi.localUrl' = $Url; 'wichi.localPasswordFile' = "$tmp\pw.txt"; 'window.restoreWindows' = 'none'; 'telemetry.telemetryLevel' = 'off' } | ConvertTo-Json) | Set-Content -Path "$tmp\user\User\settings.json" -Encoding utf8
$env:WICHI_TEST_URL = $Url; $env:WICHI_TEST_PW = $pw; $env:WICHI_TEST_OUT = $out
Remove-Item Env:ELECTRON_RUN_AS_NODE -ErrorAction SilentlyContinue
$vsArgs = @('--extensionDevelopmentPath=D:\Wichi\vscode', '--extensionTestsPath=D:\Wichi\motor\test\vscode-real\index.cjs', "--user-data-dir=$tmp\user", "--extensions-dir=$tmp\ext", '--disable-extensions', '--disable-workspace-trust', '--disable-gpu', "$tmp\work")
$p = Start-Process -FilePath $Code -ArgumentList $vsArgs -PassThru
if (-not $p.WaitForExit(200000)) {
  'VS Code no terminó en 200 s: se cierra la ventana de prueba'
  Get-CimInstance Win32_Process | Where-Object { $_.CommandLine -match [regex]::Escape($tmp) } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
} else { "código de salida de VS Code: $($p.ExitCode)" }
if (Test-Path $out) { Get-Content $out } else { 'VS Code no escribió resultado' }
Remove-Item Env:WICHI_TEST_PW
Remove-Item -Recurse -Force $tmp -ErrorAction SilentlyContinue
