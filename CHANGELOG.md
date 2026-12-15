# Changelog

All notable changes to this project are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [2.31.2] - 2026-12-15

### Fixed

- The Windows small window: its buttons answer over their whole height again, its bar shows the same move cursor everywhere, without the "Drag to move" tooltip (#353).

## [2.31.1] - 2026-12-15

### Fixed

- The Windows small window moves from the free part of its top bar up to its top edge, not only from a thin band under it (#351).

## [2.31.0] - 2026-12-14

### Changed

- Activities → Trackers: more space between the week and the trackers under it (#348).
- The Today's activities widget: a tap on a quantity (e.g. minutes) adds its usual amount, its default value or else the last one, instead of opening the app; its tile shows today's total (#350).

## [2.30.0] - 2026-12-14

### Added

- More home screen widgets on Android (#346): **Trackers** (Today's circles, a tap logs as in Today), **Today's activities** (a tap checks a check activity, other kinds open Today), **Summary** (the date, the trackers, today's activities and the next event, a tap on it opens its day) and **Summary and clock** (the same with the time on top).

### Fixed

- The to-do widget's checked items stay readable in dark mode (#346).

## [2.29.0] - 2026-12-14

### Changed

- Activities → Trackers shows the week first, then the trackers with their + block at the end (#344).

### Fixed

- An update opens the installer directly again, instead of asking which app opens the downloaded file (#343).

## [2.28.0] - 2026-12-14

### Added

- A to-do widget for the Android home screen (#341): long press the home screen → **Widgets** → **Activity Tracker**. It shows a list (Today by default) with its count; ‹ › switch lists, a tap on a to-do checks it, the title or **+** opens the list in the app.

## [2.27.0] - 2026-12-14

### Changed

- Trackers move into the Activities tab, and the Track tab goes (#339). Activities now has three panels: your activities, your trackers (their blocks, then their week), and the heatmaps and stats, where a new **Trackers** choice shows the trackers' stats. **New tracker** sits under **New activity**. Trackers keep their row at the top of Today. Old Track links lead to the new panels.

## [2.26.1] - 2026-12-14

### Changed

- New list pop-up: the List and Routine boxes are the same size, with their names at the same place (#337).

## [2.26.0] - 2026-12-12

### Added

- Windows app: Settings → Windows can also put the app in the Start menu (#335).

### Changed

- Activities every N days: the next one comes N days after the last time you did it. Done a day late (it rained), the next one moves too, and the streak goes on. Weekdays and monthly plans stay fixed (#334).

## [2.25.2] - 2026-12-12

### Changed

- README: a few words about me, and a photo of Tino and Khadgar (#331).

## [2.25.1] - 2026-12-11

### Fixed

- Releases the to-do order of v2.25.0, which wasn't published: a test still expected new to-dos at the bottom (#329).

## [2.25.0] - 2026-12-11

### Changed

- To-do lists: checked items go to the bottom and new items appear on top, sliding in under the "Add an item" field, which now stays above the list (#327).

## [2.24.0] - 2026-12-10

### Added

- Windows app: Settings → Windows puts a shortcut on the desktop and starts the app with Windows (#324).

### Changed

- Windows app: the small window moves from its whole top bar, up to its top edge (not from its buttons), and no longer shakes while moved (#325).

### Fixed

- Windows app: after an update, the restarted small window answers clicks again: the update waits for the old app's web view to close, and the window sets itself up even when Windows starts it in the background (#323).

## [2.23.0] - 2026-12-10

### Changed

- Windows app: the small window also moves from its top edge (#321).

## [2.22.5] - 2026-12-10

### Fixed

- Windows app: the small window keeps its size, so its top bar no longer shows resize arrows (#319).

## [2.22.4] - 2026-12-10

### Fixed

- Windows app: backups and exports go to Downloads/Activity Tracker when Windows' ransomware protection keeps the app out of Documents, instead of failing (#317).
- Windows app: moving the small window no longer freezes it, and the black band no longer comes back at its top (#317).

## [2.22.3] - 2026-12-10

### Changed

- The README shows screenshots of the app, a theme, the Windows app and its small window (#315).

## [2.22.2] - 2026-12-10

### Fixed

- Windows app: the small window moves again: drag it from the empty space between the list arrows and ⤢. It stays where you put it, the next times too (#313).

## [2.22.1] - 2026-12-10

### Fixed

- Windows app: the ‹ › buttons at the top of the small window switch lists again, instead of dragging the window or, on a double click, making it full screen (#311).

## [2.22.0] - 2026-12-10

### Added

- The Windows app updates itself: when a new version is out it shows "Update available", and Update downloads it, closes the app, replaces its files and starts it again. Your data is kept (#309).

### Fixed

- Windows app: Backup now, automatic backups, exports and Send log work: files go to Documents/Activity Tracker and the Explorer shows them, instead of failing with "Cannot invoke JavaScript outside of a WebView context" (#308).
- Settings → Diagnostics: when Send log fails, "Copy the log" puts it in the clipboard as text, to paste in a message (#308).

## [2.21.0] - 2026-12-10

### Added

- Windows app: the small window has no title bar and no taskbar button anymore, but an icon next to the clock (click to show or hide it, right-click to open the app or quit). Its buttons sit above the list: ‹ › (or the arrow keys) switch to-do lists, ⤢ opens the whole app, – hides it. Closing the whole app shrinks it back (#306).

## [2.20.1] - 2026-12-10

### Fixed

- Settings → Sync: a linked phone can scan a code again, and when linking, the phone's data is the highlighted choice, so a quick tap never replaces it with the computer's (#304).

## [2.20.0] - 2026-12-10

### Added

- A Windows app: a small, slightly see-through window in the bottom-right corner, over your other windows, with today's to-dos. ⤢ opens the whole app, ⤡ on Today shrinks it back, and Settings → Sync links it to your phone. Download the `-windows.zip` from the release, unzip it and run `ActivityTracker.Desktop.exe` (#302).

## [2.19.0] - 2026-12-10

### Fixed

- The gold recap bubble in the shop floats over the page again with a theme on, instead of pushing the shop down and showing through (#299).

### Added

- Routines in the calendar: turn on "Show in calendar" in a routine's settings to see its icon on the days its tasks were done, are due, or are planned, and its tasks in the day panel (#298).

## [2.18.0] - 2026-12-10

### Added

- Routines: an element can have plain to-dos too (+ To-do), e.g. Insecticide for the Monstera. They show under the element and in Today, with the element's name, until checked (#296).

### Changed

- A routine's card in the Todo tab shows its elements, each with a little clock and the days before its next task (#296).

## [2.17.0] - 2026-12-10

### Changed

- The + of the Todo tab opens a pop-up: pick a List or a Routine from a little example of each, then give it a name, an icon and a color. Any list can have an icon (also in its settings). Routines have no example texts and no plant icon by default, and their parts are called tasks (#294).

## [2.16.0] - 2026-12-10

### Added

- Routines in the Todo tab: the + offers a List or a Routine. A routine (e.g. 🪴 Plants) has elements (Begonia, Monstera), each with its cares (water every 14 days, fertilize on the 1st and 15th, repot every 6 months). A care that's due shows in Today until checked, with a yellow hourglass when it's late. ✓ on the routine's page marks it done, even early (#291).

## [2.15.0] - 2026-12-10

### Changed

- Steps have their own gold: 2 for 6,000 steps a day, 5 more for 10,000, instead of 5 for any day logged. Gold already earned stays (#288).

### Security

- Updated the ASP.NET Core packages to 10.0.16 (a vulnerability in Microsoft.Extensions.Validation) (#287).

## [2.14.0] - 2026-12-09

### Added

- New test commands, typed as a to-do and checked: `give me money`, `level up`, `unlock everything` and `new in shop`. They are all listed in docs/COMMANDS.md (#280).

## [2.13.1] - 2026-12-09

### Changed

- Android: the dot on the settings wheel when an update is available is now pink (#278).

## [2.13.0] - 2026-12-09

### Changed

- Shop: the mushrooms are now two props, Red mushrooms and Brown mushrooms. If you bought Mushrooms, you keep the red ones (#276).
- The NEW! badge on the shop is drawn in pixels and tilted (#276).

## [2.12.0] - 2026-12-09

### Added

- Two new props: Grass and Mushrooms (the Mushroom theme's forest), standing here and there on the tab bar and moving in the wind (#274).

## [2.11.0] - 2026-12-09

### Changed

- A new activity starts with an objective of 7 times a week, and the Objective section tells it gives up to 25 gold a week. "Add objective" (per month or year, with their own rewards) is coming soon (#271).
- The cats move as soon as the tab changes, and can sit on the Todo tab's lists too (#271).

### Fixed

- Noting the shop's items seen made a change in Settings → History; v2.10.0 wasn't published because of it (#272).

## [2.10.0] - 2026-12-09

### Added

- A NEW! over the shop's icon on Today when an update brings something to the shop, and a New tag on it in the shop (#269).
- A tap on your gold in the shop tells how to earn gold, and what is still to earn today and this week (#269).

### Changed

- An activity with a weekly objective gives its coin each session until the objective is met; then its objective's coin is collected, and no more gold until next week (#269).
- No grey coin in the Track tab's week once a day is missed: it looked like a coin already earned (#269).

## [2.9.1] - 2026-12-09

### Changed

- A simpler README: the links, how to pin the app on iPhone, Android and a computer, how updates arrive, and what the app does (#267).

## [2.9.0] - 2026-12-09

### Changed

- The shop is in tabs: Owned (use a look, show or hide your props, several at once), then Colors by family, Themes and Props for sale (#264).
- The buy window previews a look on a small Today, like a screenshot, instead of trying it on the app (#264).
- An event's to-dos give no gold anymore: each counts double in the to-do XP, and all of them done by the day gives XP only (#265).

### Fixed

- Trying a look could leave its bar after going back, and Stop kept the look tried: trying on the app is gone (#264).

## [2.8.0] - 2026-12-09

### Added

- Props in the shop: Tino and Khadgar, two pixel cats. One bought sits on top of a box with room above it or on the tab bar, turns now and then, and moves around; a tap in the shop hides it or shows it again (#262).

## [2.7.0] - 2026-12-09

### Changed

- The Today trackers are pixel buttons: corners cut by a pixel, a darker pixel shadow under them, pressed down on tap (#260).

### Removed

- The events' "Every…" days: activities already come back on chosen days. An event saved with it comes back every week (#259).

## [2.6.0] - 2026-12-09

### Added

- An event can have an end time, once it has a time (#256).
- An event can come back "Every…" chosen days of the week, e.g. every Wednesday (#256).

### Changed

- No example text in the event's name and to-do fields (#256).
- On Today, the + of a to-do card puts the cursor in the new item's field, so the keyboard opens (#257).

### Fixed

- The custom color circle is the same size as the other colors (#256).

## [2.5.0] - 2026-12-09

### Changed

- On Today, the trackers are pixel squares instead of circles, a bit smaller, with the pixel check when done (#254).

## [2.4.0] - 2026-12-09

### Changed

- The Looks page is in folds: Pastel, Neon, Classic, Elements and Themes (#252).
- A tap on a look not owned opens a window with its preview, its price, Cancel, Try and Buy. Try shows it on the whole app without saving it, with a bar to buy it or stop (#252).

## [2.3.0] - 2026-12-09

### Fixed

- The Calendar tab's digits no longer touch the band at the top of its page (#250).

### Changed

- An activity's gold comes with its first log of the day, a tap on + is enough; its XP still with a planned day done (#249).
- A weekly objective met: its coin waits on the activity's card, a tap collects it, now with 20 XP too, and floats up like the other rewards. It can wait until the end of the next week (#249).

### Added

- Events in the calendar (#248): made from a day's panel, with a time, a color, a note, and repeating every week, month or year. A small calendar in their color next to the day, on top of the day in the week.
- An event's to-dos (#248): on the day or some days before, they come in Today in the event's color with a small clock and the days left; a repeating event brings them again each time. All done by the event: a coin.

## [2.2.0] - 2026-12-09

### Changed

- Every activity done gives its gold, an activity without a schedule too (once a day); every tracker's streak and every weekly objective too: no more caps (#240).
- A tracker's streak gives 1, 2 or 3 gold (3, 5 or 7 days in a row) instead of 3, 7 or 10; its XP stays (#240).
- The coin is on the top right corner of the activity's card, bigger, and no more on Today; it spins a little slower (#240).
- A weekly objective met: its gold flies up from its card on the Activities tab, not on Today (#240).
- On Today, an activity done stays where it is until the tab is left, to tap it again (#240).

## [2.1.3] - 2026-12-09

### Changed

- The Calendar tab's icon is 1 pixel wider, so its pixel digits have room around and between them (#244).

## [2.1.2] - 2026-12-09

### Fixed

- Under a theme, the calendar's day panel and the other windows open over the page again, not at its end (#241).
- Steps under its objective shows once in the calendar, not a second time as planned (#242).

## [2.1.1] - 2026-12-09

### Changed

- The Calendar tab's icon shows the day in Titi's pixel digits too (#238).

## [2.1.0] - 2026-12-09

### Added

- What you earn floats up from what you tapped: "+N XP", and Titi's pixel coin spinning with the gold (#235).
- Coins show the gold still to earn: after each tracker's week (full while the 7 days in a row can still be done, empty once a day is missed), on today's activities and on the week's objectives (#235).
- The shop: color presets cost 10 gold and themes 70; "My colors" stays free, and the look in use stays yours. To test it, check a to-do named `give me credit` (1000 gold) or `reset shop` (#236).

### Changed

- The calendar's day numbers are drawn in Titi's pixel-art digits (#234).

## [2.0.1] - 2026-12-08

### Added

- The pixel-art sources (Pixelorama files) are kept in the repository (#230).

## [2.0.0] - 2026-12-08

### Added

- Gamification, first part: a level, an XP gauge and gold on Today, under the date. XP comes from to-dos, trackers, activities and active days; gold from activities, streaks of 3, 5 and 7 days, and weekly objectives. Everything is counted from your history, so past days count too (#209, #210).

## [1.30.0] - 2026-12-08

### Changed

- Themes: the cards let a little of the background through, slightly blurred (#227).

## [1.29.0] - 2026-12-08

### Added

- My colors: tap it on Looks to pick your own background, cards, text, accent and six item colors. They make your own preset, synced with your other devices; Reset goes back to the app's colors (#225).

## [1.28.0] - 2026-12-08

### Changed

- Sync works between different app versions: an older app keeps what a newer one added and passes it on untouched, and syncs everything else. Only a newer data format still asks to update (#222).

## [1.27.0] - 2026-12-08

### Added

- Sync: pull the page down to sync at once; the app also syncs when it comes back to the screen, and a dot on Today's settings icon tells when the sync is blocked (e.g. the other device has a newer version) (#220).

## [1.26.0] - 2026-12-08

### Changed

- Mushroom theme: a small forest of mushrooms and clusters along the tab bar, and a cluster on the top corners of every card (#218).
- The tab icons take the color preset's accent: yellow under Night, green under Forest… (grey presets keep them grey) (#218).

## [1.25.0] - 2026-12-08

### Changed

- The Woodland prototype becomes the Mushroom theme: Titi's wood, repeated as drawn, and Titi's red and brown mushrooms standing on the tab bar, each switching between its two images at its own pace (#216).

## [1.24.0] - 2026-12-08

### Added

- Sync between devices: Settings → Sync shows a QR code to scan (or a code to paste) on the other device. Then the phone and the computer keep the same data: each change reaches the other, encrypted on the device so the sync server can't read it, and changes made on both sides are all kept (#49, #212, #213, #214).

## [1.23.0] - 2026-12-08

### Added

- Woodland theme (prototype): light wood planks, with its own colors, Oak, and a mushroom red (#207).

## [1.22.1] - 2026-12-08

### Added

- The web app is online at https://titimichon.github.io/activity-tracker/, so friends on iPhone can try it from Safari (Share → Add to Home Screen) (#205).

## [1.22.0] - 2026-12-08

### Added

- Starry night: shooting stars cross the sky now and then, sparkling as they go, over the sky and under the cards (none when the phone asks for less motion) (#203).

### Changed

- Leopard: Titi's own leopard tile, turned and mirrored into the fur (#203).

## [1.21.1] - 2026-12-08

### Fixed

- v1.21.0 was never published (a test stopped the release build): this version brings its changes (#201).

## [1.21.0] - 2026-12-08

### Changed

- Looks: all the colors first, in one block with short names (the plain Starry night colors are now Night, the Leopard ones Savanna), then the themes (#199).
- Steps is now a special activity template, not a tracker: a daily objective like any activity, 6,000 steps then 10,000 at best (both editable), with its bar on Today and in Activities. A Steps tracker made with v1.20 becomes this activity (#198).

## [1.20.1] - 2026-12-08

### Changed

- Leopard theme: rosettes (orange centers in broken brown rings) instead of lone spots, like a real leopard print (#196).
- The Track tab shows Titi's pixel-art icon, with a dark outline so it reads on light themes (#195).

## [1.20.0] - 2026-12-08

### Added

- A Steps tracker, a special template on Android phones with a step counter: the phone counts the steps (after you allow Physical activity), with two goals, at least 6,000 and 10,000 at best, both editable. On Today, its ring fills toward the second goal, the circle fills at the first one and a star marks the second. Steps walked while the app wasn't opened count on the day it opens next (#193).

## [1.19.2] - 2026-12-08

### Fixed

- Themes: texts and icons drawn straight on the background get a halo in the cards' color, so the leopard spots don't hide them (#191).
- The splash shows the logo alone on the look's color, without the indigo disk around it (Android 13+) (#190).

## [1.19.1] - 2026-12-08

### Changed

- Settings: the app icon picker is folded; closed, it shows the icon in use and a small arrow (#188).

## [1.19.0] - 2026-12-08

### Changed

- The Today and Calendar tabs show Titi's pixel-art house and calendar, with today's day of the month on the calendar (#186).

## [1.18.0] - 2026-12-08

### Changed

- The Activities tab shows Titi's pixel-art guitar (#184).

### Added

- A Leopard theme in the Looks page: leopard-print fur with its own warm colors and splash color (#183).

## [1.17.0] - 2026-12-07

### Changed

- **Pick your mood in one tap**: a long press on a scale tracker (Mood) on Today shows all its levels, with their colors and names, instead of + and −. Tap one to pick it, tap it again to clear the day (#181).

## [1.16.0] - 2026-12-07

### Added

- **Splash in your colors**: on Android 13+, the splash takes the background of the colors or theme you picked in Looks, from the next start (#178).

### Changed

- **Simpler to-dos on Today**: tapping an item no longer opens its editor (that's in the Todo tab), and items already checked are gone when you open Today; one you check stays until you leave, so you can uncheck it. The Todo tab still shows everything (#177).

## [1.15.0] - 2026-12-07

### Added

- **Starry night theme**: in Looks → Themes, a sky made from Titi's pixel-art tiles, mixed and turned, with stars that twinkle (still when the phone asks for less motion) (#174).

### Fixed

- **App icon flags show every stripe**: Android only shows the middle of the icon, so flags with many stripes lost the top and bottom ones (#173).

### Changed

- **Forest, Sunset and Ocean less white**: their background is now sage, peach and sea foam, their cards a soft cream (#175).

## [1.14.3] - 2026-12-07

### Changed

- **Pixel-art logo**: Titi's pixel check is now the app's icon (Android, on every background, the splash and the web app) and the Todo tab's icon (#171).

## [1.14.2] - 2026-12-07

### Changed

- **New logo: a check**: the app's icon is now a simple white check, on Android (whatever the background picked), on the splash and for the web app, which still had Blazor's logo (#169).

## [1.14.1] - 2026-12-07

### Changed

- **Today: activities first**: the activities come right under the trackers, then the to-dos (#167).

## [1.14.0] - 2026-12-07

### Added

- **App icon** (Android): Settings → App icon puts the logo on another background: 8 colors, or a pride flag (rainbow, trans, bi, pan, ace, aro, lesbian, non-binary). The home screen can take a few seconds to show it. After this update, the app's shortcut may leave your home screen once: add it back from the app list (#165).
- **Folders for the pixel art**: `art/` holds the hand-drawn art, with a README on sizes and format (#164).

## [1.13.2] - 2026-12-07

### Changed

- **A Check tracker's plan has no Anytime**: it's **Every day** by default (once a day, as before), **Some days** or **Every N** days (#162).

## [1.13.1] - 2026-12-07

### Removed

- **Activity description**: the activity editor no longer has a Description field, like the tracker editor (#159).

## [1.13.0] - 2026-12-07

### Added

- **When a Check tracker is due**: right under its type, a Check tracker can be **Daily**, on some **Days** (e.g. the bins on Tuesday and Friday) or **Every N** days (e.g. the cats' litter every 3 days, counted from the last time it was checked, so a late one stays due), and a number of times a day. On Today it shows only on those days, with a ring while it's due, and "1/2" until it's done enough times. The tracker reminder skips it on other days (#155).

### Changed

- **Activities list: next session and objective**: under each activity's name, when its next session is ("Today" until it's done, "Tomorrow", "Thursday", or the date), then a bar toward its objective for the current period, e.g. 3 / 7 this week, red once over a limit (#157).
- **A shorter activity editor**: like the tracker editor, the icon, name and color sit on one line, with the step and its unit (30 min) under them, and no section titles or examples. The objective is off to start, and is just a target number, empty until you type one. The roadmap left the activity page for now; tasks can still be linked to an activity (#156).

## [1.12.0] - 2026-12-03

### Added

- **Color presets**: the 🛍 next to Settings on Today opens **Looks**: 13 presets (pastels, neons, black & white, black & gold, starry night, forest, sunset, ocean) that color the whole app (background, cards, text, accent) and give your activities, trackers and lists matching colors, new ones too. **My colors** brings back yours at any time, and a color you pick by hand stays under every preset. Buttons filled with an activity's color now get dark or light text, whichever reads (#148).

## [1.11.1] - 2026-12-03

### Removed

- **Groups**: the last trace of activity groups, the Calendar filter by group, is gone; older data still loads, without its groups (#147).
- **Dev builds**: a push to `main` no longer publishes a "dev" pre-release APK, and the diagnostic log no longer has an "Update channel" line. The app already offered releases only (#147).

## [1.11.0] - 2026-12-03

### Changed

- **Today: to-dos and activities apart, pins instead of "More for today"**: Today's to-dos have their own card, with a little **+** to add one, and the activities theirs ("1 / 2 done"). **Pin on Today**, in an activity's editor or a list's ⚙️, shows it on Today every day: a pinned activity after the planned ones, a pinned list as a card in its colors with its items to check. The "More for today" panel is gone (log another activity, objectives, today's log); objectives are in Activities → Stats (#143).

### Fixed

- **French dates among English text (Android)**: on a phone set to French, dates showed as "lun. 16 nov." in English sentences; the app now writes them in English until it is translated (#142, #113).

## [1.10.2] - 2026-12-03

### Fixed

- **Back from a to-do list**: the phone's Back button now goes back to the Todo tab, instead of through every list visited with ‹ › (#140).

## [1.10.1] - 2026-12-03

### Fixed

- **Crash when picking a list color**: dragging the color wheel in a list's settings could close the app. The color is now saved once, when the wheel closes, so it also takes one place in the change history instead of filling it (#138).

## [1.10.0] - 2026-12-02

### Added

- **To-do lists**: the Todo tab shows your lists as cards in two columns, **Today** and **Backlog** first, each with a preview of its items. Tap a card to open the list; ‹ › next to its name go to the other lists, and **+** adds an item. The last card makes a new list. The ⚙️ of a list sets its name, background and text colors, **Check all** / **Uncheck all**, **Lock** (items can still be checked, nothing else changes), **Duplicate**, **Export CSV** and **Delete** (with undo). In Today and Backlog, swiping an item sideways sends it to the other one. In your own lists, a long press opens a menu: **Select several** (then check, uncheck or change them together), the **activity** (its icon shows next to the item), **Also in** Today or Backlog (the same item: checking it there checks it in its list, and it keeps its list's colors), and a **date** (the item shows in Today from that day) (#129).
- **Today at midnight**: in Today's ⚙️, choose whether the items still unchecked stay in Today (the default) or go to Backlog (#129).

### Changed

- **Today is "things to do now", not a date**: tasks no longer have a planned day. Your current tasks are in **Backlog**; tasks with a date still come to Today on that day (#129).

## [1.9.1] - 2026-12-02

### Fixed

- **v1.9.0 had no Android app**: its release build failed, so 1.9.1 is the first version with the 1.9.0 changes on Android (#135).

## [1.9.0] - 2026-12-02

### Changed

- **Settings behind an icon, a Todo tab**: the tabs are Today, Calendar, Todo, Track and Activities. Settings opens from the ⚙️ icon at the top right of Today (a dot on it when an update is available), with a back arrow. The **Todo** tab lists every task: today's, then the backlog (moved from Today, which keeps the day's tasks); the to-do lists come next (#128).
- **Simpler Settings, with little text**: **Reminders** has a switch (off by default) for one daily reminder of the trackers with nothing logged today, "X hours before the end of the day" or "at X o'clock", and Allow notifications. **Update** shows the installed version, the last check, Check and Update: releases only, the dev builds choice is gone. **Backup** shows the last backup, the auto backup switch (Android), **Backup now** and **Restore backup** (pick a file); "Your data" merged into it, and "Reset all data" is a small button at the bottom. Diagnostics keeps Send log (#128, #103).
- **Backups outside the app (Android)**: backups go to Documents/Activity Tracker in the phone storage, kept when the app is uninstalled; no folder to choose any more (a folder chosen before is replaced). After a reinstall, Restore backup picks the file there (#128).
- **History instead of restore points**: the last 3 changes are kept automatically ("Mood logged", "Task added: …"), each undone in one tap, and the undo too. No more checkpoints, daily points or "before" points; older restore points go as new changes come (#128).
- **Tracker reminders in Settings**: trackers no longer have a reminder time each; a tracker that had one turns the shared reminder on at the earliest of those hours (#103).- **Calendar week: today stands out, no tracker tint**: the week's days no longer take the background tracker's color, which was confusing; only today is highlighted, outlined and lightly tinted in the accent color, with its date in that color. Activities still to do today show at full opacity (with their dashed border); on the other days they stay faded. The month keeps the background tracker's tint (#130).
- **Calendar week: today stands out, no tracker tint**: the week's days no longer take the background tracker's color, which was confusing; only today is highlighted, outlined and lightly tinted in the accent color, with its date in that color. Activities still to do today show at full opacity (with their dashed border); on the other days they stay faded. The month keeps the background tracker's tint (#130).
- **Activities: quantity only, + and − on Today**: new activities are quantities (Check and Scale are no longer offered; older check and scale activities keep working, their kind shown in the editor). Each one has a **step**, required, 30 min by default; the Sport template is now 30 min a session. On Today, an activity's + adds its step; once something is logged, "− 60 min +" shows the day's total, − takes a step off (and removes the entry below one step), and a tap on the total sets an exact value (#132).
- **Track: edit a past day, clearer week squares, stats of the period shown**: a tap on a tracker's square in the week view, or on a day of its heatmap, opens a small editor for that day: check or uncheck, pick a level or clear it, or − value +. Today and the days back to the tracker's "Retroactive" days can be changed; other days can't be tapped. In the week view, a check is empty or full, a scale shows its level's color (empty when none is set), and a quantity grows stronger toward its daily goal (a small ✓ once reached) or limit (a small ✕ once reached), or is full once logged. The heatmap has Month and Year only, and its stats follow the month or the year shown: total and per day for a quantity, days done for a check, the podium for a scale (#131, #114).

## [1.8.0] - 2026-12-02

### Changed

- **Activities: back to the v1.6.0 list and editor**: the activity editor has its v1.6.0 design again (sections for General, What do you log?, Periodicity and Objective), so activities keep a look of their own. The Activities tab opens on the v1.6.0 list again: one card per activity with its kind, schedule and objective, dragged by its grip to reorder them. The "New activity" button moved from the top right to a block with a dotted border under the list, which also holds the templates; the archived activities follow, faded. The Week view is gone: the tab has the list and the stats. Groups are hidden for now: no group headers, no group list and no group field in the editor (an activity's group is kept in the data) (#124).
- **Activities: Heatmap, Stats and Objectives**: the tab's second panel has a large switch at the top. **Heatmap**: one heatmap per activity, in its color, under its icon and name, in the list's order, then the tasks done; Day / Hour and the period (last 30 days, 3, 6 or 12 months, or a year with data) are shown right above them, without the settings icon. **Stats**: a compact card per activity with the times this week, this month and in total (and the hours for a quantity in minutes or hours), and the current and best streaks. **Objectives**: the progress of each activity that has one. The pickers (an activity, All, a group, one per activity) and the roadmap heatmaps are gone; old heatmap links open the heatmaps with their period and Day / Hour (#125).
- **Clearer heatmap colors, no Less/More legend**: an activity's heatmap counts in steps of its set amount (its default value, else its daily goal): with 30 min, a day up to 30 min is the lightest color, 60 min the next one, and 120 min or more the full color; a check is done or not, a scale takes the level's color. In the Track tab, a scale tracker takes the level's color, a check is done or not, and a quantity grows stronger with the amount, full at its daily goal or limit (or at the highest value of the period without one) (#126).

## [1.7.1] - 2026-12-02

### Changed

- **Track stats**: the Month / Weeks / Year switch of the heatmap is always shown, without the settings icon (#122).

## [1.7.0] - 2026-12-02

### Changed

- **Activity editor in the tracker editor's style**: the emoji slot (type an emoji from the keyboard), the name, the color circle (color wheel) and the type (Check, Quantity, Scale) on top, without the helper texts. Quantity keeps its unit and default value; Scale uses the round level boxes with a name under each, and Reset puts back the mood levels. The schedule stays in sight, on one compact line (with the weekdays under it). The goal, the reminder, the start date, the deadline, the group, "Show in calendar", "Archived" and the description are folded under **Advanced**, with switches; archiving now takes effect on Save (#120).
- **The Activities tab works like the Track tab**: three views, switched by icons or a swipe. **Week**, the default: one row per activity, one square per day, full when done, outlined when planned and missed, faintly outlined when planned today or later, empty otherwise; the arrows go back and ahead. **List**: one block per activity with its icon, its name and ✓ once done today (or its next planned day), dragged by its grip to reorder them (the order is used everywhere); then a dotted "Add" block, then the archived activities, faded. A tap or a long press opens the editor, which comes back to the list. Groups show as a small header above their blocks, still foldable; the group list (rename, delete) shows under them once there is a group. The templates and the helper text are gone. **Stats**: the heatmap, moved from the Calendar: pick an activity by its icon (the first one by default), All, a group or Tasks; the period, Days / Hours and "One per activity" are behind the settings icon. Under it, a card with the times this week, this month and over its lifetime, the current and best streaks, and the objective's progress (#119).
- **The Calendar keeps Week and Month**: its Heatmap tab is gone. Old heatmap links (`calendar?view=heatmap`, `/heatmap`) open the Activities stats with their options (#119).

## [1.6.0] - 2026-12-02

### Added

- **A note for each day**: the calendar's day panel has a note for the day (not tied to an activity or a tracker). Days with a note show a small note icon in the week and the month. Notes are part of backups and imports (#115).

### Changed

- **Calendar rework**: the Calendar has **Week** and **Month** (and Heatmap); the Day view is gone. In the **week**, every tracker is the same placeholder under the day's activities, outlined in its color, with its icon (or its name) and the day's value (the level's emoji, a check or the number); a tap on a day opens its **day panel**; "Today" is now "This week" (and "This month"), and the filter lists activities only. In the **month**, the trackers' dots sit at the bottom of each day, under the activities, on days they were logged; a **tap** selects a day and shows its summary under the month (activities, trackers, note; today by default), and a **long press** opens its day panel. The **day panel** slides up over the calendar: the day's activities as large blocks (a tap edits a done one, logs a planned one; + logs another), then its trackers as rows like in the Track tab (changeable within their retroactive days), then the note. The back button closes it (#115).

- **Icon and name under the tracker circles on Today**: each tracker shows its icon (if it has one) and its name on one line under its circle, the name cut short with "…" when it is too long. "Icon on Today" in the tracker editor now shows only the icon; it is off for every tracker, so they all show both (#109).
- **The Track tab opens on the week**: the views are, from left to right, the trackers, the week (the default) and the stats; a horizontal swipe moves to the next one, and the small switch still works. The trackers are full-width rows: arrows change a scale's level, + and − a quantity, and a check tracker keeps its button. Drag a tracker by its grip (⋮⋮) to reorder them; Today follows the same order. A long press still opens the editor, and saving goes back to the trackers (#111).
- **Tracker stats in their own card**: the stats now sit in a card under the heatmap. A scale shows a **podium** of its three most common levels (fewer when fewer are used) over the week, the month or its lifetime: rounded bars in the level's color, the tallest for the first, with the number of days in a contrasting color and the level's emoji and name above. Check and quantity stats are unchanged (#112).
- **Tracker editor, second round**: Advanced uses **switches** instead of checkboxes. **Paused** replaces Active (off by default; a paused tracker leaves Today and shows faded in the Track tab). "Use tracker color as calendar background" names the tracker that has it now, e.g. "(now: Mood)". "Icon on Today" is now "Show only icon on Today". A new **Retroactive** setting holds how many past days of the tracker can be edited (30 by default). The group and the objective are gone from trackers. A Quantity tracker has a **goal or a limit**, picked with a toggle, and one value; its unit and step are gone and **each tap adds 1** (a tracker that added more per tap, e.g. 250 ml, is now counted in taps: its past entries, goal and limit are divided by its step, so every day keeps its place against the goal). Scale levels are **round boxes** with their color and emoji again, and a **name** under each; Reset puts back the named levels. The color is picked on a **color wheel** (a disc for the hue, a bar from white to black) instead of the phone's picker, also for the activity editor's custom color and its scale options (#110).

## [1.5.0] - 2026-12-01

### Added

- **Trackers in the Calendar**: a tracker shown in the calendar is a small dot next to the day number in the month (the level's color, or the tracker's color, lighter until its daily goal) and a short mark in the week (its icon and "3/8" or "✓"). Trackers are no longer shown as "planned" every day, only on days with a value. The tracker chosen for the **calendar background** tints the whole day with that day's value: the level's color for a scale, the tracker's color once done for a check, and for a quantity a tint that gets stronger toward the daily goal. The tint stays light in both themes and keeps the today border (#101).

### Changed

- **Trackers are their own category**: a tracker is created and edited from the Track tab (its own editor, `track/new` and `track/<id>`), and the activity editor no longer has the "Tracker" checkbox. Old links to a tracker in the activity editor open it in the Track tab (#95).
- **A simpler tracker editor**: icon, name, color and type first, Notion-like, without boxed fields or helper text. Tap the empty slot before the name and type any emoji from the keyboard; the color is the small circle after the name. A Quantity tracker has a unit, a step, and an optional daily **goal** (a check on the tracker once reached) and **limit** (a cross once reached); a daily objective on its total from before becomes its goal or limit. A Scale tracker's levels are a color and an optional emoji, without labels; **Reset** puts back the blue to yellow levels, asking first when they were changed. Everything else is folded under **Advanced**: active, show in calendar, calendar background (one tracker at a time), icon on Today, scale colors, an objective over a period ("at least 5 times a week") and the group. Periodicity and Archive are gone from trackers (#96).
- **New tracker circles on Today**: each tracker is a circle filled with its color (a scale takes the color of the day's level when scale colors are on), wrapping onto more lines instead of scrolling sideways. A check tracker shows a check mark; a quantity shows the day's number, with a small check at the top left once its goal is reached (it keeps counting) or a cross once its limit is; a scale shows the level's emoji, if it has one. The marks are dark on light colors and white on dark ones. Under the circle: the tracker's icon, or its name when it has none or "Icon on Today" is off (#97).
- **A tap toggles a check tracker**: the first tap checks it, the next one unchecks it, and it has at most one entry a day; on a long press, + checks it and − unchecks it. Quantities still add one per tap (#97).
- **Active / Inactive replaces Archive for trackers**: an inactive tracker leaves Today and shows faded at the end of the Track tab; turn it back on from its editor. Trackers archived before are inactive (#95).
- **The Track tab shows trackers as blocks**: one block per active tracker, tinted with its color (or its scale level of the day), with its icon, name and today's value, + and − or a check button, and a small check once its goal or objective is met; then an "Add" block with a dotted border and the inactive trackers, faded. A long press on a block opens its editor. The helper text and the templates are gone, and trackers are no longer listed by group (#98).
- **Week view of the trackers**: a small switch at the top of the Track tab shows the week instead of the blocks: one row per active tracker with a square per day. A check fills its square; a goal or objective fills it as it progresses, with a check once reached; a limit shows green under it, orange at it and red over it; a scale shows the day's level color. The arrows go back to earlier weeks (#99).
- **Heatmap and stats of the trackers in the Track tab**: the third view of the switch. Pick a tracker by its icon (or color) to see the days of the month as a heatmap; the settings icon switches to the weeks of the year (the average per day of each week) or the days of the year, and the arrows go back in time. Below, its stats this week, this month and over its lifetime: the total of a quantity, the most frequent and the average level of a scale, the days done of a check. The Calendar's Heatmap is for activities only now: trackers left its chips, its "All activities" map and its maps per activity (#100).

## [1.4.1] - 2026-11-30

### Fixed

- **Updates on a phone that blocks the app's internet access**: when Android refuses network access to the app (`EPERM`), Settings → Updates now says so and offers **Open app settings**, where Wi-Fi, mobile and background data and the battery mode can be checked; a VPN, firewall or ad-blocking app can also be the cause (#92).

## [1.4.0] - 2026-11-30

### Added

- **Activity roadmap**: the steps toward an activity's long-term goal (Music → learn to read notes, learn a partition). Add them from the activity's page, or link any task to an activity from its panel. The activity page lists them in order (reorder with the arrows) with their progress ("2 / 5 done", also on the Activities list); plan each one for a day like any task. Linked tasks show the activity's icon and color in Today and the backlog. Ticking one does not log the activity. Deleting an activity keeps its tasks, unlinked; archiving it keeps the roadmap (#38).
- **Task heatmap**: Calendar → Heatmap → **Tasks** shows the tasks done per day (how many, on how many days, the most in a day), and with **Hours** at what time of the week they get ticked. Select an activity with a roadmap and its roadmap tasks get a map of their own, in the activity's color, below its heatmap. A task counts on the day it was last ticked; unticking it takes it off. Tasks already ticked keep the time they were ticked, so they show too (#41).
- **Activity groups**: put activities and trackers in groups (Health, Learning, Home…) from the activity's page, where "+ New group…" creates one. The Activities and Track lists show one section per group, with how many activities and entries this week; tap a group to fold it (it stays folded). Manage the groups (add, rename, delete) at the bottom of Activities; deleting a group keeps its activities, without group. The Calendar filter and the heatmap's chips can select a whole group (#43).
- **Automatic backups**: Settings → Backups. In the Android app, choose a folder (phone storage, Downloads, or a cloud folder the system picker offers) and a backup file is written there every day or every week, even when the app is closed; the last 8 are kept. In the browser, which cannot save files on its own, the same schedule is a reminder with a one-tap download. Either way, Settings reminds you when the last backup is old (or there was none), and backup files are normal exports that Import backup restores (#45).
- **Restore points**: Settings → Restore points goes back to an earlier version of your data ("restore yesterday"). The app keeps the data as it was before the first change of each day (every day for a week, then one a week for a month) and before an import, a restore or "Delete all data"; **Create restore point** adds a named checkpoint (the last 10 are kept). Restoring asks to confirm and can be undone. Restore points are compressed and stay on this device, within a fixed size (#44).
- **Diagnostic log**: Settings → Diagnostics keeps a short log on this device of what happens behind the scenes (update checks with what each GitHub host answered, update installs, backups, restore points, reminder scheduling, imports and errors), to help find a problem. **Send log** shares it (Android) or downloads it as a text file (web), with the app version, the platform, the phone model, the time zone and the update channel at the top; it never holds activity names, entries or tasks. **Clear log** empties it. It keeps the last 500 entries (about 200 KB at most) and is not part of the data, the backups or the exports (#88).

### Changed

- **A page that runs into an error** now shows "Something went wrong" with **Try again** instead of stopping the whole app; going to another tab also leaves it behind. The error is written to the diagnostic log (#88).

## [1.3.3] - 2026-11-30

### Fixed

- **Updates when api.github.com is blocked**: some phones, DNS filters or ad-blockers block GitHub's API host. The app now falls back to the public releases feed on github.com (the same site the browser downloads from). If GitHub still cannot be reached, Settings → Updates shows what each host answered and where to check the app's network access (#86).

## [1.3.2] - 2026-11-29

### Fixed

- **Calendar with large or wide fonts**: the view switch shrinks to fit instead of making the page scroll sideways (#83).

## [1.3.1] - 2026-11-29

### Fixed

- **Calendar on small phones**: the Day · Week · Month · Heatmap switch no longer makes the page scroll sideways (#83).

## [1.3.0] - 2026-11-29

### Added

- **Limit goals** for things to reduce ("at most 5 cigarettes a day", "at most 2 coffees"): choose *at least* or *at most* in the activity's Objective. Staying under is the success: the objective shows what is still allowed and turns red with ⚠️ once exceeded, a tracker's circle turns red over its daily limit, streaks count the days within the limit (even with nothing logged), and the heatmap is strongest on days with nothing logged, paler near the limit and red over it. Existing objectives stay *at least* (#36).
- **Subtasks**: split a task into steps (Cleanup → windows, floor…) from its edit panel: add, tick, rename, reorder and delete them (with undo). The task shows its progress ("2/5"); ticking every step ticks the task and unticking one reopens it (can be turned off per task). **Untick all** reuses a list, e.g. groceries (#33).
- **Planned day and due date** in the task panel, each with a date picker and quick choices (Today, Tomorrow, Next week, None). The planned day puts the task in Today; the due date brings it to Today on that day even if not planned. Overdue tasks get a red edge and badge, tasks due today an orange one, in Today and the backlog. They replace the "Plan for today", "Plan for a day" and "Back to backlog" buttons (#34).
- **Weekday × hour heatmap**: Calendar → Heatmap → **Hours** shows when things happen, a grid of weekdays × hours of the day colored by the number of entries (e.g. "mostly Tuesday evenings"), with the busiest hour and day. For all activities, one activity, or one per activity, over the last 12 months or a given year; weeks start on the first day set in Settings, and it fits a phone screen. Entries logged at exactly 00:00 are taken as having no time of day: they are left out and counted below the grid (#42).

### Changed

- **Mood tracker by default, with a calm look**: every new app starts with the Mood tracker, its levels colored from blue (awful) to yellow (great) and without emoji (add one per level in the tracker's settings if you like). A Mood made from the template becomes this tracker when the app opens: its history is kept, and so are colors set on single entries and levels you changed (#68).

### Fixed

- **"Could not reach GitHub"** in Settings → Updates now says why (e.g. "Unable to resolve host") and offers **Download from GitHub**, which opens the latest release in the browser (#81).

## [1.2.1] - 2026-11-29

### Fixed

- The heatmap opens again in the Android app: Calendar → Heatmap showed "An unhandled error has occurred" (#76).

## [1.2.0] - 2026-11-28

### Added

- **Trackers** at the top of Today, for things measured every day (mood, water, cigarettes…): a row of circles with the name below, empty until logged. A tap adds one (or moves a scale such as mood to its next level, back to empty after the last); a long press shows **+**, **−** and **⚙** (edit). The **+** circle at the end adds a tracker; any activity can become one with the new "Tracker" option. Trackers no longer appear in the day's list (#35).
- **Backlog** of tasks without a day: add tasks to it, sorted by due date ("due in 3 days" stands out), and plan them for today or another day; a task planned today can go back to the backlog. On phones it is a tab next to Today ("Backlog (4)"), on wide screens the right column (#32).
- **Dev builds**: every change merged to `main` is published within minutes as a release-signed Android APK (a GitHub pre-release such as `1.1.1-dev.42`), installable over the current version (#59).
- **Updates from inside the Android app**: it checks GitHub when it starts (at most every 6 hours) and shows "Update available"; one tap downloads the new version and opens Android's installer. Settings → Updates shows the installed version, "Check now" and the channel: releases only, or every change (dev builds) (#60).
- **Today is one list for the day**: tasks planned or due today, overdue tasks (in red) and unfinished tasks from earlier days ("since Tue 24 Nov"), then the activities planned today with their reminder time. Type a task and press Enter to add it; tick, rename or delete it (with undo). Tapping an activity's round button logs it ("2/8" for several times a day, a mini picker for Quantity and Scale); tapping again unticks a done check-in. Other activities, objectives and today's log moved to the folded "More for today" section (#31).

### Changed

- **Tabs: Today · Calendar · Track · Activities · Settings.** The heatmap is now a view of Calendar (Day / Week / Month / Heatmap; old `/heatmap` links still work). The new **Track** tab lists the trackers, with the Mood and Water templates; Activities only lists the activities you plan. Editing a tracker from Today goes back to Today (#67).
- **More room on screen**: no more "Activity Tracker" bar. Today's title is the short date ("27 Nov"); tabs stay at the bottom on phones and move to a rail on the left on wider screens (#66).
- **Data format v2** to store tasks. Your data is upgraded automatically the first time v1.2 opens, and backups from v1.0 and v1.1 still import. Backups made with v1.2 need v1.2 or later to import (#30).

### Fixed

- The Android app can reach GitHub to check for updates: release builds lacked the Internet permission ("Could not reach GitHub") (#63).

## [1.1.0] - 2026-11-26

### Added

- **Android app** (.NET MAUI Blazor Hybrid) with the same screens as the web app: data stored in the app, backups exported through the Android share sheet, imported with the file picker, Android notifications (#19).
- **Android APK on every release**, signed with the same release key so new versions install over the previous one and keep your data; update notifications with Obtainium (#21, #28).
- **Reminders**: a time per planned activity; if it is not done by then, a notification (when allowed) and an in-app message, once per day. Settings lists the reminders and asks for notification permission. On Android they arrive even when the app is closed (an alarm wakes the app; set again after a reboot, an update or a time zone change; can be a few minutes late while the phone is idle). On the web they work while the app is open (#20).
- **Times per day** for planned activities (e.g. water 8× a day): each tap counts, tiles and the planned list show "3 / 8", the day is done (and the streak continues) only once the target is reached. The month view groups repeated entries into one badge with a count.
- **Hide from calendar** option per activity. Hidden activities still appear on Today, in the heatmap and when explicitly selected in the calendar filter.

### Changed

- Heatmap days take the color of the last entry of the day, including its custom color, instead of the option closest to the day's average score.

### Fixed

- Time fields (reminder time, entry time) no longer snap back to their previous value in the browser (#9).

## [1.0.0] - 2026-11-16

### Added

- Activities with a name, emoji logo, color and one of three kinds: **Check** (done / not done), **Quantity** (value + unit) and **Scale** (options with their own icon, color and score, e.g. mood).
- Templates: music practice, sport, reading, mood, meditation, water.
- Periodicity: anytime, daily, selected weekdays, every N days, monthly; start date and optional deadline.
- Objectives per day / week / month / year / total-until-deadline, counted in times or summed values, with progress bars.
- Quick add from the Today page: one tap for Check activities, value or option picker for the others, with Undo.
- Per-entry custom icon and color overriding the option or activity defaults.
- Calendar with day, week and month views, activity filter and "planned but not done" markers.
- GitHub-style heatmap for all activities, one activity, or one per activity, with streaks and totals.
- Settings: first day of the week, JSON export / import, delete all data.
- Installable offline PWA; data stored locally in the browser.
- Unit tests (xUnit), component tests (bUnit), end-to-end tests (Playwright), `scripts/validate.ps1`, CI and release pipelines with GitHub Pages deployment.

[Unreleased]: ../../compare/v1.0.0...HEAD
[1.0.0]: ../../releases/tag/v1.0.0
