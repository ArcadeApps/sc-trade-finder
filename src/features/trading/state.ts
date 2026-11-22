export interface TradingState {
  manualOriginId: number;
  locationMode: "manual" | "auto";
  autoTerminal: { location: string; id: number };
  selectedOrbit: string;
  cargo: number;
  budget: number;
  sameSystem: boolean;
  selected: string;
}

export type TradingAction =
  | { type: "set-location-mode"; mode: TradingState["locationMode"] }
  | { type: "select-orbit"; orbit: string }
  | { type: "select-terminal"; id: number; location: string }
  | { type: "set-cargo"; cargo: number }
  | { type: "set-budget"; budget: number }
  | { type: "set-same-system"; enabled: boolean }
  | { type: "select-route"; key: string };

// Keep dependent selections in one transition: an orbit change clears its terminal,
// and location/filter changes return to the best route for the new criteria.
export function tradingReducer(
  state: TradingState,
  action: TradingAction,
): TradingState {
  switch (action.type) {
    case "set-location-mode":
      return { ...state, locationMode: action.mode, selected: "" };
    case "select-orbit":
      return {
        ...state,
        selectedOrbit: action.orbit,
        manualOriginId: 0,
        selected: "",
      };
    case "select-terminal":
      return state.locationMode === "auto"
        ? {
            ...state,
            autoTerminal: { location: action.location, id: action.id },
            selected: "",
          }
        : { ...state, manualOriginId: action.id, selected: "" };
    case "set-cargo":
      return { ...state, cargo: action.cargo };
    case "set-budget":
      return { ...state, budget: action.budget };
    case "set-same-system":
      return { ...state, sameSystem: action.enabled, selected: "" };
    case "select-route":
      return { ...state, selected: action.key };
  }
}
