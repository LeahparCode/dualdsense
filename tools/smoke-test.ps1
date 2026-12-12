<#
  Teste de fumaça no Windows: abre o DualDsense, confere que ele não fecha sozinho,
  tira uma captura de cada seção (atalhos Ctrl+1..6) e falha se o app registrou erros.
  Uso: ./tools/smoke-test.ps1 -Exe publish/leve/DualDsense.exe -Out capturas
#>
param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [string]$Out = "capturas"
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Windows.Forms, System.Drawing

New-Item -ItemType Directory -Force -Path $Out | Out-Null
$settingsDir = Join-Path $env:APPDATA "DualDsense"
New-Item -ItemType Directory -Force -Path $settingsDir | Out-Null
Remove-Item (Join-Path $settingsDir "erros.log") -ErrorAction SilentlyContinue
'{ "startMinimized": false, "startWithWindows": false }' | Set-Content (Join-Path $settingsDir "settings.json") -Encoding utf8

function Show-CrashDetails {
    $appLog = Join-Path $settingsDir "erros.log"
    if (Test-Path $appLog) {
        Write-Host "---- erros.log ----"
        Get-Content $appLog
    }

    Write-Host "---- Visualizador de Eventos (.NET Runtime / Application Error) ----"
    Get-WinEvent -FilterHashtable @{ LogName = "Application"; StartTime = $script:startedAt } -ErrorAction SilentlyContinue |
        Where-Object { $_.ProviderName -in @(".NET Runtime", "Application Error") } |
        ForEach-Object { $_.Message }
}

$script:startedAt = Get-Date
$process = Start-Process -FilePath (Resolve-Path $Exe) -PassThru
Start-Sleep -Seconds 8
if ($process.HasExited) {
    Show-CrashDetails
    throw "O DualDsense fechou sozinho (código $($process.ExitCode))."
}

$process.Refresh()
Write-Host ("Memória do processo: {0:N1} MB (working set)" -f ($process.WorkingSet64 / 1MB))

function Save-Screen([string]$name) {
    $bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bitmap = New-Object System.Drawing.Bitmap $bounds.Width, $bounds.Height
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.CopyFromScreen($bounds.Location, [System.Drawing.Point]::Empty, $bounds.Size)
    $bitmap.Save((Join-Path $Out "$name.png"), [System.Drawing.Imaging.ImageFormat]::Png)
    $graphics.Dispose()
    $bitmap.Dispose()
}

$shell = New-Object -ComObject WScript.Shell
$pages = @("controle", "gatilhos", "luzes", "emulacao", "jogos", "configuracoes")
for ($i = 0; $i -lt $pages.Count; $i++) {
    [void]$shell.AppActivate($process.Id)
    Start-Sleep -Milliseconds 500
    [System.Windows.Forms.SendKeys]::SendWait("^$($i + 1)")
    Start-Sleep -Milliseconds 1200
    Save-Screen ("{0}-{1}" -f ($i + 1), $pages[$i])
}

if ($process.HasExited) {
    Show-CrashDetails
    throw "O DualDsense fechou durante o teste (código $($process.ExitCode))."
}

Stop-Process -Id $process.Id -Force

$log = Join-Path $settingsDir "erros.log"
if (Test-Path $log) {
    Get-Content $log
    throw "O DualDsense registrou erros."
}

Write-Host "Teste de fumaça ok."
