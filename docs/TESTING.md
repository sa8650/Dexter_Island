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
| `Core.Tests` | Settings validation and defaults, responsive breakpoints and panel-size clamping, module ordering and mandatory modules, settings schema migration, path safety, search ranking, `AppPaths`, `OperationResult`, branding |
| `Infrastructure.Tests` | Database creation, migration to the current schema version, CRUD for each repository, reopen persistence, invalid/corrupt data handling, settings round-trip and fallback, window-placement clamping |
| `Productivity.Tests` | Clipboard history (dedupe, retention, pause, whitespace rejection), notes CRUD and autosave, task completion and filtering, Pomodoro phase maths, calculator edge cases (divide by zero, overflow, backspace, clear), calendar grid generation |
| `SystemMonitor.Tests` | CPU usage arithmetic, memory percentages, disk ratios, network rate calculation, unsupported sensors returning null, implausible temperature rejection, provider failure isolation, simulated readings |
| `Launcher.Tests` | Search filtering and ranking, favourites, shortcut validation, invalid and script paths rejected, launch request validation, index bounding |
| `App.Tests` | Service graph construction and registration, settings load, startup and shutdown ordering, module navigation and Productivity sub-navigation, theme-preset resolution, design-system resource completeness, layout-defect regressions |

## Current results

Measured on the Windows CI runner (merge of all six reports, 2026-12-08), for the
UI-overhaul change:

| Suite | Tests | Result |
| --- | --- | --- |
| `Core.Tests` | 117 | pass |
| `App.Tests` | 78 | pass |
| `Productivity.Tests` | 44 | pass |
| `Infrastructure.Tests` | 20 | pass |
| `SystemMonitor.Tests` | 18 | pass |
| `Launcher.Tests` | 14 | pass |
| **Total** | **291** | **all pass** |

These counts are published as a check annotation on every run, so they can be
checked against a real CI result rather than taken on trust.

Coverage over the six product assemblies: **43.8 % lines**, **37.1 % branches**,
**44.5 % methods**. Per-assembly figures are in the coverage report artifact and
in the CI step summary; the line total is also published as a check annotation on
every run, so the number travels with the commit that produced it.

Up from 215 tests and 42.4 % lines before this change (291 and 43.8 % after). The new tests are
concentrated where the change was: breakpoints, module ordering, schema
migration, preset resolution, the four-preset key contract, and specific
layout-defect regressions rather than broad coverage padding.

The shape of those numbers is deliberate rather than accidental: the pure logic
that users depend on (validation, search ranking, timer maths, model rules) is
well covered, while WPF view models and Win32 wrappers are thin by design and are
exercised by composition and XAML audits instead of unit tests. Low coverage in
`Launcher` is mostly the Win32 shortcut-resolution path, which cannot run against
real shell objects in a test.

## What the automated UI checks do and do not prove

This change reworked the entire interface, so it is worth being precise about what
the automated checks establish.

**They do prove:**

* Every XAML file parses and compiles for WPF.
* Every `{StaticResource}` key referenced anywhere resolves — to a theme
  dictionary, to `App.xaml`, or to the file's own resources. A missing brush or
  style fails the build instead of rendering nothing.
* All four theme presets define exactly the same colour keys, so no preset can
  be missing a brush the others have.
* The specific layout defects are absent from the markup: no fixed-width rail, no
  two buttons sharing a grid column in the launcher row, no `Width="180"` /
  `MaxWidth="150"` in Notes, no fixed-width date picker in Tasks, no zero-width
  content columns, no page-level horizontal scrolling.
* Every `Button` carries an `AutomationProperties.Name`, so icon-only controls are
  not silent to a screen reader.
* The responsive arithmetic itself: breakpoint boundaries, size clamping, module
  ordering, and the schema migration are unit tested without a window.
* Resource dictionaries load on an STA thread, which proves the pack URIs and the
  dictionary structure are valid.

**They do not prove:**

* That anything looks right. **No window was rendered during this change.** No
  screenshot exists, no animation was watched, and no layout was inspected on a
  real display.
* That the panel fits at every size on real hardware with real font metrics and
  DPI scaling. The breakpoint arithmetic is tested; the resulting pixels are not.
* That the notch, the tray icon, dragging, the global shortcut or the expand
  animation behave correctly in a live session.
* That the four themes are legible or attractive — only that their key sets match
  and that each keeps its surface distinct from its accent, and the notch dark.
* That the Launcher's two action buttons are reachable at every width in a real
  window; only that they occupy different, Auto-sized columns in the markup.

Those items need a Windows desktop, and are listed as outstanding in
`docs/DELIVERY.md`. Treating a green build as visual verification would be wrong.

## Test doubles

`NSubstitute` for interfaces, hand-written fakes where behaviour matters
(`SimulatedCpuProvider` and friends). `PomodoroService` takes an injected time
source, so timer tests advance time instead of sleeping.

## What is deliberately not tested automatically

| Area | Why | How it was checked |
| --- | --- | --- |
| Real rendered UI | Requires an interactive desktop; no headless UI runner in CI | **Not verified visually.** The XAML compiles, every `StaticResource` key resolves, and the specific defects are asserted absent from the markup. No window was rendered, no animation was watched, and no screenshot exists. See "What the automated UI checks do and do not prove" below. |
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
