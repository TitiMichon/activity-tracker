# Contributing

## Workflow

Work stays local. Only releases are pushed.

| Branch | Role |
|---|---|
| `main` | Releases only; pushed with each release tag |
| `staging` | Local integration branch; every finished issue is merged here |
| `<issue-number>_<name-of-feature>` | One per issue, from `staging`, e.g. `6_reminder-time-reset` |

1. Every change starts from a GitHub issue (create one if needed).
2. Branch from an up-to-date `staging`.
3. Split commits by concern (code, tests, docs). Message format: `<type>: <message> (#<issue-number>)`,
   with type one of `feat`, `fix`, `refacto`, `test`, `docs`, `ci`, `chore`, `perf`, `style`,
   e.g. `fix: keep the typed reminder time (#6)`.
4. Add a line under `## [Unreleased]` in `CHANGELOG.md` for user-visible changes.
5. Build and run the tests you touched, then merge into `staging` with a merge commit that closes the issue:
   `git checkout staging && git merge --no-ff <branch> -m "Merge #6: <title>" -m "Closes #6"`, then delete the branch.
   While the app has only a few testers, the full validation (`./scripts/validate.ps1`) runs in CI, not locally (#161).
6. Release right away (see below), so the change can be tried on a phone.

### Several agents at once

Each agent works on its own issue branch from `staging`. Work in the main folder when you can. An agent running at the same time as another one gets its own worktree (`git worktree add ../Calendar-<issue> -b <branch> staging`), removed after the merge. Pick issues that touch different areas, rebase on `staging` and validate again before merging, and merge one branch at a time.

### Release

Every finished change is released at once. Versions stay `1.x`: `minor` for features, `patch` for fixes; `2.0` is kept for later (e.g. gamification).

1. Create a "Release vX.Y.Z" issue and branch from `staging`, run `./scripts/bump-version.ps1 -Part minor|patch`, and commit `chore: release vX.Y.Z (#<issue>)`.
2. Merge into `staging`, then fast-forward `main`: `git checkout main && git merge --ff-only staging`.
3. `git tag -a vX.Y.Z -m vX.Y.Z && git push origin main vX.Y.Z`. The `Closes #N` lines close the issues. The release workflow runs the full validation, then publishes the web zip and the APK.
4. If that validation fails, nothing is published: fix it in a new issue and release again.

## Where tests go

| Change | Test |
|---|---|
| Logic (schedule, goals, streaks, heatmap, persistence) | `tests/ActivityTracker.Core.Tests`: put logic in `Core` so it can be unit tested |
| A component or page behavior | `tests/ActivityTracker.Web.Tests` (bUnit) |
| A complete user journey across pages, storage, routing | `tests/ActivityTracker.E2E` (Playwright) |

Tests use a fixed clock (`FakeTimeProvider`, Monday 16 Nov 2026) so dates are deterministic. Never use `DateTime.Now` in app code: go through `TrackerService.Now` / `Today`.

## Data format changes

The persisted JSON has a `schemaVersion` (`TrackerData.CurrentSchemaVersion`).
Adding optional fields needs no change. Any other change bumps the schema version and adds a step to `TrackerMigrations` (it works on the raw JSON, so it can rename or reshape fields), with a test that a backup from the previous version still imports.
Data is always upgraded automatically, so this is a **minor** version of the app (see [ROADMAP.md](ROADMAP.md#versioning)). Older apps refuse newer data with "Please update the app".
A one-time change of the content (e.g. new colors for a template's levels) is not a format change: add it to `TrackerUpgrades`. It runs once, and its key is kept in the optional `upgrades` list so the user's later edits stay.

| Schema | App | Change |
|---|---|---|
| 1 | 1.0 | Activities, entries, settings |
| 2 | 1.2 | Tasks |
