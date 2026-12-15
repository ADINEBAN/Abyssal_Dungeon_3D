<#
.SYNOPSIS
    Full 1-command pipeline for Abyssal Dungeon 3D:
    1) Optional version bump in GameAutoUpdater.cs (-Version or -BumpPatch)
    2) Automated Unity Win64 Build (works both via live open Unity Editor bridge OR headless -batchmode)
    3) Package Abyssal_Dungeon_3D_Win64.zip + version.json (SHA-256)
    4) Publish straight to GitHub Releases via gh CLI (auto-updates all players on next launch)

.EXAMPLE
    .\Tools\AutoBuildAndPublish.ps1 -Notes "- Fix giat lui`n- Khoa ten nhan vat tren dau"

.EXAMPLE
    .\Tools\AutoBuildAndPublish.ps1 -BumpPatch -Notes "- Them boss moi"
#>
param(
    [string]$Version = "",
    [switch]$BumpPatch,
    [string]$Notes = "Ban cap nhat moi cho Abyssal Dungeon 3D.",
    [string]$BuildDir = "",
    [string]$UnityExe = "C:\Program Files\Unity\Hub\Editor\2021.3.11f1\Editor\Unity.exe",
    [switch]$SkipBuild,
    [switch]$NoUpload,
    [int]$BuildTimeoutSec = 420
)

$ErrorActionPreference = "Stop"

$RepoRoot = Split-Path -Parent $PSScriptRoot
$UpdaterCs = Join-Path $RepoRoot "Assets\Scripts\Game\Net\GameAutoUpdater.cs"
$PublishScript = Join-Path $RepoRoot "Tools\PublishRelease.ps1"
$LockFile = Join-Path $RepoRoot "Temp\UnityLockfile"
$ReqFile = Join-Path $RepoRoot "Temp\AbyssalAutoBuildRequest.json"
$ResFile = Join-Path $RepoRoot "Temp\AbyssalAutoBuildResult.json"

if ([string]::IsNullOrWhiteSpace($BuildDir)) {
    $BuildDir = Join-Path $RepoRoot "Builds\Win64"
}

function Get-CodeVersion {
    $m = Select-String -Path $UpdaterCs -Pattern 'CurrentVersion\s*=\s*"([^"]+)"' | Select-Object -First 1
    if (-not $m) { throw "Khong doc duoc CurrentVersion tu $UpdaterCs" }
    return $m.Matches[0].Groups[1].Value.Trim()
}

function Set-CodeVersion([string]$newVer) {
    $clean = $newVer.Trim().TrimStart('v', 'V')
    $raw = [System.IO.File]::ReadAllText($UpdaterCs, [System.Text.Encoding]::UTF8)
    $updated = [System.Text.RegularExpressions.Regex]::Replace(
        $raw,
        'CurrentVersion\s*=\s*"[^"]+"',
        ('CurrentVersion = "' + $clean + '"')
    )
    if ($updated -ne $raw) {
        $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
        [System.IO.File]::WriteAllText($UpdaterCs, $updated, $utf8NoBom)
        Write-Host "Da cap nhat CurrentVersion -> v$clean trong GameAutoUpdater.cs" -ForegroundColor Cyan
    }
    return $clean
}

$curVer = Get-CodeVersion
if ($BumpPatch) {
    $parts = $curVer.Split('.')
    if ($parts.Length -ge 3) {
        $p2 = [int]$parts[2] + 1
        $Version = "$($parts[0]).$($parts[1]).$p2"
    } else {
        $Version = "$curVer.1"
    }
}

if (-not [string]::IsNullOrWhiteSpace($Version)) {
    $targetVer = Set-CodeVersion $Version
} else {
    $targetVer = $curVer
}

Write-Host "=================================================" -ForegroundColor Yellow
Write-Host " ABYSSAL AUTO-BUILD & RELEASE PIPELINE (v$targetVer)" -ForegroundColor Yellow
Write-Host "=================================================" -ForegroundColor Yellow

