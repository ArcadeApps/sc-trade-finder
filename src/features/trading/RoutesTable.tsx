import { ArrowDown, ArrowUpRight, Package } from "lucide-react";
import { routeKey } from "./use-trading";
import type { Route } from "./trading";
import { formatNumber as number } from "../../shared/lib/format";

interface RoutesTableProps {
  routes: Route[];
  active: Route | undefined;
  onSelect: (key: string) => void;
}

export function RoutesTable({ routes, active, onSelect }: RoutesTableProps) {
  return (
    <section className="alternatives">
      <div className="section-heading">
        <h2>
          <ArrowUpRight size={17} /> Available routes{" "}
          <span className="count">{routes.length}</span>
        </h2>
        <span className="muted">Ranked by total cargo profit</span>
      </div>
      <div className="table-scroll">
        <table>
          <thead>
            <tr>
              <th>COMMODITY / DESTINATION</th>
              <th>BUY / SELL PER SCU</th>
              <th>CARGO</th>
              <th>
                EST. PROFIT <ArrowDown size={11} />
              </th>
            </tr>
          </thead>
          <tbody>
            {routes.slice(0, 30).map((r) => (
              <tr
                key={routeKey(r)}
                className={
                  active && routeKey(active) === routeKey(r) ? "selected" : ""
                }
                onClick={() => onSelect(routeKey(r))}
              >
                <td>
                  <button
                    className="route-choice"
                    onClick={() => onSelect(routeKey(r))}
                  >
                    <span className="mini-cargo">
                      <Package size={16} />
                    </span>
                    <span>
                      <strong>
                        {r.commodity}
                        {r.local && (
                          <span className="local-badge">YOUR PRICE</span>
                        )}
                      </strong>
                      <small>
                        {r.destination.name}{" "}
                        <span>· {r.destination.star_system_name}</span>
                      </small>
                    </span>
                  </button>
                </td>
                <td>
                  {number(r.buy)} <span className="dim">/</span>{" "}
                  {number(r.sell)}
                </td>
                <td>
                  {number(r.quantity)} <span className="dim">SCU</span>
                </td>
                <td className="profit-cell">
                  +{number(r.profit)}
                  <small>{r.margin.toFixed(1)}% margin</small>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
        {!routes.length && (
          <p className="table-empty">
            Routes will appear here when a profitable trade is available.
          </p>
        )}
      </div>
      {routes.length > 30 && (
        <p className="table-note">
          Showing the 30 highest profit routes of {routes.length}.
        </p>
      )}
    </section>
  );
}
