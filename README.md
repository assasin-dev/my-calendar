# My Calendar

An offline, to-do style calendar for Windows. Each day shows its tasks; tick them done or not done, add checkpoints, and get alarm or Windows-notification reminders.

## Features
- Profiles (e.g. Personal, Business): add, rename and remove them, view one or all; reminders fire for every profile
- Month, Week and Day views — no time grid, just the date, the weekday and the day's task list
- Tasks with optional checkpoints and per-day done / not done (repeating tasks are tracked per day)
- Repeats: daily, weekdays, weekly, monthly, yearly, custom interval (e.g. every 14 days) and specific days of the month (e.g. 15th and 16th), with an optional end date
- Reminders: looping alarm with snooze and "Mark done", or a Windows notification
- Runs in the system tray so reminders keep firing after you close the window; optional "Start with Windows"
- Fully offline; data stays on your PC (export / import JSON backup in Settings)

## Run from source
```
npm install
npm start
```

## Build the Windows app
```
npm run build
```
The installer is written to `dist/`.

## Keyboard shortcuts
`a` / `c` add task · `t` today · `m` `w` `d` switch view · `←` `→` previous / next
