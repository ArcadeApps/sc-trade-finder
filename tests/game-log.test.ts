import { test } from "node:test";
import assert from "node:assert/strict";
import { createRequire } from "node:module";
import { mkdtemp, writeFile, appendFile, rename, rm } from "node:fs/promises";
import { tmpdir } from "node:os";
import path from "node:path";
const { LocationParser, GameLogWatcher } = createRequire(import.meta.url)(
  "../electron/game-log/watcher.cjs",
);
const event = (location: string) =>
  `<2026-11-19T20:56:48.929Z> [Notice] <RequestLocationInventory> Player[TestPilot] requested inventory for Location[${location}] [Team_CoreGameplayFeatures][Inventory]\r\n`;
const change = (id: string) =>
  `<2026-11-19T20:56:31.229Z> [Notice] <Update Inventory Location> Player [TestPilot] is changing location. Landing [0] -> [${id}]. Location [0] -> [${id}]. Pending [0]`;

test("inventory events track names, invalidate a departed location, and mark disconnects", () => {
  const parser = new LocationParser();
  parser.line('<Channel Created> nickname="TestPilot"');
  parser.line(change("3723364946"));
  parser.line(event("Nyx_Levski"));
  assert.equal(parser.state.location, "Nyx_Levski");
  parser.line(event("Remote_Inventory").replace("TestPilot", "OtherPlayer"));
  assert.equal(parser.state.location, "Nyx_Levski");
  parser.line("noise: mission destination Ruin Station position[1,2,3]");
  assert.equal(parser.state.location, "Nyx_Levski");
  parser.line(change("42"));
  assert.equal(parser.state.location, "Nyx_Levski");
  assert.equal(parser.state.locationId, "3723364946");
  // A recognized station replaces the last recognized location.
  parser.line(event("RR_ARC_L1"));
  assert.equal(parser.state.location, "RR_ARC_L1");
  parser.line('<Channel Disconnected> gamerules="SC_Frontend"');
  assert.equal(parser.state.session, "online");
  parser.line('<Channel Disconnected> gamerules="SC_Default"');
  assert.equal(parser.state.session, "offline");
  assert.equal(parser.state.location, "RR_ARC_L1");
  parser.line("<Join PU>");
  assert.equal(parser.state.location, null);
  assert.equal(parser.state.observedAt, null);
});

test("monitoring waits for the game, clears state on exit, and resumes on launch", async () => {
  const directory = await mkdtemp(path.join(tmpdir(), "sc-process-log-test-"));
  const file = path.join(directory, "Game.log");
  let running = false;
  const watcher = new GameLogWatcher(
    () => {},
    60_000,
    async () => running,
  );
  async function poll() {
    await watcher.poll(watcher.generation);
    clearTimeout(watcher.timer);
  }
  try {
    // Even an invalid path must not be opened while the game is closed.
    watcher.start(file);
    await new Promise((resolve) => setImmediate(resolve));
    clearTimeout(watcher.timer);
    assert.equal(watcher.snapshot().status, "game-not-running");
    assert.equal(watcher.snapshot().error, null);
    await writeFile(file, event("Nyx_Levski"));
    await poll();
    assert.equal(watcher.offset, 0);
    assert.equal(watcher.snapshot().location, null);
    running = true;
    await poll();
    assert.equal(watcher.snapshot().status, "watching");
    assert.equal(watcher.snapshot().location, "Nyx_Levski");
    running = false;
    await poll();
    assert.equal(watcher.snapshot().status, "game-not-running");
    assert.equal(watcher.snapshot().session, "offline");
    assert.equal(watcher.snapshot().location, null);
    assert.equal(watcher.snapshot().observedAt, null);
    await writeFile(file, event("RR_ARC_L1"));
    running = true;
    await poll();
    assert.equal(watcher.snapshot().location, "RR_ARC_L1");
  } finally {
    watcher.stop();
    await rm(directory, { recursive: true, force: true });
  }
});

test("a stopped watcher ignores an outstanding process check", async () => {
  let resolveCheck!: (running: boolean) => void;
  const check = new Promise<boolean>((resolve) => {
    resolveCheck = resolve;
  });
  const watcher = new GameLogWatcher(
    () => {},
    15,
    () => check,
  );
  watcher.start("/should-not-be-opened/Game.log");
  watcher.start("");
  resolveCheck(true);
  await new Promise((resolve) => setImmediate(resolve));
  assert.equal(watcher.snapshot().status, "unconfigured");
  assert.equal(watcher.snapshot().error, null);
  watcher.stop();
});

test("tailer reads startup history, partial appends, rotation, truncation, missing files and path changes", async () => {
  const directory = await mkdtemp(path.join(tmpdir(), "sc-log-test-"));
  const file = path.join(directory, "Game.log");
  const states: any[] = [];
  let notify = () => {};
  const watcher = new GameLogWatcher(
    (state: any) => {
      states.push(state);
      notify();
    },
    15,
    async () => true,
  );
  async function waitFor(predicate: (state: any) => boolean) {
    if (predicate(states.at(-1))) return;
    await new Promise<void>((resolve, reject) => {
      const timeout = setTimeout(() => {
        notify = () => {};
        reject(
          new Error("Watcher timed out: " + JSON.stringify(states.at(-1))),
        );
      }, 3000);
      notify = () => {
        if (predicate(states.at(-1))) {
          clearTimeout(timeout);
          notify = () => {};
          resolve();
        }
      };
    });
  }
  try {
    await writeFile(file, event("Nyx_Levski"));
    watcher.start(file);
    await waitFor((s) => s?.location === "Nyx_Levski");
    clearTimeout(watcher.timer);
    const next = event("RR_P6");
    await appendFile(file, next.slice(0, -4));
    // Force a completed read while the final line is incomplete.
    await watcher.poll(watcher.generation);
    clearTimeout(watcher.timer);
    assert.equal(watcher.snapshot().location, "Nyx_Levski");
    await appendFile(file, next.slice(-4));
    await watcher.poll(watcher.generation);
    clearTimeout(watcher.timer);
    assert.equal(watcher.snapshot().location, "RR_P6");
    await writeFile(path.join(directory, "next.log"), event("RR_ARC_L1"));
    await rename(path.join(directory, "next.log"), file);
    await watcher.poll(watcher.generation);
    clearTimeout(watcher.timer);
    assert.equal(watcher.snapshot().location, "RR_ARC_L1");
    await writeFile(file, "fresh session\n");
    await watcher.poll(watcher.generation);
    clearTimeout(watcher.timer);
    assert.equal(watcher.snapshot().location, null);
    watcher.start(path.join(directory, "missing.log"));
    await waitFor((s) => s?.status === "missing");
    await writeFile(path.join(directory, "missing.log"), event("Nyx_Levski"));
    await waitFor((s) => s?.location === "Nyx_Levski");
    watcher.start("");
    assert.equal(watcher.snapshot().status, "unconfigured");
    assert.equal(watcher.snapshot().location, null);
  } finally {
    watcher.stop();
    await rm(directory, { recursive: true, force: true });
  }
});
