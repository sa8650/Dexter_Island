# Security and privacy

## Data model

Everything the application knows lives on the machine it runs on:

```
%LOCALAPPDATA%\DesktopControlCenter\
  database\desktop-control-center.db   notes, tasks, clipboard history, favourites
  settings\settings.json               preferences
  logs\app-*.log                       diagnostics
  backups\                             database copies
```

There is no server, no account, no sync and no remote configuration. There is no
code path in the shipped application that opens a network connection; the quality
workflow fails the build if an `HttpClient` appears in a product project.

## Encryption: stated plainly

**The local database and settings file are not encrypted.** They are protected by
your Windows user account's file permissions and by Windows disk encryption if you
have enabled BitLocker. Anyone who can read your profile directory can read this
data.

The application does not claim otherwise. Adding a passphrase-derived key is a
considered future feature, not a hidden one.

## Clipboard handling

- Monitoring is **off by default** and must be switched on in the Clipboard tab.
- Only text is captured. Images, files and custom formats are ignored.
- Capture pauses while the application itself writes to the clipboard, so copying
  an entry does not duplicate it.
- History is bounded by a configurable retention limit and can be cleared entirely.
- Nothing is uploaded; there is nowhere for it to be uploaded to.

### What the application does *not* claim

It does **not** detect passwords, and it does not promise to skip sensitive
content. Reliable password detection is not possible with the clipboard API — there
is no trustworthy signal, and heuristics would give false confidence. Treat the
clipboard history as a plain text log of what you copied while capture was on. If
that is not acceptable, leave capture off or pause it before handling secrets.

## Launcher safety

The launcher opens things; it never executes arbitrary commands.

- Shell metacharacters (`| & ; < > " ' * ?`) cause a path to be rejected outright
  rather than escaped.
- Only absolute paths are accepted.
- These extensions are blocked outright because they execute code implicitly:
  `.ps1 .psm1 .bat .cmd .vbs .vbe .js .jse .wsf .wsh .scr .pif .hta .cpl .msc .reg`.
- Website shortcuts must be `http` or `https`; `file:`, `javascript:` and custom
  schemes are refused.
- Launching goes through `IProcessLauncher`, which uses `ShellExecute` with
  `UseShellExecute = true` on a validated path only. No `cmd.exe`, no argument
  string interpolation.
- Shortcut discovery is bounded (depth 4, 1 500 entries per folder) so a hostile or
  enormous Start Menu cannot stall startup.

## Input and storage

- All SQL is parameterised. No string concatenation builds a query.
- Database files are opened with `PRAGMA foreign_keys = ON` and `journal_mode = WAL`.
- Corrupt or unreadable data is handled by falling back to defaults and logging,
  not by crashing or by silently discarding the user's file.
- Settings writes are atomic (write to a temporary file, then replace), so a power
  loss cannot leave a half-written settings file.

## Logging

Logs contain operational facts (startup, schema version, feature failures). They do
not contain clipboard contents, note bodies, task titles or file paths the user
opened. Log files roll daily and are capped at seven files.

## Supply chain

- Every CI and release step uses a pinned major version of a first-party action.
- `actions/dependency-review-action` fails pull requests that introduce a high
  severity advisory.
- `gitleaks` scans every push for committed credentials.
- Builds are reproducible in the sense that outputs are deterministic
  (`Deterministic=true`) and built from a pinned SDK, though no byte-for-byte
  reproducibility claim is made.
- Releases are **not code-signed**. There is no certificate, so Windows SmartScreen
  may show a warning on first run. Checksums in `SHA256SUMS.txt` let you verify the
  download matches what CI produced. No signing claim is made anywhere in the
  product.

## Reporting a problem

Open an issue at
<https://github.com/sa8650/Dexter_Island/issues>. Do not include personal data from
your local database in a report.
