# Activity Tracker

Track anything you do (music, sport, reading, mood, habits) on a calendar, with objectives and heatmaps.
It is a Blazor WebAssembly progressive web app: it runs entirely in the browser, works offline, can be installed on a phone or desktop, and keeps your data on your device.

Try it online: **https://titimichon.github.io/activity-tracker/** (on iPhone: Safari → Share → Add to Home Screen).

What comes next is in the [roadmap](ROADMAP.md).

## Features (v1)

| | |
|---|---|
| **Activities** | Name, emoji logo, color. New activities are *Quantities* (value + unit) with a **step** (e.g. 30 min) that + adds on Today. Older activities can also be *Check* (done/not done) or *Scale* (named options with their own color and optional emoji; a higher score is better): they keep working, their kind shown but no longer offered (#132). Created and edited on their own page, with sections: General, What do you log?, Periodicity and Objective. |
| **Periodicity** | Anytime, every day, chosen weekdays, every N days, monthly. Start date and optional deadline. Times per day (e.g. water 8×) with "3 / 8" progress. |
| **Reminders** | A time per planned activity: if not done by then, a notification. For trackers, one daily reminder in Settings (off by default), some hours before the end of the day or at a set hour, for the active trackers with nothing logged that day. On Android it arrives even when the app is closed; on the web, while the app is open (tab or installed). |
| **Objectives** | "3× per week", "150 min per week", "500 pages until the deadline"… with progress bars. Limits too: "at most 5 cigarettes a day", where staying under is the success (progress, streaks and heatmap). |
| **Today** | A card of to-dos (the Today list, with items of other lists shown there and the ones whose date has come; a little + adds one), a card of the activities planned today and the ones pinned on Today, then the to-do lists pinned on Today, in their colors. Type a task and press Enter to add it; tick, rename, delete (with undo). A task can be split into steps with a "2/5" progress; ticking every step ticks it, and "Untick all" reuses a list (groceries). Ticking an activity logs it; a quantity's + adds its step, then "− 60 min +" shows the day's total (− takes a step off, a tap on the total sets an exact value); an older Scale opens a mini picker. |
| **Trackers** | Things measured every day (mood, water, cigarettes…) as circles at the top of Today, filled with their color (or the scale level's): a check mark, the day's number with a small ✓ at the goal or ✕ at the limit, or the level's emoji; the icon (or the name) below. A new app starts with the Mood tracker: a tap logs (a scale cycles its levels, a check toggles), a long press shows +, − and settings. Created, edited and turned inactive (off Today, faded at the end of the list) in the **Track** tab, in a short editor: icon (any emoji), name, color, type, a daily goal (✓) and limit (✕) for quantities, levels for scales, the rest under Advanced; the Activities tab keeps the activities you plan in the week. |
| **To-do lists** | The **Todo** tab: lists as cards in two columns, **Today** (things to do now) and **Backlog** (some day) first, then your own lists (holiday, groceries…). ‹ › switch lists, + adds an item, and the list's ⚙️ sets its colors, check / uncheck all, lock, duplicate, export as CSV and delete. A side swipe moves an item between Today and Backlog. In your lists a long press selects several items, links an activity, shows the item in Today or Backlog too (the same item, in its list's colors) or sets a date (the item comes to Today from that day, overdue in red after). Today's ⚙️ chooses whether unchecked items stay at midnight or go to Backlog. |
| **Roadmap** | An activity's steps toward a long-term goal (Music → learn to read notes on Monday, a partition on Friday): tasks linked to the activity, added on its page or from a task's panel, listed in order with "2 / 5 done". They show the activity's icon and color in Today and the backlog; ticking one does not log the activity. Deleting the activity keeps its tasks, unlinked. |
| **Track tab** | **Blocks**: one block per active tracker in a light tint of its color (or of the day's level for a scale), with its icon, name and today's value, + and − (a check button for a Check tracker) and a small ✓ once its daily goal or objective is met; then an "Add" block and the inactive trackers, faded. A long press on a block opens its editor. **Week**: one row per active tracker with a square per day (a check is empty or full, a scale takes the day's level color or stays empty, a quantity grows stronger toward its daily goal, ✓ once reached, or its limit, ✕ once reached, or is full once logged), week by week. **Stats**: pick a tracker by its icon (or color) for its heatmap (a scale in the level's color, a check done or not, a quantity stronger with the amount, full at its daily goal or limit), the days of the month or of the year, and its stats for the month or year shown: the total and per day of a quantity, the days done of a check, the podium of a scale's levels. A tap on a day's square (week) or cell (heatmap) opens a small editor for that day, from today back to the tracker's "Retroactive" days. A small switch of icons picks the view. |
| **Updates (Android)** | The app offers new releases and installs them in one tap. Settings shows the installed version and the last check, with Check and Update; a dot on Today's settings icon tells when an update is available. |
| **Custom look per entry** | Any entry can override its icon and color (e.g. a special 🎉 day). |
| **Activities tab** | **List**, the default: one card per activity (icon, name, kind, schedule, objective, deadline, roadmap), dragged by its grip to reorder them (the order is used everywhere); under them a block with a dotted border for a new activity, blank or from a template; then the archived activities, faded. **Heatmap · Stats · Objectives**, the second panel, picked with a large switch at its top: the heatmaps (below), a compact stats card per activity (times this week, this month and in total, hours for a quantity in time, current and best streaks), and the objectives' progress. A small switch of icons, or a swipe, picks the panel, as in the Track tab. |
| **Calendar** | Week / month views, filter by activity (activities only), planned-but-missed markers. In the week, each tracker is a placeholder under the day's activities (its icon or name, and the day's value); in the month, a dot at the bottom of the days it was logged. One tracker can tint each day's background with its value (e.g. the mood's color). In the month a tap selects a day for a summary below, a long press opens the **day panel**; in the week a tap opens it. The panel shows the day's activities, its trackers as rows to change, and a **note for the day** (days with a note show a small icon; notes are in backups). Activities and trackers can be hidden from the calendar. |
| **Heatmap** | In the Activities tab's second panel, for activities (trackers have theirs in the Track tab): one heatmap per active activity, in its color, under its icon and name, then the tasks done. **Day / Hour** and the period (last 30 days, 3, 6 or 12 months, or a year with data) are right above them. Each day takes the color chosen that day (mood option, or the entry's custom color); a quantity counts in steps of its set amount (default value, else daily goal: 1×, 2×, 3×, 4× and more), a check is done or not. No legend. **Hour** switches to a weekday × hour grid of when entries happen, with the busiest hour and day (entries at exactly 00:00 count as having no time and are left out). A tap on a day opens it in the Calendar. |
| **Looks** | The 🛍 next to Settings on Today: color presets (pastel, neon, monochrome and more) for the app's background, cards, text and accent, and matching colors for activities, trackers and lists. **My colors** brings yours back; a color picked by hand stays under every preset (#148). |
| **Data** | Stored in the browser (localStorage) or in the Android app's folder. Backup now / Restore backup in Settings for backups and moving between devices. |
| **Sync** | Settings → Sync: the same data on several devices (phone, computer). **Show a code** shows a QR code, **Scan a code** (or paste it) on the other device links them, choosing which device's data both keep. Then each change reaches the others (when the app opens, a few seconds after a change and every 30 s while open). The data is encrypted on the device with the code's key before it goes to the relay (`relay/`), which can't read it. Changes made on both sides are all kept, item by item; the same value changed on both takes the latest change. |
| **History** | Settings → History: the last 3 changes ("Mood logged", "Task added: …"), each undone in one tap (back to the data as it was before it); the undo is a change too. Compressed, on this device only. |
| **Diagnostics** | Settings → Diagnostics: a small log on this device of update checks (what each host answered), installs, backups, the history, reminder scheduling and errors (an error in a page shows "Something went wrong" and is logged). **Send log** shares it on Android or downloads a `.txt` on the web, headed by the app version, platform, phone model, time zone and update channel; no activity names, entries or tasks. Last 500 entries / about 200 KB, kept apart from the data and the backups. |
| **Backups** | Settings → Backup: the last backup, **Backup now** and **Restore backup** (pick a file). Android: backups go to Documents/Activity Tracker in the phone storage, kept when the app is uninstalled, and **Auto backup** (on by default) writes one weekly, even with the app closed; the last 8 are kept. Web: a browser cannot write files on its own, so Backup now downloads the file and the last backup turns orange when it is old. |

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

