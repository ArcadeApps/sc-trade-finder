// Test the real sandboxed settings UI and separate overlay without network data.
const { app, BrowserWindow, screen } = require("electron");
const assert = require("node:assert/strict");
const fs = require("node:fs/promises");
const path = require("node:path");
const os = require("node:os");
const { normalizeOverlay } = require("../electron/overlay/settings.cjs");
const live = process.argv.includes("--live");
if (!live) app.commandLine.appendSwitch("ozone-platform", "headless");
app.commandLine.appendSwitch("disable-gpu");
const deadline = setTimeout(() => {
  console.error("Overlay smoke timed out");
  app.exit(1);
}, 25000);
const wait = async (fn) => {
  const start = Date.now();
  while (!(await fn())) {
    if (Date.now() - start > 6000) throw Error("Timed out waiting for overlay");
    await new Promise((resolve) => setTimeout(resolve, 50));
  }
};
(async () => {
  const directory = await fs.mkdtemp(
    path.join(os.tmpdir(), "sc-overlay-smoke-"),
  );
  app.setPath("userData", directory);
  const settingsPath = path.join(directory, "settings.json");
  const initial = normalizeOverlay({
    enabled: true,
    opacity: 65,
    widgets: {
      cargo: { enabled: true, anchor: "BottomRight", marginX: 24, marginY: 32 },
    },
  });
  await fs.writeFile(
    settingsPath,
    JSON.stringify({ gameLogPath: "", overlay: initial }),
  );
  const windows = [];
  app.on("browser-window-created", (_, win) => {
    windows.push(win);
    win.webContents.once("did-finish-load", async () => {
      if (new URL(win.webContents.getURL()).searchParams.has("overlay")) return;
      try {
        await wait(() =>
          windows
            .find((item) => item.webContents.getURL().includes("overlay=1"))
            ?.isVisible(),
        );
        const overlay = windows.find((item) => item !== win);
        assert.equal(BrowserWindow.getAllWindows().length, 2);
        await wait(
          () =>
            JSON.stringify(overlay.getBounds()) ===
            JSON.stringify(screen.getPrimaryDisplay().bounds),
        );
        await wait(() =>
          overlay.webContents.executeJavaScript(
            `document.querySelector('[data-widget="cargo"]')?.textContent.includes('120 SCU')`,
          ),
        );
        if (live) {
          assert.equal(app.commandLine.getSwitchValue("ozone-platform"), "x11");
          // Exercise actual compositor placement, rather than headless's one
          // virtual screen, while the companion stays on the primary monitor.
          for (const display of screen.getAllDisplays()) {
            await win.webContents.executeJavaScript(`(async () => {
              const state = await window.desktop.getOverlayState();
              await window.desktop.saveOverlaySettings({ ...state.settings, displayId: ${JSON.stringify(String(display.id))} });
            })()`);
            await wait(
              () =>
                JSON.stringify(overlay.getBounds()) ===
                JSON.stringify(display.bounds),
            );
            assert.equal(overlay.isAlwaysOnTop(), true);
            console.log(
              `Monitor placement verified: ${display.label}, ${JSON.stringify(overlay.getBounds())}`,
            );
          }
          // A managed ABOVE window loses to KWin's active fullscreen layer.
          // Check root-level X11 stacking, which also includes our unmanaged
          // overlay (unlike _NET_CLIENT_LIST_STACKING).
          const { execFileSync } = require("node:child_process");
          const xid = overlay.getNativeWindowHandle().readUInt32LE(0);
          assert.equal(overlay.isFocusable(), false);
          const other = new BrowserWindow({
            x: overlay.getBounds().x + 50,
            y: overlay.getBounds().y + 50,
            width: 200,
            height: 120,
            show: true,
          });
          try {
            const otherId = other.getNativeWindowHandle().readUInt32LE(0);
            const aboveOther = () => {
              const result = execFileSync(
                "python3",
                [
                  path.join(__dirname, "x11-stacking.py"),
                  String(xid),
                  String(otherId),
                ],
                { encoding: "utf8" },
              );
              return JSON.parse(result).above;
            };
            other.show();
            other.focus();
            await wait(aboveOther);
            other.setFullScreen(true);
            await wait(() => other.isFullScreen());
            other.focus();
            const fullscreenAbove = () => {
              const active = execFileSync(
                "xprop",
                ["-root", "_NET_ACTIVE_WINDOW"],
                {
                  encoding: "utf8",
                },
              );
              const state = execFileSync(
                "xprop",
                ["-id", String(otherId), "_NET_WM_STATE"],
                {
                  encoding: "utf8",
                },
              );
              return (
                Number.parseInt(active.match(/0x[0-9a-f]+/)?.[0], 16) ===
                  otherId &&
                state.includes("_NET_WM_STATE_FULLSCREEN") &&
                aboveOther()
              );
            };
            await wait(fullscreenAbove);
            // Reassert game focus/stacking, then test the overlay after remapping
            // and after click-through is disabled as well.
            for (const clickThrough of [true, false]) {
              await win.webContents.executeJavaScript(`(async () => {
                const state = await window.desktop.getOverlayState();
                await window.desktop.saveOverlaySettings({ ...state.settings, enabled: false });
                await window.desktop.saveOverlaySettings({ ...state.settings, enabled: true, clickThrough: ${clickThrough} });
              })()`);
              other.focus();
              other.moveTop();
              await wait(fullscreenAbove);
            }
            console.log(
              "X11 stacking above normal and focused fullscreen windows verified, including remapping and click-through toggle",
            );
          } finally {
            other.destroy();
          }
          await win.webContents.executeJavaScript(
            `window.desktop.saveOverlaySettings(${JSON.stringify(initial)})`,
          );
        }
        const restored = await win.webContents.executeJavaScript(
          `window.desktop.getOverlayState()`,
        );
        assert.deepEqual(restored.settings, initial);
        await win.webContents.executeJavaScript(`(async () => {
          const wait = async (fn) => { const start = Date.now(); while (!fn()) { if (Date.now() - start > 5000) throw Error(document.body.innerText); await new Promise(r => setTimeout(r, 50)); } };
          document.querySelector('button[title="Settings"]').click();
          await wait(() => document.querySelector('#overlay-tab'));
          document.querySelector('#overlay-tab').click();
          await wait(() => document.querySelector('#overlay-display') && !document.querySelector('.overlay-fields').disabled);
          if (document.querySelector('#overlay-opacity').value !== '65') throw Error('Saved opacity missing');
          const input = document.querySelector('#overlay-opacity');
          Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(input, '75');
          input.dispatchEvent(new Event('input', { bubbles: true }));
          await new Promise(r => setTimeout(r, 50));
          const anchor = document.querySelector('#widget-anchor');
          Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype, 'value').set.call(anchor, 'CenterRight');
          anchor.dispatchEvent(new Event('change', { bubbles: true }));
          await new Promise(r => setTimeout(r, 50));
          const margin = document.querySelector('#widget-margin-x');
          Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(margin, '48');
          margin.dispatchEvent(new Event('input', { bubbles: true }));
          await new Promise(r => setTimeout(r, 50));
          document.querySelector('#overlay-panel form').requestSubmit();
          await wait(() => document.querySelector('#overlay-panel [role="status"]'));
        })()`);
        const saved = JSON.parse(await fs.readFile(settingsPath, "utf8"));
        assert.equal(saved.overlay.opacity, 75);
        assert.equal(saved.overlay.widgets.route.anchor, "CenterRight");
        assert.equal(saved.overlay.widgets.route.marginX, 48);
        assert.equal(saved.gameLogPath, "");
        await wait(() =>
          overlay.webContents.executeJavaScript(
            `document.querySelector('[data-widget="cargo"]').style.opacity === '0.75'`,
          ),
        );
        await win.webContents.executeJavaScript(`(async () => {
          const state = await window.desktop.getOverlayState();
          await Promise.all([
            window.desktop.saveGameLogPath(''),
            window.desktop.saveOverlaySettings({ ...state.settings, displayId: '-999999', widgets: { ...state.settings.widgets, location: { ...state.settings.widgets.location, enabled: false } } })
          ]);
        })()`);
        await wait(
          () =>
            JSON.stringify(overlay.getBounds()) ===
            JSON.stringify(screen.getPrimaryDisplay().bounds),
        );
        await wait(() =>
          overlay.webContents.executeJavaScript(
            `!document.querySelector('[data-widget="location"]')`,
          ),
        );
        const merged = JSON.parse(await fs.readFile(settingsPath, "utf8"));
        assert.equal(merged.overlay.displayId, "-999999");
        assert.equal(merged.gameLogPath, "");
        await win.webContents.executeJavaScript(`(async () => {
          document.querySelector('.settings-page .page-heading button').click();
          await new Promise(r => setTimeout(r, 50));
          const input = document.querySelector('#cargo');
          Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(input, '240');
          input.dispatchEvent(new Event('input', { bubbles: true }));
        })()`);
        await wait(() =>
          overlay.webContents.executeJavaScript(
            `document.querySelector('[data-widget="cargo"]').textContent.includes('240 SCU')`,
          ),
        );
        // Check every anchor against real DOM bounds, including margins and
        // widgets whose live content changes their height.
        for (const anchor of [
          "TopLeft",
          "TopCenter",
          "TopRight",
          "CenterLeft",
          "Center",
          "CenterRight",
          "BottomLeft",
          "BottomCenter",
          "BottomRight",
        ]) {
          await win.webContents.executeJavaScript(`(async () => {
            const state = await window.desktop.getOverlayState();
            await window.desktop.saveOverlaySettings({ ...state.settings, widgets: { ...state.settings.widgets, cargo: { enabled: true, anchor: '${anchor}', marginX: 24, marginY: 32 } } });
          })()`);
          await wait(() =>
            overlay.webContents.executeJavaScript(`(() => {
            const bounds = document.querySelector('[data-widget="cargo"]').getBoundingClientRect();
            const anchor = '${anchor}';
            const x = anchor.endsWith('Left') ? 24 : anchor.endsWith('Right') ? innerWidth - 24 - bounds.width : (innerWidth - bounds.width) / 2 + 24;
            const y = anchor.startsWith('Top') ? 32 : anchor.startsWith('Bottom') ? innerHeight - 32 - bounds.height : (innerHeight - bounds.height) / 2 + 32;
            return Math.abs(bounds.left - Math.max(0, Math.min(innerWidth - bounds.width, x))) < 1 && Math.abs(bounds.top - Math.max(0, Math.min(innerHeight - bounds.height, y))) < 1;
          })()`),
          );
        }
        const placement = await overlay.webContents.executeJavaScript(`(() => {
          const element = document.querySelector('[data-widget="cargo"]');
          const bounds = element.getBoundingClientRect();
          return { transparent: getComputedStyle(document.documentElement).backgroundColor === 'rgba(0, 0, 0, 0)', fits: bounds.left >= -1 && bounds.top >= -1 && bounds.right <= innerWidth + 1 && bounds.bottom <= innerHeight + 1 };
        })()`);
        assert.deepEqual(placement, { transparent: true, fits: true });
        await win.webContents.executeJavaScript(
          `(async () => { const state = await window.desktop.getOverlayState(); await window.desktop.saveOverlaySettings({ ...state.settings, enabled: false }); })()`,
        );
        assert.equal(overlay.isVisible(), false);
        console.log(
          "OVERLAY SMOKE PASS: separate transparent window, restored settings, UI apply, concurrent persistence, monitor fallback, widget visibility, live cargo, edge placement, disable",
        );
        clearTimeout(deadline);
        win.destroy();
        await fs.rm(directory, { recursive: true, force: true });
        app.exit(0);
      } catch (error) {
        console.error(error);
        clearTimeout(deadline);
        app.exit(1);
      }
    });
  });
  require("../electron/main.cjs");
})().catch((error) => {
  console.error(error);
  clearTimeout(deadline);
  app.exit(1);
});
