import { test } from "node:test";
import assert from "node:assert/strict";
import { terminalOrbit } from "../src/locations.ts";
import type { Terminal } from "../src/trading.ts";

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
