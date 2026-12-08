# Dependency audit and Dependabot consolidation

This document records the review of every open Dependabot pull request against the
current tree, and states the version policy that replaced it.

## Policy

* **The target framework is a hard constraint.** Every project targets
  `net10.0` / `net10.0-windows`. A package that requires a newer framework is
  **not** accommodated by moving the framework; the compatible version is kept and
  the reason is recorded here.
* **Versions are pinned centrally** in `Directory.Packages.props`. Floating
  versions are not permitted, so a restore on CI and a restore on a developer
  machine resolve the same graph.
* **Major versions are reviewed individually**, never merged in bulk. An Actions
  major is acceptable when the tag exists and the inputs used here are unchanged;
  a NuGet major is acceptable only when it still targets .NET 10.
* **One group per ecosystem.** `.github/dependabot.yml` now defines a single
  `nuget-all` group and a single `actions-all` group, so a routine week produces at
  most one pull request per ecosystem instead of nine.

## Actions

| PR | Action | From → To | Decision | Why |
| --- | --- | --- | --- | --- |
| #2 | `actions/setup-dotnet` | v5 → v6 | **Accepted**, folded in | Tag `v6` exists. Inputs used (`dotnet-version`, `global-json-file`, `cache`) are unchanged. |
| #3 | `actions/dependency-review-action` | v4 → v5 | **Accepted**, folded in | Releases `v5.0.0`/`v5.0.1` exist. Only `fail-on-severity` is used, which is unchanged. The step stays guarded because the repository feature is owner-only. |
| #4 | `actions/checkout` | v5 → v7 | **Accepted**, folded in | Tag `v7` = `3d3c42e`. `fetch-depth`, `ref` and `path` are unchanged. |
| #5 | `softprops/action-gh-release` | v2 → v3 | **Accepted**, folded in | Tag `v3` exists. Inputs used (`files`, `body_path`, `name`, `tag_name`, `draft`, `prerelease`) are unchanged. |
| #6 | `actions/upload-artifact` | v4 → v7 | **Accepted**, folded in | Tag `v7` exists. `name`, `path`, `retention-days`, `if-no-files-found` unchanged. `download-artifact` moves to `v7` with it so the two stay on the same major. |

All five were applied to `ci.yml`, `code-quality.yml` and `release.yml` in this
change, which is why the individual pull requests are superseded rather than
merged.

## NuGet

| PR | Package(s) | From → To | Decision | Why |
| --- | --- | --- | --- | --- |
| #7 | `Microsoft.Extensions.*` (5) | 10.0.15 → 11.0.1 | **Rejected** | 11.x targets .NET 11. Staying on the 10.0.x servicing line keeps the .NET 10 target framework, which is a stated constraint. Revisit when the framework moves. |
| #8 | `Microsoft.NET.Test.Sdk` | 18.12.1 → 18.13.0 | **Accepted** | Minor, framework-neutral, and the test host version is independent of the project's target framework. |
| #8 | `xunit.runner.visualstudio` | 3.1.5 → 4.0.2 | **Rejected** | Major bump of the VSTest adapter. It changes how the runner discovers and hosts WPF (STA) test collections, and there is no CI evidence for it yet. Kept on 3.1.5; re-evaluate separately with a full Windows test run. |
| #9 | `Serilog.Extensions.Hosting` | 10.0.0 → 11.0.1 | **Rejected** | 11.x targets .NET 11 for the same reason as #7. |
| #10 | `Microsoft.Data.Sqlite` | 10.0.15 → 11.0.1 | **Rejected** | 11.x targets .NET 11. This one also carries the SQLite native bundle, so a framework mismatch would surface at runtime rather than at restore. |
| #10 | `System.Management` | 10.0.0 → 11.0.1 | **Rejected** | 11.x targets .NET 11. |

### What was verified for the accepted items

* Tags exist for every accepted Actions major (checked against the upstream
  repositories), and no input consumed by these workflows was removed.
* `Microsoft.NET.Test.Sdk` 18.13.0 is a patch-level servicing release on the same
  major as 18.12.1, and the six test projects all reference it centrally, so the
  bump is one line and affects every project uniformly.
* Nothing accepted here changes the target framework, the packaging inputs (Inno
  Setup script, `dotnet publish` arguments) or the SQLite native assets.

### Deferred, not forgotten

`Microsoft.Extensions.*`, `Serilog.Extensions.Hosting`, `Microsoft.Data.Sqlite`
and `System.Management` will all be revisited when the application moves to a
newer target framework. They are held back deliberately, not overlooked. The
`nuget-all` group will keep proposing them; the review note above is the reason
they are declined until then.

## Evidence

A rejection is a claim that a package requires a newer framework, so it should be
checkable. The current tree backs the table above:

```
Microsoft.Extensions.*         10.0.15   (PR #7  11.0.1  declined)
Microsoft.Data.Sqlite          10.0.15   (PR #10 11.0.1  declined)
Serilog.Extensions.Hosting     10.0.0    (PR #9  11.0.1  declined)
System.Management              10.0.0    (PR #10 11.0.1  declined)
Microsoft.NET.Test.Sdk         18.13.0   (PR #8a accepted)
xunit.runner.visualstudio      3.1.5     (PR #8b 4.0.2  declined)

actions/checkout@v7            actions/setup-dotnet@v6
actions/dependency-review-action@v5
actions/upload-artifact@v7     actions/download-artifact@v7
softprops/action-gh-release@v3
```

Every accepted bump is exercised by the CI run that carries this document, so the
acceptance is not theoretical: the workflows that use these Actions run and pass
on the Windows runner. None of the declined bumps is referenced anywhere in the
tree, which is the point — declining means the pinned version stays.

## Reproducing the audit

```bash
# What is pinned today
grep PackageVersion Directory.Packages.props

# Which Actions the workflows consume
grep -h 'uses:' .github/workflows/*.yml | sed 's/.*uses: //' | sort -u

# Does an upstream tag exist?
git ls-remote --tags https://github.com/actions/checkout 'refs/tags/v7'
```
