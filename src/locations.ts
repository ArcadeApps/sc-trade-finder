import type { Terminal } from "./trading";

// Ignore spacing and punctuation differences such as Area18 / Area 18.
const normalized = (name: string) =>
  name.toLowerCase().replace(/[^a-z0-9]/g, "");

export function detectedLocationTerminals(
  terminals: Terminal[],
  location: string | null,
) {
  if (!location) return [];
  const name = normalized(location);
  return terminals.filter((terminal) =>
    [
      terminal.city_name,
      terminal.space_station_name,
      terminal.outpost_name,
      terminal.displayname,
      terminal.name,
    ].some((value) => value && normalized(value) === name),
  );
}

export function terminalOrbit(terminal: Terminal) {
  const isLagrangePoint = /lagrange\s+point/i.test(terminal.orbit_name ?? "");
  const name =
    (isLagrangePoint && terminal.planet_name) ||
    terminal.orbit_name ||
    terminal.planet_name ||
    "Unspecified orbit";
  const id =
    isLagrangePoint && terminal.planet_name
      ? terminal.id_planet
      : terminal.id_orbit;
  return {
    key: JSON.stringify([terminal.star_system_name, id || name]),
    label: `${terminal.star_system_name} / ${name}`,
  };
}
