// Test the real sandboxed settings UI and separate overlay without network data.
const { app, BrowserWindow, screen } = require("electron");
const assert = require("node:assert/strict");
const fs = require("node:fs/promises");
const path = require("node:path");
const os = require("node:os");
const { normalizeOverlay } = require("../electron/overlay-settings.cjs");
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
          // Verify the window manager's state and actual stacking order after
          // another normal window is raised, not just Electron's cached flag.
          const { execFileSync } = require("node:child_process");
          const handle = overlay.getNativeWindowHandle();
          const xid = handle.readUInt32LE(0);
          await wait(() =>
            /_NET_WM_STATE_ABOVE/.test(
              execFileSync("xprop", ["-id", String(xid), "_NET_WM_STATE"], {
                encoding: "utf8",
              }),
            ),
          );
          const other = new BrowserWindow({
            width: 200,
            height: 120,
            show: true,
          });
          other.show();
          other.moveTop();
          const otherId = other.getNativeWindowHandle().readUInt32LE(0);
          await wait(() => {
            const stacking = execFileSync(
              "xprop",
              ["-root", "_NET_CLIENT_LIST_STACKING"],
              { encoding: "utf8" },
            );
            const ids =
              stacking
                .match(/0x[0-9a-f]+/g)
                ?.map((id) => Number.parseInt(id, 16)) ?? [];
            return (
              ids.includes(otherId) && ids.indexOf(xid) > ids.indexOf(otherId)
            );
          });
          other.destroy();
          console.log(
            "X11 ABOVE state and stacking above a newly raised normal window verified",
          );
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
