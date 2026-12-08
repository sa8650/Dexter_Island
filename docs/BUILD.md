# Build

## Prerequisites

| Requirement | Version | Notes |
| --- | --- | --- |
| Windows | 10 22H2 / 11 | Windows-only: WPF, Win32 APIs |
| .NET SDK | 10.0.x | Pinned by `global.json` with `rollForward: latestFeature` |
| PowerShell | 7.x | `pwsh` for `scripts/validate.ps1` |
| Inno Setup | 6.x | Optional, only for building the installer |

The .NET SDK is pinned in `global.json`:

```json
{ "sdk": { "version": "10.0.100", "rollForward": "latestFeature" } }
```

`rollForward` matters because GitHub's `windows-2025` image ships a newer patch
(and even a preview 11.x SDK) by default; the pin keeps local and CI builds on the
same toolchain.

## Build

```powershell
dotnet restore DesktopControlCenter.sln
dotnet build DesktopControlCenter.sln --configuration Release
```

## Run

```powershell
dotnet run --project src/DesktopControlCenter.App
```

## Validate everything

```powershell
pwsh ./scripts/validate.ps1
```

This runs, in order: toolchain check, restore, solution structure check,
`dotnet format --verify-no-changes`, `dotnet build --warnaserror`, all tests, and a
self-contained publish. `-Fast` skips tests, `-Publish` also builds the release
artifacts.

## Publish

```powershell
dotnet publish src/DesktopControlCenter.App/DesktopControlCenter.App.csproj `
  --configuration Release --runtime win-x64 --self-contained true `
  --output artifacts/publish
```

Output is a self-contained x64 folder: `DesktopControlCenter.exe` plus the runtime.
No .NET installation is required on the target machine.

## Package a release

```powershell
pwsh ./scripts/package.ps1 -Version 1.0.0 -BuildInstaller
```

Produces in `artifacts/release`:

- `DesktopControlCenter-1.0.0-win-x64.zip` — portable
- `DesktopControlCenter-1.0.0-setup.exe` — installer (skipped with a warning if
  Inno Setup is missing)
- `SHA256SUMS.txt`

The ZIP is always written before the installer is attempted.

## Package versions

All package versions are centralised in `Directory.Packages.props` with
`ManagePackageVersionsCentrally`. Do not add a `Version` attribute to a
`PackageReference`; add or change the version there.

## Common problems

| Symptom | Cause / fix |
| --- | --- |
| `NETSDK1045: The current .NET SDK does not support targeting .NET 10` | An older SDK is first on `PATH`. Install .NET 10 or remove the old one. |
| `error MC1002` / XAML compile errors | A resource key referenced in XAML does not exist. Run the `XamlResourceTests` for a precise key name. |
| `dotnet format` reports changes in CI but not locally | Line endings. `.gitattributes` normalises to LF; ensure `core.autocrlf` is `input` or `false`. |
| App starts and exits immediately | Another instance is already running (single-instance guard) or the data folder is unwritable. Check `%LOCALAPPDATA%\DesktopControlCenter\logs`. |
| `Address already in use` style failures | Not applicable — the app opens no sockets. If you see one, something has been wired incorrectly. |

## CI

`ci.yml` runs the same steps on `windows-2025` for every push to `main` and every
pull request. It is the authoritative build: if it is green, the solution
compiles, formats, tests and publishes.
