import { Crosshair } from "lucide-react";
import type { TradingState } from "./state";

interface TradeEmptyStateProps {
  hasMarket: boolean;
  hasOrigin: boolean;
  loading: boolean;
  filterMode: TradingState["filterMode"];
}

export function TradeEmptyState({
  hasMarket,
  hasOrigin,
  loading,
  filterMode,
}: TradeEmptyStateProps) {
  return (
    <section className="empty-state">
      <Crosshair size={30} />
      <h2>
        {!hasMarket
          ? loading
            ? "Connecting to UEX…"
            : "Market data unavailable"
          : !hasOrigin
            ? "Where are you trading?"
            : "No profitable routes found"}
      </h2>
      <p>
        {!hasOrigin
          ? filterMode === "simple"
            ? "Waiting for automatic location detection. Start Star Citizen in the desktop app, or switch to Advanced to choose a location manually."
            : "Select a terminal above to find your next trade."
          : filterMode === "advanced"
            ? "Try lowering minimum ROI, increasing your budget, choosing another terminal, or including other systems. Zero reported stock or demand excludes a route."
            : "Try increasing your cargo space or capital. Zero reported stock or demand excludes a route."}
      </p>
    </section>
  );
}
