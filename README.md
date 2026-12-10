# Activity Tracker

A small personal app to follow what you do: your activities (music, sport, reading…), your daily trackers (mood, water,
steps…), your to-do lists and your events, on a calendar. It's a bit of a game too: you earn XP and gold coins, and
spend them in a shop on colors, themes and pixel cats.

Everything stays on your device: no account, no ads, it works offline.

**Open the app: https://titimichon.github.io/activity-tracker/**

**Android app (APK): [latest release](https://github.com/TitiMichon/activity-tracker/releases/latest)**

<p align="center">
  <img src="docs/screenshots/today.png" width="180" alt="Today: trackers, activities and to-dos" />
  <img src="docs/screenshots/todo.png" width="180" alt="To-do lists and a routine" />
  <img src="docs/screenshots/calendar.png" width="180" alt="The month calendar" />
  <img src="docs/screenshots/track.png" width="180" alt="Trackers over the week" />
</p>
<p align="center">
  <img src="docs/screenshots/activities.png" width="180" alt="Activities" />
  <img src="docs/screenshots/activities-theme.png" width="180" alt="Activities with the starry night theme and pixel cats" />
</p>

**Windows app**: the whole app in a window, or a small one in a corner over your other windows, with your to-dos.

<p align="center">
  <img src="docs/screenshots/windows-app.png" width="480" alt="The Windows app: the shop's colors" />
  <img src="docs/screenshots/windows-small.png" width="240" alt="The Windows app's small window with a to-do list" />
</p>

## Install it on your phone

The app runs in the browser, but it's nicer pinned on your home screen: it opens full screen, like a real app.

### iPhone / iPad

1. Open **https://titimichon.github.io/activity-tracker/** in **Safari** (not Chrome: only Safari can do this on iOS).
2. Tap the **Share** button (the square with an arrow, at the bottom).
3. Scroll down and tap **Add to Home Screen**, then **Add**.
4. Open the app from its icon on your home screen from now on.

### Android

Two ways, pick one:

- **The Android app** (reminders even when the app is closed, automatic backups, it updates itself):
  1. On the phone, open the [latest release](https://github.com/TitiMichon/activity-tracker/releases/latest) and download
     `activity-tracker-vX.Y.Z.apk`.
  2. Open it. Android asks to allow installing apps from your browser: allow it, then **Install**.
  3. Play Protect may offer to scan it: that's normal for an app that doesn't come from the Play Store.
- **Or the web app**: open **https://titimichon.github.io/activity-tracker/** in **Chrome**, tap **⋮** → **Add to Home
  screen** (or **Install app**).

### Computer

Open **https://titimichon.github.io/activity-tracker/** in Chrome or Edge, then click the install icon at the right of the
address bar (or **⋮** → **Install Activity Tracker**). Or just keep it as a bookmark.

**Windows app**: a small window in the bottom-right corner, over your other windows, with your to-do lists, and an
icon next to the clock.
1. From the [latest release](https://github.com/TitiMichon/activity-tracker/releases/latest), download
   `activity-tracker-vX.Y.Z-windows.zip` and unzip it where you like (e.g. in Documents).
2. Run `ActivityTracker.Desktop.exe`. Windows may say it protected your PC: click **More info** → **Run anyway**.
3. **‹ ›** (or the arrow keys) switch lists, **⤢** opens the whole app (**⤡** on Today, or closing it, shrinks it
   back), **–** hides it: click its icon next to the clock to show it again. Drag it from its top bar to move it. Right-click the icon to quit. To get your
   phone's data, link them in Settings → Sync.
4. Settings → Windows: **Add to desktop** puts a shortcut on your desktop, **Start with Windows** opens it when you log in.

It updates itself: when a new version is out it shows **Update available**; click **Update** and it restarts in the
new version. Your data is kept. Backups and exports go to Documents/Activity Tracker (Downloads/Activity Tracker when Windows protects Documents).

## Getting the updates

- **iPhone and web app**: a new version downloads by itself and is used **the next time the app starts**. To get it now,
  close the app completely (swipe it away in the app switcher) and open it again; sometimes twice. No need to reinstall.
- **Android app**: it checks when it starts and shows **Update available**; tap **Update**. The first time, Android asks
  to allow Activity Tracker to install apps: allow it, go back and tap **Update** again.

Your data is kept with every update.

## What it does

- **Today**: your day on one screen. Your trackers at the top (a tap logs them), the activities planned today, and your
  to-dos. Your level, XP and gold at the top.
- **Activities**: what you want to do regularly (every day, some weekdays, 3 times a week…), with objectives ("150 min a
  week"), reminders, streaks, heatmaps and stats, and steps toward a long-term goal.
- **Trackers** (the Track tab): what you measure every day, like mood, water, coffee or steps, with a daily goal or a
  limit, and a week view and stats for each.
- **To-do lists** (the Todo tab): Today, Backlog and your own lists (groceries, holidays…), with steps inside an item,
  a date for later, and lists pinned on Today.
- **Calendar**: your week or month at a glance. Tap a day to see it, change it and write a note. Add **events** (a
  birthday, an appointment), once or every week, month or year, with their to-dos that come to Today a few days before.
- **Rewards**: XP and levels for what you do, gold coins for your activities, trackers' streaks and weekly objectives.
- **The shop** (the 🛍 on Today): color sets, themes with a background, and props like Tino and Khadgar, two pixel cats
  that live on the app. A preview shows each look before you buy it.
- **Your data**: sync between your devices with a QR code (encrypted, nobody else can read it), backups, and an undo
  of the last changes in Settings.

All the details: [docs/FEATURES.md](docs/FEATURES.md). What comes next: [ROADMAP.md](ROADMAP.md). What changed:
[CHANGELOG.md](CHANGELOG.md).

## Your data and privacy

There is no account and no server keeping your data: it's stored on your device. Clearing the browser's data for the
site deletes it, so make a backup now and then (**Settings → Backup now**), or link a second device with **Settings →
Sync**. The sync relay only passes your data along, encrypted on your device first.

## For developers

How to build, test and release: [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md). The workflow: [CONTRIBUTING.md](CONTRIBUTING.md).
