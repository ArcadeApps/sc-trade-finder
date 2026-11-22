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
  `${route.origin.id}:${route.commodityId}:${route.destination.id}`;

function initialTradingState(): TradingState {
  return {
    filterMode:
      readStored<TradingState["filterMode"]>("filterMode", "simple") ===
      "advanced"
        ? "advanced"
        : "simple",
    minRoi: Math.max(0, Number(readStored("minRoi", 0)) || 0),
    manualOriginId: readStored("origin", 0),
    locationMode:
      readStored<TradingState["locationMode"]>("locationMode", "manual") ===
      "auto"
        ? "auto"
        : "manual",
    autoTerminal: { location: "", id: 0 },
    selectedSystem: readStored("starSystem", ""),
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
    filterMode,
    minRoi,
    manualOriginId,
    locationMode,
    autoTerminal,
    selectedSystem,
    selectedOrbit,
    cargo,
    budget,
    sameSystem,
    selected,
  } = state;
  const simpleMode = filterMode === "simple";
  const automaticLocation = simpleMode || locationMode === "auto";
  const [observations, setObservations] = useState<Observation[]>(() =>
    readStored("observations", []),
  );
  useEffect(() => {
    saveStored("filterMode", filterMode);
    saveStored("minRoi", minRoi);
    saveStored("origin", manualOriginId);
    saveStored("cargo", cargo);
    saveStored("budget", budget);
    saveStored("locationMode", locationMode);
  }, [manualOriginId, cargo, budget, locationMode, filterMode, minRoi]);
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
      terminalOrbit(t).key === selectedOrbit ||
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
  const manualSystem =
    manualOrigin?.star_system_name ??
    savedOrbitTerminal?.star_system_name ??
    selectedSystem;
  const detectedSystems = new Set(
    detectedTerminals.map((t) => t.star_system_name),
  );
  const currentSystem = automaticLocation
    ? (autoOrigin?.star_system_name ??
      (detectedSystems.size === 1 ? [...detectedSystems][0] : ""))
    : manualSystem;
  const starSystems = useMemo(
    () =>
      [...new Set(terminals.map((t) => t.star_system_name))].sort((a, b) =>
        a.localeCompare(b),
      ),
    [terminals],
  );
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
          terminals
            .filter(
              (t) => automaticLocation || t.star_system_name === currentSystem,
            )
            .map((t) => {
              const orbit = terminalOrbit(t);
              return [
                orbit.key,
                {
                  ...orbit,
                  name: orbit.label.slice(t.star_system_name.length + 3),
                },
              ];
            }),
        ).values(),
      ).sort((a, b) => a.label.localeCompare(b.label)),
    [terminals, automaticLocation, currentSystem],
  );
  const orbitTerminals = automaticLocation
    ? detectedTerminals
    : terminals.filter(
        (t) =>
          t.star_system_name === currentSystem &&
          terminalOrbit(t).key === currentOrbit,
      );
  const originId =
    orbitTerminals.length === 1
      ? orbitTerminals[0].id
      : automaticLocation
        ? autoOriginId
        : manualOriginId;
  const origin = orbitTerminals.find((t) => t.id === originId);
  useEffect(() => {
    saveStored("orbit", manualOrbit);
    saveStored("starSystem", manualSystem);
  }, [manualOrbit, manualSystem]);
  // Auto mode can change the origin through log updates, outside UI actions.
  useEffect(() => {
    dispatch({ type: "select-route", key: "" });
  }, [originId, detectedLocation]);
  const routes = useMemo(
    () =>
      market
        ? rankRoutes(
            market,
            observations,
            simpleMode ? detectedTerminals.map((t) => t.id) : originId,
            cargo,
            budget,
            simpleMode || sameSystem,
            simpleMode ? 0 : minRoi,
          )
        : [],
    [
      market,
      observations,
      originId,
      cargo,
      budget,
      sameSystem,
      simpleMode,
      minRoi,
      detectedTerminals,
    ],
  );
  const active = routes.find((r) => routeKey(r) === selected) ?? routes[0];

  const effectiveOrigin = simpleMode
    ? (active?.origin ?? autoOrigin ?? detectedTerminals[0])
    : origin;

  function saveObservations(value: Observation[]) {
    setObservations(value);
    if (!saveStored("observations", value))
      setNotice(
        "Changes are active for this session, but could not be saved locally.",
      );
  }
  return {
    filterMode,
    minRoi,
    cargo,
    budget,
    sameSystem,
    automaticLocation,
    detectedLocation,
    detectedTerminals,
    originId: simpleMode ? (effectiveOrigin?.id ?? 0) : originId,
    origin: effectiveOrigin,
    currentSystem,
    starSystems,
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

export type TradingModel = ReturnType<typeof useTrading>;
