param(
    [Parameter(Mandatory = $true)]
    [ValidateSet("Deploy", "Restore")]
    [string]$Action,

    [string[]]$Mods = @()
)

$ErrorActionPreference = "Stop"

if (-not $env:APPDATA) {
    throw "APPDATA is not set; cannot resolve the Vintage Story directories."
}

$repoRoot = Split-Path -Parent $PSScriptRoot
$modsRoot = Join-Path $repoRoot "mods"
$gameDir = if ($env:VINTAGE_STORY) { $env:VINTAGE_STORY } else { Join-Path $env:APPDATA "Vintagestory" }
$dataDir = if ($env:VINTAGE_STORY_DATA) { $env:VINTAGE_STORY_DATA } else { Join-Path $env:APPDATA "VintagestoryData" }
$runtimeLinksDir = Join-Path $env:LOCALAPPDATA "VintageStoryMods"
$modsDir = Join-Path $dataDir "Mods"
$markerFileName = ".mod-dev-managed"
$legacyMarkerFileName = ".seraphqol-dev-managed"

function Ensure-DirectoryJunction([string]$linkPath, [string]$targetPath) {
    if (-not (Test-Path -LiteralPath $targetPath)) {
        return
    }

    $parentDir = Split-Path -Parent $linkPath
    if (-not (Test-Path -LiteralPath $parentDir)) {
        New-Item -ItemType Directory -Path $parentDir -Force | Out-Null
    }

    if (Test-Path -LiteralPath $linkPath) {
        $item = Get-Item -LiteralPath $linkPath -Force
        if ($item.LinkType -eq "Junction" -and $item.Target -contains $targetPath) {
            return
        }
        throw "Unexpected runtime path: $linkPath. Check the junction target before deploying."
    }

    New-Item -ItemType Junction -Path $linkPath -Target $targetPath | Out-Null
}

function Assert-GameStopped {
    if (Get-Process -Name "Vintagestory" -ErrorAction SilentlyContinue) {
        throw "Close Vintage Story before deploying or restoring development mods."
    }
}

function Assert-ManagedDevDirectory([string]$modDir) {
    if (-not (Test-Path -LiteralPath $modDir)) {
        return
    }

    $marker = Join-Path $modDir $markerFileName
    $legacyMarker = Join-Path $modDir $legacyMarkerFileName
    if (-not (Test-Path -LiteralPath $marker) -and -not (Test-Path -LiteralPath $legacyMarker)) {
        throw "Refusing to modify $modDir because it has no $markerFileName marker."
    }
}

function Get-DiscoveredMods {
    if (-not (Test-Path -LiteralPath $modsRoot)) {
        throw "Mods directory not found: $modsRoot"
    }

    $discovered = @()
    foreach ($dir in (Get-ChildItem -LiteralPath $modsRoot -Directory | Sort-Object Name)) {
        if ($dir.Name -eq 'seraph-diagnostics') { continue }
        $modInfoPath = Join-Path $dir.FullName "modinfo.json"
        $csproj = Get-ChildItem -LiteralPath $dir.FullName -Filter "*.csproj" -File | Select-Object -First 1
        if (-not (Test-Path -LiteralPath $modInfoPath) -or -not $csproj) {
            continue
        }

        $modInfo = Get-Content -LiteralPath $modInfoPath -Raw | ConvertFrom-Json
        $modId = if ($modInfo.modid) { $modInfo.modid.ToString().Trim().ToLowerInvariant() } else { "" }
        if (-not $modId) {
            throw "Missing 'modid' in $modInfoPath"
        }

        [xml]$csprojXml = Get-Content -LiteralPath $csproj.FullName -Raw
        $propGroups = @($csprojXml.Project.PropertyGroup)
        $tfm = ($propGroups | ForEach-Object { $_.TargetFramework } | Where-Object { $_ } | Select-Object -First 1)
        if (-not $tfm) { $tfm = "net10.0" }

        $assemblyName = ($propGroups | ForEach-Object { $_.AssemblyName } | Where-Object { $_ } | Select-Object -First 1)
        if (-not $assemblyName) { $assemblyName = $csproj.BaseName }

        $displayName = if ($modInfo.name) { $modInfo.name.ToString().Trim() } else { $assemblyName }

        $discovered += [PSCustomObject]@{
            FolderName   = $dir.Name
            ModId        = $modId
            DisplayName  = $displayName
            AssemblyName = $assemblyName
            CsprojName   = $csproj.BaseName
            CsprojPath   = $csproj.FullName
            ProjectDir   = $dir.FullName
            OutputDir    = Join-Path $dir.FullName (Join-Path "bin\Debug" $tfm)
            DevDir       = Join-Path $modsDir "$modId-dev"
            ZipPath      = Join-Path $modsDir "$modId.zip"
            BackupPath   = Join-Path $modsDir "$modId.zip.dev-backup"
        }
    }

    if ($discovered.Count -eq 0) {
        throw "No mods with modinfo.json and *.csproj found under $modsRoot"
    }

    return $discovered
}

function Select-TargetMods([object[]]$allMods, [string[]]$requested) {
    $tokens = @(
        $requested |
        ForEach-Object { $_ -split "," } |
        ForEach-Object { $_.Trim().ToLowerInvariant() } |
        Where-Object { $_ }
    )

    if ($tokens.Count -eq 0 -or ($tokens -contains "all") -or ($tokens -contains "*")) {
        return $allMods
    }

    $selected = @()
    foreach ($mod in $allMods) {
        $candidates = @(
            $mod.FolderName.ToLowerInvariant(),
            $mod.ModId.ToLowerInvariant(),
            $mod.AssemblyName.ToLowerInvariant(),
            $mod.CsprojName.ToLowerInvariant()
        )
        if ($tokens | Where-Object { $candidates -contains $_ }) {
            $selected += $mod
        }
    }

    if ($selected.Count -eq 0) {
        $available = ($allMods | ForEach-Object { "$($_.ModId) ($($_.FolderName))" }) -join ", "
        throw "No matching mods found for '$($tokens -join ', ')'. Available mods: $available"
    }

    return $selected
}

