# Local validation for Desktop Control Center.
#
# Runs every check that CI runs, in the same order, on a developer machine.
# Usage:
#   pwsh ./scripts/validate.ps1              # full validation
#   pwsh ./scripts/validate.ps1 -Fast        # skip tests
#   pwsh ./scripts/validate.ps1 -Publish     # also produce a release build

[CmdletBinding()]
param(
    [switch] $Fast,
    [switch] $Publish,
    [string] $Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$script:failures = [System.Collections.Generic.List[string]]::new()
$script:stepNumber = 0

function Invoke-Step {
    param(
        [Parameter(Mandatory = $true)][string] $Name,
        [Parameter(Mandatory = $true)][scriptblock] $Action,
        [switch] $Fatal
    )

    $script:stepNumber++
    Write-Host ''
    Write-Host ("[{0}] {1}" -f $script:stepNumber, $Name) -ForegroundColor Cyan
    $started = Get-Date

    try {
        & $Action
        if ($LASTEXITCODE -ne 0 -and $null -ne $LASTEXITCODE) {
            throw "Command exited with code $LASTEXITCODE."
        }
        $elapsed = ((Get-Date) - $started).TotalSeconds
        Write-Host ("      PASS ({0:N1}s)" -f $elapsed) -ForegroundColor Green
    }
    catch {
        $elapsed = ((Get-Date) - $started).TotalSeconds
        Write-Host ("      FAIL ({0:N1}s): {1}" -f $elapsed, $_.Exception.Message) -ForegroundColor Red
        $script:failures.Add($Name)
        if ($Fatal) { throw }
    }
}

$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot
try {
    Write-Host 'Desktop Control Center - local validation' -ForegroundColor White
    Write-Host "Repository: $repoRoot"
    Write-Host "Configuration: $Configuration"

    Invoke-Step 'Toolchain' -Fatal {
        dotnet --version
        $sdk = dotnet --version
        if ($sdk -notmatch '^10\.') {
            throw "A .NET 10 SDK is required, found $sdk. Check global.json."
        }
        Write-Host "      SDK $sdk"
    }

    Invoke-Step 'Restore' -Fatal {
        dotnet restore DesktopControlCenter.sln
    }

    Invoke-Step 'Solution structure' {
        $expected = @(
            'src/DesktopControlCenter.App/DesktopControlCenter.App.csproj',
            'src/DesktopControlCenter.Core/DesktopControlCenter.Core.csproj',
            'src/DesktopControlCenter.Infrastructure/DesktopControlCenter.Infrastructure.csproj',
            'src/DesktopControlCenter.SystemMonitor/DesktopControlCenter.SystemMonitor.csproj',
            'src/DesktopControlCenter.Productivity/DesktopControlCenter.Productivity.csproj',
            'src/DesktopControlCenter.Launcher/DesktopControlCenter.Launcher.csproj',
            'tests/DesktopControlCenter.Core.Tests/DesktopControlCenter.Core.Tests.csproj',
            'tests/DesktopControlCenter.Infrastructure.Tests/DesktopControlCenter.Infrastructure.Tests.csproj',
            'tests/DesktopControlCenter.SystemMonitor.Tests/DesktopControlCenter.SystemMonitor.Tests.csproj',
            'tests/DesktopControlCenter.Productivity.Tests/DesktopControlCenter.Productivity.Tests.csproj',
            'tests/DesktopControlCenter.Launcher.Tests/DesktopControlCenter.Launcher.Tests.csproj',
            'tests/DesktopControlCenter.App.Tests/DesktopControlCenter.App.Tests.csproj'
        )
        $missing = $expected | Where-Object { -not (Test-Path $_) }
        if ($missing) { throw "Missing: $($missing -join ', ')" }
    }

    Invoke-Step 'Formatting' {
        dotnet format DesktopControlCenter.sln --verify-no-changes --verbosity minimal
    }

    Invoke-Step 'Build (warnings are errors)' -Fatal {
        dotnet build DesktopControlCenter.sln --configuration $Configuration --no-restore --warnaserror
    }

    if (-not $Fast) {
        Invoke-Step 'Tests' {
            dotnet test DesktopControlCenter.sln --configuration $Configuration --no-build --logger 'console;verbosity=normal'
        }
    }

    Invoke-Step 'XAML and executable publish' {
        dotnet publish src/DesktopControlCenter.App/DesktopControlCenter.App.csproj `
            --configuration $Configuration `
            --runtime win-x64 `
            --self-contained true `
            --output artifacts/publish
        if (-not (Test-Path 'artifacts/publish/DesktopControlCenter.exe')) {
            throw 'Publish did not produce DesktopControlCenter.exe.'
        }
    }

    if ($Publish) {
        Invoke-Step 'Package release artifacts' {
            & (Join-Path $PSScriptRoot 'package.ps1') -Version '0.0.0-local' -SkipInstaller
        }
    }

    Write-Host ''
    if ($script:failures.Count -eq 0) {
        Write-Host 'All validation steps passed.' -ForegroundColor Green
        exit 0
    }

    Write-Host 'Failed steps:' -ForegroundColor Red
    $script:failures | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
    exit 1
}
finally {
    Pop-Location
}
