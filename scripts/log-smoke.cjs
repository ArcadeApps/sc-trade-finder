// Exercise the real main process, sandboxed bridge, settings UI, and status bar.
const { app } = require("electron");
const fs = require("node:fs/promises");
const path = require("node:path");
const os = require("node:os");
const { spawn } = require("node:child_process");
// A harmless stand-in visible through the same /proc detection as Wine.
const game = spawn("/bin/bash", ["-c", "exec -a StarCitizen.exe sleep 60"]);
process.on("exit", () => game.kill());
app.commandLine.appendSwitch("ozone-platform", "headless");
app.commandLine.appendSwitch("disable-gpu");
const event = (name) =>
  `<2026-11-19T20:56:48.929Z> [Notice] <RequestLocationInventory> Player[TestPilot] requested inventory for Location[${name}] [Team_CoreGameplayFeatures][Inventory]\n`;
const deadline = setTimeout(() => {
  console.error("Log smoke timed out");
  app.exit(1);
}, 25000);
(async () => {
  const directory = await fs.mkdtemp(path.join(os.tmpdir(), "sc-log-smoke-"));
  app.setPath("userData", directory);
  const first = path.join(directory, "Game.log");
  const second = path.join(directory, "other.log");
  await fs.writeFile(
    first,
    event("Nyx_Levski") + '<Channel Disconnected> gamerules="SC_Default"\n',
  );
  await fs.writeFile(second, event("RR_ARC_L1"));
  await fs.writeFile(
    path.join(directory, "settings.json"),
    JSON.stringify({ gameLogPath: first }),
  );
  app.on("browser-window-created", (_, win) => {
    win.webContents.once("did-finish-load", async () => {
      if (new URL(win.webContents.getURL()).searchParams.has("overlay")) return;
      try {
        const result = await win.webContents.executeJavaScript(`(async () => {
          const wait = async (fn) => { const start = Date.now(); while (!fn()) { if (Date.now() - start > 5000) throw Error(document.body.innerText); await new Promise(r => setTimeout(r, 50)); } };
          await wait(() => document.querySelector('.location-status')?.textContent.includes('Offline · last detected: Levski'));
          document.querySelector('button[title="Settings"]').click();
          await wait(() => document.querySelector('#game-log-path'));
          if (document.querySelector('#game-log-path').value !== ${JSON.stringify(first)}) throw Error('Saved path missing');
          const input = document.querySelector('#game-log-path');
          Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(input, ${JSON.stringify(second)});
          input.dispatchEvent(new Event('input', { bubbles: true }));
          document.querySelector('#log-panel form').requestSubmit();
          await wait(() => document.querySelector('.location-status').textContent.includes('ARC-L1 Wide Forest Station'));
          return await window.desktop.getGameLogState();
        })()`);
        const saved = JSON.parse(
          await fs.readFile(path.join(directory, "settings.json"), "utf8"),
        );
        if (saved.gameLogPath !== second || result.path !== second)
          throw Error("Path did not persist");
        await fs.appendFile(
          second,
          event("AsteroidClusterBase_Nyx_Social_Keeger_002"),
        );
        await win.webContents.executeJavaScript(`(async () => {
          const start = Date.now();
          while (!document.querySelector('.location-status').textContent.includes("People's Service Station Delta")) {
            if (Date.now() - start > 5000) throw Error('Appended event not shown');
            await new Promise(r => setTimeout(r, 50));
          }
          document.querySelector('.settings-page .page-heading button').click();
          await new Promise(r => setTimeout(r, 50));
          if (!document.querySelector('#orbit')) throw Error('Could not return to trading');
        })()`);
        console.log(
          "LOG SMOKE PASS: startup path, offline sample, settings save, persistence, path switch, live append, return to trading",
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