function Restore-Mod($mod) {
    Assert-ManagedDevDirectory $mod.DevDir

    if ((Test-Path -LiteralPath $mod.ZipPath) -and (Test-Path -LiteralPath $mod.BackupPath)) {
        throw "A $($mod.ModId).zip appeared while the development backup exists; refusing to overwrite it. Resolve $($mod.ZipPath) and $($mod.BackupPath) manually."
    }

    if (Test-Path -LiteralPath $mod.DevDir) {
        Get-ChildItem -LiteralPath $mod.DevDir -Force | Remove-Item -Recurse -Force
        Remove-Item -LiteralPath $mod.DevDir -Force
        Write-Host "Removed dev directory $($mod.DevDir)"
    }

    if (Test-Path -LiteralPath $mod.BackupPath) {
        Move-Item -LiteralPath $mod.BackupPath -Destination $mod.ZipPath
        Write-Host "Restored $($mod.ModId) from $($mod.BackupPath)"
    } else {
        Write-Host "No installed $($mod.ModId).zip backup to restore."
    }
}

Assert-GameStopped

$allMods = Get-DiscoveredMods
$targetMods = Select-TargetMods -allMods $allMods -requested $Mods

if ($Action -eq "Deploy") {
    $gameExe = Join-Path $gameDir "Vintagestory.exe"
    if (-not (Test-Path -LiteralPath $gameExe)) {
        throw "Vintage Story executable not found: $gameExe. Set VINTAGE_STORY to the installation directory."
    }

    $canUseNoRestore = $true
    foreach ($mod in $targetMods) {
        if (-not (Test-Path -LiteralPath (Join-Path $mod.ProjectDir "obj\project.assets.json"))) {
            $canUseNoRestore = $false
            break
        }
    }

    $buildArgs = @("build")
    if ($targetMods.Count -eq $allMods.Count) {
        $buildArgs += (Join-Path $repoRoot "VintageStoryMods.sln")
    }

    if ($targetMods.Count -eq $allMods.Count) {
        $args = @($buildArgs + @("--configuration", "Debug", "-m:1", "-p:VintageStoryDir=$gameDir"))
        if ($canUseNoRestore) { $args += "--no-restore" }
        & dotnet @args
        if ($LASTEXITCODE -ne 0) {
            throw "Solution Debug build failed with exit code $LASTEXITCODE."
        }
    } else {
        foreach ($mod in $targetMods) {
            $args = @("build", $mod.CsprojPath, "--configuration", "Debug", "-m:1", "-p:VintageStoryDir=$gameDir")
            if ($canUseNoRestore) { $args += "--no-restore" }
            & dotnet @args
            if ($LASTEXITCODE -ne 0) {
                throw "$($mod.DisplayName) Debug build failed with exit code $LASTEXITCODE."
            }
        }
    }

    New-Item -ItemType Directory -Path $modsDir -Force | Out-Null
    Ensure-DirectoryJunction (Join-Path $runtimeLinksDir "game") $gameDir
    Ensure-DirectoryJunction (Join-Path $runtimeLinksDir "mods") $modsDir

    foreach ($mod in $targetMods) {
        if (-not (Test-Path -LiteralPath $mod.OutputDir)) {
            throw "$($mod.DisplayName) Debug output was not created: $($mod.OutputDir)"
        }

        Assert-ManagedDevDirectory $mod.DevDir

        if ((Test-Path -LiteralPath $mod.ZipPath) -and (Test-Path -LiteralPath $mod.BackupPath)) {
            throw "Both $($mod.ZipPath) and $($mod.BackupPath) exist. Resolve them before deploying to avoid overwriting either copy."
        }

        $movedOriginal = $false
        $markerPath = Join-Path $mod.DevDir $markerFileName
        try {
            if (Test-Path -LiteralPath $mod.ZipPath) {
                Move-Item -LiteralPath $mod.ZipPath -Destination $mod.BackupPath
                $movedOriginal = $true
                Write-Host "Backed up installed $($mod.ModId) to $($mod.BackupPath)"
            }

            if (-not (Test-Path -LiteralPath $mod.DevDir)) {
                New-Item -ItemType Directory -Path $mod.DevDir | Out-Null
            }
            Set-Content -LiteralPath $markerPath -Value "Managed by scripts/mod-dev.ps1" -Encoding Ascii

            Get-ChildItem -LiteralPath $mod.DevDir -Force |
                Where-Object { $_.FullName -ne $markerPath } |
                Remove-Item -Recurse -Force
            Copy-Item -Path (Join-Path $mod.OutputDir "*") -Destination $mod.DevDir -Recurse -Force
            Write-Host "Deployed $($mod.DisplayName) ($($mod.ModId)) Debug build to $($mod.DevDir)"
        } catch {
            if (Test-Path -LiteralPath $markerPath) {
                Get-ChildItem -LiteralPath $mod.DevDir -Force | Remove-Item -Recurse -Force
                Remove-Item -LiteralPath $mod.DevDir -Force
            }
            if ($movedOriginal -and (Test-Path -LiteralPath $mod.BackupPath) -and -not (Test-Path -LiteralPath $mod.ZipPath)) {
                Move-Item -LiteralPath $mod.BackupPath -Destination $mod.ZipPath
            }
            throw
        }
    }

    Write-Host "Debug symbols are included. Ready to launch debugger."
    exit 0
}

foreach ($mod in $targetMods) {
    Restore-Mod $mod
}
