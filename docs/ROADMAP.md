# Roadmap and known limitations

This file records what is *not* done, so the state of the project is not
overstated anywhere else.

## Known limitations in 1.0

| Area | Limitation | Impact |
| --- | --- | --- |
| GPU utilisation | Requires performance counters that most consumer GPUs do not expose for non-elevated processes (Windows removed GPU engine counters from standard users in later builds). | The dashboard commonly shows "Unavailable" on real hardware. |
| CPU / GPU temperature | WMI thermal zones are frequently absent or report a single system-wide value. Values outside −20…110 °C are rejected as implausible. | Temperature usually reads "Unavailable". This is intentional: no invented numbers. |
| Per-core CPU | Only aggregate utilisation is sampled. | Fine for a glanceable dashboard; not a task-manager replacement. |
| Notifications | Tray balloons only, and only while the application is running. | A Pomodoro phase that ends after the app is closed produces no notification. |
| Code signing | No certificate. | SmartScreen warning on first run of the installer or portable build. |
| Encryption at rest | Local database and settings are plain SQLite/JSON. | Anything that can read your profile can read the data. Documented, not hidden. |
| Clipboard formats | Text only. | Images and file lists are not stored. |
| Password detection | Not attempted. | Clipboard history is a plain text log while capture is enabled. |
| Multi-monitor | The panel lives on one monitor at a time and can be dragged between them. | No simultaneous panels per display. |
| Launcher scope | Start Menu, desktop, `App Paths`, and user shortcuts. | Not an everything-search; no whole-disk index. |
| Localisation | English only. | No resource-based localisation yet. |

## Verified versus unverified

**Verified by automation**

- The solution restores, formats, builds with warnings as errors, and publishes on
  a clean Windows Server 2025 runner.
- 215 unit tests pass across six suites, covering models, storage, productivity
  logic, metric arithmetic and launch validation.
- Overall line coverage is 42.4 %; `Core` (the referenced-by-everything model and
  validation layer) is at 83.5 %.
- The published output contains a runnable `DesktopControlCenter.exe` (201 KB
  assembly, 297 files, self-contained).
- A static XAML audit verifies that every `{StaticResource}` key and converter
  reference resolves, and that every view has a matching code-behind class.
- Design-system resource dictionaries load and contain the keys the views require.

**Not verified**

- Visual appearance: no automated UI test exists, and the interface has not been
  rendered on a physical Windows desktop as part of this work.
- Animation smoothness, DPI behaviour on real mixed-DPI setups, and multi-monitor
  placement.
- Tray icon behaviour, balloon notifications and hotkey registration on a real
  interactive session.
- Real GPU utilisation and temperature readings on real hardware.
- Installer execution end to end (the script builds; the produced installer has not
  been run on a clean machine).

## Planned

### 1.1
- [ ] Optional passphrase encryption for the notes and clipboard tables.
- [ ] Per-core CPU view behind an expander.
- [ ] Clipboard capture rules (ignore applications, ignore files over a size limit).
- [ ] Export/import of notes and tasks as JSON.

### 1.2
- [ ] Localisation infrastructure and a second language.
- [ ] Recurring tasks.
- [ ] Rich clipboard formats (images) with an explicit size cap.
- [ ] Signed releases, if a certificate becomes available.

### Later
- [ ] Plugin surface for custom dashboard tiles.
- [ ] Optional multiple panels on multiple monitors.
- [ ] Statistics view over local history (no telemetry, purely local aggregation).

## Explicitly not planned

- Cloud sync, accounts, or any hosted service
- Telemetry or analytics of any kind
- A backend API
- Mobile or web clients
- Subscription licensing
