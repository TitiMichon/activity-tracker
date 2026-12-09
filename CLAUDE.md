# Activity Tracker – working conventions

Blazor WebAssembly PWA (.NET 10). See README.md for what the app is, docs/DEVELOPMENT.md for the layout and builds, and CONTRIBUTING.md for the full workflow.

## Branches

- `main`: releases only. It changes only when a release is pushed.
- `staging`: the local integration branch. All finished work is merged here. It is **not pushed**, except as part of a release.
- `<issue-number>_<name-of-feature>`: one branch per issue, created from an up-to-date `staging`, e.g. `6_reminder-time-reset`.

## Git workflow (mandatory)

- Always work locally. Push only releases: `main` and the release tag. Never push issue branches or open PRs for them.
- Every change starts from a GitHub issue in `TitiMichon/activity-tracker`. If none exists, create one first (`gh issue create`).
- Never commit directly to `main` or `staging`. Work on the issue branch.
- Split commits by concern (e.g. the fix, its tests, docs/CHANGELOG), each building on its own when possible.
- Commit message format: `<type>: <message> (#<issue-number>)`
  - types: `feat`, `fix`, `refacto`, `test`, `docs`, `ci`, `chore`, `perf`, `style`
  - e.g. `fix: keep the typed reminder time (#6)`
- When the issue is done and validated, merge it into `staging` with a merge commit that closes the issue (it closes when the release reaches `main`):
  `git checkout staging && git merge --no-ff <branch> -m "Merge #6: <title>" -m "Closes #6"`
  Then delete the issue branch.

## Several agents

- Every agent works on its own issue branch taken from `staging`, and knows the whole project (read README.md, docs/DEVELOPMENT.md, CONTRIBUTING.md and this file).
- Work in the main directory (`Calendar/`) whenever possible.
- Only when agents run **at the same time** does each extra agent get its own worktree (one folder can only have one branch checked out):
  `git worktree add ../Calendar-<issue> -b <issue>_<name> staging`
  Remove it after the merge: `git worktree remove ../Calendar-<issue>`.
- Run agents in parallel only on issues that touch different areas (e.g. tasks vs. heatmap), to avoid merge conflicts.
- Before merging into `staging`, rebase the branch on the latest `staging` and rerun the tests you touched.
- Merge into `staging` one branch at a time.

## Validation (for now: only Titi and a few testers, #161)

- Don't run `./scripts/validate.ps1` locally before merging or releasing. Build and run the tests you touched, then go on.
- The release workflow runs the full validation in CI before publishing. If it fails, nothing is published: fix it in a new issue and release again; don't hold other changes back.
- Add an entry under `## [Unreleased]` in CHANGELOG.md for user-visible changes.

## Release

Release every finished change right away, so Titi can try it. Versions stay `1.x`: `minor` for features, `patch` for fixes. No `2.0` until it's decided (e.g. gamification).

1. Create a "Release vX.Y.Z" issue and a branch `<issue>_release-X.Y.Z` from `staging`.
2. `./scripts/bump-version.ps1 -Part minor|patch`, commit `chore: release vX.Y.Z (#<issue>)`.
3. Merge into `staging` (as above), then `git checkout main && git merge --ff-only staging`.
4. `git tag -a vX.Y.Z -m vX.Y.Z`, then `git push origin main vX.Y.Z`. The `Closes #N` lines in the merge commits close the issues, and release.yml validates, then publishes the web zip and the APK. Check the run (`gh run list`) and report it.

## Tools

- GitHub CLI: `C:\Program Files\GitHub CLI\gh.exe` (may not be on PATH in older shells). Use `gh` for all GitHub operations.