if (-not $SkipBuild) {
    New-Item -ItemType Directory -Force -Path $BuildDir | Out-Null
    $unityOpen = Test-Path $LockFile

    if ($unityOpen) {
        Write-Host "[1/2] Phat hien Unity Editor dang mo -> gui lenh Build qua Editor Bridge..." -ForegroundColor Cyan
        if (Test-Path $ResFile) { Remove-Item -Force $ResFile }

        $reqId = [Guid]::NewGuid().ToString("N")
        $reqObj = [ordered]@{
            requestId = $reqId
            outputDir = $BuildDir
            notes     = $Notes
            upload    = (-not $NoUpload)
        }
        $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $ReqFile) | Out-Null
        [System.IO.File]::WriteAllText($ReqFile, ($reqObj | ConvertTo-Json -Depth 3), $utf8NoBom)

        # Gently bring Unity window to foreground so it triggers AssetDatabase refresh + EditorApplication.update immediately
        try {
            Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class WinFocusHelper {
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
}
"@ -ErrorAction SilentlyContinue
            $uProc = Get-Process -Name "Unity" -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero } | Select-Object -First 1
            if ($uProc) {
                [WinFocusHelper]::ShowWindow($uProc.MainWindowHandle, 9) | Out-Null
                [WinFocusHelper]::SetForegroundWindow($uProc.MainWindowHandle) | Out-Null
            }
        } catch {}

        $sw = [System.Diagnostics.Stopwatch]::StartNew()
        $done = $false
        $resultObj = $null
        while ($sw.Elapsed.TotalSeconds -lt $BuildTimeoutSec) {
            if (Test-Path $ResFile) {
                Start-Sleep -Milliseconds 300
                try {
                    $parsed = Get-Content -Path $ResFile -Raw -Encoding UTF8 | ConvertFrom-Json
                    if ($parsed -and $parsed.requestId -eq $reqId) {
                        $resultObj = $parsed
                        $done = $true
                        break
                    }
                } catch {}
            }
            Start-Sleep -Seconds 2
        }

        if (-not $done) {
            throw "Het thoi gian cho Unity Editor build ($BuildTimeoutSec s). Hay kiem tra cua so Unity Console xem co loi compile hay dialog dang chan khong."
        }
        if (-not $resultObj.ok) {
            throw "Unity Editor build THAT BAI: $($resultObj.error)"
        }
        Write-Host "   Unity Editor build THANH CONG: $($resultObj.exePath) ($([int]$sw.Elapsed.TotalSeconds)s)" -ForegroundColor Green
    } else {
        Write-Host "[1/2] Unity Editor dang dong -> chay Unity batchmode Build Win64..." -ForegroundColor Cyan
        if (-not (Test-Path $UnityExe)) {
            throw "Khong tim thay Unity.exe tai: $UnityExe"
        }
        $logFile = Join-Path $RepoRoot "Temp\AutoBuild.log"
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $logFile) | Out-Null
        $argList = @(
            "-batchmode",
            "-quit",
            "-nographics",
            "-projectPath", "`"$RepoRoot`"",
            "-buildTarget", "Win64",
            "-executeMethod", "AbyssGame.Editor.AbyssalReleasePublisherWindow.BuildWin64Batch",
            "-buildOutDir", "`"$BuildDir`"",
            "-logFile", "`"$logFile`""
        )
        $proc = Start-Process -FilePath $UnityExe -ArgumentList $argList -Wait -PassThru
        if ($proc.ExitCode -ne 0) {
            throw "Unity batchmode build THAT BAI (exit $($proc.ExitCode)). Xem log tai: $logFile"
        }
        Write-Host "   Unity batchmode build THANH CONG!" -ForegroundColor Green
    }
} else {
    Write-Host "[1/2] Bo qua buoc Build (-SkipBuild), dung thu muc: $BuildDir" -ForegroundColor Cyan
}

Write-Host "[2/2] Dang dong goi & phat hanh v$targetVer..." -ForegroundColor Cyan
$pubArgs = @(
    "-NoProfile",
    "-ExecutionPolicy", "Bypass",
    "-File", $PublishScript,
    "-BuildDir", $BuildDir,
    "-Version", $targetVer,
    "-Notes", $Notes
)
if (-not $NoUpload) {
    $pubArgs += "-Upload"
}

& powershell.exe @pubArgs
if ($LASTEXITCODE -ne 0) {
    throw "PublishRelease.ps1 that bai (exit $LASTEXITCODE)"
}
