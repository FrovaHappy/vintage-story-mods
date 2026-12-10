<#
.SYNOPSIS
  Servidor dedicado local aislado para probar los mods del repo (SeraphQoL / TradersOverhaul).

.DESCRIPTION
  Copia los paquetes de dist\ (o los compila antes con -Build) a una carpeta de datos
  aislada, siembra serverconfig.json + politica de SeraphQoL si faltan y arranca
  VintagestoryServer.exe con --dataPath=<aislado> --port=<puerto>.
  Por defecto exige ConfigLib y VSImGui en los mods del usuario (dependencias de ambos mods).

.EXAMPLE
  pwsh -File scripts/start-local-test-server.ps1 -Build -Visible -Wait
.EXAMPLE
  pwsh -File scripts/start-local-test-server.ps1 -Stop
#>
[CmdletBinding()]
param(
    [int]$Port = 42421,
    [string]$DataPath = (Join-Path $env:LOCALAPPDATA 'Temp\opencode\seraphqol-local-server'),
    [string[]]$Mods = @('seraphqol', 'tradersoverhaul'),
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [switch]$Build,
    [switch]$Fresh,
    [switch]$Foreground,
    [switch]$Visible,
    [switch]$Wait,
    [int]$TimeoutSec = 180,
    [switch]$Stop
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path $PSScriptRoot -Parent
$gameDir = if ($env:VINTAGE_STORY) { $env:VINTAGE_STORY } else { Join-Path $env:APPDATA 'Vintagestory' }
$dataDir = if ($env:VINTAGE_STORY_DATA) { $env:VINTAGE_STORY_DATA } else { Join-Path $env:APPDATA 'VintagestoryData' }
$serverExe = Join-Path $gameDir 'VintagestoryServer.exe'
$userMods = Join-Path $dataDir 'Mods'
$modsDir = Join-Path $DataPath 'Mods'
$configDir = Join-Path $DataPath 'ModConfig'
$savesDir = Join-Path $DataPath 'Saves'
$logsDir = Join-Path $DataPath 'Logs'
$pidPath = Join-Path $DataPath 'server.pid'
$serverLog = Join-Path $logsDir 'server-main.log'
$ownModIds = @('seraphqol', 'tradersoverhaul')

$normalizedMods = @(
    $Mods |
        ForEach-Object { $_ -split ',' } |
        ForEach-Object { $_.Trim().ToLowerInvariant() } |
        Where-Object { $_ }
)
if ($normalizedMods.Count -eq 0) { throw 'Selecciona al menos un mod con -Mods.' }
foreach ($modId in $normalizedMods) {
    if ($ownModIds -notcontains $modId) {
        throw "Mod no soportado en el servidor local: $modId. Validos: $($ownModIds -join ', ')."
    }
}

function Get-PortListener {
    Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue |
        Select-Object -First 1
}

function Stop-LocalServer {
    $targetPid = $null
    if (Test-Path $pidPath) {
        $pidText = (Get-Content $pidPath -Raw).Trim()
        $parsedPid = 0
        if ([int]::TryParse($pidText, [ref]$parsedPid)) {
            $proc = Get-Process -Id $parsedPid -ErrorAction SilentlyContinue
            if ($proc -and $proc.ProcessName -eq 'VintagestoryServer') { $targetPid = $parsedPid }
        }
    }
    if (-not $targetPid) {
        $listener = Get-PortListener
        if ($listener) { $targetPid = $listener.OwningProcess }
    }
    if (-not $targetPid) {
        Write-Host "No hay un servidor local en ejecucion en el puerto $Port."
        return
    }
    $proc = Get-Process -Id $targetPid -ErrorAction SilentlyContinue
    if (-not $proc -or $proc.ProcessName -ne 'VintagestoryServer') {
        throw "El PID $targetPid no es VintagestoryServer; no se detuvo nada."
    }
    Write-Host "Deteniendo servidor local (PID $targetPid) en el puerto $Port..."
    Write-Host "Ojo: esto es un cierre inmediato; para un apagado limpio usa la ventana del servidor (Ctrl+C)." -ForegroundColor Yellow
    Stop-Process -Id $targetPid -Force
    $deadline = (Get-Date).AddSeconds(15)
    while ((Get-Date) -lt $deadline -and (Get-PortListener)) { Start-Sleep -Milliseconds 500 }
    if (Get-PortListener) { throw "El puerto $Port sigue ocupado tras detener el proceso $targetPid." }
    if (Test-Path $pidPath) { Remove-Item $pidPath -Force }
    Write-Host 'Servidor local detenido.'
}

if ($Stop) {
    Stop-LocalServer
    exit 0
}

if (-not (Test-Path $serverExe)) {
    throw "No se encontro VintagestoryServer.exe en $serverExe. Ajusta VINTAGE_STORY si el juego esta en otra ruta."
}

$existingListener = Get-PortListener
if ($existingListener) {
    $owner = Get-Process -Id $existingListener.OwningProcess -ErrorAction SilentlyContinue
    if (-not $owner -or $owner.ProcessName -ne 'VintagestoryServer') {
        $ownerName = if ($owner) { $owner.ProcessName } else { 'proceso desconocido' }
        throw "El puerto $Port ya esta en uso por $ownerName (PID $($existingListener.OwningProcess)). Elige otro puerto con -Port."
    }
    if ($Fresh) {
        throw "Hay un servidor local en ejecucion (PID $($owner.Id)). Detenlo primero (scripts/start-local-test-server.ps1 -Stop o su ventana) para usar -Fresh."
    }
    Write-Host "El servidor local ya esta en ejecucion (PID $($owner.Id)) en 127.0.0.1:$Port; se reutiliza sin tocar sus mods."
    Write-Host 'Si cambiaste codigo, deténlo y vuelve a arrancar para recargar los paquetes nuevos.' -ForegroundColor Yellow
    exit 0
}

$configLib = Get-ChildItem $userMods -Filter 'configlib_*.zip' -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
$vsImgui = Get-ChildItem $userMods -Filter 'vsimgui_*.zip' -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
if ($null -eq $configLib -or $null -eq $vsImgui) {
    throw "Faltan configlib_*.zip o vsimgui_*.zip en $userMods."
}

if ($Build) {
    $packageScript = Join-Path $PSScriptRoot 'package-mods.ps1'
    Write-Host "Compilando y empaquetando ($Configuration): $($normalizedMods -join ', ')..."
    & pwsh -NoProfile -ExecutionPolicy Bypass -File $packageScript -BuildOnly `
        -Configuration $Configuration -Mods ($normalizedMods -join ',')
    if ($LASTEXITCODE -ne 0) {
        throw "Fallo el empaquetado (package-mods.ps1 -BuildOnly) con codigo $LASTEXITCODE."
    }
}

foreach ($modId in $normalizedMods) {
    $package = Join-Path $repoRoot "dist\$modId.zip"
    if (-not (Test-Path $package)) {
        throw "No existe $package. Ejecuta scripts/package-mods.ps1 -BuildOnly o arranca este script con -Build."
    }
}

if ($Fresh -and (Test-Path $DataPath)) {
    Remove-Item $DataPath -Recurse -Force
}

foreach ($dir in @($DataPath, $modsDir, $configDir, $savesDir, $logsDir)) {
    New-Item $dir -ItemType Directory -Force | Out-Null
}

foreach ($modId in $ownModIds) {
    $targetZip = Join-Path $modsDir "$modId.zip"
    if ($normalizedMods -contains $modId) {
        Copy-Item (Join-Path $repoRoot "dist\$modId.zip") $targetZip -Force
    } elseif (Test-Path $targetZip) {
        Remove-Item $targetZip -Force
    }
}
Copy-Item $configLib.FullName (Join-Path $modsDir $configLib.Name) -Force
Copy-Item $vsImgui.FullName (Join-Path $modsDir $vsImgui.Name) -Force

$serverConfigPath = Join-Path $DataPath 'serverconfig.json'
if (-not (Test-Path $serverConfigPath)) {
    & $serverExe "--dataPath=$DataPath" --genconfig | Out-Null
    if (-not (Test-Path $serverConfigPath)) {
        throw "El servidor no genero $serverConfigPath."
    }

    $serverConfig = Get-Content $serverConfigPath -Raw | ConvertFrom-Json
    $serverConfig.ServerName = 'SeraphQoL Local Test'
    $serverConfig.ServerDescription = 'Servidor local para probar cambios de politica en vivo'
    $serverConfig.WelcomeMessage = 'Servidor local SeraphQoL. Eres admin: abre ConfigLib para probar cambios.'
    $serverConfig.Port = $Port
    $serverConfig.Password = $null
    $serverConfig.Upnp = $false
    $serverConfig.AdvertiseServer = $false
    $serverConfig.MaxClients = 4
    $serverConfig.DefaultRoleCode = 'admin'
    $serverConfig | ConvertTo-Json -Depth 100 | Set-Content $serverConfigPath -Encoding UTF8
}

$policyPath = Join-Path $configDir 'seraphqol-server.json'
if ($normalizedMods -contains 'seraphqol' -and -not (Test-Path $policyPath)) {
    @'
{
  "FaunaPreset": "Vanilla",
  "EnableFaunaRebalance": false,
  "EnableInventoryManagement": true,
  "EnableStoreNearby": true,
  "StoreNearbyRadius": 6,
  "RequireLandClaimPermission": true,
  "AllowSortingRuinedContainers": false,
  "AllowHotbarRefill": true,
  "AllowProjectileTracker": true,
  "AllowHandbookNearbyCrafting": true,
  "EnableAutoLoot": false,
  "StackSizePreset": "Vanilla",
  "EnableStackSizeModifier": false,
  "BackpackPreset": "Balanced15x",
  "EnableBackpackExpansion": true,
  "GlobalBackpackMultiplier": 1.0,
  "StandardBackpacksMultiplier": 1.5,
  "SpecializedBagsMultiplier": 1.5,
  "SaddlebagsMultiplier": 1.5,
  "ModdedBackpacksMultiplier": 1.5,
  "MaxBackpackSlotsCap": 48
}
'@ | Set-Content $policyPath -Encoding UTF8
}

function Test-ServerLogReady {
    # El log de VS se rota/buffera al arrancar: solo vale la linea de listo con marca
    # temporal posterior a este arranque (las de sesiones anteriores quedan descartadas).
    if (-not (Test-Path $serverLog)) { return $false }
    $line = Get-Content $serverLog -Tail 50 -ErrorAction SilentlyContinue |
        Select-String -SimpleMatch 'Dedicated Server now running' | Select-Object -Last 1
    if (-not $line) { return $false }
    if ($line.Line -match '^(\d{2}\.\d{2}\.\d{4} \d{2}:\d{2}:\d{2})') {
        try {
            $ts = [datetime]::ParseExact($Matches[1], 'dd.MM.yyyy HH:mm:ss', $null)
            return $ts -ge $serverLaunchTime.AddSeconds(-2)
        } catch {
            return $false
        }
    }
    return $false
}

function Wait-ServerReady {
    param([System.Diagnostics.Process]$Process)

    # Listo = socket en escucha y mundo cargado (linea de listo del log de ESTE arranque).
    # Si el log se retrasa mas de 30 s tras abrir el puerto, el socket manda.
    $deadline = (Get-Date).AddSeconds($TimeoutSec)
    $listenerSince = $null
    while ((Get-Date) -lt $deadline) {
        if ($Process -and $Process.HasExited) {
            throw "El servidor local termino antes de estar listo (codigo $($Process.ExitCode)). Revisa $serverLog."
        }
        if (Get-PortListener) {
            if (-not $listenerSince) { $listenerSince = Get-Date }
            if ((Get-Date) - $listenerSince -ge [timespan]::FromSeconds(30)) { return }
            if (Test-ServerLogReady) { return }
        }
        Start-Sleep -Seconds 1
    }
    throw "El servidor local no estuvo listo en $TimeoutSec s (puerto $Port sin escucha). Revisa $serverLog."
}

function Save-ServerPid {
    $listener = Get-PortListener
    if ($listener) {
        $listener.OwningProcess | Set-Content $pidPath -Encoding ASCII
        return $listener.OwningProcess
    }
    return $null
}

$serverLaunchTime = Get-Date
$arguments = @("--dataPath=$DataPath", "--port=$Port")
if ($Foreground) {
    Write-Host "Iniciando servidor local en primer plano: http://127.0.0.1:$Port"
    & $serverExe @arguments
    exit $LASTEXITCODE
}

if ($Visible) {
    $launcher = Join-Path $DataPath 'start-visible.cmd'
    @"
@echo off
title SeraphQoL Local Test Server - port $Port
cd /d "$(Split-Path $serverExe -Parent)"
"$serverExe" --dataPath="$DataPath" --port=$Port
echo.
echo Servidor detenido. Pulsa una tecla para cerrar esta ventana...
pause >nul
"@ | Set-Content $launcher -Encoding ASCII

    Start-Process -FilePath $launcher -WorkingDirectory $DataPath
    Write-Host "Servidor local iniciado en una consola visible."
    Write-Host "  Datos:    $DataPath"
    Write-Host "  Consola:  ventana 'SeraphQoL Local Test Server'"
    Write-Host "  Cliente:  127.0.0.1:$Port"
    Write-Host "  Rol:      admin por defecto, sin contraseña (solo para pruebas locales)"
    Write-Host "  Mods:     $($normalizedMods -join ', ') + ConfigLib + vsimgui"
    if ($Wait) {
        Write-Host "Esperando a que el servidor este listo (max $TimeoutSec s)..."
        Wait-ServerReady
        $serverPid = Save-ServerPid
        Write-Host "Servidor listo en 127.0.0.1:$Port (PID $serverPid)."
    }
    Write-Host "Cierra la ventana o pulsa Ctrl+C para detener el servidor, o ejecuta este script con -Stop."
    return
}

$stdout = Join-Path $logsDir 'server-console.log'
$stderr = Join-Path $logsDir 'server-console-error.log'
$process = Start-Process -FilePath $serverExe -ArgumentList $arguments `
    -WorkingDirectory (Split-Path $serverExe -Parent) `
    -RedirectStandardOutput $stdout -RedirectStandardError $stderr `
    -PassThru
$process.Id | Set-Content $pidPath -Encoding ASCII

$ip = Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue |
    Where-Object { $_.IPAddress -notlike '127.*' -and $_.IPAddress -notlike '169.254.*' } |
    Select-Object -First 1 -ExpandProperty IPAddress

Write-Host "Servidor local iniciado (PID $($process.Id))."
Write-Host "  Datos:    $DataPath"
Write-Host "  Logs:     $logsDir"
Write-Host "  Consola:  $stdout"
Write-Host "  Cliente:  127.0.0.1:$Port"
if ($ip) { Write-Host "  LAN:      ${ip}:$Port" }
Write-Host "  Rol:      admin por defecto, sin contraseña (solo para pruebas locales)"
Write-Host "  Mods:     $($normalizedMods -join ', ') + ConfigLib + vsimgui"
if ($Wait) {
    Write-Host "Esperando a que el servidor este listo (max $TimeoutSec s)..."
    Wait-ServerReady -Process $process
    Write-Host "Servidor listo en 127.0.0.1:$Port."
} else {
    Write-Host "Espera a que el log muestre 'Dedicated Server now running' antes de conectar."
}
