# Final delivery report

**Repository** <https://github.com/sa8650/Dexter_Island>
**Branch** `arena/0c497054-dexter-island` (branched from `main` @ `97a21d4`)
**Pull request** #11 — full interface overhaul, dependabot resolution and CI hardening
**Head commit** `3bf58b160366d492a3bd4d66f4585749d99279ea`
**Release** <https://github.com/sa8650/Dexter_Island/releases/tag/v1.0.0>

Everything below was executed on GitHub's Windows runner. The Linux sandbox used
for editing has no .NET SDK and cannot build WPF, so CI is the only source of
build truth — every claim here is backed by a run ID.

---

## 1. What was built

A local-first Windows desktop control center built around a notch — a small,
always-black capsule at the top of the screen that expands into a full panel.
C# / .NET 10 / WPF / MVVM / SQLite, no network code, no account, no telemetry.

| Module | Implemented |
| --- | --- |
| **A — Shell** | Always-on-top 420×44 notch, black in every theme; expands into the panel with an eased resize (reduced-motion option); four-item bottom navigation with Settings in the header and the strip; drag positioning clamped to the visible work area; tray icon with menu; single instance via named mutex; per-user start-with-Windows; configurable global shortcut (default `Ctrl+Shift+Space`); four appearance presets (Pure Black default, Ember Dark, Vivid, Silver) plus follow-Windows, swapped at runtime; multi-monitor and per-monitor-v2 DPI handling; `Esc` to collapse; close-to-tray; clean shutdown disposing every subscription. |
| **B — System monitor** | CPU % with sparkline history, RAM total/used/available/%, per-drive disk, network down/up rates, battery %, GPU % and temperatures **only when the hardware exposes them** — otherwise "Unavailable". Configurable sample interval, no overlapping polling, provider failures isolated. |
| **C — Productivity** | Clipboard history (opt-in, text-only, search, delete/clear, retention limit, pause); notes with debounced autosave, search, pin, dates; tasks with due dates, priority, filters, search; month calendar with due-date markers; Pomodoro with configurable phases, pause/resume/reset/skip, session counter, restart persistence; calculator with keyboard entry, overflow and divide-by-zero handling. |
| **D — Launcher** | Bounded Start Menu / desktop / `App Paths` discovery, custom shortcuts (app, file, folder, website), favourites, recents, ranked search, keyboard navigation, Win32 `ShellExecute` on validated paths only. |

## 2. Verified results

| Check | Result | Evidence |
| --- | --- | --- |
| `dotnet restore` / `build -warnaserror` | pass, **0 warnings** | run `48180416128` |
| `dotnet format --verify-no-changes` | pass | same run |
| **291 tests** across 6 suites | **291 passed, 0 failed, 0 skipped** | published as a check annotation: App 78, Core 117, Infrastructure 20, Launcher 14, Productivity 44, SystemMonitor 18 |
| Coverage (merged) | **43.8 % lines**, 37.1 % branches, 44.5 % methods | coverage annotation on the same run, up from 42.4 % |
| Publish `win-x64` self-contained | pass | ci artifact `DesktopControlCenter-win-x64` |
| `code-quality.yml` (3 jobs) | pass | run `48133370146` |
| `release.yml` on tag `v1.0.0` | **3/3 jobs pass** | run `48146813088` |
| Release assets | ZIP 64 705 689 B, `setup.exe` 47 532 133 B, `SHA256SUMS.txt` | release `v1.0.0` |

The test and coverage numbers are now emitted as check annotations on every run,
which is deliberate: earlier in this change the reported test total silently moved
between 215, 247 and 291 because two TRX files could overwrite each other, and a
failing suite was briefly reported as a green run. Both are fixed, and the numbers
are published where the run itself can be checked.

## 2a. What this change altered

| Area | Before | After |
| --- | --- | --- |
| Structure | 7-destination panel behind a 150 px left rail | Floating notch (420×44, always black) that expands into the panel; four-item bottom navigation with Settings in both header and strip |
| Appearance | Light / dark / follow-Windows | Four complete presets — Pure Black (default), Ember Dark, Vivid, Silver — plus follow-Windows, all with an identical 26-key colour contract |
| Responsiveness | Fixed widths; several screens overflowed | One breakpoint model (compact < 720, medium < 900, wide ≥ 900) driven from the real panel size, applied to every screen |
| Design system | Ad-hoc brushes and sizes per view | Typed tokens: spacing, radius, control sizes, typography, card, button and navigation styles |
| Accessibility | Icon-only buttons with no name | Every `Button` carries `AutomationProperties.Name`, enforced by a test |
| Module management | Fixed order | Modules can be reordered and hidden (Home and Settings cannot) and the order persists through a schema 1→2 migration |
| Settings | Basic | Preset picker with swatches, module ordering, and the four themes shown as rendered |

The visual intent was "the island from the top of the screen expands into a
control center": a quiet, always-black resting state that becomes a full panel.
That is what the markup describes; see the limitation in section 7 about how far
that has actually been verified.

## 2b. Dependabot: every PR resolved individually

