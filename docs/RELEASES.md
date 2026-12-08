# Releases

## Versioning

`MAJOR.MINOR.PATCH`, following semantic versioning for a desktop application:

- **MAJOR** — a change that requires user action (data migration that cannot be
  reversed, removed feature, changed file layout under `%LOCALAPPDATA%`).
- **MINOR** — new features, backward compatible.
- **PATCH** — fixes only.

Pre-release tags use a suffix: `v1.1.0-beta.1`.

The version is set once per release from the git tag; `Directory.Build.props`
carries the development default (`1.0.0`).

## Cutting a release

```bash
git tag v1.0.0
git push origin v1.0.0
```

That is the whole process. The `release` workflow then:

1. validates the tag is a semantic version;
2. restores, builds with warnings as errors, and runs every test;
3. publishes a self-contained `win-x64` build;
4. creates `DesktopControlCenter-1.0.0-win-x64.zip` (portable, **always produced**);
5. attempts an Inno Setup installer in a **separate job** that is allowed to fail;
6. writes `SHA256SUMS.txt`;
7. creates the GitHub Release with all artifacts attached and generated notes.

Because the portable ZIP is built and uploaded in the first job, an installer
failure cannot leave the release empty. The `publish-release` job depends on
`portable` and tolerates the absence of an installer.

The workflow can also be run manually from the Actions tab with
`workflow_dispatch`; in that case it produces a draft release with version
`0.0.0-dev`.

## Artifacts

| File | Contents |
| --- | --- |
| `DesktopControlCenter-<version>-win-x64.zip` | Portable application, self-contained, plus `README.txt` |
| `DesktopControlCenter-<version>-setup.exe` | Per-user installer (when Inno Setup is available) |
| `SHA256SUMS.txt` | SHA-256 of every file above |

## Verifying a download

```powershell
Get-FileHash .\DesktopControlCenter-1.0.0-win-x64.zip -Algorithm SHA256
Get-Content .\SHA256SUMS.txt
```

The hashes must match character for character.

## Signing

Releases are **not** code-signed. There is no certificate, so no signing claim is
made in the application, the installer or this documentation. SmartScreen may warn
on first run; the checksum is the available integrity check.

## Data compatibility

The SQLite schema is versioned with `PRAGMA user_version`. Migrations are additive
and run inside a transaction. Upgrading preserves existing data; a pre-migration
copy is written to `backups\` first.

Downgrading is not supported: an older build refuses to open a newer schema and
reports the mismatch instead of corrupting the database.

## Rollback

Keep the previous portable ZIP. To roll back, extract it over the current install
directory. If the newer version migrated the schema, restore the backup from
`backups\` before starting the older build.

## Changelog

## 1.0.0

First release.

- Floating pill shell with expand/collapse animation, tray icon, drag positioning,
  per-user start-with-Windows and a configurable global shortcut.
- System dashboard: CPU with history graph, memory, per-drive disk, network
  throughput, battery, and GPU/temperature when the hardware exposes them.
- Clipboard history (opt-in, local, text only), quick notes with autosave, task
  list with due dates and calendar, Pomodoro timer, calculator.
- Launcher for Start Menu apps, custom shortcuts, favourites and recents.
- Light and dark themes, reduced-motion option, keyboard navigation throughout.
- Local SQLite storage with versioned migrations and manual backup.
- Automated Windows build, 190+ unit tests, portable ZIP and optional installer.
