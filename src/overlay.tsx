import { useEffect, useRef, useState } from "react";
import { locationLabel, type GameLogState } from "./game-log";

export const widgetNames = {
  route: "Selected trade route",
  location: "Last detected location",
  cargo: "Cargo & budget",
  market: "Market status",
};
export type WidgetId = keyof typeof widgetNames;
export interface OverlaySettings {
  enabled: boolean;
  displayId: string;
  opacity: number;
  clickThrough: boolean;
  widgets: Record<WidgetId, { enabled: boolean; x: number; y: number }>;
}
export interface OverlayState {
  settings: OverlaySettings;
  displays: {
    id: string;
    label: string;
    width: number;
    height: number;
    primary: boolean;
  }[];
}
export interface OverlayData {
  route: {
    commodity: string;
    origin: string;
    destination: string;
    quantity: number;
    profit: number;
  } | null;
  gameLog: GameLogState | null;
  cargo: number;
  budget: number;
  fetchedAt: number | null;
}
const ids = Object.keys(widgetNames) as WidgetId[];
const defaults: OverlaySettings = {
  enabled: false,
  displayId: "primary",
  opacity: 90,
  clickThrough: true,
  widgets: {
    route: { enabled: true, x: 3, y: 5 },
    location: { enabled: true, x: 3, y: 80 },
    cargo: { enabled: false, x: 75, y: 5 },
    market: { enabled: false, x: 75, y: 80 },
  },
};
const format = (value: number) =>
  new Intl.NumberFormat("en-US", { maximumFractionDigits: 0 }).format(value);

