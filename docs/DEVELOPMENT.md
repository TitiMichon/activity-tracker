# Development

How to build, test and release Activity Tracker. The workflow (issues, branches, commits) is in [CONTRIBUTING.md](../CONTRIBUTING.md). Hidden test commands (gold, levels, shop): [COMMANDS.md](COMMANDS.md).

## Getting started

Requirements: [.NET SDK 10](https://dotnet.microsoft.com/download) (see `global.json`).

```powershell
dotnet run --project src/ActivityTracker.Web      # then open the URL printed in the console
```

### Android app

The Android app (`src/ActivityTracker.Mobile`, .NET MAUI Blazor Hybrid) shows the same screens as the web app,
stores its data in the app's private folder, writes backups to Documents/Activity Tracker and uses Android notifications.

**Backups** (Settings → Backup): files go to *Documents/Activity Tracker* in the phone storage, outside the app's private
folder, so they stay when the app is uninstalled. From Android 10 they are written through MediaStore, which needs no
permission; Android 8 and 9 ask for the storage permission on **Backup now**. With **Auto backup** on (the default), an
inexact alarm (around 3 am on the due day) writes `activity-tracker-backup-YYYY-MM-DD.json` there weekly while the app is
closed, and the last 8 are kept. After a reinstall the app no longer sees the files it wrote before: **Restore backup**
opens the system file picker to choose one. To keep a copy off the phone, let a sync app upload that folder.

Requirements: the .NET `android` workload (`dotnet workload install maui-android`) and the Android SDK (installed with Visual Studio, or `dotnet build -t:InstallAndroidDependencies`).

```powershell
# Run on a connected phone (USB debugging) or a started emulator
dotnet build src/ActivityTracker.Mobile -t:Run -f net10.0-android

# Build an installable APK -> artifacts/android/activity-tracker-v<version>.apk
./scripts/build-android.ps1
```

Locally the APK is signed with your debug key unless `ANDROID_KEYSTORE_PATH` and `ANDROID_KEYSTORE_PASSWORD` point to the
release key. Published APKs are all **release-signed**, so each one installs over the previous one:

| Build | When | Version | Where |
|---|---|---|---|
| Release | version tag `vX.Y.Z` | `1.2.0` | [GitHub release](https://github.com/TitiMichon/activity-tracker/releases/latest) |
| Check | every pull request | `1.1.0-ci.42`, debug key | workflow artifact (not installable over the others) |

#### Install on your phone

1. Open the [latest release](https://github.com/TitiMichon/activity-tracker/releases/latest) on the phone and download `activity-tracker-vX.Y.Z.apk`.
2. Open it and allow "Install unknown apps" for your browser / file manager when Android asks.

Updates install over the previous version and keep your data, as long as both are signed with the release key.
**Coming from an APK built on a PC** (debug key): Android refuses that update. Export a backup in Settings, uninstall
the app, install the release APK, then import the backup.

#### Updates from inside the app

The Android app looks for a new version when it starts (at most every 6 hours) and shows **Update available**. **Update**
downloads the APK and opens Android's installer; your data is kept. The first time, Android asks you to allow Activity
Tracker to install apps: allow it, go back and tap **Update** again. Play Protect may also offer to scan the app, which is
normal for apps that don't come from the Play Store.

**Settings → Update**: installed version, the last check, **Check** and **Update**. The app only offers releases.
Android only installs a download signed with the same release key as the installed app.

#### Get notified of new versions (Obtainium)

Optional now that the app updates itself.

[Obtainium](https://github.com/ImranR98/Obtainium) watches the GitHub releases and installs updates in one tap
(Android still asks to confirm each install of an app that doesn't come from the Play Store).

1. Install Obtainium from its [releases](https://github.com/ImranR98/Obtainium/releases) or from F-Droid.
2. **Add app** → `https://github.com/TitiMichon/activity-tracker` → Add (no token needed, the repository is public).
   If Activity Tracker is already installed from a
   release APK, Obtainium recognizes it; otherwise tap **Install**.

Obtainium checks for updates in the background; tap **Update** when a new version shows up. Your data is kept.

The Mobile project is not in `ActivityTracker.sln`, so `validate.ps1` does not need the Android workload.

### Windows app

The Windows app (`src/ActivityTracker.Desktop`, .NET MAUI Blazor Hybrid, #302) starts as a small window in the
bottom-right corner over the other windows, a bit see-through, on the `/mini` page: the to-do lists, ‹ › to switch
(#306). Small, it has no title bar and no taskbar button: its icon next to the clock (`TrayIcon`, Win32
`Shell_NotifyIcon`) shows or hides it, and its menu opens the app or quits. **⤢** makes it a normal window with the
whole app (`IAppWindow.ExpandAsync`); **⤡** on Today or closing it makes it small again. `IAppWindow.Changed` tells
the layout, which shows the matching page. Its data is a file in the user's app data folder; it links to the phone with
Settings → Sync.

Its platform services are native (#308): services living outside the page can't run its JavaScript in a
BlazorWebView. Backups and exports go to Documents/Activity Tracker. It updates itself (`WindowsAppUpdater`, #309):
it downloads the release's `-windows.zip`, and a small script waits for the app to close, copies the new files over it
and starts it again.

A see-through web view can't show a blurred (acrylic) backdrop in WinUI 3: it paints the theme's page color instead. So
the whole window is made see-through (a layered window), not blurred.

Requirements: Windows and the `maui-windows` workload (`dotnet workload install maui-windows`).

```powershell
# Run it
dotnet build src/ActivityTracker.Desktop -c Release; ./src/ActivityTracker.Desktop/bin/Release/net10.0-windows10.0.19041.0/win-x64/ActivityTracker.Desktop.exe

# A zip to unpack and run -> artifacts/windows/activity-tracker-v<version>-windows.zip
./scripts/build-windows.ps1
```

Like Mobile, it's not in `ActivityTracker.sln`. The release workflow builds the zip on a Windows runner.

## Project layout

```
src/
  ActivityTracker.Core/        Domain model and logic, no UI: schedules, goals, streaks, heatmap, persistence
  ActivityTracker.UI/          Shared UI (Razor class library): pages, components, layout, CSS/JS, app services.
                               Platform services (storage, file export, notifications) sit behind interfaces
                               in Platform/, with browser implementations; native hosts plug their own.
  ActivityTracker.Web/         Blazor WebAssembly PWA host (index.html, service worker, manifest)
  ActivityTracker.Mobile/      Android app host (.NET MAUI Blazor Hybrid): file storage, share sheet, notifications
  ActivityTracker.Desktop/     Windows app host (.NET MAUI Blazor Hybrid): a small window with today's to-dos
tests/
  ActivityTracker.Core.Tests/  Unit tests (xUnit)
  ActivityTracker.Web.Tests/   Component tests (bUnit): UI behavior without a browser
  ActivityTracker.E2E/         End-to-end tests (Playwright + Chromium) against the published app
relay/                         The sync relay (Cloudflare Worker), see relay/README.md
scripts/
  validate.ps1                 Full validation of a version (used locally and in CI)
  bump-version.ps1             Bumps the version and finalizes the changelog
  build-android.ps1            Builds the Android APK (release key when the signing secrets are set)
  build-windows.ps1            Builds the Windows app zip
  prepare-pages.ps1            Adapts the published site for GitHub Pages
.github/workflows/
  ci.yml                       On every push / PR: validate.ps1 + a check that the Android APK builds
  changelog.yml                On PRs: requires a CHANGELOG entry for src/ changes (label skip-changelog to bypass)
  release.yml                  On tag vX.Y.Z (or run by hand): validate, GitHub release with web zip + signed APK,
                               optional GitHub Pages deploy
```

## Testing

```powershell
dotnet test                       # unit + component tests (E2E tests are skipped)
./scripts/validate.ps1            # everything, including publish and browser E2E tests
./scripts/validate.ps1 -SkipE2E   # quick check without browser
```

The first E2E run downloads Chromium (about 150 MB, cached afterwards).
To run only the E2E tests against an existing publish: set `E2E_APP_DIR` to `artifacts/publish/wwwroot` and run `dotnet test tests/ActivityTracker.E2E`.
Setting `SCREENSHOT_DIR` as well captures screenshots of every page with demo data.

## Versioning and releases

The version lives in **one place**: `<VersionPrefix>` in `Directory.Build.props` ([SemVer](https://semver.org/)). It is shown in the app (Settings page).

- `MAJOR`: incompatible change (e.g. data format that older versions can't read)
- `MINOR`: new feature
- `PATCH`: bug fix

Release flow:

```powershell
# 1. Describe the changes under "## [Unreleased]" in CHANGELOG.md (done in each PR)
# 2. Bump the version: moves Unreleased into a dated section, commits and tags
./scripts/bump-version.ps1 -Part minor -Commit
# 3. Push: the Release workflow validates, then publishes the web zip and the signed APK on GitHub Releases
git push origin main --follow-tags
```

If a release run failed or a tag was pushed before the workflow existed: **Actions → Release → Run workflow** with the tag.

The release pipeline refuses to publish if the tag does not match `Directory.Build.props`, if the changelog has no section for that version, or if any test fails. CI builds get a `-ci.N` suffix and are never published.

## One-time GitHub setup

1. Create an empty repository on GitHub, then:
   ```powershell
   git remote add origin https://github.com/<you>/<repo>.git
   git push -u origin main --follow-tags
   ```
2. **Android signing key** (once, keep a backup outside GitHub: every update must use the same key):
   ```powershell
   keytool -genkeypair -keystore activity-tracker-release.jks -storetype PKCS12 -alias activity-tracker `
           -keyalg RSA -keysize 4096 -validity 10000 -dname "CN=Activity Tracker"
   [Convert]::ToBase64String([IO.File]::ReadAllBytes("activity-tracker-release.jks")) | gh secret set ANDROID_KEYSTORE_BASE64
   gh secret set ANDROID_KEYSTORE_PASSWORD      # the password chosen above
   ```
3. Optional, **GitHub Pages** (public repositories or paid plans): Settings → Pages → Source: GitHub Actions, then set the
   repository variable `DEPLOY_PAGES` to `true` so releases also deploy the app to `https://<you>.github.io/<repo>/`.
3. Recommended: **Settings → Branches → add a rule for `main`**: require the `Build & test` check to pass before merging.
