import { Package, TrendingUp } from "lucide-react";
import type { GameLogState } from "../game-log/game-log";
import { NumberField } from "../../shared/components/NumberField";
import { LocationFilter, type LocationControls } from "./LocationFilter";
import type { TradingModel } from "./use-trading";

type FilterControls = LocationControls &
  Pick<TradingModel, "cargo" | "budget" | "minRoi">;

export function TradeFilters({
  trading,
  gameLog,
}: {
  trading: FilterControls;
  gameLog: GameLogState | null;
}) {
  const { filterMode, cargo, budget, minRoi, dispatch } = trading;
  return (
    <>
      <div className="filter-heading">
        <span className="eyebrow">TRADE FILTERS</span>
        <div className="filter-modes" role="group" aria-label="Filter mode">
          {(["simple", "advanced"] as const).map((mode) => (
            <button
              key={mode}
              type="button"
              aria-pressed={filterMode === mode}
              onClick={() => dispatch({ type: "set-filter-mode", mode })}
            >
              {mode === "simple" ? "Simple" : "Advanced"}
            </button>
          ))}
        </div>
      </div>
      <section
        className={`config-panel ${filterMode}`}
        aria-label={`${filterMode === "simple" ? "Simple" : "Advanced"} trade filters`}
      >
        <LocationFilter trading={trading} gameLog={gameLog} />
        <NumberField
          id="cargo"
          label="CARGO CAPACITY"
          icon={Package}
          value={cargo}
          min={1}
          max={100000}
          step={1}
          unit="SCU"
          description="Available cargo space"
          onChange={(cargo) => dispatch({ type: "set-cargo", cargo })}
        />
        <NumberField
          id="budget"
          label="AVAILABLE CAPITAL"
          icon={TrendingUp}
          value={budget}
          min={0}
          step={1000}
          unit="aUEC"
          description="Maximum purchase budget"
          onChange={(budget) => dispatch({ type: "set-budget", budget })}
        />
        {filterMode === "advanced" && (
          <NumberField
            id="min-roi"
            label="MIN. ROI"
            icon={TrendingUp}
            value={minRoi}
            min={0}
            step={0.1}
            unit="%"
            description="Minimum return on cargo cost"
            className="roi-field"
            onChange={(minRoi) => dispatch({ type: "set-min-roi", minRoi })}
          />
        )}
      </section>
    </>
  );
}
