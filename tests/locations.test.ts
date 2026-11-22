import { test } from "node:test";
import assert from "node:assert/strict";
import {
  detectedLocationTerminals,
  terminalOrbit,
} from "../src/features/trading/locations.ts";
import {
  locationLabel,
  type GameLogState,
} from "../src/features/game-log/game-log.ts";
import type { Terminal } from "../src/features/trading/trading.ts";

const planet: Terminal = {
  id: 1,
  name: "TDD Area 18",
  star_system_name: "Stanton",
  planet_name: "ArcCorp",
  id_planet: 4,
  orbit_name: "ArcCorp",
  id_orbit: 4,
  moon_name: null,
  is_available_live: 1,
  is_available: 1,
  is_nqa: 0,
};

test("Lagrange terminals share the parent planet orbit", () => {
  const station = {
    ...planet,
    name: "Admin - ARC-L1",
    orbit_name: "ArcCorp Lagrange Point 1",
    id_orbit: 326,
  };
  assert.deepEqual(terminalOrbit(station), terminalOrbit(planet));
  assert.equal(terminalOrbit(station).label, "Stanton / ArcCorp");
});

test("parent association uses UEX planet data rather than parsing orbit names", () => {
  const station = {
    ...planet,
    planet_name: "Terminus",
    id_planet: 245,
    orbit_name: "Pyro VI Lagrange Point 5",
    id_orbit: 374,
    star_system_name: "Pyro",
  };
  assert.deepEqual(terminalOrbit(station), {
    key: '["Pyro",245]',
    label: "Pyro / Terminus",
  });
});

test("other orbits and systems stay distinct; missing planet metadata stays usable", () => {
  assert.notEqual(
    terminalOrbit({ ...planet, orbit_name: "Other orbit", id_orbit: 999 }).key,
    terminalOrbit(planet).key,
  );
  assert.notEqual(
    terminalOrbit({ ...planet, star_system_name: "Pyro" }).key,
    terminalOrbit(planet).key,
  );
  assert.equal(
    terminalOrbit({
      ...planet,
      planet_name: null,
      id_planet: undefined,
      orbit_name: "Unknown Lagrange Point 1",
      id_orbit: 888,
    }).label,
    "Stanton / Unknown Lagrange Point 1",
  );
});

test("detected cities and stations match market metadata without guessing a terminal", () => {
  const city = { ...planet, city_name: "Area 18" };
  const station = {
    ...planet,
    id: 2,
    name: "Admin - ARC-L1",
    space_station_name: "ARC-L1 Wide Forest Station",
    orbit_name: "ArcCorp Lagrange Point 1",
    id_orbit: 326,
  };
  assert.deepEqual(detectedLocationTerminals([city, station], "Area18"), [
    city,
  ]);
  assert.deepEqual(
    detectedLocationTerminals([city, station], "ARC-L1 Wide Forest Station"),
    [station],
  );
  assert.equal(terminalOrbit(city).key, terminalOrbit(station).key);
  assert.deepEqual(detectedLocationTerminals([city, station], "ARC-L"), []);
  assert.deepEqual(detectedLocationTerminals([city, station], null), []);
  const secondCityTerminal = { ...city, id: 3, name: "Other terminal" };
  assert.deepEqual(
    detectedLocationTerminals([city, secondCityTerminal, station], "Area18"),
    [city, secondCityTerminal],
  );
});

test("numeric and aliased log locations select the same station and follow new detections", () => {
  const delta = {
    ...planet,
    id: 855,
    name: "Admin - People's Service Station Delta",
    star_system_name: "Nyx",
    space_station_name: "People's Service Station Delta",
  };
  const levski = {
    ...planet,
    id: 778,
    name: "Levski",
    star_system_name: "Nyx",
  };
  const terminals = [delta, levski];
  const state: GameLogState = {
    path: "/Game.log",
    status: "watching",
    location: null,
    locationId: "1123010922",
    observedAt: null,
    session: "online",
    error: null,
  };
  assert.deepEqual(detectedLocationTerminals(terminals, locationLabel(state)), [
    delta,
  ]);
  state.location = "AsteroidClusterBase_Nyx_Social_Keeger_002";
  assert.deepEqual(detectedLocationTerminals(terminals, locationLabel(state)), [
    delta,
  ]);
  state.location = "Nyx_Levski";
  assert.deepEqual(detectedLocationTerminals(terminals, locationLabel(state)), [
    levski,
  ]);
  state.location = "Unknown";
  assert.deepEqual(
    detectedLocationTerminals(terminals, locationLabel(state)),
    [],
  );
});
