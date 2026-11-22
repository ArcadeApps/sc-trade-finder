import { ChevronDown, MapPin, Navigation } from "lucide-react";
import { locationLabel, type GameLogState } from "../game-log/game-log";
import type { TradingModel } from "./use-trading";

export type LocationControls = Pick<
  TradingModel,
  | "filterMode"
  | "automaticLocation"
  | "detectedLocation"
  | "detectedTerminals"
  | "originId"
  | "origin"
  | "currentSystem"
  | "starSystems"
  | "currentOrbit"
  | "orbits"
  | "orbitTerminals"
  | "dispatch"
>;

export function LocationFilter({
  trading,
  gameLog,
}: {
  trading: LocationControls;
  gameLog: GameLogState | null;
}) {
  const {
    filterMode,
    automaticLocation,
    detectedLocation,
    detectedTerminals,
    originId,
    origin,
    currentSystem,
    starSystems,
    currentOrbit,
    orbits,
    orbitTerminals,
    dispatch,
  } = trading;
  return (
    <>
      {filterMode === "simple" ? (
        <div className="location-field">
          <div className="location-heading">
            <span className="location-caption">
              <MapPin size={14} /> CURRENT LOCATION
            </span>
            <span className="auto-badge">AUTO</span>
          </div>
          <output className="terminal-value" aria-live="polite">
            {detectedLocation ?? "Waiting for location…"}
          </output>
          <small>
            {!window.desktop
              ? "Auto location requires the desktop app"
              : !detectedLocation
                ? locationLabel(gameLog)
                : !detectedTerminals.length
                  ? "No matching trade terminal in market data"
                  : `Following player location · ${detectedTerminals.length === 1 ? "Terminal detected" : "Best trade terminal selected automatically"}`}
          </small>
        </div>
      ) : (
        <div className="location-field">
          <div className="location-heading">
            <label htmlFor={automaticLocation ? "orbit" : "star-system"}>
              <MapPin size={14} />{" "}
              {automaticLocation ? "CURRENT ORBIT" : "STAR SYSTEM"}
            </label>
            <button
              type="button"
              className="location-mode"
              role="switch"
              aria-label="Use detected player location"
              aria-checked={automaticLocation}
              onClick={() =>
                dispatch({
                  type: "set-location-mode",
                  mode: automaticLocation ? "manual" : "auto",
                })
              }
            >
              <span className="location-mode-track">
                <span />
              </span>
              {automaticLocation ? "AUTO" : "MANUAL"}
            </button>
          </div>
          {!automaticLocation && (
            <>
              <div className="select-wrap">
                <select
                  id="star-system"
                  value={currentSystem}
                  onChange={(e) =>
                    dispatch({
                      type: "select-system",
                      system: e.target.value,
                    })
                  }
                >
                  <option value="">Select your star system</option>
                  {starSystems.map((system) => (
                    <option key={system} value={system}>
                      {system}
                    </option>
                  ))}
                </select>
                <ChevronDown size={16} />
              </div>
              <label htmlFor="orbit" className="terminal-label">
                <MapPin size={14} /> ORBIT
              </label>
            </>
          )}
          <div className="select-wrap">
            <select
              id="orbit"
              value={currentOrbit}
              disabled={automaticLocation || !currentSystem}
              onChange={(e) => {
                dispatch({
                  type: "select-orbit",
                  orbit: e.target.value,
                });
              }}
            >
              <option value="">
                {automaticLocation
                  ? detectedTerminals.length
                    ? "Choose a trade terminal below"
                    : "Waiting for detected location"
                  : currentSystem
                    ? "Select your orbit"
                    : "Choose a star system first"}
              </option>
              {orbits.map((orbit) => (
                <option key={orbit.key} value={orbit.key}>
                  {automaticLocation ? orbit.label : orbit.name}
                </option>
              ))}
            </select>
            <ChevronDown size={16} />
          </div>
          <label htmlFor="location" className="terminal-label">
            <Navigation size={14} /> TRADE TERMINAL
          </label>
          {orbitTerminals.length === 1 ? (
            <output id="location" className="terminal-value">
              {orbitTerminals[0].name}
              {orbitTerminals[0].moon_name
                ? ` · ${orbitTerminals[0].moon_name}`
                : ""}
            </output>
          ) : (
            <div className="select-wrap">
              <select
                id="location"
                value={originId}
                disabled={
                  automaticLocation ? !detectedTerminals.length : !currentOrbit
                }
                onChange={(e) => {
                  dispatch({
                    type: "select-terminal",
                    id: Number(e.target.value),
                    location: detectedLocation ?? "",
                  });
                }}
              >
                <option value={0}>
                  {currentOrbit ||
                  (automaticLocation && detectedTerminals.length)
                    ? "Select your trade terminal"
                    : "Choose an orbit first"}
                </option>
                {orbitTerminals.map((t) => (
                  <option key={t.id} value={t.id}>
                    {t.name}
                    {t.moon_name ? ` · ${t.moon_name}` : ""}
                  </option>
                ))}
              </select>
              <ChevronDown size={16} />
            </div>
          )}
          <small>
            {automaticLocation
              ? !window.desktop
                ? "Auto location requires the desktop app"
                : !detectedLocation
                  ? locationLabel(gameLog)
                  : !detectedTerminals.length
                    ? `${detectedLocation} · No matching trade terminal in market data`
                    : `${detectedLocation} · Following player location${detectedTerminals.length > 1 ? " · Choose a trade terminal" : ""}`
              : origin
                ? [
                    origin.star_system_name,
                    origin.planet_name,
                    origin.moon_name,
                  ]
                    .filter(Boolean)
                    .join(" / ")
                : currentOrbit
                  ? `${orbitTerminals.length} trade terminals in this orbit`
                  : "Choose a star system, orbit, then where you will buy cargo"}
          </small>
        </div>
      )}
    </>
  );
}
