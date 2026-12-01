param(
    [Parameter(Mandatory = $true)]
    [ValidateSet("Deploy", "Restore")]
    [string]$Action
)

$ErrorActionPreference = "Stop"

& (Join-Path $PSScriptRoot "mod-dev.ps1") -Action $Action -Mods "seraphqol"
exit $LASTEXITCODE
