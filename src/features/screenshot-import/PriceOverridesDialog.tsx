import { Camera, X } from "lucide-react";
import { age, type Market, type Observation } from "../trading/trading";
import { formatNumber as number } from "../../shared/lib/format";

interface PriceOverridesDialogProps {
  market: Market | null;
  observations: Observation[];
  onClose: () => void;
  onRemove: (id: string) => void;
}

export function PriceOverridesDialog({
  market,
  observations,
  onClose,
  onRemove,
}: PriceOverridesDialogProps) {
  return (
    <div className="modal-backdrop">
      <section className="modal">
        <div className="modal-heading">
          <div>
            <span className="eyebrow">LOCAL PRICE INTELLIGENCE</span>
            <h2>Your price overrides</h2>
          </div>
          <button onClick={() => onClose()} aria-label="Close price overrides">
            <X size={20} />
          </button>
        </div>
        <p className="muted">
          Saved on this device. A price is used only while its observation is
          newer than the UEX report.
        </p>
        <div className="observations">
          {observations.length ? (
            observations.map((o) => (
              <div key={o.id} className="observation">
                <div>
                  <strong>
                    {market?.prices.find(
                      (p) => p.id_commodity === o.commodityId,
                    )?.commodity_name ?? `Commodity ${o.commodityId}`}
                  </strong>
                  <small>
                    {market?.terminals.find((t) => t.id === o.terminalId)?.name}{" "}
                    · {o.side} · {age(o.observedAt)}
                  </small>
                </div>
                <span>{number(o.price)} / SCU</span>
                <button
                  title="Remove override and restore UEX price"
                  onClick={() => onRemove(o.id)}
                >
                  <X size={16} />
                </button>
              </div>
            ))
          ) : (
            <div className="empty-state">
              <Camera size={25} />
              <p>
                No local prices yet. Import a terminal screenshot to add one.
              </p>
            </div>
          )}
        </div>
      </section>
    </div>
  );
}
