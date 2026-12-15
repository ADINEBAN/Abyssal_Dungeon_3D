<#
.SYNOPSIS
    Packages a Unity Windows Standalone build of Abyssal Dungeon 3D into an auto-updater release
    (Abyssal_Dungeon_3D_Win64.zip + version.json with SHA-256) ready for GitHub Releases.

.EXAMPLE
    .\Tools\PublishRelease.ps1 -BuildDir "C:\LTG\Builds\Abyssal_Win64" -Notes "- Them boss moi`n- Can bang ky nang"

.EXAMPLE
    .\Tools\PublishRelease.ps1 -BuildDir "C:\LTG\Builds\Abyssal_Win64" -Version "1.0.1" -Notes "Sua loi Co-op" -Upload
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$BuildDir,

    [string]$Version = "",

    [string]$Notes = "Ban cap nhat moi cho Abyssal Dungeon 3D.",

    [string]$OutDir = "",

    [switch]$Mandatory,

    [switch]$Upload
)

$ErrorActionPreference = "Stop"

$RepoRoot = Split-Path -Parent $PSScriptRoot
$UpdaterCs = Join-Path $RepoRoot "Assets\Scripts\Game\Net\GameAutoUpdater.cs"
$RepoOwner = "ADINEBAN"
$RepoName = "Abyssal_Dungeon_3D"
$ZipName = "Abyssal_Dungeon_3D_Win64.zip"

if (-not (Test-Path $BuildDir)) {
    throw "Khong tim thay thu muc BuildDir: $BuildDir"
}
$BuildDir = (Resolve-Path $BuildDir).Path

$exeFile = Get-ChildItem -Path $BuildDir -Filter "*.exe" -File | Where-Object { $_.Name -notlike "UnityCrashHandler*" } | Select-Object -First 1
if (-not $exeFile) {
    throw "Khong tim thay file .exe game trong: $BuildDir"
}

$codeVer = ""
if (Test-Path $UpdaterCs) {
    $m = Select-String -Path $UpdaterCs -Pattern 'CurrentVersion\s*=\s*"([^"]+)"' | Select-Object -First 1
    if ($m) { $codeVer = $m.Matches[0].Groups[1].Value.Trim() }
}

if ([string]::IsNullOrWhiteSpace($Version)) {
    if ([string]::IsNullOrWhiteSpace($codeVer)) {
        throw "Vui long truyen -Version (vi du: -Version 1.0.1)"
    }
    $Version = $codeVer
}
$Version = $Version.Trim().TrimStart('v', 'V')

if ($codeVer -and $codeVer -ne $Version) {
    Write-Warning "CurrentVersion trong GameAutoUpdater.cs dang la '$codeVer' nhung ban dang dong goi '$Version'! Hay nho doi CurrentVersion trong code truoc khi Build .exe."
}

if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $OutDir = Join-Path $RepoRoot "ReleaseOutput"
}
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$ZipPath = Join-Path $OutDir $ZipName
$ManifestPath = Join-Path $OutDir "version.json"
$CleanStage = Join-Path $env:TEMP ("AbyssalReleaseStage_" + [Guid]::NewGuid().ToString("N"))

