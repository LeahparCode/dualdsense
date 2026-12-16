<#
  Teste de fumaça no Windows: abre o DualDsense, confere que ele não fecha sozinho,
  tira uma captura de cada seção (atalhos Ctrl+1..7) e falha se o app registrou erros.
  Uso: ./tools/smoke-test.ps1 -Exe publish/leve/DualDsense.exe -Out capturas
#>
param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [string]$Out = "capturas",
    # Imprime as capturas (reduzidas, em base64) no log, para quem não consegue baixar os artefatos.
    [switch]$PrintScreens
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

function Save-Bottom([string]$name) {
    # Só o centro inferior da tela, onde aparece o aviso "Controle conectado".
    $bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $w = 760; $h = 220
    $x = [int](($bounds.Width - $w) / 2); $y = $bounds.Height - $h
    $bitmap = New-Object System.Drawing.Bitmap $w, $h
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.CopyFromScreen($x, $y, 0, 0, (New-Object System.Drawing.Size $w, $h))
    $bitmap.Save((Join-Path $Out "$name.png"), [System.Drawing.Imaging.ImageFormat]::Png)
    $graphics.Dispose()
    $bitmap.Dispose()
}

$script:startedAt = Get-Date
$process = Start-Process -FilePath (Resolve-Path $Exe) -ArgumentList "--exemplo-aviso" -PassThru
# Sequência do aviso de conexão (aparece logo que o app abre).
$stopwatch = [System.Diagnostics.Stopwatch]::StartNew()
foreach ($ms in @(900, 1300, 2300, 7200, 12100, 17000)) {
    while ($stopwatch.ElapsedMilliseconds -lt $ms) { Start-Sleep -Milliseconds 20 }
    Save-Bottom ("0-aviso-{0:D4}ms" -f $ms)
}
Start-Sleep -Seconds 3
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
$pages = @("controle", "gatilhos", "luzes", "vibracao", "emulacao", "jogos", "configuracoes")
for ($i = 0; $i -lt $pages.Count; $i++) {
    [void]$shell.AppActivate($process.Id)
    Start-Sleep -Milliseconds 500
    [System.Windows.Forms.SendKeys]::SendWait("^$($i + 1)")
    Start-Sleep -Milliseconds 1200
    Save-Screen ("{0}-{1}" -f ($i + 1), $pages[$i])
}

# Configurações com a janela maximizada, para mostrar os cartões do fim (créditos e "Sobre").
Add-Type -Namespace Win32 -Name Window -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, int data, UIntPtr extra);
'@
$process.Refresh()
[void][Win32.Window]::ShowWindow($process.MainWindowHandle, 3)
Start-Sleep -Milliseconds 800
[void]$shell.AppActivate($process.Id)
[System.Windows.Forms.SendKeys]::SendWait("^1")
Start-Sleep -Milliseconds 1200
Save-Screen "8-controle-maximizada"
# Rola até o desenho do controle.
$bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
[void][Win32.Window]::SetCursorPos([int]($bounds.Width * 0.55), [int]($bounds.Height * 0.6))
[Win32.Window]::mouse_event(0x0800, 0, 0, -720, [UIntPtr]::Zero)
Start-Sleep -Milliseconds 800
Save-Screen "8-controle-desenho"
[System.Windows.Forms.SendKeys]::SendWait("^7")
Start-Sleep -Milliseconds 1200
Save-Screen "8-configuracoes-maximizada"

# Tema claro (Ctrl+T recria a janela com as cores novas).
[System.Windows.Forms.SendKeys]::SendWait("^t")
Start-Sleep -Milliseconds 1500
foreach ($page in @(@{ Key = "1"; Name = "9-claro-controle" }, @{ Key = "4"; Name = "10-claro-vibracao" }, @{ Key = "7"; Name = "11-claro-configuracoes" })) {
    [void]$shell.AppActivate($process.Id)
    Start-Sleep -Milliseconds 400
    [System.Windows.Forms.SendKeys]::SendWait("^$($page.Key)")
    Start-Sleep -Milliseconds 1200
    Save-Screen $page.Name
}

if ($process.HasExited) {
    Show-CrashDetails
    throw "O DualDsense fechou durante o teste (código $($process.ExitCode))."
}

# Reinício: uma cópia aberta com --restart deve fechar a atual e assumir o lugar dela.
$second = Start-Process -FilePath (Resolve-Path $Exe) -ArgumentList "--restart" -PassThru
Start-Sleep -Seconds 10
if (-not $process.HasExited) {
    Show-CrashDetails
    throw "A cópia antiga não fechou ao reiniciar."
}
if ($second.HasExited) {
    Show-CrashDetails
    throw "A cópia nova fechou ao reiniciar (código $($second.ExitCode))."
}
Write-Host "Reinício ok."

Stop-Process -Id $second.Id -Force

$log = Join-Path $settingsDir "erros.log"
if (Test-Path $log) {
    Get-Content $log
    throw "O DualDsense registrou erros."
}

if ($PrintScreens) {
    $jpeg = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq "image/jpeg" }
    $params = New-Object System.Drawing.Imaging.EncoderParameters 1
    $params.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality, [long]70)
    foreach ($file in Get-ChildItem $Out -Filter *.png | Sort-Object Name) {
        $image = [System.Drawing.Image]::FromFile($file.FullName)
        $small = New-Object System.Drawing.Bitmap $image, ([int]($image.Width * 0.75)), ([int]($image.Height * 0.75))
        $stream = New-Object System.IO.MemoryStream
        $small.Save($stream, $jpeg, $params)
        $base64 = [Convert]::ToBase64String($stream.ToArray())
        Write-Host "=== CAPTURA $($file.BaseName) ==="
        for ($i = 0; $i -lt $base64.Length; $i += 4000) {
            Write-Host $base64.Substring($i, [Math]::Min(4000, $base64.Length - $i))
        }
        Write-Host "=== FIM ==="
        $stream.Dispose(); $small.Dispose(); $image.Dispose()
    }
}

Write-Host "Teste de fumaça ok."
