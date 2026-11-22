import { useEffect, useMemo, useReducer, useState } from "react";
import { readStored, saveStored } from "../../shared/lib/storage";
import { detectedLocationTerminals, terminalOrbit } from "./locations";
import { locationLabel, type GameLogState } from "../game-log/game-log";
import {
  isAvailableTerminal,
  rankRoutes,
  type Market,
  type Observation,
  type Route,
} from "./trading";
import { tradingReducer, type TradingState } from "./state";

export const routeKey = (route: Route) =>
  `${route.commodityId}:${route.destination.id}`;

function initialTradingState(): TradingState {
  return {
    manualOriginId: readStored("origin", 0),
    locationMode:
      readStored<TradingState["locationMode"]>("locationMode", "manual") ===
      "auto"
        ? "auto"
        : "manual",
    autoTerminal: { location: "", id: 0 },
    selectedOrbit: readStored("orbit", ""),
    cargo: readStored("cargo", 120),
    budget: readStored("budget", 1000000),
    sameSystem: true,
    selected: "",
  };
}

export function useTrading(
  market: Market | null,
  gameLog: GameLogState | null,
  setNotice: (notice: string) => void,
) {
  const [state, dispatch] = useReducer(
    tradingReducer,
    undefined,
    initialTradingState,
  );
  const {
    manualOriginId,
    locationMode,
    autoTerminal,
    selectedOrbit,
    cargo,
    budget,
    sameSystem,
    selected,
  } = state;
  const automaticLocation = locationMode === "auto";
  const [observations, setObservations] = useState<Observation[]>(() =>
    readStored("observations", []),
  );
  useEffect(() => {
    saveStored("origin", manualOriginId);
    saveStored("cargo", cargo);
    saveStored("budget", budget);
    saveStored("locationMode", locationMode);
  }, [manualOriginId, cargo, budget, locationMode]);
  const terminals = useMemo(
    () =>
      market?.terminals
        .filter(isAvailableTerminal)
        .sort((a, b) => a.name.localeCompare(b.name)) ?? [],
    [market],
  );
  const detectedLocation =
    gameLog && (gameLog.location || gameLog.locationId)
      ? locationLabel(gameLog)
      : null;
  const detectedTerminals = useMemo(
    () => detectedLocationTerminals(terminals, detectedLocation),
    [terminals, detectedLocation],
  );
  const autoOriginId =
    autoTerminal.location === detectedLocation &&
    detectedTerminals.some((t) => t.id === autoTerminal.id)
      ? autoTerminal.id
      : detectedTerminals.length === 1
        ? detectedTerminals[0].id
        : 0;
  const autoOrigin = terminals.find((t) => t.id === autoOriginId);
  const manualOrigin = terminals.find((t) => t.id === manualOriginId);
  // Derive the orbit from a saved terminal to preserve existing location settings.
  const savedOrbitTerminal = terminals.find(
    (t) =>
      JSON.stringify([
        t.star_system_name,
        t.id_orbit || t.orbit_name || t.planet_name || "Unspecified orbit",
      ]) === selectedOrbit,
  );
  const manualOrbit = manualOrigin
    ? terminalOrbit(manualOrigin).key
    : savedOrbitTerminal
      ? terminalOrbit(savedOrbitTerminal).key
      : selectedOrbit;
  const detectedOrbits = new Set(
    detectedTerminals.map((t) => terminalOrbit(t).key),
  );
  const currentOrbit = automaticLocation
    ? autoOrigin
      ? terminalOrbit(autoOrigin).key
      : detectedOrbits.size === 1
        ? detectedOrbits.values().next().value!
        : ""
    : manualOrbit;
  const orbits = useMemo(
    () =>
      Array.from(
        new Map(
          terminals.map((t) => {
            const orbit = terminalOrbit(t);
            return [orbit.key, orbit];
          }),
        ).values(),
      ).sort((a, b) => a.label.localeCompare(b.label)),
    [terminals],
  );
  const orbitTerminals = automaticLocation
    ? detectedTerminals
    : terminals.filter((t) => terminalOrbit(t).key === currentOrbit);
  const originId =
    orbitTerminals.length === 1
      ? orbitTerminals[0].id
      : automaticLocation
        ? autoOriginId
        : manualOriginId;
  const origin = orbitTerminals.find((t) => t.id === originId);
  useEffect(() => {
    saveStored("orbit", manualOrbit);
  }, [manualOrbit]);
  // Auto mode can change the origin through log updates, outside UI actions.
  useEffect(() => {
    dispatch({ type: "select-route", key: "" });
  }, [originId]);
  const routes = useMemo(
    () =>
      market
        ? rankRoutes(market, observations, originId, cargo, budget, sameSystem)
        : [],
    [market, observations, originId, cargo, budget, sameSystem],
  );
  const active = routes.find((r) => routeKey(r) === selected) ?? routes[0];

  function saveObservations(value: Observation[]) {
    setObservations(value);
    if (!saveStored("observations", value))
      setNotice(
        "Changes are active for this session, but could not be saved locally.",
      );
  }
  return {
    cargo,
    budget,
    sameSystem,
    automaticLocation,
    detectedLocation,
    detectedTerminals,
    originId,
    origin,
    currentOrbit,
    orbits,
    orbitTerminals,
    routes,
    active,
    observations,
    saveObservations,
    dispatch,
  };
}
