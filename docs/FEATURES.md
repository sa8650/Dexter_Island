# Features

Every entry below is implemented in this repository. Where something is limited,
the limitation is stated rather than glossed over.

## A. Desktop shell

| Feature | Behaviour |
| --- | --- |
| Floating notch | 420 × 44 pure-black capsule at the top centre of the chosen monitor, always on top, no taskbar button. The notch stays black in every theme; it is the product's resting identity. |
| Expand / collapse | The notch grows into the panel with a cubic-eased resize, and the panel content scales in. Duration is configurable and "reduce motion" disables it. `Esc` collapses. |
| Dragging | Drag the notch or the panel header to move the window; the position is clamped to a visible work area. |
| Bottom navigation | A centred icon strip: Home, System, Productivity and Launcher, with Settings in the header and in the strip. One icon system (Segoe Fluent), one size, a tooltip and an accessible name on every item, and hover / active / focus states. The 150 px left rail is gone. |
| Tray icon | Click toggles the panel, right-click menu offers Open, Launcher, Settings and Exit. Closing the window hides to the tray. |
| Single instance | A named mutex; a second launch signals the running instance to show itself and then exits. |
| Start with Windows | Per-user `Run` key, toggleable in Settings. No service, no admin rights. |
| Global shortcut | `Ctrl+Shift+Space` by default, configurable. A registration failure (another application owns the combination) is reported in the status line rather than failing silently. |
| Appearance | Four complete presets — Pure Black (default), Ember Dark, Vivid and Silver — plus "follow Windows". Hot-switchable, persisted, and every preset defines the same 26 colour keys. |
| Responsive layout | One breakpoint model drives every screen: compact below 720 DIP, medium to 899, wide at 900 and above. Dashboards go from three columns to two to one; the Launcher and Settings reflow with star sizing. |
| Module management | Modules can be hidden and reordered from Settings and the choice persists. Home and Settings cannot be hidden, because hiding them would leave no way to re-enable anything. |
| Monitoring | Per-monitor v2 DPI awareness, multi-monitor placement, and focus that stays out of the way: the panel does not activate itself when a sample arrives. |
| Keyboard | Full navigation with `Tab`, `Esc` to collapse, arrow keys and `Enter` inside the launcher. |

## B. System monitor

| Metric | Source | Notes |
| --- | --- | --- |
| CPU utilisation | `GetSystemTimes` deltas | Percentage plus a ring-buffer history graph. |
| Memory | `GlobalMemoryStatusEx` | Total, used, available, percentage. |
| Disk | `DriveInfo` | One row per ready drive with used/free. |
| Network | Per-interface byte counters | Down and up throughput, computed from deltas. |
| Battery | `GetSystemPowerStatus` | Percentage, charging flag, estimated remaining time. |
| GPU utilisation | Performance counters (`engtype_3D`), when present | Summed across engines, clamped to 100. Shows "Unavailable" when no counter exists. |
| Temperatures | WMI thermal zone, when present | Values outside −20…110 °C are rejected as implausible and reported as unavailable. |

Sampling interval is configurable (default 2 s) and the aggregator never queues
overlapping runs. A provider that throws is isolated; the rest of the dashboard
still updates.

**Honest limitation:** CPU and GPU temperature support depends entirely on what the
firmware exposes. On many laptops and most desktops, WMI thermal zones are absent
or report a single meaningless value, so the UI will say "Unavailable". That is the
intended behaviour.

## C. Productivity

### Productivity hub
Notes, tasks, the clipboard and the focus timer live behind one module with a
horizontal sub-navigation strip, so the primary navigation stays four items.

### Clipboard manager
- Opt-in text capture, searchable history, copy an entry back to the clipboard,
  delete one, clear all.
- Configurable retention limit (default 200 entries).
- Pause and resume from the toolbar.
- No password detection and no claim of one (see `SECURITY.md`).

### Quick notes
- Create, edit, delete, search, pin.
- Debounced autosave with a visible "Saving…/Saved" indicator.
- Created and modified timestamps retained.
- Two layouts. Above 900 DIP the list and editor sit side by side; below it they
  are separate screens with a "Back to Notes" action. The editor is never
  squeezed into a thin column.

### Tasks
- Create, edit, complete, reopen, delete.
- Optional due date, priority, notes.
- Filters for open / done / all, plus free-text search.
- Month calendar shows days that have due tasks and navigates from there.
- The add form wraps instead of overflowing: the title field, date picker and
  button flow onto a second line at compact widths.

### Pomodoro
- Configurable focus, short break and long break durations, and the number of
  focus sessions before a long break.
- Start, pause, resume, reset, skip phase.
- Session counter and current-phase label.
- Optional tray balloon when a phase ends.
- State survives an application restart.

**Limitation:** reminders and phase notifications only fire while the application
is running. There is no background service and no scheduled task.

### Calculator
- Basic arithmetic on `decimal` with operator precedence handled by an explicit
  accumulator (not `DataTable` or a script engine).
- Keyboard entry, clear, backspace, sign toggle.
- Division by zero and overflow produce a visible error state instead of an
  exception or `Infinity`.

### Calendar
- Month grid with correct leading blanks, weekday headers, today highlighted.
- Previous/next/today navigation.
- Days with due tasks are marked; selecting a day filters the task list.

## D. Launcher

- Indexes Start Menu shortcuts (per-user and all-users), optionally the desktop,
  plus applications registered in `App Paths`.
- Custom shortcuts: application, file, folder or website with a validated target.
- Search ranking: exact name, then prefix, then word start, then substring, with
  favourites and recency as tie-breakers.
- Recent and favourites lists, limited in size.
- Keyboard: `Up`/`Down` to move, `Enter` to launch, `Esc` to return.
- Index refresh on demand, and after a custom shortcut changes.
- Each result row reserves separate columns for the icon, name and path, kind,
  favourite and Open. The name column is the only one that flexes, so the two
  actions can never overlap or be pushed off the row.
- No recursion of whole drives: discovery is bounded by depth and entry count, and
  only known shortcut folders are walked.

## Explicitly out of scope for 1.0

- Cloud sync, accounts, remote configuration
- Any AI or network feature
- Code signing
- Password-manager style secret detection
- Background reminders when the app is closed
- Per-monitor independent panels
