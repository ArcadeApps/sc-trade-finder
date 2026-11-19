const {
  app,
  BrowserWindow,
  globalShortcut,
  ipcMain,
  shell,
  dialog,
} = require("electron");
const path = require("node:path");
const fs = require("node:fs/promises");
const { GameLogWatcher } = require("./game-log.cjs");
let logWatcher;
let logPath = "";
let win,
  passthrough = false;
app.whenReady().then(async () => {
  const settingsPath = path.join(app.getPath("userData"), "settings.json");
  try {
    const settings = JSON.parse(await fs.readFile(settingsPath, "utf8"));
    if (typeof settings.gameLogPath === "string")
      logPath = settings.gameLogPath;
  } catch (error) {
    if (error.code !== "ENOENT")
      console.error("Could not read log settings:", error.message);
  }
  logWatcher = new GameLogWatcher((state) => {
    if (win && !win.isDestroyed())
      win.webContents.send("game-log-state", state);
  });
  ipcMain.handle("game-log-state", () => logWatcher.snapshot());
  ipcMain.handle("game-log-browse", async () => {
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
  ipcMain.handle("game-log-save", async (_, value) => {
    if (
      typeof value !== "string" ||
      value.length > 4096 ||
      value.includes("\0")
    )
      throw new Error("Invalid log path.");
    const next = value.trim();
    if (next && !path.isAbsolute(next))
      throw new Error("Enter an absolute Linux path to Game.log.");
    await fs.writeFile(
      settingsPath + ".tmp",
      JSON.stringify({ gameLogPath: next }),
      { mode: 0o600 },
    );
    await fs.rename(settingsPath + ".tmp", settingsPath);
    logPath = next;
    logWatcher.start(logPath);
    return logWatcher.snapshot();
  });
  logWatcher.start(logPath);
  win = new BrowserWindow({
    width: 1180,
    height: 830,
    minWidth: 640,
    minHeight: 520,
    transparent: true,
    frame: false,
    backgroundColor: "#00000000",
    alwaysOnTop: true,
    webPreferences: {
      preload: path.join(__dirname, "preload.cjs"),
      contextIsolation: true,
      nodeIntegration: false,
      sandbox: true,
    },
  });
  win.loadFile(path.join(__dirname, "../dist/index.html"));
  win.webContents.setWindowOpenHandler(() => ({ action: "deny" }));
  win.webContents.on("will-navigate", (e) => e.preventDefault());
  globalShortcut.register("CommandOrControl+Shift+Space", () =>
    win.isVisible() ? win.hide() : win.show(),
  );
  globalShortcut.register("CommandOrControl+Shift+X", () => {
    passthrough = !passthrough;
    win.setIgnoreMouseEvents(passthrough, { forward: true });
    win.webContents.send("passthrough", passthrough);
  });
  ipcMain.on("window-action", (_, action) => {
    if (action === "close") win.close();
    if (action === "minimize") win.minimize();
    if (action === "compact") win.setSize(640, 630);
    if (action === "expand") win.setSize(1180, 830);
    if (action === "uex") shell.openExternal("https://uexcorp.space");
  });
});
app.on("will-quit", () => {
  logWatcher?.stop();
  globalShortcut.unregisterAll();
});
app.on("window-all-closed", () => app.quit());
