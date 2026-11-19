import type { Terminal } from "./trading";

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