## Project layout

```
src/
  ActivityTracker.Core/        Domain model and logic, no UI: schedules, goals, streaks, heatmap, persistence
  ActivityTracker.UI/          Shared UI (Razor class library): pages, components, layout, CSS/JS, app services.
                               Platform services (storage, file export, notifications) sit behind interfaces
                               in Platform/, with browser implementations; native hosts plug their own.
  ActivityTracker.Web/         Blazor WebAssembly PWA host (index.html, service worker, manifest)
  ActivityTracker.Mobile/      Android app host (.NET MAUI Blazor Hybrid): file storage, share sheet, notifications
tests/
  ActivityTracker.Core.Tests/  Unit tests (xUnit)
  ActivityTracker.Web.Tests/   Component tests (bUnit): UI behavior without a browser
  ActivityTracker.E2E/         End-to-end tests (Playwright + Chromium) against the published app
relay/                         The sync relay (Cloudflare Worker), see relay/README.md
scripts/
  validate.ps1                 Full validation of a version (used locally and in CI)
  bump-version.ps1             Bumps the version and finalizes the changelog
  build-android.ps1            Builds the Android APK (release key when the signing secrets are set)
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

## Data and privacy

There is no server. Everything is stored in your browser's local storage on each device. Clearing site data deletes it, so use *Settings → Backup now* regularly.