export function OverlaySettingsTab() {
  const [draft, setDraft] = useState<OverlaySettings>(defaults);
  const [displays, setDisplays] = useState<OverlayState["displays"]>([]);
  const [ready, setReady] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [saved, setSaved] = useState(false);
  const [selected, setSelected] = useState<WidgetId>("route");
  const preview = useRef<HTMLDivElement>(null);
  const drag = useRef<{
    id: WidgetId;
    x: number;
    y: number;
    startX: number;
    startY: number;
  } | null>(null);
  useEffect(() => {
    let active = true;
    const desktop = window.desktop;
    if (!desktop) return;
    const unsubscribe = desktop.onOverlayState((state) => {
      if (active) setDisplays(state.displays);
    });
    void desktop
      .getOverlayState()
      .then((state) => {
        if (!active) return;
        setDraft(state.settings);
        setDisplays(state.displays);
        setReady(true);
      })
      .catch(() => {
        if (active)
          setError(
            "Could not load overlay settings. Reopen this tab to retry.",
          );
      });
    return () => {
      active = false;
      unsubscribe();
    };
  }, []);
  function update(patch: Partial<OverlaySettings>) {
    setDraft((value) => ({ ...value, ...patch }));
    setSaved(false);
  }
  function updateWidget(
    id: WidgetId,
    patch: Partial<OverlaySettings["widgets"][WidgetId]>,
  ) {
    setDraft((value) => ({
      ...value,
      widgets: { ...value.widgets, [id]: { ...value.widgets[id], ...patch } },
    }));
    setSaved(false);
  }
  async function save(event: React.FormEvent) {
    event.preventDefault();
    if (!window.desktop || busy || !ready) return;
    setBusy(true);
    setError("");
    setSaved(false);
    try {
      const state = await window.desktop.saveOverlaySettings(draft);
      setDraft(state.settings);
      setDisplays(state.displays);
      setSaved(true);
    } catch (e) {
      setError(
        e instanceof Error ? e.message : "Could not save overlay settings.",
      );
    } finally {
      setBusy(false);
    }
  }
  const display =
    displays.find((item) => item.id === draft.displayId) ??
    displays.find((item) => item.primary);
  const widget = draft.widgets[selected];
  return (
    <div>
      <h2>In-game overlay</h2>
      <p>
        Keep small trading widgets above your game. Choose a monitor and arrange
        your layout, then apply it.
      </p>
      {!window.desktop && (
        <p className="banner">
          Overlay configuration is available in the desktop app.
        </p>
      )}
      <form onSubmit={save}>
        <fieldset className="overlay-fields" disabled={!ready || busy}>
          <label className="check-label">
            <input
              type="checkbox"
              checked={draft.enabled}
              onChange={(e) => update({ enabled: e.target.checked })}
            />{" "}
            Enable overlay
          </label>
          <div className="overlay-options">
            <div>
              <label htmlFor="overlay-display">Monitor</label>
              <select
                id="overlay-display"
                value={draft.displayId}
                onChange={(e) => update({ displayId: e.target.value })}
              >
                <option value="primary">Follow primary monitor</option>
                {displays.map((item) => (
                  <option key={item.id} value={item.id}>
                    {item.label} · {item.width} × {item.height}
                    {item.primary ? " · Primary" : ""}
                  </option>
                ))}
                {draft.displayId !== "primary" &&
                  !displays.some((item) => item.id === draft.displayId) && (
                    <option value={draft.displayId}>
                      Disconnected monitor · using primary
                    </option>
                  )}
              </select>
            </div>
            <div>
              <label htmlFor="overlay-opacity">
                Widget opacity · {draft.opacity}%
              </label>
              <input
                id="overlay-opacity"
                type="range"
                min="20"
                max="100"
                value={draft.opacity}
                onChange={(e) => update({ opacity: Number(e.target.value) })}
              />
            </div>
          </div>
          <label className="check-label">
            <input
              type="checkbox"
              checked={draft.clickThrough}
              onChange={(e) => update({ clickThrough: e.target.checked })}
            />{" "}
            Pass mouse clicks through to the game
          </label>
          <p className="privacy">
            Ctrl + Shift + Space shows or hides the overlay. Ctrl + Shift + X
            temporarily toggles click-through. Turning click-through off makes
            the overlay capture mouse input across the selected monitor.
          </p>
          <h3>Widgets & placement</h3>
          <div className="widget-toggles">
            {ids.map((id) => (
              <label key={id} className="check-label">
                <input
                  type="checkbox"
                  checked={draft.widgets[id].enabled}
                  onChange={(e) =>
                    updateWidget(id, { enabled: e.target.checked })
                  }
                />
                {widgetNames[id]}
              </label>
            ))}
          </div>
          <p className="privacy">
            Drag a widget in the monitor preview, or select it and adjust its
            position below. Positions run from 0% at the left/top edge to 100%
            at the right/bottom edge.
          </p>
          <div
            className="overlay-preview"
            ref={preview}
            style={{
              aspectRatio: display
                ? `${display.width} / ${display.height}`
                : "16 / 9",
            }}
            onPointerMove={(event) => {
              if (!drag.current || !preview.current) return;
              const bounds = preview.current.getBoundingClientRect();
              const target = event.currentTarget.querySelector<HTMLElement>(
                `[data-widget="${drag.current.id}"]`,
              );
              if (!target) return;
              const travelX = bounds.width - target.offsetWidth;
              const travelY = bounds.height - target.offsetHeight;
              updateWidget(drag.current.id, {
                x: Math.round(
                  Math.max(
                    0,
                    Math.min(
                      100,
                      drag.current.x +
                        ((event.clientX - drag.current.startX) /
                          Math.max(1, travelX)) *
                          100,
                    ),
                  ),
                ),
                y: Math.round(
                  Math.max(
                    0,
                    Math.min(
                      100,
                      drag.current.y +
                        ((event.clientY - drag.current.startY) /
                          Math.max(1, travelY)) *
                          100,
                    ),
                  ),
                ),
              });
            }}
            onPointerUp={() => {
              drag.current = null;
            }}
            onPointerCancel={() => {
              drag.current = null;
            }}
          >
            <span className="preview-caption">
              {display?.label || "Monitor preview"}
            </span>
            {ids
              .filter((id) => draft.widgets[id].enabled)
              .map((id) => (
                <button
                  key={id}
                  data-widget={id}
                  type="button"
                  aria-pressed={selected === id}
                  className={`preview-widget ${selected === id ? "selected" : ""}`}
                  style={{
                    left: `${draft.widgets[id].x}%`,
                    top: `${draft.widgets[id].y}%`,
                    transform: `translate(-${draft.widgets[id].x}%, -${draft.widgets[id].y}%)`,
                    opacity: draft.opacity / 100,
                  }}
                  onClick={() => setSelected(id)}
                  onPointerDown={(event) => {
                    setSelected(id);
                    drag.current = {
                      id,
                      ...draft.widgets[id],
                      startX: event.clientX,
                      startY: event.clientY,
                    };
                    event.currentTarget.parentElement?.setPointerCapture(
                      event.pointerId,
                    );
                  }}
                >
                  {widgetNames[id]}
                </button>
              ))}
            {!ids.some((id) => draft.widgets[id].enabled) && (
              <span className="preview-empty">
                Enable a widget to arrange it here.
              </span>
            )}
          </div>
          <div className="widget-position">
            <div>
              <label htmlFor="overlay-widget">Position widget</label>
              <select
                id="overlay-widget"
                value={selected}
                onChange={(e) => setSelected(e.target.value as WidgetId)}
              >
                {ids.map((id) => (
                  <option key={id} value={id}>
                    {widgetNames[id]}
                    {draft.widgets[id].enabled ? "" : " (hidden)"}
                  </option>
                ))}
              </select>
            </div>
            <div>
              <label htmlFor="widget-x">Horizontal · {widget.x}%</label>
              <input
                id="widget-x"
                type="range"
                min="0"
                max="100"
                value={widget.x}
                onChange={(e) =>
                  updateWidget(selected, { x: Number(e.target.value) })
                }
              />
            </div>
            <div>
              <label htmlFor="widget-y">Vertical · {widget.y}%</label>
              <input
                id="widget-y"
                type="range"
                min="0"
                max="100"
                value={widget.y}
                onChange={(e) =>
                  updateWidget(selected, { y: Number(e.target.value) })
                }
              />
            </div>
          </div>
          <div className="overlay-actions">
            <button className="primary" type="submit">
              {busy ? "Applying…" : "Apply overlay settings"}
            </button>
            <button
              className="secondary"
              type="button"
              onClick={() => {
                setDraft(defaults);
                setSaved(false);
              }}
            >
              Reset to defaults
            </button>
          </div>
        </fieldset>
        {saved && (
          <p role="status">
            Overlay settings saved.{" "}
            {draft.enabled ? "Your layout is active." : "Overlay disabled."}
          </p>
        )}
        {error && (
          <p className="banner warning" role="alert">
            {error}
          </p>
        )}
      </form>
    </div>
  );
}