try {
    Write-Host "1. Chuan bi tep build (loai bo thu muc debug DoNotShip)..." -ForegroundColor Cyan
    New-Item -ItemType Directory -Force -Path $CleanStage | Out-Null
    & robocopy.exe $BuildDir $CleanStage /E /XD "*_BurstDebugInformation_DoNotShip" "*_BackUpThisFolder_ButDontShipItWithYourGame" /NFL /NDL /NJH /NJS | Out-Null
    if ($LASTEXITCODE -ge 8) {
        throw "Loi robocopy khi chuan bi goi release (exit $LASTEXITCODE)"
    }

    if (Test-Path $ZipPath) { Remove-Item -Force $ZipPath }
    Write-Host "2. Dang nen $ZipName..." -ForegroundColor Cyan
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory(
        $CleanStage,
        $ZipPath,
        [System.IO.Compression.CompressionLevel]::Optimal,
        $false
    )

    $zipInfo = Get-Item $ZipPath
    $sha256 = (Get-FileHash -Path $ZipPath -Algorithm SHA256).Hash.ToLowerInvariant()
    $downloadUrl = "https://github.com/$RepoOwner/$RepoName/releases/download/v$Version/$ZipName"

    $manifestObj = [ordered]@{
        version    = $Version
        url        = $downloadUrl
        sha256     = $sha256
        notes      = $Notes
        sizeBytes  = [int64]$zipInfo.Length
        mandatory  = [bool]$Mandatory
        releasedAt = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ")
    }

    $jsonText = $manifestObj | ConvertTo-Json -Depth 4
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($ManifestPath, $jsonText, $utf8NoBom)

    $sizeMb = [Math]::Round($zipInfo.Length / 1MB, 2)
    Write-Host ""
    Write-Host "=== DONG GOI RELEASE THANH CONG ===" -ForegroundColor Green
    Write-Host "  Version : v$Version"
    Write-Host "  Zip     : $ZipPath ($sizeMb MB)"
    Write-Host "  SHA-256 : $sha256"
    Write-Host "  Manifest: $ManifestPath"
    Write-Host ""

    if ($Upload) {
        $gh = Get-Command gh -ErrorAction SilentlyContinue
        if (-not $gh) {
            Write-Warning "Chua cai GitHub CLI (gh). Hay upload thu cong 2 file tren len GitHub Releases."
        } else {
            $tag = "v$Version"
            Write-Host "3. Dang dang GitHub Release $tag ($RepoOwner/$RepoName)..." -ForegroundColor Cyan
            $prevErrPref = $ErrorActionPreference
            $ErrorActionPreference = "Continue"
            & gh release view $tag --repo "$RepoOwner/$RepoName" 2>&1 | Out-Null
            $exists = ($LASTEXITCODE -eq 0)
            $ErrorActionPreference = $prevErrPref

            if ($exists) {
                Write-Host "   Release $tag da ton tai -> dang cap nhat tep va ghi chu..." -ForegroundColor Cyan
                & gh release upload $tag $ZipPath $ManifestPath --repo "$RepoOwner/$RepoName" --clobber
                if ($LASTEXITCODE -ne 0) {
                    throw "gh release upload that bai (exit $LASTEXITCODE)"
                }
                & gh release edit $tag --repo "$RepoOwner/$RepoName" --title "Abyssal Dungeon 3D $tag" --notes $Notes --latest
                if ($LASTEXITCODE -ne 0) {
                    throw "gh release edit that bai (exit $LASTEXITCODE)"
                }
            } else {
                & gh release create $tag $ZipPath $ManifestPath --repo "$RepoOwner/$RepoName" --title "Abyssal Dungeon 3D $tag" --notes $Notes --latest
                if ($LASTEXITCODE -ne 0) {
                    throw "gh release create that bai (exit $LASTEXITCODE)"
                }
            }
            Write-Host "DA PHAT HANH LEN GITHUB RELEASES THANH CONG!" -ForegroundColor Green
            Write-Host "URL: https://github.com/$RepoOwner/$RepoName/releases/tag/$tag" -ForegroundColor Green
        }
    } else {
        Write-Host "BUOC CUOI - Dang len GitHub Releases (10 giay):" -ForegroundColor Yellow
        Write-Host "  1. Mo: https://github.com/$RepoOwner/$RepoName/releases/new?tag=v$Version"
        Write-Host "  2. Keo tha DUNG 2 FILE sau vao muc 'Attach binaries':"
        Write-Host "     - $ZipPath"
        Write-Host "     - $ManifestPath"
        Write-Host "  3. Bam 'Publish release' -> moi may ban be mo game se tu hien Popup Cap Nhat!"
    }
}
finally {
    if (Test-Path $CleanStage) {
        Remove-Item -Recurse -Force $CleanStage -ErrorAction SilentlyContinue
    }
}
