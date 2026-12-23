<#
.SYNOPSIS
  Prepara el modo multijugador de depuracion: despliega los mods Debug en el cliente
  y arranca el servidor dedicado local aislado, listo para la conexion del cliente.

.DESCRIPTION
  1. Despliega los mods en Debug en VintagestoryData\Mods (scripts/mod-dev.ps1 -Action Deploy).
  2. Compila/empaqueta en Release y arranca el servidor aislado en ventana visible
     (scripts/start-local-test-server.ps1 -Visible -Wait).
  El cliente lo lanza VS Code con -c 127.0.0.1:<puerto>; este script solo lo prepara.
  Los scripts invocados corren en procesos pwsh separados porque mod-dev.ps1 termina con exit.

.EXAMPLE
  pwsh -File scripts/start-multiplayer-dev.ps1
.EXAMPLE
  pwsh -File scripts/start-multiplayer-dev.ps1 -Mods seraphqol -Port 42421
#>
[CmdletBinding()]
param(
    [int]$Port = 42421,
    [string]$DataPath = (Join-Path $env:LOCALAPPDATA 'Temp\opencode\seraphqol-local-server'),
    [string[]]$Mods = @('seraphqol', 'tradersoverhaul', 'seraphatlas'),
    [switch]$Fresh
)

$ErrorActionPreference = 'Stop'

$normalizedMods = @(
    $Mods |
        ForEach-Object { $_ -split ',' } |
        ForEach-Object { $_.Trim().ToLowerInvariant() } |
        Where-Object { $_ }
)
if ($normalizedMods.Count -eq 0) { throw 'Selecciona al menos un mod con -Mods.' }
$modsArg = $normalizedMods -join ','
$serverMods = ($normalizedMods | Where-Object { $_ -ne 'seraphatlas' }) -join ','
if (-not $serverMods) { throw 'Seraph Atlas es de cliente. Selecciona también un mod de servidor.' }

Write-Host "1/2 Desplegando mods Debug en el cliente ($modsArg)..."
& pwsh -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'mod-dev.ps1') `
    -Action Deploy -Mods $modsArg
if ($LASTEXITCODE -ne 0) {
    throw "Fallo el despliegue Debug del cliente (mod-dev.ps1) con codigo $LASTEXITCODE."
}

Write-Host "2/2 Levantando servidor dedicado local en el puerto $Port..."
$serverArgs = @(
    '-NoProfile', '-ExecutionPolicy', 'Bypass',
    '-File', (Join-Path $PSScriptRoot 'start-local-test-server.ps1'),
    '-Port', $Port,
    '-DataPath', $DataPath,
    '-Mods', $serverMods,
    '-Build', '-Visible', '-Wait'
)
if ($Fresh) { $serverArgs += '-Fresh' }
& pwsh @serverArgs
if ($LASTEXITCODE -ne 0) {
    throw "Fallo el arranque del servidor local (start-local-test-server.ps1) con codigo $LASTEXITCODE."
}

Write-Host "Modo MP listo: servidor en 127.0.0.1:$Port. El cliente se conecta con -c 127.0.0.1:$Port."
