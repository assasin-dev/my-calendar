const { app, BrowserWindow, Tray, Menu, ipcMain, nativeImage } = require("electron");
const path = require("path");

const startHidden = process.argv.includes("--hidden");
const iconPath = path.join(__dirname, "build", "icon.png");
// A portable exe unpacks to a temp folder each run, so "start with Windows" must point at the real file.
const exePath = process.env.PORTABLE_EXECUTABLE_FILE || process.execPath;
const loginOpts = { path: exePath, args: ["--hidden"] };

let win = null, tray = null, quitting = false;

function createWindow() {
  win = new BrowserWindow({
    width: 1280, height: 820, minWidth: 700, minHeight: 500,
    title: "My Calendar", icon: iconPath, autoHideMenuBar: true, show: !startHidden,
    webPreferences: {
      preload: path.join(__dirname, "preload.js"),
      contextIsolation: true,
      backgroundThrottling: false,                 // keep the reminder timer accurate while hidden
      autoplayPolicy: "no-user-gesture-required",  // let the alarm sound play without a click
    },
  });
  win.setMenuBarVisibility(false);
  win.loadFile("index.html");
  // Closing the window hides it to the tray so reminders keep working.
  win.on("close", (e) => { if (!quitting) { e.preventDefault(); win.hide(); } });
}

function showWindow() {
  if (!win) return;
  win.show(); if (win.isMinimized()) win.restore(); win.focus();
}

if (!app.requestSingleInstanceLock()) {
  app.quit();
} else {
  app.on("second-instance", showWindow);
  app.setAppUserModelId("com.mycalendar.app");   // needed for Windows toast notifications
  app.whenReady().then(() => {
    createWindow();
    tray = new Tray(nativeImage.createFromPath(iconPath).resize({ width: 16, height: 16 }));
    tray.setToolTip("My Calendar");
    tray.setContextMenu(Menu.buildFromTemplate([
      { label: "Open Calendar", click: showWindow },
      { type: "separator" },
      { label: "Quit (stops reminders)", click: () => { quitting = true; app.quit(); } },
    ]));
    tray.on("click", showWindow);
  });
  app.on("before-quit", () => { quitting = true; });
  app.on("window-all-closed", () => {});         // stay alive in the tray
}

ipcMain.on("attention", () => {                  // alarm fired: pop the window to the front
  if (!win) return;
  showWindow();
  win.setAlwaysOnTop(true);
  win.flashFrame(true);
  setTimeout(() => { if (win) win.setAlwaysOnTop(false); }, 1500);
});
ipcMain.handle("autostart:get", () => app.getLoginItemSettings(loginOpts).openAtLogin);
ipcMain.handle("autostart:set", (_e, on) => {
  app.setLoginItemSettings({ openAtLogin: !!on, ...loginOpts });
  return app.getLoginItemSettings(loginOpts).openAtLogin;
});
