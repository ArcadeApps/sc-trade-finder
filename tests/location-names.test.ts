import { test } from "node:test";
import assert from "node:assert/strict";
import { createRequire } from "node:module";
import {
  locationLabel,
  type GameLogState,
} from "../src/features/game-log/game-log.ts";
const { LocationParser } = createRequire(import.meta.url)(
  "../electron/game-log/watcher.cjs",
);
const state = (value: Partial<GameLogState>): GameLogState => ({
  path: "/Game.log",
  status: "watching",
  location: null,
  locationId: null,
  observedAt: null,
  session: "online",
  error: null,
  ...value,
});

test("supplied Delta log identifiers and numeric-only observations display the localized station name", () => {
  assert.equal(
    locationLabel(
      state({
        location: "AsteroidClusterBase_Nyx_Social_Keeger_002",
        locationId: "1123010922",
      }),
    ),
    "People's Service Station Delta",
  );
  assert.equal(
    locationLabel(state({ locationId: "1123010922" })),
    "People's Service Station Delta",
  );
  assert.equal(locationLabel(state({ locationId: "3723364946" })), "Levski");
  const parser = new LocationParser();
  parser.line(
    "<2026-11-19T22:02:30.579Z> [Notice] <Update Inventory Location> Player [Pilot] is changing location. Landing [3723364946] -> [1123010922]. Location [2627827560] -> [1123010922]. Pending [0]",
  );
  assert.equal(locationLabel(parser.state), "People's Service Station Delta");
});

test("localization keys resolve for stations and cities without altering raw data", () => {
  const cases = {
    Nyx_Levski: "Levski",
    RR_ARC_L1: "ARC-L1 Wide Forest Station",
    RR_P6: "Ruin Station",
    Nyx_SocialStation_001: "People's Service Station Alpha",
    Nyx_SocialStation_003: "People's Service Station Theta",
    Nyx_SocialStation_004: "People's Service Station Lambda",
    Stanton1_Lorville: "Lorville",
  };
  for (const [location, expected] of Object.entries(cases)) {
    const observation = state({ location });
    assert.equal(locationLabel(observation), expected);
    assert.equal(observation.location, location);
  }
});

test("unknown names and IDs are omitted rather than guessed", () => {
  assert.equal(
    locationLabel(
      state({ location: "Some_Unknown_002", locationId: "1123010922" }),
    ),
    "No location detected",
  );
  assert.equal(
    locationLabel(
      state({ location: "AsteroidClusterBase_Nyx_Social_Keeger_999" }),
    ),
    "No location detected",
  );
  assert.equal(
    locationLabel(state({ locationId: "999" })),
    "No location detected",
  );
  assert.equal(
    locationLabel(state({ location: "constructor" })),
    "No location detected",
  );
});

test("unknown events retain the last recognized location and its timestamp, while a new session clears it", () => {
  const parser = new LocationParser();
  parser.line(
    "<2026-11-19T22:02:30.580Z> <RequestLocationInventory> Player[Pilot] requested inventory for Location[AsteroidClusterBase_Nyx_Social_Keeger_002]",
  );
  const recognized = { ...parser.state };
  parser.line(
    "<2026-11-19T22:04:00.000Z> <Update Inventory Location> Player [Pilot] is changing location. Location [1123010922] -> [999].",
  );
  parser.line(
    "<2026-11-19T22:05:00.000Z> <RequestLocationInventory> Player[Pilot] requested inventory for Location[Unmapped_Station]",
  );
  assert.equal(locationLabel(parser.state), "People's Service Station Delta");
  assert.equal(parser.state.observedAt, recognized.observedAt);
  parser.line("<Join PU>");
  assert.equal(
    locationLabel({ ...parser.state, status: "watching" }),
    "No location detected",
  );
});
