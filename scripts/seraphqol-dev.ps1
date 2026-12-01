param(
    [Parameter(Mandatory = $true)]
    [ValidateSet("Deploy", "Restore")]
    [string]$Action
)

$ErrorActionPreference = "Stop"

if (-not $env:APPDATA) {
    throw "APPDATA is not set; cannot resolve the Vintage Story directories."
}

$repoRoot = Split-Path -Parent $PSScriptRoot
$gameDir = if ($env:VINTAGE_STORY) { $env:VINTAGE_STORY } else { Join-Path $env:APPDATA "Vintagestory" }
$dataDir = if ($env:VINTAGE_STORY_DATA) { $env:VINTAGE_STORY_DATA } else { Join-Path $env:APPDATA "VintagestoryData" }
$modsDir = Join-Path $dataDir "Mods"
$modDir = Join-Path $modsDir "seraphqol-dev"
$markerPath = Join-Path $modDir ".seraphqol-dev-managed"
$zipPath = Join-Path $modsDir "seraphqol.zip"
$backupPath = Join-Path $modsDir "seraphqol.zip.dev-backup"
$outputDir = Join-Path $repoRoot "mods\seraph-qol\bin\Debug\net10.0"

function Assert-GameStopped {
    if (Get-Process -Name "Vintagestory" -ErrorAction SilentlyContinue) {
        throw "Close Vintage Story before deploying or restoring the SeraphQoL development mod."
    }
}

function Assert-ManagedDevDirectory {
    if ((Test-Path -LiteralPath $modDir) -and -not (Test-Path -LiteralPath $markerPath)) {
        throw "Refusing to modify $modDir because it has no $([System.IO.Path]::GetFileName($markerPath)) marker."
    }
}

Assert-GameStopped

if ($Action -eq "Deploy") {
    $gameExe = Join-Path $gameDir "Vintagestory.exe"
    if (-not (Test-Path -LiteralPath $gameExe)) {
        throw "Vintage Story executable not found: $gameExe. Set VINTAGE_STORY to the installation directory."
    }

    $projectPath = Join-Path $repoRoot "mods\seraph-qol\SeraphQoL.csproj"
    & dotnet build $projectPath --configuration Debug --no-restore -m:1 "-p:VintageStoryDir=$gameDir"
    if ($LASTEXITCODE -ne 0) {
        throw "SeraphQoL Debug build failed with exit code $LASTEXITCODE."
    }
    if (-not (Test-Path -LiteralPath $outputDir)) {
        throw "SeraphQoL Debug output was not created: $outputDir"
    }

    New-Item -ItemType Directory -Path $modsDir -Force | Out-Null
    Assert-ManagedDevDirectory

    if ((Test-Path -LiteralPath $zipPath) -and (Test-Path -LiteralPath $backupPath)) {
        throw "Both the installed SeraphQoL zip and its dev backup exist. Resolve them before deploying to avoid overwriting either copy."
    }

    $movedOriginal = $false
    try {
        if (Test-Path -LiteralPath $zipPath) {
            Move-Item -LiteralPath $zipPath -Destination $backupPath
            $movedOriginal = $true
            Write-Host "Backed up installed mod to $backupPath"
        }

        if (-not (Test-Path -LiteralPath $modDir)) {
            New-Item -ItemType Directory -Path $modDir | Out-Null
        }
        Set-Content -LiteralPath $markerPath -Value "Managed by scripts/seraphqol-dev.ps1" -Encoding Ascii

        Get-ChildItem -LiteralPath $modDir -Force |
            Where-Object { $_.FullName -ne $markerPath } |
            Remove-Item -Recurse -Force
        Copy-Item -Path (Join-Path $outputDir "*") -Destination $modDir -Recurse -Force
        Write-Host "Deployed Debug mod to $modDir"
        Write-Host "Debug symbols are included. Launch VS Code configuration 'Vintage Story - SeraphQoL Dev'."
    } catch {
        if (Test-Path -LiteralPath $markerPath) {
            Get-ChildItem -LiteralPath $modDir -Force | Remove-Item -Recurse -Force
            Remove-Item -LiteralPath $modDir -Force
        }
        if ($movedOriginal -and (Test-Path -LiteralPath $backupPath) -and -not (Test-Path -LiteralPath $zipPath)) {
            Move-Item -LiteralPath $backupPath -Destination $zipPath
        }
        throw
    }

    exit 0
}

Assert-ManagedDevDirectory
if ((Test-Path -LiteralPath $zipPath) -and (Test-Path -LiteralPath $backupPath)) {
    throw "A SeraphQoL zip appeared while the development backup exists; refusing to overwrite it. Resolve $zipPath and $backupPath manually."
}

if (Test-Path -LiteralPath $modDir) {
    Get-ChildItem -LiteralPath $modDir -Force | Remove-Item -Recurse -Force
    Remove-Item -LiteralPath $modDir -Force
}

if (Test-Path -LiteralPath $backupPath) {
    Move-Item -LiteralPath $backupPath -Destination $zipPath
    Write-Host "Restored installed mod from $backupPath"
} else {
    Write-Host "No installed SeraphQoL zip backup to restore."
}
