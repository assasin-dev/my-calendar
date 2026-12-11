# My Calendar

An offline, to-do style calendar for Windows. Each day shows its tasks; tick them done or not done, add checkpoints, and get alarm or Windows-notification reminders.

The installer is under 300 KB: the app uses the Microsoft Edge WebView2 Runtime that is already part of Windows 11 and up-to-date Windows 10.

## Features
- Profiles (e.g. Personal, Business): add, rename and remove them, view one or all; reminders fire for every profile
- Month, Week and Day views — no time grid, just the date, the weekday and the day's task list
- Tasks with optional checkpoints and per-day done / not done (repeating tasks are tracked per day)
- Repeats: daily, weekdays, weekly, monthly, yearly, custom interval (e.g. every 14 days) and specific days of the month (e.g. 15th and 16th), with an optional end date
- Reminders: looping alarm with snooze and "Mark done", or a Windows notification
- Runs in the system tray so reminders keep firing after you close the window; optional "Start with Windows"
- Fully offline; data stays on your PC (export / import JSON backup in Settings)

## Upgrading from 1.1.0 or earlier
Quit the old app (tray icon → Quit), then run the new installer. Your tasks are copied over the first time the new app starts, and the installer offers to remove the old version.

## Build
Needs Windows and [NSIS](https://nsis.sourceforge.io).
```
powershell -ExecutionPolicy Bypass -File build.ps1
```
The installer is written to `dist-lite/`. The version number is in `VERSION`.

- `index.html` — the whole calendar
- `src/App.cs` — the window, tray icon, notifications and "Start with Windows"
- `installer.nsi` — the installer

## Keyboard shortcuts
`a` / `c` add task · `t` today · `m` `w` `d` switch view · `←` `→` previous / next
