# Release packaging for Desktop Control Center.
#
# Produces, in artifacts/release:
#   DesktopControlCenter-<version>-win-x64.zip   portable, always
#   SHA256SUMS.txt                               checksums for everything produced
#   DesktopControlCenter-<version>-setup.exe     optional, requires Inno Setup 6
#
# The ZIP is written before the installer is attempted, so a missing compiler can
# never block a release.

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^\d+\.\d+\.\d+(-[0-9A-Za-z.\-]+)?$')]
    [string] $Version,

    [string] $PublishDirectory = 'artifacts/publish',

    [string] $OutputDirectory = 'artifacts/release',

    [switch] $SkipInstaller,

    [switch] $BuildInstaller
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Write-Section([string] $message) {
    Write-Host ''
    Write-Host "== $message" -ForegroundColor Cyan
}

$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot
try {
    Write-Section "Packaging Desktop Control Center $Version"

    if (-not (Test-Path $PublishDirectory)) {
        throw "Publish directory '$PublishDirectory' does not exist. Run 'dotnet publish' first."
    }

    $exe = Join-Path $PublishDirectory 'DesktopControlCenter.exe'
    if (-not (Test-Path $exe)) {
        throw "Published executable not found at '$exe'."
    }

    New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null

    # --- Portable ZIP -------------------------------------------------------
    $zipName = "DesktopControlCenter-$Version-win-x64.zip"
    $zipPath = Join-Path $OutputDirectory $zipName

    Write-Section "Creating $zipName"
    if (Test-Path $zipPath) { Remove-Item $zipPath -Force }

    $stage = Join-Path ([System.IO.Path]::GetTempPath()) ("dcc-pack-" + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force -Path $stage | Out-Null
    try {
        Copy-Item -Path (Join-Path $PublishDirectory '*') -Destination $stage -Recurse -Force

        $readme = @"
Desktop Control Center $Version (portable)
==========================================

Run DesktopControlCenter.exe. Nothing is installed and no administrator rights
are required.

All data is stored locally in:
  %LOCALAPPDATA%\DesktopControlCenter

Uninstalling means deleting this folder. Nothing is uploaded anywhere; the
application makes no network requests.
"@
        Set-Content -Path (Join-Path $stage 'README.txt') -Value $readme -Encoding utf8

        Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zipPath -CompressionLevel Optimal
        Write-Host "  $zipPath ($([math]::Round((Get-Item $zipPath).Length / 1MB, 1)) MB)"
    }
    finally {
        Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
    }

    # --- Installer ----------------------------------------------------------
    $installerProduced = $false
    if (-not $SkipInstaller -or $BuildInstaller) {
        Write-Section 'Building installer'

        $iscc = @(
            'C:\Program Files (x86)\Inno Setup 6\ISCC.exe',
            'C:\Program Files\Inno Setup 6\ISCC.exe'
        ) | Where-Object { Test-Path $_ } | Select-Object -First 1

        if (-not $iscc) {
            Write-Warning 'Inno Setup 6 was not found, skipping the installer. The portable ZIP is still valid.'
        }
        else {
            $issPath = Join-Path $PSScriptRoot 'installer.iss'
            $installerPath = Join-Path $OutputDirectory "DesktopControlCenter-$Version-setup.exe"

            # Windows version resources reject pre-release suffixes.
            $numericVersion = ($Version -split '-')[0]

            $isccOutput = & $iscc `
                "/DAppVersion=$Version" `
                "/DAppVersionNumeric=$numericVersion" `
                "/DSourceDir=$((Resolve-Path $PublishDirectory).Path)" `
                "/DOutputDir=$((Resolve-Path $OutputDirectory).Path)" `
                $issPath 2>&1
            $isccExit = $LASTEXITCODE
            $isccOutput | ForEach-Object { Write-Host "    $_" }

            Set-Content -Path (Join-Path $OutputDirectory 'installer-build.log') -Value $isccOutput -Encoding utf8

            if ($isccExit -ne 0) {
                Write-Warning "ISCC exited with code $isccExit. The portable ZIP is still valid."
            }
            elseif (Test-Path $installerPath) {
                $installerProduced = $true
                Write-Host "  $installerPath"
            }
            else {
                Write-Warning "The installer was not produced at '$installerPath'."
            }
        }
    }

    # --- Checksums ----------------------------------------------------------
    Write-Section 'Writing SHA256SUMS.txt'
    $checksumPath = Join-Path $OutputDirectory 'SHA256SUMS.txt'
    $artifacts = Get-ChildItem -Path $OutputDirectory -File |
        Where-Object { $_.Name -ne 'SHA256SUMS.txt' -and ($_.Extension -in '.zip', '.exe') }

    $lines = foreach ($artifact in $artifacts) {
        $hash = (Get-FileHash -Path $artifact.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash  $($artifact.Name)"
    }
    Set-Content -Path $checksumPath -Value $lines -Encoding ascii
    $lines | ForEach-Object { Write-Host "  $_" }

    Write-Section 'Summary'
    Get-ChildItem -Path $OutputDirectory -File | ForEach-Object {
        Write-Host ("  {0,-48} {1,8:N1} MB" -f $_.Name, ($_.Length / 1MB))
    }

    if (-not $installerProduced) {
        Write-Host ''
        Write-Host 'No installer in this build; publishes the portable ZIP only.' -ForegroundColor Yellow
    }
}
finally {
    Pop-Location
}
