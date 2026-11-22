// Exercise the real app lifecycle and native tray callbacks without a desktop.
const { app, BrowserWindow, nativeImage, session } = require("electron");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const os = require("node:os");
const path = require("node:path");
const { normalizeOverlay } = require("../electron/overlay/settings.cjs");
app.commandLine.appendSwitch("ozone-platform", "headless");
app.commandLine.appendSwitch("disable-gpu");
const directory = fs.mkdtempSync(path.join(os.tmpdir(), "sc-tray-smoke-"));
app.setPath("userData", directory);
let controller;
const trayModule = require("../electron/tray.cjs");
const createAppTray = trayModule.createAppTray;
trayModule.createAppTray = (...args) => {
  controller = createAppTray(...args);
  return controller;
};
const deadline = setTimeout(() => {
  console.error("Tray smoke timed out");
  app.exit(1);
}, 20000);
const wait = async (check) => {
  const start = Date.now();
  while (!(await check())) {
    if (Date.now() - start > 6000) throw Error("Timed out waiting for app");
    await new Promise((resolve) => setTimeout(resolve, 50));
  }
};

(async () => {
  await app.whenReady();
  session.defaultSession.webRequest.onBeforeRequest(
    { urls: ["http://*/*", "https://*/*"] },
    (_, callback) => callback({ cancel: true }),
  );
  require("../electron/main.cjs");
  await wait(() => controller && BrowserWindow.getAllWindows().length === 2);
  await wait(() =>
    BrowserWindow.getAllWindows().every(
      (window) =>
        window.webContents.getURL() && !window.webContents.isLoading(),
    ),
  );
  const main = BrowserWindow.getAllWindows().find(
    (window) => !window.webContents.getURL().includes("overlay=1"),
  );
  const overlay = BrowserWindow.getAllWindows().find(
    (window) => window !== main,
  );
  await wait(() => overlay.isVisible());
  assert.equal(main.isVisible(), false, "Startup must stay in the tray");
  assert.equal(main.webContents.getBackgroundThrottling(), false);
  assert.equal(normalizeOverlay().enabled, true);
  assert.equal(normalizeOverlay({ enabled: false }).enabled, false);
  assert.equal(
    nativeImage
      .createFromPath(path.join(__dirname, "../assets/tray-icon.png"))
      .isEmpty(),
    false,
  );
  assert.deepEqual(
    controller.menu.items
      .filter((item) => item.type !== "separator")
      .map((item) => item.label),
    ["Show main window", "Quit SC Trade Finder"],
  );

  controller.tray.emit("click");
  assert.equal(main.isVisible(), true);
  controller.tray.emit("click");
  assert.equal(main.isVisible(), false);
  controller.menu.items[0].click();
  assert.equal(main.isVisible(), true);
  main.close();
  assert.equal(main.isDestroyed(), false, "Close must hide the main window");
  assert.equal(main.isVisible(), false);
  assert.equal(overlay.isVisible(), true);
  controller.tray.emit("click");
  assert.equal(main.isVisible(), true, "A closed window must be reopenable");
  main.minimize();
  // Headless Electron does not implement minimizing on every platform.
  if (main.isMinimized()) {
    controller.tray.emit("click");
    assert.equal(main.isMinimized(), false);
    assert.equal(main.isVisible(), true);
  }
  // Verify the title-bar IPC close path as well as native window close.
  await main.webContents.executeJavaScript(`window.desktop.action("close")`);
  await wait(() => !main.isVisible());
  assert.equal(overlay.isVisible(), true);
  controller.menu.items[0].click();
  // Hidden companion data must still reach the visible overlay.
  main.hide();
  await main.webContents.executeJavaScript(`window.desktop.publishOverlayData({
    route: null, cargo: 321, budget: 1000, fetchedAt: null,
    gameLog: { status: "error", error: "Tray smoke update", session: "unknown" }
  })`);
  await wait(() =>
    overlay.webContents.executeJavaScript(
      `document.body.textContent.includes("Tray smoke update")`,
    ),
  );
  app.on("will-quit", () => {
    try {
      assert.equal(main.isDestroyed(), true);
      assert.equal(overlay.isDestroyed(), true);
      assert.equal(controller.tray.isDestroyed(), true);
      clearTimeout(deadline);
      fs.rmSync(directory, { recursive: true, force: true });
      console.log(
        "TRAY SMOKE PASS: hidden startup, default overlay, icon, menu, click toggle, close to tray, restore, hidden data updates, full quit",
      );
    } catch (error) {
      console.error(error);
      app.exit(1);
    }
  });
  controller.menu.items[2].click();
})().catch((error) => {
  console.error(error);
  clearTimeout(deadline);
  fs.rmSync(directory, { recursive: true, force: true });
  app.exit(1);
});
