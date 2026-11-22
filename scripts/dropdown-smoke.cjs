// Exercise the shipped location controls with real Chromium input, without UEX.
const assert = require("node:assert/strict");
const { app, BrowserWindow } = require("electron");
const { mkdtempSync, rmSync } = require("node:fs");
const { tmpdir } = require("node:os");
const path = require("node:path");

const profile = mkdtempSync(path.join(tmpdir(), "sc-dropdown-smoke-"));
app.setPath("userData", profile);
app.commandLine.appendSwitch("ozone-platform", "headless");
app.commandLine.appendSwitch("ozone-override-screen-size", "1180,830");
const timeout = setTimeout(() => app.exit(1), 20000);
app.on("quit", () => rmSync(profile, { recursive: true, force: true }));
const pause = () => new Promise((resolve) => setTimeout(resolve, 30));

app.whenReady().then(async () => {
  const win = new BrowserWindow({
    width: 1180,
    height: 830,
    frame: false,
    webPreferences: { sandbox: true, backgroundThrottling: false },
  });
  const evaluate = (expression) =>
    win.webContents.executeJavaScript(expression);
  async function wait(expression) {
    for (let attempt = 0; attempt < 100; attempt++) {
      if (await evaluate(expression)) return;
      await pause();
    }
    throw new Error(`Timed out: ${expression}`);
  }
  async function click(x, y) {
    win.webContents.sendInputEvent({ type: "mouseMove", x, y });
    win.webContents.sendInputEvent({
      type: "mouseDown",
      x,
      y,
      button: "left",
      clickCount: 1,
    });
    await pause();
    win.webContents.sendInputEvent({
      type: "mouseUp",
      x,
      y,
      button: "left",
      clickCount: 1,
    });
    await pause();
  }
  async function key(keyCode) {
    win.webContents.sendInputEvent({ type: "keyDown", keyCode });
    win.webContents.sendInputEvent({ type: "keyUp", keyCode });
    await pause();
  }
  async function open(id, horizontal = 0.5, vertical = 0.5) {
    const point = await evaluate(`(() => {
      const r = document.getElementById(${JSON.stringify(id)}).getBoundingClientRect();
      return {x: Math.round(r.x + r.width * ${horizontal}), y: Math.round(r.y + r.height * ${vertical})};
    })()`);
    await click(point.x, point.y);
    await wait(
      `document.getElementById(${JSON.stringify(id)}).matches(':open')`,
    );
  }
  async function assertPlacement(id) {
    const bounds = await evaluate(`(() => {
      const s = document.getElementById(${JSON.stringify(id)});
      const r = s.getBoundingClientRect();
      const picker = getComputedStyle(s, '::picker(select)');
      const option = s.selectedOptions[0].getBoundingClientRect();
      return {control: r.toJSON(), option: option.toJSON(), height: parseFloat(picker.height), viewport: innerHeight};
    })()`);
    // Options have layout boxes only in the in-page picker. The native popup
    // would be shifted over the trigger in the original Crusader reproduction.
    assert.ok(bounds.option.height > 0, "Picker must render inside the page");
    assert.ok(bounds.height > 0 && bounds.height <= bounds.viewport);
    assert.ok(
      bounds.option.bottom <= bounds.control.top ||
        bounds.option.top >= bounds.control.bottom,
      `Selected option overlaps its trigger: ${JSON.stringify(bounds)}`,
    );
  }
  try {
    const terminals = Array.from({ length: 17 }, (_, index) => ({
      id: index + 1,
      name: `Terminal ${String(index + 1).padStart(2, "0")}`,
      star_system_name: "Stanton",
      planet_name: "Crusader",
      orbit_name: "Crusader",
      id_orbit: 59,
      moon_name: "Cellin",
      is_available: 1,
      is_available_live: 1,
      is_nqa: 0,
    }));
    const prices = [
      {
        id_commodity: 1,
        id_terminal: 1,
        commodity_name: "Gold",
        price_buy: 100,
        price_sell: 0,
        scu_buy: 10,
        scu_sell: 0,
        date_modified: 100,
      },
    ];
    await win.webContents.session.protocol.handle(
      "https",
      (request) =>
        new Response(
          JSON.stringify({
            status: "ok",
            data: new URL(request.url).pathname.endsWith("/terminals")
              ? terminals
              : prices,
          }),
          { headers: { "Content-Type": "application/json" } },
        ),
    );
    const file = path.join(__dirname, "../dist/index.html");
    await win.loadFile(file);
    await wait(`document.querySelector('.filter-modes') !== null`);
    await evaluate(`(() => {
      const settings = {filterMode: 'advanced', locationMode: 'manual', starSystem: 'Stanton', orbit: '["Stanton",59]', origin: 13};
      for (const [key, value] of Object.entries(settings)) localStorage.setItem(key, JSON.stringify(value));
    })()`);
    await win.loadFile(file);
    await wait(`document.querySelector('#location')?.options.length === 18`);
    win.focus();
    assert.equal(
      await evaluate(
        `getComputedStyle(document.querySelector('#location')).appearance`,
      ),
      "base-select",
    );

    // Text and arrow, including both vertical edges: the opening click must
    // never change the terminal, even when Chromium has painted the picker.
    for (const horizontal of [0.15, 0.98]) {
      for (const vertical of [0.1, 0.5, 0.9]) {
        await open("location", horizontal, vertical);
        assert.equal(
          await evaluate(`document.querySelector('#location').value`),
          "13",
        );
        await assertPlacement("location");
        await key("Escape");
        assert.equal(
          await evaluate(
            `document.querySelector('#location').matches(':open')`,
          ),
          false,
        );
      }
    }
    await open("location");
    const option = await evaluate(`(() => {
      const o = document.querySelector('#location').options[14];
      o.scrollIntoView({block: 'nearest'});
      const r = o.getBoundingClientRect();
      return {x: Math.round(r.x + r.width / 2), y: Math.round(r.y + r.height / 2), value: o.value};
    })()`);
    await click(option.x, option.y);
    await wait(
      `document.querySelector('#location').value === ${JSON.stringify(option.value)}`,
    );
    assert.equal(
      await evaluate(`document.querySelector('#location').matches(':open')`),
      false,
    );

    await evaluate(`document.querySelector('#location').focus()`);
    await key("Down");
    await key("Down");
    await key("Enter");
    assert.equal(
      await evaluate(`document.querySelector('#location').value`),
      "15",
    );
    await open("location");
    await click(10, 10);
    assert.equal(
      await evaluate(`document.querySelector('#location').matches(':open')`),
      false,
    );

    for (const id of ["star-system", "orbit"]) {
      await open(id);
      await assertPlacement(id);
      await key("Escape");
    }
    win.setSize(640, 520);
    await pause();
    await evaluate(
      `document.querySelector('#location').scrollIntoView({block: 'center'})`,
    );
    await open("location");
    await assertPlacement("location");
    await key("Escape");
    console.log(
      "DROPDOWN SMOKE PASS: opening clicks, option selection, keyboard, dismissal, and viewport placement",
    );
    clearTimeout(timeout);
    app.exit(0);
  } catch (error) {
    console.error(error);
    clearTimeout(timeout);
    app.exit(1);
  }
});
