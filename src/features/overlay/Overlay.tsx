import { useEffect, useState } from "react";
import { formatInteger as format } from "../../shared/lib/format";
import {
  anchors,
  anchorAxes,
  placementStyle,
  type WidgetAnchor,
  type WidgetPlacement,
} from "./position";
import { locationLabel, type GameLogState } from "../game-log/game-log";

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
  widgets: Record<WidgetId, WidgetPlacement & { enabled: boolean }>;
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
  enabled: true,
  displayId: "primary",
  opacity: 90,
  clickThrough: true,
  widgets: {
    route: { enabled: true, anchor: "TopLeft", marginX: 24, marginY: 24 },
    location: { enabled: true, anchor: "BottomLeft", marginX: 24, marginY: 24 },
    cargo: { enabled: false, anchor: "TopRight", marginX: 24, marginY: 24 },
    market: { enabled: false, anchor: "BottomRight", marginX: 24, marginY: 24 },
  },
};
// Widget height follows its live content, so keep the placement bounds current.
function measureWidget(element: HTMLElement | null) {
  if (!element) return;
  const measure = () => {
    element.style.setProperty("--widget-width", `${element.offsetWidth}px`);
    element.style.setProperty("--widget-height", `${element.offsetHeight}px`);
  };
  measure();
  const observer = new ResizeObserver(measure);
  observer.observe(element);
  return () => observer.disconnect();
}

export function OverlaySettingsTab() {
  const [draft, setDraft] = useState<OverlaySettings>(defaults);
  const [displays, setDisplays] = useState<OverlayState["displays"]>([]);
  const [ready, setReady] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [saved, setSaved] = useState(false);
  const [selected, setSelected] = useState<WidgetId>("route");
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
  const axes = anchorAxes(widget.anchor);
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
            Choose a screen location for each widget, then fine-tune its margins
            in pixels. Click a widget in the preview to select it.
          </p>
          <div
            className="overlay-preview"
            style={{
              aspectRatio: display
                ? `${display.width} / ${display.height}`
                : "16 / 9",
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
                  ref={measureWidget}
                  type="button"
                  aria-pressed={selected === id}
                  className={`preview-widget ${selected === id ? "selected" : ""}`}
                  style={{
                    ...placementStyle(
                      draft.widgets[id],
                      display?.width ?? 1920,
                      display?.height ?? 1080,
                    ),
                    opacity: draft.opacity / 100,
                  }}
                  onClick={() => setSelected(id)}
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
              <label htmlFor="widget-anchor">Screen location</label>
              <select
                id="widget-anchor"
                value={widget.anchor}
                onChange={(e) => {
                  const anchor = e.target.value as WidgetAnchor;
                  const next = anchorAxes(anchor);
                  updateWidget(selected, {
                    anchor,
                    marginX:
                      next.x === 50
                        ? widget.marginX
                        : Math.max(0, widget.marginX),
                    marginY:
                      next.y === 50
                        ? widget.marginY
                        : Math.max(0, widget.marginY),
                  });
                }}
              >
                {Object.entries(anchors).map(([value, label]) => (
                  <option key={value} value={value}>
                    {label}
                  </option>
                ))}
              </select>
            </div>
            <div>
              <label htmlFor="widget-margin-x">
                {axes.x === 0
                  ? "Left margin"
                  : axes.x === 100
                    ? "Right margin"
                    : "Horizontal offset"}{" "}
                (px)
              </label>
              <input
                id="widget-margin-x"
                type="number"
                min={axes.x === 50 ? -10000 : 0}
                max="10000"
                step="1"
                value={widget.marginX}
                onChange={(e) =>
                  updateWidget(selected, {
                    marginX: Math.min(
                      10000,
                      Math.max(
                        axes.x === 50 ? -10000 : 0,
                        Number(e.target.value),
                      ),
                    ),
                  })
                }
              />
            </div>
            <div>
              <label htmlFor="widget-margin-y">
                {axes.y === 0
                  ? "Top margin"
                  : axes.y === 100
                    ? "Bottom margin"
                    : "Vertical offset"}{" "}
                (px)
              </label>
              <input
                id="widget-margin-y"
                type="number"
                min={axes.y === 50 ? -10000 : 0}
                max="10000"
                step="1"
                value={widget.marginY}
                onChange={(e) =>
                  updateWidget(selected, {
                    marginY: Math.min(
                      10000,
                      Math.max(
                        axes.y === 50 ? -10000 : 0,
                        Number(e.target.value),
                      ),
                    ),
                  })
                }
              />
            </div>
          </div>
          <p className="privacy">
            Margins move widgets inward from the selected edges. Center offsets
            move right or down when positive, left or up when negative. Large
            margins stop at the screen boundary.
          </p>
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
  const [size, setSize] = useState({
    width: window.innerWidth,
    height: window.innerHeight,
  });
  useEffect(() => {
    const resize = () =>
      setSize({ width: window.innerWidth, height: window.innerHeight });
    window.addEventListener("resize", resize);
    return () => window.removeEventListener("resize", resize);
  }, []);
  const [settings, setSettings] = useState<OverlaySettings>(defaults);
  const [data, setData] = useState<OverlayData | null>(null);
  useEffect(() => {
    document.documentElement.classList.add("overlay-document");
    const desktop = window.desktop;
    if (!desktop) return;
    let active = true;
    // A live event is newer than the initial IPC snapshot, even if it arrives first.
    let receivedState = false;
    let receivedData = false;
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
              ref={measureWidget}
              style={{
                ...placementStyle(widget, size.width, size.height),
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
                    {data?.gameLog?.session === "offline" &&
                    data.gameLog.status !== "game-not-running"
                      ? "Offline · "
                      : ""}
                    {locationLabel(data?.gameLog ?? null)}
                  </strong>
                  <p>
                    {data?.gameLog?.error ||
                      (data?.gameLog?.status === "game-not-running"
                        ? "Game.log monitoring paused"
                        : data?.gameLog?.observedAt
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
