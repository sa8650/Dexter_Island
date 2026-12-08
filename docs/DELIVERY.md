# Final delivery report

**Repository** <https://github.com/sa8650/Dexter_Island>
**Branch** `arena/0c497054-dexter-island` (branched from `main` @ `97a21d4`)
**Head commit** `a661dc796aca398378101dd114d0d9691868f1a4`
**Release** <https://github.com/sa8650/Dexter_Island/releases/tag/v1.0.0>

Everything below was executed on GitHub's Windows runner. The Linux sandbox used
for editing has no .NET SDK and cannot build WPF, so CI is the only source of
build truth — every claim here is backed by a run ID.

---

## 1. What was built

A local-first Windows desktop control center: a floating pill that expands into a
seven-destination panel. C# / .NET 10 / WPF / MVVM / SQLite, no network code, no
account, no telemetry.

| Module | Implemented |
| --- | --- |
| **A — Shell** | Always-on-top 440×76 pill; cubic-eased expand/collapse with reduced-motion option; drag positioning clamped to the visible work area; tray icon with menu; single instance via named mutex; per-user start-with-Windows; configurable global shortcut (default `Ctrl+Shift+Space`); light/dark/follow-Windows themes swapped at runtime; multi-monitor and per-monitor-v2 DPI handling; `Esc` to collapse; close-to-tray; clean shutdown disposing every subscription. |
| **B — System monitor** | CPU % with sparkline history, RAM total/used/available/%, per-drive disk, network down/up rates, battery %, GPU % and temperatures **only when the hardware exposes them** — otherwise "Unavailable". Configurable sample interval, no overlapping polling, provider failures isolated. |
| **C — Productivity** | Clipboard history (opt-in, text-only, search, delete/clear, retention limit, pause); notes with debounced autosave, search, pin, dates; tasks with due dates, priority, filters, search; month calendar with due-date markers; Pomodoro with configurable phases, pause/resume/reset/skip, session counter, restart persistence; calculator with keyboard entry, overflow and divide-by-zero handling. |
| **D — Launcher** | Bounded Start Menu / desktop / `App Paths` discovery, custom shortcuts (app, file, folder, website), favourites, recents, ranked search, keyboard navigation, Win32 `ShellExecute` on validated paths only. |

## 2. Verified results

| Check | Result | Evidence |
| --- | --- | --- |
| `dotnet restore` / `build -warnaserror` | pass, **0 warnings** | run `48146309276` |
| `dotnet format --verify-no-changes` | pass, 0 of 161 files changed | same run |
| **215 tests** across 6 suites | **215 passed, 0 failed, 0 skipped** | 80 + 44 + 39 + 20 + 18 + 14 |
| Coverage (merged) | **42.4 % lines**, 35.3 % branches, 45 % methods | ReportGenerator over 6 Cobertura reports |
| Publish `win-x64` self-contained | pass, 297 files, `DesktopControlCenter.exe` 201 216 B | ci artifact `DesktopControlCenter-win-x64` |
| `code-quality.yml` (3 jobs) | pass | run `48133370146` |
| `release.yml` on tag `v1.0.0` | **3/3 jobs pass** | run `48146813088` |
| Release assets | ZIP 64 705 689 B, `setup.exe` 47 532 133 B, `SHA256SUMS.txt` | release `v1.0.0` |

Per-assembly line coverage: Core **83.5 %**, Infrastructure 53.8 %, Productivity
50.9 %, SystemMonitor 47.1 %, Launcher 31.8 %, App 19.3 %.

The shape is deliberate: pure logic that users depend on is well covered; WPF view
models and Win32 wrappers are thin and are covered by composition and XAML audits.

## 3. Defects found and fixed by CI (not known beforehand)

1. **Converter parameter ignored** — `ConverterParameter=invert` did nothing, so
   empty-state text never collapsed. Fixed and locked down by `ConverterTests`.
2. **Wrong converter for a string** — the launcher placeholder bound a `string` to
   a boolean-to-visibility converter; it could never have hidden.
3. **Converters declared per view** — moved to `App.xaml` so no view can reference
   an undeclared converter.
4. **Missing resource keys** — the new static XAML audit found references that
   would have rendered invisible content at runtime.
5. **Installer version resource** — a pre-release tag produced a non-numeric
   `VersionInfoVersion`, failing ISCC; now stripped for the file version only.
6. **Release notes empty** — changelog extraction exited on the first heading;
   the release body now carries the real changelog.
7. Smaller compile/semantic fixes: theme-enum ambiguity, Serilog `ILogger`
   ambiguity, `IOException`/`Path` usings, a command name shadowing its enum type,
   an event raised from outside its declaring class, temperature upper bound,
   search-ranking ordering, `Cancel()`→`CancelAsync()`, blocking `IsDBNull`,
   `CA1826`/`CA1715`/`CA1716` findings.

