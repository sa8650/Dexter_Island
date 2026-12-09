# Architecture

## Goals

1. **Offline by construction.** No HTTP client exists in the shipped application.
   Every feature works with the network cable unplugged.
2. **Testable core.** Hardware, the file system, the clipboard and the clock sit
   behind interfaces, so the interesting logic runs in plain unit tests.
3. **Small, single-purpose types.** View models stay thin; services own behaviour;
   the storage layer owns SQL.
4. **Honest reporting.** A sensor that cannot be read shows "Unavailable". It is
   never replaced by a plausible-looking guess.

## Projects

```
DesktopControlCenter.Core            ← referenced by everything, references nothing
DesktopControlCenter.Infrastructure  → Core
DesktopControlCenter.SystemMonitor   → Core
DesktopControlCenter.Productivity    → Core
DesktopControlCenter.Launcher        → Core
DesktopControlCenter.App             → all of the above
tests/*                              → one suite per project
```

`Core` holds models (`AppSettings`, `Note`, `TaskItem`, `ClipboardEntry`,
`LauncherItem`), contracts (`IDatabase`, the repository interfaces, the hardware
provider interfaces, platform services) and pure helpers (`SettingsValidator`,
`PathSafety`, `LauncherSearch`, `AppPaths`). It has no dependency on SQLite, WPF or
Windows APIs, which is what makes it the most heavily tested project.

`Infrastructure`, `SystemMonitor`, `Productivity` and `Launcher` target
`net10.0-windows` because they touch Win32, SQLite and the file system. `App` is a
WPF executable.

## Layers

### Presentation (`App`)

- **`MainWindow`** owns the two visual states: a collapsed notch (420 × 44, black
  in every theme) and the expanded panel. It animates between them with a
  `CubicEase`, positions itself from `IWindowPlacementService` (DPI-aware, clamped
  to the visible work area of whichever monitor the pointer is on), and hides to
  the tray rather than exiting when closed.
- **Layout is size-driven, not window-driven.** `MainWindow` forwards the real
  `PanelHost.SizeChanged` to `LayoutState.Update(width)`, which resolves
  `Breakpoint` and `IsCompact`/`IsMedium`/`IsWide`. Every responsive decision in the
  XAML and model triggers on those properties, so a single breakpoint model governs
  all screens. The earlier design read a serialized window size, which was only
  correct after a manual resize and left the compact layout disengaged.
- **`ShellViewModel`** owns navigation (`ShellDestination` enum), the expand and
  collapse state machine, and the status line. It raises events
  (`ExpandRequested`, `CollapseRequested`, `HideRequested`, `ExitRequested`,
  `ThemeChanged`) instead of touching the window directly, which keeps it testable.
- **`LayoutState`** (`ViewModels/LayoutState.cs`) derives the breakpoint and column
  count; it holds no dependency on WPF, so its arithmetic is unit tested directly.
- **Destination view models** (`OverviewViewModel`, `SystemViewModel`,
  `LauncherViewModel`, `NotesViewModel`, `TasksViewModel`, `ClipboardViewModel`,
  `ToolsViewModel`, `SettingsViewModel`) each own one screen. They inherit `ViewModelBase`, which
  provides `IsBusy`, `ErrorMessage`, `ReportStatus` and a guarded async runner so no
  view model can raise an unobserved task exception.
- **The design system** is data, not markup scattered per view. `Themes/Tokens.xaml`
  holds spacing, radius, control sizes, typography and effects;
  `Themes/Components/{Typography,Cards,Navigation}.xaml` hold the styles that consume
  them; `Themes/Colors.{PureBlack,EmberDark,Vivid,Silver}.xaml` each define the same
  26 `Brush.*` keys. `App.xaml` merges the token dictionary, the selected colour
  dictionary and the components, so a view can only reference what actually exists,
  and a test asserts the four colour dictionaries stay key-identical.
- **Views** are `UserControl`s that bind only to view-model properties. Focus and
  keyboard behaviour live in code-behind, because that is what WPF input requires;
  they never contain business logic.

### Application services

| Service | Responsibility |
| --- | --- |
| `SqliteDatabase` | Connection pooling, `PRAGMA` setup, schema migration |
| `JsonSettingsService` | Atomic read/write of `settings.json` with validation and fallback |
| `MonitoringService` | Polls providers on a timer, applies back-pressure, honours settings |
| `MetricsAggregator` | Fans out to providers, tolerates individual failures |
| `MetricsHistory` | Bounded ring buffer behind the sparklines |
| `ClipboardHistoryService` | Opt-in clipboard polling, dedupe, retention |
| `NotesService`, `TaskService` | Validation, autosave, ordering |
| `PomodoroService` | Timer state, phase transitions, persistence across restarts |
| `CalculatorEngine` | Decimal arithmetic, overflow and divide-by-zero handling |
| `ShortcutIndex` | Bounded Start Menu scan, cached index, refresh |
| `LauncherService` | Search ranking, favourites, recents, safe launch |
| `ThemeManager` | Swaps the colour dictionary at runtime |

### Platform abstraction

Everything that can only run on a real desktop is an interface:

```
IHotkeyService          RegisterHotKey / WM_HOTKEY
IClipboardService       clipboard read/write, change notification
IWindowPlacementService monitor work area, DPI, clamping
IStartupService         per-user Run key
IThemeWatcher           Windows light/dark preference
IProcessLauncher        ShellExecute with path validation
ISingleInstanceGuard    named mutex + activation signal
INotificationService    tray balloon
```

Tests substitute these. Nothing in the automated suite reads real hardware, the
real clipboard, or another user's files.

## Data flow

```
Timer tick ──► MonitoringService ──► MetricsAggregator ──► providers
                                            │
                                            ▼
                                     SystemMetrics record
                                            │
                              ┌─────────────┴─────────────┐
                              ▼                           ▼
                        MetricsHistory             OverviewViewModel
                        (ring buffer)              (bound properties)
                                                          │
                                                          ▼
                                                    SparkLine / TextBlocks
```

Hardware providers return *nullable* values. A null temperature travels all the
way to the UI and renders as "Unavailable", so the absence of a sensor is visible
rather than masked by a zero.

## Storage

`%LOCALAPPDATA%\DesktopControlCenter\`

```
database\desktop-control-center.db   SQLite, WAL mode
logs\app-YYYYMMDD.log                rolling daily, 7 files retained
backups\                             manual and pre-migration copies
cache\                               regenerable launcher index data
settings\settings.json               user preferences
```

Schema version lives in `PRAGMA user_version`. Migrations run inside a
transaction; if one fails the database is left at its previous version and the
failure is logged rather than silently discarded. All SQL is parameterised.

## Threading

- The UI thread only renders. Sampling, file I/O and SQLite run on background
  tasks with `CancellationToken` support.
- `MonitoringService` uses a single periodic timer with no overlapping work: a
  slow sample delays the next one instead of queueing.
- Every service that owns a timer, subscription or handle implements
  `IDisposable`, and the service provider disposes them on shutdown.

## Extension points

- **New metric** — implement `IGpuProvider`-style interface, register it in
  `SystemMonitor/ServiceCollectionExtensions.cs`, add it to `MetricsAggregator`.
- **New destination** — add a `ShellDestination` value, a view model, a
  `DataTemplate` in `MainWindow.xaml`, and a navigation entry.
- **New theme** — add `Themes/Colors.<Name>.xaml` with the same keys; the resource
  test enforces key parity with the existing dictionaries.
