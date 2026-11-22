const {
  app,
  BrowserWindow,
  globalShortcut,
  ipcMain,
  shell,
  dialog,
  screen,
} = require("electron");
// Electron defaults to native Wayland, where setBounds and always-on-top are
// unsupported. Use XWayland for the overlay's placement and stacking controls.
// Keep explicit backends (including headless tests) intact.
if (
  process.platform === "linux" &&
  process.env.DISPLAY &&
  app.commandLine.getSwitchValue("ozone-platform") !== "headless" &&
  !process.argv.some((argument) => /^--ozone-platform(?:=|$)/.test(argument))
) {
  // Ozone is selected before this entry point runs. Changing the switch here
  // only changes its reported value, not the active window-system backend.
  if (app.commandLine.getSwitchValue("ozone-platform") !== "x11") {
    app.relaunch({ args: [...process.argv.slice(1), "--ozone-platform=x11"] });
    app.exit(0);
    return;
  }
}
const path = require("node:path");
const fs = require("node:fs/promises");
const { GameLogWatcher } = require("./game-log/watcher.cjs");
let logWatcher;
let logPath = "";
let win, overlayWin;
let tray;
let quitting = false;
const { createAppTray } = require("./tray.cjs");
const { normalizeOverlay } = require("./overlay/settings.cjs");
app.whenReady().then(async () => {
  const settingsPath = path.join(app.getPath("userData"), "settings.json");
  let settings = {};
  let overlaySettings = normalizeOverlay();
  let overlayData = null;
  let overlayVisible = true;
  // Serialize writes so concurrent IPC saves cannot overwrite each other.
  // Rename a complete temporary file to keep the previous settings on failure.
  let saving = Promise.resolve();
  function saveSettings(patch) {
    const operation = saving.then(async () => {
      const next = { ...settings, ...patch };
      await fs.writeFile(settingsPath + ".tmp", JSON.stringify(next), {
        mode: 0o600,
      });
      await fs.rename(settingsPath + ".tmp", settingsPath);
      settings = next;
    });
    saving = operation.catch(() => {});
    return operation;
  }
  try {
    settings = JSON.parse(await fs.readFile(settingsPath, "utf8"));
    overlaySettings = normalizeOverlay(settings.overlay);
    if (typeof settings.gameLogPath === "string")
      logPath = settings.gameLogPath;
  } catch (error) {
    if (error.code !== "ENOENT")
      console.error("Could not read log settings:", error.message);
  }
  const overlayState = () => ({
    settings: overlaySettings,
    displays: screen.getAllDisplays().map((display) => ({
      id: String(display.id),
      label: display.label || `Display ${display.id}`,
      width: display.bounds.width,
      height: display.bounds.height,
      primary: display.id === screen.getPrimaryDisplay().id,
    })),
  });
  function broadcastOverlay() {
    for (const window of [win, overlayWin]) {
      if (window && !window.isDestroyed())
        window.webContents.send("overlay-state", overlayState());
    }
  }
  function overlayDisplay() {
    return (
      screen
        .getAllDisplays()
        .find((d) => String(d.id) === overlaySettings.displayId) ||
      screen.getPrimaryDisplay()
    );
  }
  function applyOverlay() {
    if (!overlayWin || overlayWin.isDestroyed()) return;
    const display = overlayDisplay();
    overlayWin.setIgnoreMouseEvents(overlaySettings.clickThrough, {
      forward: true,
    });
    if (overlaySettings.enabled && overlayVisible) overlayWin.showInactive();
    else overlayWin.hide();
    // Apply placement after mapping too, so the window manager's initial
    // placement cannot override the monitor chosen in settings.
    overlayWin.setBounds(display.bounds);
    overlayWin.setAlwaysOnTop(true);
    if (overlayWin.isVisible()) overlayWin.moveTop();
    broadcastOverlay();
  }
  ipcMain.handle("overlay-state", () => overlayState());
  ipcMain.handle("overlay-save", async (event, value) => {
    if (event.sender !== win.webContents)
      throw new Error("Settings can only be changed in the companion.");
    const next = normalizeOverlay(value);
    await saveSettings({ overlay: next });
    overlaySettings = next;
    overlayVisible = true;
    applyOverlay();
    return overlayState();
  });
  ipcMain.on("overlay-data", (event, value) => {
    if (event.sender !== win.webContents) return;
    overlayData = value;
    if (overlayWin && !overlayWin.isDestroyed())
      overlayWin.webContents.send("overlay-data", value);
  });
  ipcMain.handle("overlay-data", () => overlayData);
  for (const event of [
    "display-added",
    "display-removed",
    "display-metrics-changed",
  ])
    screen.on(event, applyOverlay);
  logWatcher = new GameLogWatcher((state) => {
    if (win && !win.isDestroyed())
      win.webContents.send("game-log-state", state);
  });
  ipcMain.handle("game-log-state", () => logWatcher.snapshot());
  ipcMain.handle("game-log-browse", async (event) => {
    if (event.sender !== win.webContents)
      throw new Error("Use the companion to choose a log.");
    const result = await dialog.showOpenDialog(win, {
      title: "Choose Star Citizen Game.log",
      properties: ["openFile"],
      filters: [
        { name: "Game logs", extensions: ["log"] },
        { name: "All files", extensions: ["*"] },
      ],
    });
    return result.canceled ? null : result.filePaths[0];
  });
  ipcMain.handle("game-log-save", async (event, value) => {
    if (event.sender !== win.webContents)
      throw new Error("Use the companion to change the log path.");
    if (
      typeof value !== "string" ||
      value.length > 4096 ||
      value.includes("\0")
    )
      throw new Error("Invalid log path.");
    const next = value.trim();
    if (next && !path.isAbsolute(next))
      throw new Error("Enter an absolute Linux path to Game.log.");
    await saveSettings({ gameLogPath: next });
    logPath = next;
    logWatcher.start(logPath);
    return logWatcher.snapshot();
  });
  logWatcher.start(logPath);
  win = new BrowserWindow({
    show: false,
    width: 1180,
    height: 830,
    minWidth: 640,
    minHeight: 520,
    transparent: true,
    frame: false,
    backgroundColor: "#00000000",
    webPreferences: {
      preload: path.join(__dirname, "preload.cjs"),
      contextIsolation: true,
      nodeIntegration: false,
      sandbox: true,
      // The hidden companion still supplies market refreshes and overlay data.
      backgroundThrottling: false,
    },
  });
  ({ tray } = createAppTray(win));
  win.on("close", (event) => {
    if (quitting) return;
    event.preventDefault();
    win.hide();
  });
  overlayWin = new BrowserWindow({
    ...overlayDisplay().bounds,
    show: false,
    transparent: true,
    frame: false,
    backgroundColor: "#00000000",
    alwaysOnTop: true,
    skipTaskbar: true,
    resizable: false,
    // On Linux this creates an unmanaged X11 overlay. KWin places managed
    // ABOVE windows below the active fullscreen game, regardless of moveTop().
    // The overlay only displays widgets and never needs keyboard focus.
    focusable: process.platform !== "linux",
    hasShadow: false,
    webPreferences: {
      preload: path.join(__dirname, "preload.cjs"),
      contextIsolation: true,
      nodeIntegration: false,
      sandbox: true,
    },
  });
  overlayWin.webContents.setWindowOpenHandler(() => ({ action: "deny" }));
  overlayWin.webContents.on("will-navigate", (e) => e.preventDefault());
  overlayWin.once("ready-to-show", applyOverlay);
  overlayWin.loadFile(path.join(__dirname, "../dist/index.html"), {
    query: { overlay: "1" },
  });
  win.on("closed", () => {
    if (overlayWin && !overlayWin.isDestroyed()) overlayWin.destroy();
  });
  win.loadFile(path.join(__dirname, "../dist/index.html"));
  win.webContents.setWindowOpenHandler(() => ({ action: "deny" }));
  win.webContents.on("will-navigate", (e) => e.preventDefault());
  globalShortcut.register("CommandOrControl+Shift+Space", () => {
    overlayVisible = !overlayVisible;
    applyOverlay();
  });
  globalShortcut.register("CommandOrControl+Shift+X", () => {
    overlaySettings = {
      ...overlaySettings,
      clickThrough: !overlaySettings.clickThrough,
    };
    applyOverlay();
  });
  ipcMain.on("window-action", (event, action) => {
    if (event.sender !== win.webContents) return;
    if (action === "close") win.close();
    if (action === "minimize") win.minimize();
    if (action === "compact") win.setSize(640, 630);
    if (action === "expand") win.setSize(1180, 830);
    if (action === "uex") shell.openExternal("https://uexcorp.space");
  });
});
app.on("before-quit", () => {
  quitting = true;
});
app.on("will-quit", () => {
  logWatcher?.stop();
  globalShortcut.unregisterAll();
  tray?.destroy();
});
app.on("window-all-closed", () => app.quit());
