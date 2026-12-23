param(
    [Parameter(Mandatory)][string]$Game,
    [Parameter(Mandatory)][string]$DataPath,
    [Parameter(Mandatory)][string]$World,
    [Parameter(Mandatory)][string]$Signal
)
$ErrorActionPreference = 'Stop'
if (Test-Path -LiteralPath $Signal) { throw 'Stale route signal.' }
$client = Start-Process -FilePath $Game -WorkingDirectory (Split-Path $Game) `
    -ArgumentList @("`"--dataPath=$DataPath`"", "`"--openWorld=$World`"") -PassThru
try {
    $deadline = [DateTime]::UtcNow.AddMinutes(8)
    while (-not $client.WaitForExit(500)) {
        if (Test-Path -LiteralPath $Signal) {
            $client.Refresh()
            if (-not $client.CloseMainWindow() -or -not $client.WaitForExit(60000)) {
                Write-Warning 'Cierra normalmente la ventana del ensayo para continuar.'
            }
            break
        }
        if ([DateTime]::UtcNow -ge $deadline) {
            Write-Warning 'Tiempo agotado. Cierra el cliente de ensayo normalmente.'
            throw 'Route timeout.'
        }
    }
    $client.WaitForExit()
    if ($client.ExitCode -ne 0 -or !(Test-Path -LiteralPath $Signal) -or
        (Get-Content -LiteralPath $Signal -Raw) -ne 'finished') { throw 'Route interrupted or failed.' }
} finally {
    # Never remove the deployment or start the next pass while this client is saving.
    $client.WaitForExit()
    $client.Dispose()
}