export function OverlayView() {
  const [settings, setSettings] = useState<OverlaySettings>(defaults);
  const [data, setData] = useState<OverlayData | null>(null);
  useEffect(() => {
    document.documentElement.classList.add("overlay-document");
    const desktop = window.desktop;
    if (!desktop) return;
    let active = true,
      receivedState = false,
      receivedData = false;
    const offState = desktop.onOverlayState((state) => {
      receivedState = true;
      if (active) setSettings(state.settings);
    });
    const offData = desktop.onOverlayData((value) => {
      receivedData = true;
      if (active) setData(value);
    });
    void desktop
      .getOverlayState()
      .then((state) => {
        if (active && !receivedState) setSettings(state.settings);
      })
      .catch(() => {});
    void desktop
      .getOverlayData()
      .then((value) => {
        if (active && !receivedData) setData(value);
      })
      .catch(() => {});
    return () => {
      active = false;
      offState();
      offData();
    };
  }, []);
  return (
    <div className="overlay-canvas" aria-label="Trading overlay">
      {ids
        .filter((id) => settings.widgets[id].enabled)
        .map((id) => {
          const widget = settings.widgets[id];
          return (
            <section
              key={id}
              className="live-widget"
              data-widget={id}
              style={{
                left: `${widget.x}%`,
                top: `${widget.y}%`,
                transform: `translate(-${widget.x}%, -${widget.y}%)`,
                opacity: settings.opacity / 100,
              }}
            >
              <h2>{widgetNames[id]}</h2>
              {id === "route" &&
                (data?.route ? (
                  <>
                    <strong>
                      {data.route.commodity} · {format(data.route.quantity)} SCU
                    </strong>
                    <p>
                      {data.route.origin} → {data.route.destination}
                    </p>
                    <b>+{format(data.route.profit)} aUEC estimated profit</b>
                  </>
                ) : (
                  <p>
                    Select a trade terminal in the companion to find a route.
                  </p>
                ))}
              {id === "location" && (
                <>
                  <strong>
                    {data?.gameLog?.session === "offline" ? "Offline · " : ""}
                    {locationLabel(data?.gameLog ?? null)}
                  </strong>
                  <p>
                    {data?.gameLog?.error ||
                      (data?.gameLog?.observedAt
                        ? `Last detected ${new Date(data.gameLog.observedAt).toLocaleTimeString()}`
                        : "Configure Game.log in settings.")}
                  </p>
                </>
              )}
              {id === "cargo" && (
                <>
                  <strong>{format(data?.cargo ?? 0)} SCU available</strong>
                  <p>{format(data?.budget ?? 0)} aUEC budget</p>
                </>
              )}
              {id === "market" && (
                <>
                  <strong>
                    {data?.fetchedAt ? "UEX market data" : "UEX not connected"}
                  </strong>
                  <p>
                    {data?.fetchedAt
                      ? `Synced ${new Date(data.fetchedAt).toLocaleString()}`
                      : "Waiting for market data…"}
                  </p>
                  <p>Community prices · verify in game</p>
                </>
              )}
            </section>
          );
        })}
    </div>
  );
}
