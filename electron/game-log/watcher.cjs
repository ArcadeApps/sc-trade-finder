const fs = require("node:fs/promises");
const { StringDecoder } = require("node:string_decoder");
const { isStarCitizenRunning } = require("./process.cjs");
const {
  locationNames,
  locationAliases,
  inventoryLocationKeys,
} = require("../../src/shared/data/location-names.json");
function knownName(raw) {
  const key = Object.hasOwn(locationAliases, raw) ? locationAliases[raw] : raw;
  return Object.hasOwn(locationNames, key);
}
function knownId(id) {
  return Object.hasOwn(inventoryLocationKeys, id);
}
function initialState(logPath = "") {
  return {
    path: logPath,
    status: logPath ? "waiting" : "unconfigured",
    location: null,
    locationId: null,
    observedAt: null,
    session: "unknown",
    error: null,
  };
}

class LocationParser {
  constructor() {
    this.state = initialState();
    this.player = null;
  }
  line(line) {
    const timestamp = line.match(/^<([^>]+)>/)?.[1];
    const identity = line.match(
      /<Channel (?:Created|Connection Complete)>.*nickname="([^"]+)"/,
    );
    if (identity) this.player = identity[1];
    if (line.includes("<Join PU>")) {
      Object.assign(this.state, {
        location: null,
        locationId: null,
        observedAt: null,
        session: "connecting",
      });
    }
    const change = line.match(
      /<Update Inventory Location> Player \[([^\]]+)\].*Location \[\d+\] -> \[(\d+)\]/,
    );
    if (
      change &&
      knownId(change[2]) &&
      (!this.player || change[1] === this.player)
    ) {
      if (change[2] !== this.state.locationId) this.state.location = null;
      Object.assign(this.state, {
        locationId: change[2] === "0" ? null : change[2],
        observedAt: timestamp || null,
        session: "online",
      });
    }
    const inventory = line.match(
      /<RequestLocationInventory> Player\[([^\]]+)\] requested inventory for Location\[([^\]]+)\]/,
    );
    if (
      inventory &&
      knownName(inventory[2]) &&
      (!this.player || inventory[1] === this.player)
    ) {
      Object.assign(this.state, {
        location: inventory[2],
        locationId:
          knownId(this.state.locationId) &&
          locationNames[inventoryLocationKeys[this.state.locationId]] ===
            locationNames[locationAliases[inventory[2]] || inventory[2]]
            ? this.state.locationId
            : null,
        observedAt: timestamp || null,
        session: "online",
      });
    }
    if (
      (line.includes("<Channel Disconnected>") &&
        line.includes('gamerules="SC_Default"')) ||
      line.includes("<SystemQuit>")
    )
      this.state.session = "offline";
  }
}

// Polling also works on Proton paths and when the game replaces Game.log.
class GameLogWatcher {
  constructor(onChange, interval = 1000, isGameRunning = isStarCitizenRunning) {
    this.onChange = onChange;
    this.interval = interval;
    this.isGameRunning = isGameRunning;
    this.stop();
  }
  stop() {
    clearTimeout(this.timer);
    // In-flight reads may finish after a path change; ignore their results.
    this.generation = (this.generation || 0) + 1;
  }
  start(logPath) {
    this.stop();
    this.path = logPath;
    this.reset();
    this.publish(logPath ? "waiting" : "unconfigured");
    if (logPath) void this.poll(this.generation);
  }
  reset() {
    this.parser = new LocationParser();
    this.offset = 0;
    this.identity = null;
    this.prefix = Buffer.alloc(0);
    this.pending = "";
    this.decoder = new StringDecoder("utf8");
  }
  snapshot() {
    return {
      ...this.parser.state,
      path: this.path || "",
      status: this.status,
      error: this.error || null,
    };
  }
  publish(status, error = null) {
    this.status = status;
    this.error = error;
    const state = this.snapshot();
    const serialized = JSON.stringify(state);
    if (serialized !== this.lastPublished) {
      this.lastPublished = serialized;
      this.onChange(state);
    }
  }
  async poll(generation) {
    let handle;
    try {
      if (generation !== this.generation) return;
      const running = await this.isGameRunning();
      if (generation !== this.generation) return;
      if (!running) {
        this.reset();
        this.parser.state.session = "offline";
        this.publish("game-not-running");
        return;
      }
      handle = await fs.open(this.path, "r");
      const stat = await handle.stat();
      if (!stat.isFile())
        throw new Error("Choose a log file, not a directory.");
      const prefix = Buffer.alloc(Math.min(128, stat.size));
      await handle.read(prefix, 0, prefix.length, 0);
      if (generation !== this.generation) return;
      const identity = `${stat.dev}:${stat.ino}`;
      if (
        this.identity !== identity ||
        stat.size < this.offset ||
        !prefix.subarray(0, this.prefix.length).equals(this.prefix)
      )
        this.reset();
      this.identity = identity;
      this.prefix = prefix;
      // Bound each read; retain incomplete UTF-8 characters and lines until appended.
      while (this.offset < stat.size) {
        const buffer = Buffer.alloc(
          Math.min(64 * 1024, stat.size - this.offset),
        );
        const { bytesRead } = await handle.read(
          buffer,
          0,
          buffer.length,
          this.offset,
        );
        if (generation !== this.generation) return;
        if (!bytesRead) break;
        this.offset += bytesRead;
        const lines = (
          this.pending + this.decoder.write(buffer.subarray(0, bytesRead))
        ).split("\n");
        this.pending = lines.pop().slice(-1024 * 1024);
        for (const line of lines) this.parser.line(line.replace(/\r$/, ""));
      }
      this.publish("watching");
    } catch (error) {
      if (generation !== this.generation) return;
      if (error.code === "ENOENT") {
        this.reset();
        this.publish(
          "missing",
          "Log file not found. Waiting for it to appear.",
        );
      } else
        this.publish(
          "error",
          error.code === "EACCES"
            ? "Cannot read this log file. Check its permissions."
            : error.message,
        );
    } finally {
      await handle?.close();
      if (generation === this.generation)
        this.timer = setTimeout(
          () => void this.poll(generation),
          this.interval,
        );
    }
  }
}
module.exports = { LocationParser, GameLogWatcher, initialState };