Nine Dependabot PRs (#2–#10) were open against `main`. Each was closed with its own
reason rather than merged in bulk. Three of the suggested workflow bumps are in
this branch; the six .NET 11 dependency bumps were **declined** because they
require moving the target framework, which is not a change to make as a
side-effect of a UI overhaul. The full per-PR table is in `docs/DEPENDENCIES.md`.

| Ecosystem | Outcome |
| --- | --- |
| GitHub Actions (5 PRs) | **Accepted** — checkout v7, setup-dotnet v6, dependency-review v5, upload/download-artifact v7, softprops/action-gh-release v3 |
| NuGet (4 PRs) | **Accepted only `Microsoft.NET.Test.Sdk` 18.13.0**; rejected `Microsoft.Extensions.*` 11.x, `Serilog.Extensions.Hosting` 11.x, `Microsoft.Data.Sqlite` + `System.Management` 11.x (need .NET 11) and `xunit.runner.visualstudio` 4.0.2 (major VSTest-adapter change that risks silent test-discovery loss in the WPF STA collection) |

`dependabot.yml` now groups by ecosystem so the next batch arrives as one PR per
ecosystem instead of nine separate ones. A `nuget-all` group will re-propose the
declined .NET 11 bumps; the expected response is to keep declining them until the
target framework itself is moved deliberately, which is a separate decision.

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
7. **The green run that should have been red.** The step that fails the job on a
   failing test was dropped while the reporting step was rewritten, so a run that
   contained a genuine test failure was reported as a success. Restored, and the
   verdict is now read from the TRX files rather than from `dotnet test`'s exit
   code, which is 0 without a token.
8. **Test results silently disappearing.** A solution-wide `dotnet test` names its
   TRX files from a second-resolution timestamp; two projects finishing in the
   same second overwrote each other, so the reported total moved between 215, 247
   and 291 across runs. Each project now runs separately into its own directory.
9. **Unnamed buttons — nine of them.** The accessibility audit found calculator
   digit keys, the clipboard Cancel action, the launcher's Remove and Add actions,
   the favourite and recent rows, and three Settings data actions with no
   accessible name. The audit now reports every offender in one run rather than
   the first file it trips over.
10. **The panel did not actually re-flow.** `RealizedSize` was only correct after
    a manual resize, so the compact layout never engaged at the widths where it
    was needed; it is now driven by `PanelHost.SizeChanged`.
11. **Clipped navigation.** A 44 px nav item could not fit a 16 px glyph, a 2 px
    gap and a 10.5 px label at any DPI; raised to 52 px, with a test asserting the
    arithmetic.
12. **Two buttons in one grid cell.** The launcher row placed Favourite and Open
    in the same column, so they collided at narrow widths. The row template now
    gives each its own Auto column and only the name column flexes.
13. Smaller compile/semantic fixes: theme-enum ambiguity, Serilog `ILogger`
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
- `LayoutRegressionTests` — the defects in section 3 as assertions: nav item height,
  a single horizontally scrolling navigation strip, the five default modules fitting
  that strip, every `Button` naming itself, and no fixed-width or zero-width
  constructs that caused the overflow.
- `ThemeManagerTests` — preset resolution including a first run landing on Pure
  Black, and "follow Windows" as an explicit choice rather than a default.
- `SettingsMigrationTests` / `ModulePreferencesTests` — schema 1→2, only
  out-of-range sizes clamped on load, and the stored module order honoured as a
  prefix while every module still resolves.

## 5. Repository

```
185 tracked files · 131 under src · 29 under tests
src/DesktopControlCenter.{App,Core,Infrastructure,SystemMonitor,Productivity,Launcher}
tests/DesktopControlCenter.{Core,Infrastructure,SystemMonitor,Productivity,Launcher,App}.Tests
docs/{ARCHITECTURE,BUILD,DELIVERY,DEPENDENCIES,FEATURES,RELEASES,ROADMAP,SECURITY,TESTING}.md
scripts/{validate.ps1,package.ps1,installer.iss}
.github/workflows/{ci,code-quality,release}.yml · .github/dependabot.yml
```

Key application files: `App.xaml.cs` (composition, single instance, logging,
unhandled-exception policy), `MainWindow.xaml(.cs)` (notch/panel state machine,
tray, hotkey, responsive size plumbing), `ViewModels/ShellViewModel.cs` and
`ViewModels/LayoutState.cs`, seven destination view models under
`ViewModels/Destinations`, `Themes/{Tokens,Colors.*}.xaml` plus
`Themes/Components/{Typography,Cards,Navigation}.xaml`, `Converters/Converters.cs`,
`Controls/{ResponsiveCardsPanel,SparkLine}.cs`, and nine views under `Views/`.

Dependencies are pinned centrally: CommunityToolkit.Mvvm 8.4.2, Microsoft.Extensions.* 10.0.15, Microsoft.Data.Sqlite 10.0.15, Serilog 4.4.2 (+File 8.0.0), H.NotifyIcon.Wpf 2.4.1, System.Management 10.0.0, xunit 2.9.3, NSubstitute 6.2.0, coverlet 10.1.1. No `HttpClient` dependency; a CI step fails the build if one is introduced.

## 6. Deliveries

- `ci.yml` — main/PR/dispatch: restore, solution-structure validation, format,
  build with `-warnaserror`, **tests run per project** with a TRX and a Cobertura
  report each, a verdict read from those TRX files, failure details as check
  annotations, coverage summary in the job summary, self-contained publish,
  artifact upload, least privilege (`contents: read`), concurrency cancellation.
  The per-project loop exists because a solution-wide run let two projects
  overwrite each other's TRX file, which under-reported the suite and once hid a
  real failure.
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

- **No visual verification.** The interface overhaul is verified by compile, by
  resource-key resolution, by markup assertions for the specific defects, and by
  unit tests of the layout arithmetic. **No window was rendered, no screenshot was
  taken, and no animation was watched.** What that means, item by item, is listed
  in `docs/TESTING.md` under "What the automated UI checks do and do not prove".
  A green build is not evidence that the panel looks right.
- **The notch is a desktop-application window, not an OS-level notch.** It docks to
  the top centre of the chosen monitor and stays there; it does not integrate with
  the Windows taskbar area on every build, and it is not pinned above full-screen
  applications.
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
