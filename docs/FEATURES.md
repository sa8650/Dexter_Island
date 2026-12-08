# Features

Every entry below is implemented in this repository. Where something is limited,
the limitation is stated rather than glossed over.

## A. Desktop shell

| Feature | Behaviour |
| --- | --- |
| Floating pill | 440 × 76 rounded window at the top centre of the active monitor, always on top, no taskbar button. |
| Expand / collapse | Cubic-eased width and height animation (configurable duration, disabled by "reduce motion"). `Esc` collapses. |
| Dragging | Drag anywhere on the pill's drag region to move the window; the position is remembered and clamped to a visible work area on restore. |
| Tray icon | Click toggles the panel, right-click menu offers Show/Hide, Overview, Settings and Quit. Closing the window hides to the tray. |
| Single instance | A named mutex; a second launch signals the running instance to show itself and then exits. |
| Start with Windows | Per-user `Run` key, toggleable in Settings. No service, no admin rights. |
| Global shortcut | `Ctrl+Shift+Space` by default, configurable. Registration failure (another app owns the combination) is reported in the status line instead of failing silently. |
| Themes | Light and dark, switchable at runtime, or follow the Windows setting. |
| Monitoring | High-DPI per-monitor v2 awareness, multi-monitor placement, and focus that stays out of the way: the pill does not activate itself when it updates. |
| Keyboard | Full navigation with `Tab`/`Ctrl+Tab`, `Esc` to collapse, and shortcuts inside the launcher and calculator. |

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

### Tasks
- Create, edit, complete, reopen, delete.
- Optional due date, priority, notes.
- Filters for open / done / all, plus free-text search.
- Month calendar shows days that have due tasks and navigates from there.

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
- No recursion of whole drives: discovery is bounded by depth and entry count, and
  only known shortcut folders are walked.

## Explicitly out of scope for 1.0

- Cloud sync, accounts, remote configuration
- Any AI or network feature
- Code signing
- Password-manager style secret detection
- Background reminders when the app is closed
- Per-monitor independent panels
