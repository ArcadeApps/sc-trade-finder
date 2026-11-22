import {
  Activity,
  ArrowRight,
  MapPin,
  Package,
  TrendingUp,
} from "lucide-react";
import { age, type Route } from "./trading";
import { formatNumber as number } from "../../shared/lib/format";

export function RecommendedTrade({
  active,
  isBestRoute,
}: {
  active: Route;
  isBestRoute: boolean;
}) {
  return (
    <section className="recommendation">
      <div className="route-main">
        <div className="tag">
          <span className="status-dot" />
          {isBestRoute ? "HIGHEST ESTIMATED PROFIT" : "SELECTED ROUTE"}
        </div>
        <div className="commodity">
          <div className="cargo-icon">
            <Package size={31} strokeWidth={1.3} />
          </div>
          <div>
            <h2>{active.commodity}</h2>
            <span>
              {number(active.quantity)} SCU cargo ·{" "}
              {active.local
                ? "Includes your price report"
                : "UEX market prices"}
            </span>
          </div>
        </div>
        <div className="journey">
          <div>
            <span className="step-label">
              <span className="step-dot" /> BUY AT
            </span>
            <strong>{active.origin.name}</strong>
            <small>{number(active.buy)} aUEC / SCU</small>
          </div>
          <ArrowRight className="journey-arrow" size={21} />
          <div>
            <span className="step-label">
              <MapPin size={11} /> SELL AT
            </span>
            <strong>{active.destination.name}</strong>
            <small>{number(active.sell)} aUEC / SCU</small>
          </div>
        </div>
      </div>
      <div className="profit-panel">
        <span className="eyebrow">ESTIMATED CARGO PROFIT</span>
        <div className="profit-value">+{number(active.profit)}</div>
        <span className="unit">aUEC per run</span>
        <div className="margin">
          <TrendingUp size={14} /> {active.margin.toFixed(1)}% return on cargo
        </div>
        <dl>
          <div>
            <dt>Purchase cost</dt>
            <dd>
              {number(active.cost)} <span>aUEC</span>
            </dd>
          </div>
          <div>
            <dt>Sale revenue</dt>
            <dd>
              {number(active.quantity * active.sell)} <span>aUEC</span>
            </dd>
          </div>
        </dl>
      </div>
      <div className="route-footer">
        <span>
          <Activity size={13} /> Buy report: {age(active.buyTime)} · Sell
          report: {age(active.sellTime)}
        </span>
        <span>
          {active.unknownStock
            ? "Stock or demand unknown"
            : `${number(active.quantity)} SCU within reported stock & demand`}
        </span>
      </div>
    </section>
  );
}
