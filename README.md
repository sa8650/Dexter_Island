# Desktop Control Center

A local-first floating desktop control center for Windows. It lives in a small
pill at the top of the screen, expands into a control panel when you need it, and
keeps everything — metrics, notes, tasks, clipboard history, shortcuts — on your
own machine.

It is a normal desktop application, not a web wrapper: C#, .NET 10, WPF, MVVM,
SQLite. It makes **no network requests** at all, has no account system, no
telemetry, and no cloud sync.

```
 collapsed pill  ─────►  expanded panel
 ┌───────────────────┐    ┌──────────────────────────────────────────────┐
 │  ● 42%   1.2 GB   │    │ Overview │ Launcher │ Notes │ Tasks │ …       │
 └───────────────────┘    │                                              │
                          │   CPU 18%  ▁▂▃▅▃▂▁   RAM 6.4/16 GB          │
                          │   Disk NVMe 42% free   Networking ↓1.2 MB/s  │
                          └──────────────────────────────────────────────┘
```

## Features

| Area | What it does |
| --- | --- |
| **Shell** | Always-on-top pill, smooth expand/collapse, drag to move, tray icon, single instance, per-user start-with-Windows, configurable global shortcut (`Ctrl+Shift+Space`), light/dark themes, multi-monitor and high-DPI aware, never steals focus when idle. |
| **System monitor** | CPU utilisation with history graph, RAM total/used/available, per-drive disk usage, network throughput, battery percentage and charging state. GPU utilisation and temperatures are reported **only when the hardware exposes them**, otherwise "Unavailable" — never invented. |
| **Productivity** | Clipboard history (opt-in, text only, local, searchable, retention limit), quick notes with autosave, task list with due dates and a month calendar, Pomodoro timer, calculator. |
| **Launcher** | Search Start Menu shortcuts, installed applications and your own shortcuts; launch files, folders and websites; recent and favourites lists; full keyboard navigation. |

## Requirements

- Windows 10 22H2 or Windows 11, x64
- No .NET runtime needed — releases are self-contained
- .NET 10 SDK only if you build from source

## Install

Download the latest release from
[Releases](https://github.com/sa8650/Dexter_Island/releases):

- **Portable** — extract the ZIP and run `DesktopControlCenter.exe`
- **Installer** — per-user install, no administrator rights

Verify the download against `SHA256SUMS.txt`.

All data lives in `%LOCALAPPDATA%\DesktopControlCenter`. Uninstalling the
application does not delete it; the uninstaller asks first.

## Build from source

```powershell
git clone https://github.com/sa8650/Dexter_Island.git
cd Dexter_Island
pwsh ./scripts/validate.ps1          # restore, format, build, test, publish
dotnet run --project src/DesktopControlCenter.App
```

See [docs/BUILD.md](docs/BUILD.md) for details and
[docs/TESTING.md](docs/TESTING.md) for the test strategy.

## Repository layout

```
src/
  DesktopControlCenter.App             WPF shell, views, view models, theme
  DesktopControlCenter.Core            Models, contracts, validation — no I/O
  DesktopControlCenter.Infrastructure  SQLite, settings, Win32 integration
  DesktopControlCenter.SystemMonitor   Hardware metrics providers
  DesktopControlCenter.Productivity    Clipboard, notes, tasks, timer, calculator
  DesktopControlCenter.Launcher        Shortcut index and safe launching
tests/                                 xUnit suites, one per project
docs/                                  Architecture, build, testing, security…
scripts/                               validate.ps1, package.ps1, installer.iss
```

## Privacy

No telemetry, no analytics, no accounts, no network access, no cloud. Clipboard
monitoring is **off by default** and must be switched on explicitly. Local data is
stored in SQLite and is not encrypted — see [docs/SECURITY.md](docs/SECURITY.md)
for the honest details.

## Status

Version 1.0 targets the features listed above. It is verified by an automated
Windows build, 190+ unit tests and a publish step; it has not been validated on
physical hardware for GPU temperature or multi-monitor placement. Known
limitations are listed in [docs/ROADMAP.md](docs/ROADMAP.md).

## Licence

MIT — see [LICENSE](LICENSE).
