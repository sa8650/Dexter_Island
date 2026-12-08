# Testing

## Philosophy

Tests must be worth their maintenance cost. Every suite here either:

- protects a calculation that a user would notice if it were wrong (timer phases,
  ratio maths, search ranking, calculator), or
- protects persistence that is expensive to lose (schema migration, reopen, invalid
  data), or
- protects a safety rule (path validation, launch rejection).

There are no tests that assert a framework works, and no tests that touch real
hardware, the real clipboard, or personal files.

## Running

```powershell
dotnet test DesktopControlCenter.sln
dotnet test tests/DesktopControlCenter.Productivity.Tests
dotnet test --filter "FullyQualifiedName~Pomodoro"
```

Coverage:

```powershell
dotnet test DesktopControlCenter.sln --collect "XPlat Code Coverage"
```

## Suites

| Project | Focus |
| --- | --- |
| `Core.Tests` | Settings validation and defaults, path safety, search ranking, `AppPaths`, `OperationResult`, branding |
| `Infrastructure.Tests` | Database creation, migration to the current schema version, CRUD for each repository, reopen persistence, invalid/corrupt data handling, settings round-trip and fallback, window-placement clamping |
| `Productivity.Tests` | Clipboard history (dedupe, retention, pause, whitespace rejection), notes CRUD and autosave, task completion and filtering, Pomodoro phase maths, calculator edge cases (divide by zero, overflow, backspace, clear), calendar grid generation |
| `SystemMonitor.Tests` | CPU usage arithmetic, memory percentages, disk ratios, network rate calculation, unsupported sensors returning null, implausible temperature rejection, provider failure isolation, simulated readings |
| `Launcher.Tests` | Search filtering and ranking, favourites, shortcut validation, invalid and script paths rejected, launch request validation, index bounding |
| `App.Tests` | Service graph construction and registration, settings load, startup and shutdown ordering, navigation state machine, design-system resource completeness |

## Current results

Measured on the Windows CI runner (merge of all six reports, 2026-12-08):

| Suite | Tests | Result |
| --- | --- | --- |
| `Core.Tests` | 80 | pass |
| `Productivity.Tests` | 44 | pass |
| `App.Tests` | 39 | pass |
| `Infrastructure.Tests` | 20 | pass |
| `SystemMonitor.Tests` | 18 | pass |
| `Launcher.Tests` | 14 | pass |
| **Total** | **215** | **all pass** |

Coverage over the six product assemblies: **42.4 % lines** (2 020 / 4 759),
**35.3 % branches** (679 / 1 921), **45 % methods**.

| Assembly | Line coverage |
| --- | --- |
| `DesktopControlCenter.Core` | 83.5 % |
| `DesktopControlCenter.Infrastructure` | 53.8 % |
| `DesktopControlCenter.Productivity` | 50.9 % |
| `DesktopControlCenter.SystemMonitor` | 47.1 % |
| `DesktopControlCenter.Launcher` | 31.8 % |
| `DesktopControlCenter` (App) | 19.3 % |

The shape of those numbers is deliberate rather than accidental: the pure logic
that users depend on (validation, search ranking, timer maths, model rules) is
well covered, while WPF view models and Win32 wrappers are thin by design and are
exercised by composition and XAML audits instead of unit tests. Low coverage in
`Launcher` is mostly the Win32 shortcut-resolution path, which cannot run against
real shell objects in a test.

## Test doubles

`NSubstitute` for interfaces, hand-written fakes where behaviour matters
(`SimulatedCpuProvider` and friends). `PomodoroService` takes an injected time
source, so timer tests advance time instead of sleeping.

## What is deliberately not tested automatically

| Area | Why | How it was checked |
| --- | --- | --- |
| Real rendered UI | Requires an interactive desktop; no headless UI runner in CI | Not verified. XAML compiles, and resource keys are asserted, but layout and animation have not been seen running. |
| GPU temperature and utilisation | Requires specific hardware and drivers | Only the parsing and null-handling paths are tested with simulated data. |
| Clipboard integration | Would read another user's clipboard during tests | `IClipboardService` is substituted. |
| Global hotkey registration | Requires an interactive window station | The service is substituted; key parsing is unit tested. |
| Multi-monitor placement | Requires multiple physical displays | Clamping maths is unit tested against synthetic monitor layouts. |
| Tray icon and notifications | Shell integration | Not verified. |
| Start Menu scanning | Environment-dependent | Bounded scanning and shortcut parsing are unit tested against synthetic folders. |

Nothing in this document should be read as a claim that the visual interface has
been exercised on a real desktop during automated testing.

## Interactive-desktop classification

Tests are written so that they *do not* require an interactive desktop. The only
borderline suite is `App.Tests`: `XamlResourceTests` constructs WPF resource
dictionaries on a dedicated STA thread. That works on a headless Windows runner
because no window is shown and no input is synthesised. If a future test needs a
visible window, it must be marked `[Trait("Category", "InteractiveDesktop")]` and
excluded from CI.
