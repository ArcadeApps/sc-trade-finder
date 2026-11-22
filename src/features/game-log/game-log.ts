import {
  inventoryLocationKeys,
  locationAliases,
  locationNames,
} from "../../shared/data/location-names";

export interface GameLogState {
  path: string;
  status:
    | "unconfigured"
    | "waiting"
    | "game-not-running"
    | "watching"
    | "missing"
    | "error";
  location: string | null;
  locationId: string | null;
  observedAt: string | null;
  session: "unknown" | "connecting" | "online" | "offline";
  error: string | null;
}

function lookup(entries: Readonly<Record<string, string>>, key: string) {
  return Object.hasOwn(entries, key) ? entries[key] : undefined;
}

export function locationLabel(state: GameLogState | null) {
  if (!state) return "Location detection requires the desktop app";
  if (state.status === "game-not-running") return "Waiting for Star Citizen";
  if (state.location) {
    const key = lookup(locationAliases, state.location) ?? state.location;
    return lookup(locationNames, key) ?? "No location detected";
  }
  if (state.locationId) {
    const key = lookup(inventoryLocationKeys, state.locationId);
    if (key) {
      const name = lookup(locationNames, key);
      if (name) return name;
    }
  }

  if (state.status === "unconfigured") return "Choose Game.log in Settings";
  return "No location detected";
}