## 4. Tests added beyond the initial suites

- `CompositionTests` — builds the **real** DI graph with `ValidateOnBuild` and
  substitutes only the Windows-bound leaves, proving registrations resolve.
- `XamlResourceTests` — loads the real theme dictionaries on a dedicated STA
  dispatcher; asserts light/dark key parity and required tokens.
- `XamlBindingTests` — static audit: every `{StaticResource}` key resolves, every
  converter is declared, every `x:Class` has code-behind, no WinForms namespace,
  and a guard test that fails if the audit ever finds fewer than 12 XAML files
  (i.e. protects against a vacuous pass).
- `ConverterTests` — invert-by-property, invert-by-parameter, thresholds, clamping.

## 5. Repository

```
163 tracked files · 116 under src · 24 under tests
src/DesktopControlCenter.{App,Core,Infrastructure,SystemMonitor,Productivity,Launcher}
tests/DesktopControlCenter.{Core,Infrastructure,SystemMonitor,Productivity,Launcher,App}.Tests
docs/{ARCHITECTURE,BUILD,TESTING,SECURITY,FEATURES,RELEASES,ROADMAP}.md
scripts/{validate.ps1,package.ps1,installer.iss}
.github/workflows/{ci,code-quality,release}.yml · .github/dependabot.yml
```

Key application files: `App.xaml.cs` (composition, single instance, logging,
unhandled-exception policy), `MainWindow.xaml(.cs)` (pill/panel state machine,
tray, hotkey), `ViewModels/ShellViewModel.cs` + seven destination view models,
`Themes/*` (tokens, colours, control styles), `Converters/Converters.cs`,
`Controls/{SparkLine,CircularProgress}.cs`, seven views.

Dependencies are pinned centrally: CommunityToolkit.Mvvm 8.4.2, Microsoft.Extensions.* 10.0.15, Microsoft.Data.Sqlite 10.0.15, Serilog 4.4.2 (+File 8.0.0), H.NotifyIcon.Wpf 2.4.1, System.Management 10.0.0, xunit 2.9.3, NSubstitute 6.2.0, coverlet 10.1.1. No `HttpClient` dependency; a CI step fails the build if one is introduced.

## 6. Deliveries

- `ci.yml` — main/PR/dispatch: restore, solution-structure validation, format,
  build with `-warnaserror`, tests with TRX + coverage, merged HTML/Markdown
  coverage in the job summary, self-contained publish, artifact upload, least
  privilege (`contents: read`), concurrency cancellation.
- `code-quality.yml` — format, warnings-as-errors, nullable enforcement, XAML
  compilation, repo-structure and no-build-output checks, dependency review,
  workflow-YAML validation, credential pattern scan, and an **offline-only guard**
  that fails if a runtime `HttpClient` appears.
- `release.yml` — on `v*`: build, test, publish, portable ZIP (always produced and
  uploaded before the installer is attempted), installer in a separate
  `continue-on-error` job, `SHA256SUMS.txt`, generated notes with changelog,
  release publication. Proven both ways: at `v1.0.0-rc.2` the installer failed and
  the portable ZIP still shipped.
- `scripts/validate.ps1` (mirrors CI locally), `scripts/package.ps1`,
  `scripts/installer.iss` (per-user, no elevation, keeps user data on uninstall).

## 7. Known limitations — stated, not hidden

- **No visual verification.** The UI has never been rendered on a real Windows
  desktop. XAML compiles and resource keys are proven, but layout, animation
  smoothness, DPI behaviour and tray interaction are untested. No UI automation
  exists.
- **GPU and temperatures** will usually read "Unavailable": Windows no longer
  exposes GPU engine counters to standard users, and WMI thermal zones are often
  absent. This is by design — no fabricated numbers.
- **Not code-signed.** No certificate exists; SmartScreen will warn. `SHA256SUMS.txt`
  is the only integrity check. No signing claim is made anywhere.
- **Data not encrypted** at rest; protected by NTFS/BitLocker only. Documented in
  `SECURITY.md`.
- **Clipboard is text-only** and does not detect passwords — deliberately, since
  no reliable signal exists.
- **Reminders fire only while the app runs** (tray balloons).
- The installer builds but has **not been executed on a clean machine**, and the
  ZIP has not been unpacked and run on real hardware.
- Launcher coverage is 31.8 %; the Win32 shortcut-resolution path cannot run
  against real shell objects in a test.
- Remaining: `dotnet format` and analyzers are clean, but no Roslyn-based
  architecture tests exist (project-reference rules are checked by solution
  structure validation instead).
