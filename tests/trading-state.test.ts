import assert from "node:assert/strict";
import test from "node:test";
import {
  tradingReducer,
  type TradingState,
} from "../src/features/trading/state";

const initial: TradingState = {
  manualOriginId: 1,
  locationMode: "manual",
  autoTerminal: { location: "Area 18", id: 2 },
  selectedOrbit: "ArcCorp",
  cargo: 120,
  budget: 1000000,
  sameSystem: true,
  selected: "gold:3",
};

test("changing orbit clears the terminal and selected route together", () => {
  const next = tradingReducer(initial, {
    type: "select-orbit",
    orbit: "Hurston",
  });
  assert.equal(next.selectedOrbit, "Hurston");
  assert.equal(next.manualOriginId, 0);
  assert.equal(next.selected, "");
  assert.equal(next.cargo, initial.cargo);
  assert.equal(next.budget, initial.budget);
  assert.equal(initial.manualOriginId, 1);
  assert.equal(initial.selected, "gold:3");
});

test("automatic terminal selection preserves manual preferences for switching back", () => {
  const automatic = tradingReducer(initial, {
    type: "set-location-mode",
    mode: "auto",
  });
  const chosen = tradingReducer(automatic, {
    type: "select-terminal",
    id: 4,
    location: "Lorville",
  });
  assert.deepEqual(chosen.autoTerminal, { location: "Lorville", id: 4 });
  const manual = tradingReducer(chosen, {
    type: "set-location-mode",
    mode: "manual",
  });
  assert.equal(manual.manualOriginId, 1);
  assert.equal(manual.selectedOrbit, "ArcCorp");
  assert.equal(manual.selected, "");
  const changed = tradingReducer(manual, {
    type: "select-terminal",
    id: 5,
    location: "",
  });
  assert.equal(changed.manualOriginId, 5);
  assert.deepEqual(changed.autoTerminal, chosen.autoTerminal);
});

test("cargo and budget retain the chosen route; changing the system filter resets it", () => {
  const cargo = tradingReducer(initial, { type: "set-cargo", cargo: 32 });
  const budget = tradingReducer(cargo, { type: "set-budget", budget: 50000 });
  assert.equal(budget.cargo, 32);
  assert.equal(budget.budget, 50000);
  assert.equal(budget.selected, initial.selected);
  const filtered = tradingReducer(budget, {
    type: "set-same-system",
    enabled: false,
  });
  assert.equal(filtered.sameSystem, false);
  assert.equal(filtered.selected, "");
});
