import React, { useEffect, useMemo, useRef, useState } from "react";
import { createRoot } from "react-dom/client";
import {
  Activity,
  ArrowDown,
  ArrowRight,
  ArrowUpRight,
  Camera,
  Check,
  ChevronDown,
  Crosshair,
  Expand,
  Layers,
  MapPin,
  Minus,
  Navigation,
  Package,
  RefreshCw,
  ScanLine,
  Settings2,
  ShieldCheck,
  TrendingUp,
  X,
} from "lucide-react";
import { createWorker, PSM } from "tesseract.js";
import workerUrl from "tesseract.js/dist/worker.min.js?url";
import {
  age,
  rankRoutes,
  type Market,
  type Observation,
  type Route,
} from "./trading";
import { fetchMarket, readStored, saveStored } from "./market";
import {
  detectScreenshotCommodities,
  type OcrWord,
  type ScreenshotContext,
  type TradeSide,
} from "./screenshot-import";
import { detectedLocationTerminals, terminalOrbit } from "./locations";
import { locationLabel, type GameLogState } from "./game-log";
import {
  OverlaySettingsTab,
  OverlayView,
  type OverlaySettings,
  type OverlayState,
  type OverlayData,
} from "./overlay";
import { AppearanceSettingsTab } from "./appearance";
import { normalizeFontScales, type FontScales } from "./appearance-settings";
import "./style.css";
declare global {
  interface Window {
    desktop?: {
      getOverlayState: () => Promise<OverlayState>;
      saveOverlaySettings: (value: OverlaySettings) => Promise<OverlayState>;
      onOverlayState: (callback: (value: OverlayState) => void) => () => void;
      publishOverlayData: (value: OverlayData) => void;
      getOverlayData: () => Promise<OverlayData | null>;
      onOverlayData: (callback: (value: OverlayData) => void) => () => void;
      getGameLogState: () => Promise<GameLogState>;
      browseGameLog: () => Promise<string | null>;
      saveGameLogPath: (value: string) => Promise<GameLogState>;
      onGameLogState: (callback: (value: GameLogState) => void) => () => void;
      action: (action: string) => void;
    };
  }
}
const number = (v: number) =>
  new Intl.NumberFormat("en-US", { maximumFractionDigits: 2 }).format(v);
function App() {
  const [settingsOpen, setSettingsOpen] = useState(false);
  const [fontScales, setFontScales] = useState(() =>
    normalizeFontScales(
      readStored("fontScales", null),
      readStored("fontScale", null),
    ),
  );
  const [fontScaleSaved, setFontScaleSaved] = useState(true);
  function updateFontScale(value: FontScales) {
    const next = normalizeFontScales(value);
    setFontScales(next);
    setFontScaleSaved(saveStored("fontScales", next));
  }
  const [gameLog, setGameLog] = useState<GameLogState | null>(null);
  useEffect(() => {
    const desktop = window.desktop;
    if (!desktop) return;
    let active = true;
    let received = false;
    const unsubscribe = desktop.onGameLogState((state) => {
      received = true;
      if (active) setGameLog(state);
    });
    void desktop
      .getGameLogState()
      .then((state) => {
        if (active && !received) setGameLog(state);
      })
      .catch(() => {
        if (active && !received)
          setGameLog({
            path: "",
            status: "error",
            location: null,
            locationId: null,
            observedAt: null,
            session: "unknown",
            error: "Could not connect to the log watcher.",
          });
      });
    return () => {
      active = false;
      unsubscribe();
    };
  }, []);
  const [market, setMarket] = useState<Market | null>(() =>
    readStored("market", null),
  );
  const [observations, setObservations] = useState<Observation[]>(() =>
    readStored("observations", []),
  );
  const [manualOriginId, setOriginId] = useState<number>(() =>
    readStored("origin", 0),
  );
  const [locationMode, setLocationMode] = useState<"manual" | "auto">(() =>
    readStored<"manual" | "auto">("locationMode", "manual") === "auto"
      ? "auto"
      : "manual",
  );
  const [autoTerminal, setAutoTerminal] = useState({ location: "", id: 0 });
  const automaticLocation = locationMode === "auto";
  const [selectedOrbit, setSelectedOrbit] = useState<string>(() =>
    readStored("orbit", ""),
  );
  const [cargo, setCargo] = useState<number>(() => readStored("cargo", 120));
  const [budget, setBudget] = useState<number>(() =>
    readStored("budget", 1000000),
  );
  const [sameSystem, setSameSystem] = useState(true),
    [loading, setLoading] = useState(false),
    [error, setError] = useState(""),
    [compact, setCompact] = useState(false);
  const [ocrOpen, setOcrOpen] = useState(false),
    [historyOpen, setHistoryOpen] = useState(false),
    [selected, setSelected] = useState("");
  const [notice, setNotice] = useState("");
  const refresh = async () => {
    setLoading(true);
    setError("");
    try {
      const data = await fetchMarket();
      setMarket(data);
      if (!saveStored("market", data))
        setNotice(
          "Market loaded, but local storage is full. It could not be cached.",
        );
    } catch (e) {
      setError(e instanceof Error ? e.message : "Could not reach UEX");
    } finally {
      setLoading(false);
    }
  };
  useEffect(() => {
    void refresh();
    const id = setInterval(() => void refresh(), 30 * 60 * 1000);
    return () => clearInterval(id);
  }, []);
  useEffect(() => {
    saveStored("origin", manualOriginId);
    saveStored("cargo", cargo);
    saveStored("budget", budget);
    saveStored("locationMode", locationMode);
  }, [manualOriginId, cargo, budget, locationMode]);
  const terminals = useMemo(
    () =>
      market?.terminals
        .filter((t) => t.is_available_live === 1 && t.is_available === 1)
        .sort((a, b) => a.name.localeCompare(b.name)) ?? [],
    [market],
  );
  const detectedLocation =
    gameLog && (gameLog.location || gameLog.locationId)
      ? locationLabel(gameLog)
      : null;
  const detectedTerminals = useMemo(
    () => detectedLocationTerminals(terminals, detectedLocation),
    [terminals, detectedLocation],
  );
  const autoOriginId =
    autoTerminal.location === detectedLocation &&
    detectedTerminals.some((t) => t.id === autoTerminal.id)
      ? autoTerminal.id
      : detectedTerminals.length === 1
        ? detectedTerminals[0].id
        : 0;
  const originId = automaticLocation ? autoOriginId : manualOriginId;
  const origin = terminals.find((t) => t.id === originId);
  const manualOrigin = terminals.find((t) => t.id === manualOriginId);
  // Derive the orbit from a saved terminal to preserve existing location settings.
  const savedOrbitTerminal = terminals.find(
    (t) =>
      JSON.stringify([
        t.star_system_name,
        t.id_orbit || t.orbit_name || t.planet_name || "Unspecified orbit",
      ]) === selectedOrbit,
  );
  const manualOrbit = manualOrigin
    ? terminalOrbit(manualOrigin).key
    : savedOrbitTerminal
      ? terminalOrbit(savedOrbitTerminal).key
      : selectedOrbit;
  const detectedOrbits = new Set(
    detectedTerminals.map((t) => terminalOrbit(t).key),
  );
  const currentOrbit = automaticLocation
    ? origin
      ? terminalOrbit(origin).key
      : detectedOrbits.size === 1
        ? detectedOrbits.values().next().value!
        : ""
    : manualOrbit;
  const orbits = useMemo(
    () =>
      Array.from(
        new Map(
          terminals.map((t) => {
            const orbit = terminalOrbit(t);
            return [orbit.key, orbit];
          }),
        ).values(),
      ).sort((a, b) => a.label.localeCompare(b.label)),
    [terminals],
  );
  const orbitTerminals = automaticLocation
    ? detectedTerminals
    : terminals.filter((t) => terminalOrbit(t).key === currentOrbit);
  useEffect(() => {
    saveStored("orbit", manualOrbit);
  }, [manualOrbit]);
  useEffect(() => {
    setSelected("");
  }, [originId]);
  const routes = useMemo(
    () =>
      market
        ? rankRoutes(market, observations, originId, cargo, budget, sameSystem)
        : [],
    [market, observations, originId, cargo, budget, sameSystem],
  );
  const routeKey = (r: Route) => `${r.commodityId}:${r.destination.id}`;
  const active = routes.find((r) => routeKey(r) === selected) ?? routes[0];
  useEffect(() => {
    window.desktop?.publishOverlayData({
      route: active
        ? {
            commodity: active.commodity,
            origin: active.origin.name,
            destination: active.destination.name,
            quantity: active.quantity,
            profit: active.profit,
          }
        : null,
      gameLog,
      cargo,
      budget,
      fetchedAt: market?.fetchedAt ?? null,
    });
  }, [active, gameLog, cargo, budget, market?.fetchedAt]);
  const saveObservations = (value: Observation[]) => {
    setObservations(value);
    if (!saveStored("observations", value))
      setNotice(
        "Changes are active for this session, but could not be saved locally.",
      );
  };
  const toggleCompact = () => {
    setCompact(!compact);
    window.desktop?.action(compact ? "expand" : "compact");
  };
  return (
    <div
      className={`shell ${compact ? "compact" : ""}`}
      style={
        {
          "--font-scale": fontScales.body / 100,
          "--heading-scale": fontScales.headings / 100,
          "--supporting-scale": fontScales.supporting / 100,
          "--profit-scale": fontScales.profit / 100,
        } as React.CSSProperties
      }
    >
      <header className="titlebar">
        <div className="brand">
          <div className="brandmark">
            <Navigation size={19} />
          </div>
          <strong>
            TRADE<span>FINDER</span>
          </strong>
          <span className="alpha">SC / 01</span>
        </div>
        <div className="window-controls">
          <span className="desktop-label">
            {window.desktop ? "DESKTOP COMPANION" : "TRADING COMPANION"}
          </span>
          <button
            title={settingsOpen ? "Back to trading" : "Settings"}
            aria-pressed={settingsOpen}
            onClick={() => setSettingsOpen(!settingsOpen)}
          >
            <Settings2 size={16} />
          </button>
          <button title="Toggle compact view" onClick={toggleCompact}>
            {compact ? <Expand size={15} /> : <Layers size={15} />}
          </button>
          {window.desktop && (
            <>
              <button
                title="Minimize"
                onClick={() => window.desktop?.action("minimize")}
              >
                <Minus size={16} />
              </button>
              <button
                title="Hide to tray"
                onClick={() => window.desktop?.action("close")}
              >
                <X size={16} />
              </button>
            </>
          )}
        </div>
      </header>
      <main>
        {settingsOpen ? (
          <SettingsPage
            fontScales={fontScales}
            fontScaleSaved={fontScaleSaved}
            onFontScaleChange={updateFontScale}
            state={gameLog}
            onSaved={setGameLog}
            onBack={() => setSettingsOpen(false)}
          />
        ) : (
          <>
            <div className="page-heading">
              <div>
                <div className="eyebrow">
                  <span className="status-dot" /> YOUR NEXT PROFITABLE MOVE
                </div>
                <h1>
                  Trade intelligence<span>.</span>
                </h1>
                <p>The right cargo. The right destination.</p>
              </div>
              <button
                className="secondary import-button"
                onClick={() => setOcrOpen(true)}
                disabled={!market}
              >
                <ScanLine size={17} /> Import screenshot
              </button>
            </div>
            {error && (
              <div className="banner warning">
                {error}.{" "}
                {market
                  ? "Showing cached UEX data."
                  : "Check your connection and retry."}
                <button onClick={() => void refresh()}>Retry</button>
              </div>
            )}
            {notice && (
              <div className="banner">
                {notice}
                <button onClick={() => setNotice("")}>Dismiss</button>
              </div>
            )}
            <section className="config-panel">
              <div className="location-field">
                <div className="location-heading">
                  <label htmlFor="orbit">
                    <MapPin size={14} /> CURRENT ORBIT
                  </label>
                  <button
                    type="button"
                    className="location-mode"
                    role="switch"
                    aria-label="Use detected player location"
                    aria-checked={automaticLocation}
                    onClick={() =>
                      setLocationMode(automaticLocation ? "manual" : "auto")
                    }
                  >
                    <span className="location-mode-track">
                      <span />
                    </span>
                    {automaticLocation ? "AUTO" : "MANUAL"}
                  </button>
                </div>
                <div className="select-wrap">
                  <select
                    id="orbit"
                    value={currentOrbit}
                    disabled={automaticLocation}
                    onChange={(e) => {
                      setSelectedOrbit(e.target.value);
                      setOriginId(0);
                      setSelected("");
                    }}
                  >
                    <option value="">
                      {automaticLocation
                        ? detectedTerminals.length
                          ? "Choose a trade terminal below"
                          : "Waiting for detected location"
                        : "Select your current orbit"}
                    </option>
                    {orbits.map((orbit) => (
                      <option key={orbit.key} value={orbit.key}>
                        {orbit.label}
                      </option>
                    ))}
                  </select>
                  <ChevronDown size={16} />
                </div>
                <label htmlFor="location" className="terminal-label">
                  <Navigation size={14} /> TRADE TERMINAL
                </label>
                <div className="select-wrap">
                  <select
                    id="location"
                    value={originId}
                    disabled={
                      automaticLocation
                        ? !detectedTerminals.length
                        : !currentOrbit
                    }
                    onChange={(e) => {
                      if (automaticLocation) {
                        setAutoTerminal({
                          location: detectedLocation ?? "",
                          id: Number(e.target.value),
                        });
                      } else {
                        setOriginId(Number(e.target.value));
                      }
                      setSelected("");
                    }}
                  >
                    <option value={0}>
                      {currentOrbit ||
                      (automaticLocation && detectedTerminals.length)
                        ? "Select your trade terminal"
                        : "Choose an orbit first"}
                    </option>
                    {orbitTerminals.map((t) => (
                      <option key={t.id} value={t.id}>
                        {t.name}
                        {t.moon_name ? ` · ${t.moon_name}` : ""}
                      </option>
                    ))}
                  </select>
                  <ChevronDown size={16} />
                </div>
                <small>
                  {automaticLocation
                    ? !window.desktop
                      ? "Auto location requires the desktop app"
                      : !detectedLocation
                        ? locationLabel(gameLog)
                        : !detectedTerminals.length
                          ? `${detectedLocation} · No matching trade terminal in market data`
                          : `${detectedLocation} · Following player location${detectedTerminals.length > 1 ? " · Choose a trade terminal" : ""}`
                    : origin
                      ? [
                          origin.star_system_name,
                          origin.planet_name,
                          origin.moon_name,
                        ]
                          .filter(Boolean)
                          .join(" / ")
                      : currentOrbit
                        ? `${orbitTerminals.length} trade terminals in this orbit`
                        : "Choose an orbit, then where you will buy cargo"}
                </small>
              </div>
              <div className="input-field">
                <label htmlFor="cargo">
                  <Package size={14} /> CARGO CAPACITY
                </label>
                <div>
                  <input
                    id="cargo"
                    type="number"
                    min="1"
                    max="100000"
                    step="1"
                    value={cargo}
                    onChange={(e) => setCargo(Number(e.target.value))}
                  />
                  <span>SCU</span>
                </div>
                <small>Available cargo space</small>
              </div>
              <div className="input-field">
                <label htmlFor="budget">
                  <TrendingUp size={14} /> AVAILABLE CAPITAL
                </label>
                <div>
                  <input
                    id="budget"
                    type="number"
                    min="0"
                    step="1000"
                    value={budget}
                    onChange={(e) => setBudget(Number(e.target.value))}
                  />
                  <span>aUEC</span>
                </div>
                <small>Maximum purchase budget</small>
              </div>
            </section>
            <div className="section-heading">
              <h2>
                <Crosshair size={16} /> Recommended trade
              </h2>
              <label className="checkbox">
                <input
                  type="checkbox"
                  checked={sameSystem}
                  onChange={(e) => {
                    setSameSystem(e.target.checked);
                    setSelected("");
                    void refresh();
                  }}
                />{" "}
                Same system only
              </label>
            </div>
            {active ? (
              <section className="recommendation">
                <div className="route-main">
                  <div className="tag">
                    <span className="status-dot" />
                    {routeKey(active) === routeKey(routes[0])
                      ? "HIGHEST ESTIMATED PROFIT"
                      : "SELECTED ROUTE"}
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
                    <TrendingUp size={14} /> {active.margin.toFixed(1)}% return
                    on cargo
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
                        {number(active.quantity * active.sell)}{" "}
                        <span>aUEC</span>
                      </dd>
                    </div>
                  </dl>
                </div>
                <div className="route-footer">
                  <span>
                    <Activity size={13} /> Buy report: {age(active.buyTime)} ·
                    Sell report: {age(active.sellTime)}
                  </span>
                  <span>
                    {active.unknownStock
                      ? "Stock or demand unknown"
                      : `${number(active.quantity)} SCU within reported stock & demand`}
                  </span>
                </div>
              </section>
            ) : (
              <section className="empty-state">
                <Crosshair size={30} />
                <h2>
                  {!market
                    ? loading
                      ? "Connecting to UEX…"
                      : "Market data unavailable"
                    : !origin
                      ? "Where are you trading?"
                      : "No profitable routes found"}
                </h2>
                <p>
                  {!origin
                    ? "Select a terminal above to find your next trade."
                    : "Try another terminal, increase your budget, or include other systems. Zero reported stock or demand excludes a route."}
                </p>
              </section>
            )}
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
                          active && routeKey(active) === routeKey(r)
                            ? "selected"
                            : ""
                        }
                        onClick={() => setSelected(routeKey(r))}
                      >
                        <td>
                          <button
                            className="route-choice"
                            onClick={() => setSelected(routeKey(r))}
                          >
                            <span className="mini-cargo">
                              <Package size={16} />
                            </span>
                            <span>
                              <strong>
                                {r.commodity}
                                {r.local && (
                                  <span className="local-badge">
                                    YOUR PRICE
                                  </span>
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
                    Routes will appear here when a profitable trade is
                    available.
                  </p>
                )}
              </div>
              {routes.length > 30 && (
                <p className="table-note">
                  Showing the 30 highest profit routes of {routes.length}.
                </p>
              )}
            </section>
            <section className="data-strip">
              <div>
                <ShieldCheck size={17} />
                <div>
                  <strong>Community data, your corrections.</strong>
                  <p>
                    UEX baseline + locally saved screenshot reports. Verify
                    stock and prices in game.
                  </p>
                </div>
              </div>
              <button
                className="text-button"
                onClick={() => setHistoryOpen(true)}
              >
                {observations.length} price{" "}
                {observations.length === 1 ? "override" : "overrides"}{" "}
                <ArrowUpRight size={14} />
              </button>
            </section>
          </>
        )}
      </main>
      <div className="location-status" role="status" aria-live="polite">
        <MapPin size={15} />
        <div
          title={
            [
              gameLog?.location,
              gameLog?.locationId
                ? `Inventory ID: ${gameLog.locationId}`
                : null,
            ]
              .filter(Boolean)
              .join(" · ") || undefined
          }
        >
          <strong>
            {gameLog?.status === "game-not-running"
              ? ""
              : gameLog?.session === "offline"
                ? "Offline · last detected: "
                : "Last detected: "}
            {locationLabel(gameLog)}
          </strong>
          <span>
            {gameLog?.observedAt
              ? new Date(gameLog.observedAt).toLocaleString() + " · "
              : ""}
            {gameLog?.error ||
              (gameLog?.status === "watching"
                ? "Watching Game.log"
                : gameLog?.status === "waiting"
                  ? "Checking for Star Citizen…"
                  : gameLog?.status === "game-not-running"
                    ? "Game.log monitoring paused"
                    : "")}
          </span>
        </div>
      </div>
      <footer>
        <span>
          <span className={`status-dot ${market ? "" : "offline"}`} />
          {market ? `UEX synced ${age(market.fetchedAt)}` : "UEX not connected"}
          <button
            className={loading ? "spin" : ""}
            title="Refresh UEX market data"
            disabled={loading}
            onClick={() => void refresh()}
          >
            <RefreshCw size={13} />
          </button>
        </span>
        <span>
          {window.desktop
            ? "Ctrl Shift Space · show / hide"
            : "Manual location"}{" "}
          <i />{" "}
          {window.desktop ? "Ctrl Shift X · click-through" : "Prices per SCU"}
        </span>
      </footer>
      {ocrOpen && market && (
        <OcrDialog
          market={market}
          originId={originId}
          onClose={() => setOcrOpen(false)}
          onSave={(batch) => {
            const replaced = new Set(
              batch.map((o) => `${o.terminalId}:${o.commodityId}:${o.side}`),
            );
            saveObservations([
              ...observations.filter(
                (o) =>
                  !replaced.has(`${o.terminalId}:${o.commodityId}:${o.side}`),
              ),
              ...batch,
            ]);
            setOcrOpen(false);
            setNotice(
              `${batch.length} reviewed ${batch.length === 1 ? "price is" : "prices are"} now used in trade recommendations.`,
            );
          }}
        />
      )}
      {historyOpen && (
        <div className="modal-backdrop">
          <section className="modal">
            <div className="modal-heading">
              <div>
                <span className="eyebrow">LOCAL PRICE INTELLIGENCE</span>
                <h2>Your price overrides</h2>
              </div>
              <button
                onClick={() => setHistoryOpen(false)}
                aria-label="Close price overrides"
              >
                <X size={20} />
              </button>
            </div>
            <p className="muted">
              Saved on this device. A price is used only while its observation
              is newer than the UEX report.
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
                        {
                          market?.terminals.find((t) => t.id === o.terminalId)
                            ?.name
                        }{" "}
                        · {o.side} · {age(o.observedAt)}
                      </small>
                    </div>
                    <span>{number(o.price)} / SCU</span>
                    <button
                      title="Remove override and restore UEX price"
                      onClick={() =>
                        saveObservations(
                          observations.filter((p) => p.id !== o.id),
                        )
                      }
                    >
                      <X size={16} />
                    </button>
                  </div>
                ))
              ) : (
                <div className="empty-state">
                  <Camera size={25} />
                  <p>
                    No local prices yet. Import a terminal screenshot to add
                    one.
                  </p>
                </div>
              )}
            </div>
          </section>
        </div>
      )}
    </div>
  );
}
function SettingsPage({
  fontScales,
  fontScaleSaved,
  onFontScaleChange,
  state,
  onSaved,
  onBack,
}: {
  fontScales: FontScales;
  fontScaleSaved: boolean;
  onFontScaleChange: (value: FontScales) => void;
  state: GameLogState | null;
  onSaved: (state: GameLogState) => void;
  onBack: () => void;
}) {
  const tabs = ["appearance", "log", "overlay"] as const;
  const [tab, setTab] = useState<(typeof tabs)[number]>("appearance");
  const [logPath, setLogPath] = useState(state?.path || "");
  const [dirty, setDirty] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [saved, setSaved] = useState(false);
  useEffect(() => {
    if (!dirty) setLogPath(state?.path || "");
  }, [state?.path, dirty]);
  async function browse() {
    setError("");
    try {
      const selected = await window.desktop?.browseGameLog();
      if (selected) {
        setLogPath(selected);
        setDirty(true);
        setSaved(false);
      }
    } catch (e) {
      setError(e instanceof Error ? e.message : "Could not open file picker.");
    }
  }
  async function save(event: React.FormEvent) {
    event.preventDefault();
    if (!window.desktop || busy) return;
    setBusy(true);
    setError("");
    setSaved(false);
    try {
      const next = await window.desktop.saveGameLogPath(logPath);
      onSaved(next);
      setLogPath(next.path);
      setDirty(false);
      setSaved(true);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Could not save settings.");
    } finally {
      setBusy(false);
    }
  }
  return (
    <section className="settings-page">
      <div className="page-heading">
        <div>
          <div className="eyebrow">APP PREFERENCES</div>
          <h1>
            Settings<span>.</span>
          </h1>
        </div>
        <button className="secondary" onClick={onBack}>
          Back to trading
        </button>
      </div>
      <div
        className="settings-tabs"
        role="tablist"
        aria-label="Settings sections"
        onKeyDown={(event) => {
          if (!["ArrowLeft", "ArrowRight", "Home", "End"].includes(event.key))
            return;
          event.preventDefault();
          const next =
            event.key === "Home"
              ? tabs[0]
              : event.key === "End"
                ? tabs[tabs.length - 1]
                : tabs[
                    (tabs.indexOf(tab) +
                      (event.key === "ArrowRight" ? 1 : -1) +
                      tabs.length) %
                      tabs.length
                  ];
          setTab(next);
          document.getElementById(`${next}-tab`)?.focus();
        }}
      >
        <button
          id="appearance-tab"
          role="tab"
          aria-selected={tab === "appearance"}
          tabIndex={tab === "appearance" ? 0 : -1}
          aria-controls="appearance-panel"
          onClick={() => setTab("appearance")}
        >
          Appearance
        </button>
        <button
          id="log-tab"
          role="tab"
          aria-selected={tab === "log"}
          tabIndex={tab === "log" ? 0 : -1}
          aria-controls="log-panel"
          onClick={() => setTab("log")}
        >
          Game log
        </button>
        <button
          id="overlay-tab"
          role="tab"
          aria-selected={tab === "overlay"}
          tabIndex={tab === "overlay" ? 0 : -1}
          aria-controls="overlay-panel"
          onClick={() => setTab("overlay")}
        >
          Overlay
        </button>
      </div>
      <div
        id="appearance-panel"
        role="tabpanel"
        aria-labelledby="appearance-tab"
        hidden={tab !== "appearance"}
      >
        <AppearanceSettingsTab
          scales={fontScales}
          saved={fontScaleSaved}
          onChange={onFontScaleChange}
        />
      </div>
      <div
        id="overlay-panel"
        role="tabpanel"
        aria-labelledby="overlay-tab"
        hidden={tab !== "overlay"}
      >
        <OverlaySettingsTab />
      </div>
      <div
        id="log-panel"
        role="tabpanel"
        aria-labelledby="log-tab"
        hidden={tab !== "log"}
      >
        <h2>Game log location</h2>
        <p>
          Choose Star Citizen’s Game.log. Monitoring starts automatically when
          Star Citizen is running and pauses when the game exits.
        </p>
        <form onSubmit={save}>
          <label htmlFor="game-log-path">Full path to Game.log</label>
          <div className="log-path-row">
            <input
              id="game-log-path"
              value={logPath}
              disabled={!window.desktop || busy}
              placeholder="/path/to/StarCitizen/LIVE/Game.log"
              onChange={(e) => {
                setLogPath(e.target.value);
                setDirty(true);
                setSaved(false);
              }}
            />
            <button
              type="button"
              className="secondary"
              disabled={!window.desktop || busy}
              onClick={() => void browse()}
            >
              Browse…
            </button>
          </div>
          <p className="privacy">
            For Proton, use the Linux path to the file in your Star Citizen
            installation. An empty path disables watching. Missing files are
            retried automatically.
          </p>
          <button
            className="primary"
            type="submit"
            disabled={!window.desktop || busy}
          >
            {busy ? "Saving…" : "Save settings"}
          </button>
          {saved && (
            <p role="status">
              Settings saved.{" "}
              {state?.path
                ? "Log monitoring enabled; waiting for Star Citizen if it is closed."
                : "Log watching disabled."}
            </p>
          )}
          {error && (
            <p className="banner warning" role="alert">
              {error}
            </p>
          )}
        </form>
        {!window.desktop && (
          <p className="banner">
            Log watching and file selection are available in the desktop app.
          </p>
        )}
        <p className="privacy">
          Location is experimental and updates when the game logs inventory
          location events. Known identifiers use English game names; unknown
          identifiers are ignored until a recognized location is logged. The
          last detected location may be stale during travel. Enable Auto beside
          Current Orbit to follow it; choose a trade terminal when several are
          available.
        </p>
        {state?.error && <p className="banner warning">{state.error}</p>}
      </div>
    </section>
  );
}

interface ImportRow {
  id: string;
  commodityId: number;
  side: TradeSide;
  price: string;
  included: boolean;
  source: "station" | "inventory" | "manual";
  unavailable: boolean;
  evidence: string;
}

function OcrDialog({
  market,
  originId,
  onClose,
  onSave,
}: {
  market: Market;
  originId: number;
  onClose: () => void;
  onSave: (observations: Observation[]) => void;
}) {
  const [preview, setPreview] = useState("");
  const [text, setText] = useState("");
  const [progress, setProgress] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [context, setContext] = useState<ScreenshotContext>("terminal");
  const [stationSide, setStationSide] = useState<TradeSide>("buy");
  const [scanData, setScanData] = useState<{
    words: OcrWord[];
    width: number;
  } | null>(null);
  const [rows, setRows] = useState<ImportRow[]>([]);
  const [terminal, setTerminal] = useState(originId);
  const [reviewed, setReviewed] = useState(false);
  const [observedAt, setObservedAt] = useState(() => {
    const d = new Date();
    return new Date(d.getTime() - d.getTimezoneOffset() * 60000)
      .toISOString()
      .slice(0, 16);
  });
  const mounted = useRef(true);
  const workerRef = useRef<Awaited<ReturnType<typeof createWorker>> | null>(
    null,
  );
  const previewRef = useRef("");
  useEffect(() => {
    mounted.current = true;
    return () => {
      mounted.current = false;
      void workerRef.current?.terminate();
      URL.revokeObjectURL(previewRef.current);
    };
  }, []);
  const commodities = useMemo(
    () =>
      Array.from(
        new Map(
          market.prices.map((p) => [p.id_commodity, p.commodity_name]),
        ).entries(),
      ).sort((a, b) => a[1].localeCompare(b[1])),
    [market],
  );
  useEffect(() => {
    if (!scanData) return;
    setRows(
      detectScreenshotCommodities(
        scanData.words,
        scanData.width,
        commodities,
        context,
        stationSide,
      ).map((item) => ({
        ...item,
        id: crypto.randomUUID(),
        price: item.price === null ? "" : String(item.price),
        included: item.price !== null && !item.unavailable,
      })),
    );
    setReviewed(false);
  }, [scanData, commodities, context, stationSide]);

  function updateRow(id: string, changes: Partial<ImportRow>) {
    setRows((current) =>
      current.map((row) => (row.id === id ? { ...row, ...changes } : row)),
    );
    setReviewed(false);
  }
  function addRow() {
    setRows((current) => [
      ...current,
      {
        id: crypto.randomUUID(),
        commodityId: 0,
        side: context === "inventory" ? "sell" : stationSide,
        price: "",
        included: true,
        source: "manual",
        unavailable: false,
        evidence: "",
      },
    ]);
    setReviewed(false);
  }
  async function scan(file?: File) {
    if (!file) return;
    if (
      !["image/png", "image/jpeg", "image/webp", "image/bmp"].includes(
        file.type,
      )
    ) {
      setError("Choose a PNG, JPG, WebP, or BMP screenshot.");
      return;
    }
    if (file.size > 20 * 1024 * 1024) {
      setError("Choose an image smaller than 20 MB.");
      return;
    }
    URL.revokeObjectURL(previewRef.current);
    const url = URL.createObjectURL(file);
    previewRef.current = url;
    setPreview(url);
    setBusy(true);
    setError("");
    setText("");
    setScanData(null);
    setRows([]);
    setReviewed(false);
    let worker: Awaited<ReturnType<typeof createWorker>> | undefined;
    try {
      const bitmap = await createImageBitmap(file);
      const width = bitmap.width;
      bitmap.close();
      worker = await createWorker("eng", 1, {
        workerPath: new URL(workerUrl, document.baseURI).href,
        corePath: new URL("./ocr/", document.baseURI).href,
        logger: (m) => {
          if (mounted.current)
            setProgress(`${m.status} ${Math.round((m.progress ?? 0) * 100)}%`);
        },
      });
      if (!mounted.current) return;
      workerRef.current = worker;
      await worker.setParameters({ tessedit_pageseg_mode: PSM.SPARSE_TEXT });
      const result = await worker.recognize(file, {}, { blocks: true });
      if (!mounted.current) return;
      setText(result.data.text);
      const words = (result.data.blocks ?? []).flatMap((block) =>
        block.paragraphs.flatMap((paragraph) =>
          paragraph.lines.flatMap((line) => line.words),
        ),
      );
      setScanData({ words, width });
      const lower = result.data.text.toLowerCase();
      const detectedTerminal = [...market.terminals]
        .filter((t) => t.is_available_live === 1 && t.is_available === 1)
        .sort((a, b) => b.name.length - a.name.length)
        .find((t) => lower.includes(t.name.toLowerCase()));
      if (detectedTerminal) setTerminal(detectedTerminal.id);
    } catch (e) {
      if (mounted.current)
        setError(
          `OCR failed: ${e instanceof Error ? e.message : "Could not read image"}. You can still add prices manually.`,
        );
    } finally {
      if (worker) await worker.terminate();
      workerRef.current = null;
      if (mounted.current) {
        setBusy(false);
        setProgress("");
      }
    }
  }
  const selectedRows = rows.filter((row) => row.included);
  const keys = selectedRows.map((row) => `${row.commodityId}:${row.side}`);
  const duplicates = new Set(keys).size !== keys.length;
  const timestamp = new Date(observedAt).getTime();
  const valid =
    market.terminals.some(
      (t) =>
        t.id === terminal && t.is_available_live === 1 && t.is_available === 1,
    ) &&
    selectedRows.length > 0 &&
    selectedRows.every(
      (row) =>
        commodities.some(([id]) => id === row.commodityId) &&
        Number(row.price) > 0 &&
        Number.isFinite(Number(row.price)),
    ) &&
    !duplicates &&
    Number.isFinite(timestamp) &&
    timestamp <= Date.now() + 60000 &&
    reviewed &&
    !busy;
  return (
    <div className="modal-backdrop">
      <section
        className="modal ocr-modal"
        role="dialog"
        aria-modal="true"
        aria-labelledby="ocr-title"
      >
        <div className="modal-heading">
          <div>
            <span className="eyebrow">SCREENSHOT → MARKET INTELLIGENCE</span>
            <h2 id="ocr-title">Import terminal prices</h2>
          </div>
          <button onClick={onClose} aria-label="Close screenshot import">
            <X size={20} />
          </button>
        </div>
        <p className="muted">
          Choose what your screenshot shows, then review all detected
          commodities and save them together. Prices are aUEC per SCU; stock and
          demand remain from UEX.
        </p>
        <div className="review-grid">
          <label>
            SCREENSHOT CONTEXT
            <select
              value={context}
              disabled={busy}
              onChange={(e) => {
                setContext(e.target.value as ScreenshotContext);
                setReviewed(false);
              }}
            >
              <option value="terminal">
                Full terminal · inventory left, station right
              </option>
              <option value="station">Station panel only</option>
              <option value="inventory">Player inventory only</option>
            </select>
          </label>
          {context !== "inventory" && (
            <label>
              STATION TAB SHOWN
              <select
                value={stationSide}
                disabled={busy}
                onChange={(e) => {
                  setStationSide(e.target.value as TradeSide);
                  setReviewed(false);
                }}
              >
                <option value="buy">BUY · station sells, I buy</option>
                <option value="sell">SELL · station buys, I sell</option>
              </select>
            </label>
          )}
        </div>
        <p className="privacy">
          For a full terminal, the image is split down the middle. Use a
          panel-only context for cropped images. Changing context or tab after
          scanning rebuilds the detected rows.
        </p>
        <label className={`upload ${busy ? "busy" : ""}`}>
          <ScanLine size={25} />
          <strong>{busy ? progress : "Choose a terminal screenshot"}</strong>
          <span>PNG, JPG, WebP, BMP · up to 20 MB</span>
          <input
            type="file"
            accept="image/png,image/jpeg,image/webp,image/bmp"
            disabled={busy}
            onChange={(e) => {
              void scan(e.target.files?.[0]);
              e.target.value = "";
            }}
          />
        </label>
        <p className="privacy">
          OCR runs on your device. First use downloads the English recognition
          model. Screenshots are not uploaded or saved.
        </p>
        {error && (
          <div className="banner warning" role="alert">
            {error}
          </div>
        )}
        {preview && (
          <div className="ocr-result">
            <details className="screenshot-preview">
              <summary>View screenshot</summary>
              <img
                src={preview}
                alt="Your selected trading terminal screenshot"
              />
            </details>
            <details>
              <summary>
                Recognized text {text ? "· inspect OCR output" : ""}
              </summary>
              <pre>{text || "No text recognized yet."}</pre>
            </details>
          </div>
        )}
        <div className="review-grid">
          <label>
            TRADE TERMINAL
            <select
              value={terminal}
              disabled={busy}
              onChange={(e) => {
                setTerminal(Number(e.target.value));
                setReviewed(false);
              }}
            >
              <option value={0}>Select terminal</option>
              {market.terminals
                .filter(
                  (t) => t.is_available_live === 1 && t.is_available === 1,
                )
                .map((t) => (
                  <option key={t.id} value={t.id}>
                    {t.name}
                  </option>
                ))}
            </select>
          </label>
          <label className="observed-label">
            PRICES OBSERVED AT
            <input
              type="datetime-local"
              value={observedAt}
              disabled={busy}
              onChange={(e) => {
                setObservedAt(e.target.value);
                setReviewed(false);
              }}
            />
          </label>
        </div>
        <div className="import-list-heading">
          <strong>Review commodities · {selectedRows.length} selected</strong>
          <button className="secondary" onClick={addRow} disabled={busy}>
            Add commodity
          </button>
        </div>
        {scanData && !rows.length && (
          <p className="banner">
            No known commodities detected. Check the context, try a clearer
            crop, or add commodities manually.
          </p>
        )}
        <div className="import-rows">
          {rows.map((row, index) => (
            <div
              className={`import-row ${row.included ? "" : "excluded"}`}
              key={row.id}
            >
              <div className="import-row-heading">
                <label>
                  <input
                    type="checkbox"
                    checked={row.included}
                    disabled={busy}
                    onChange={(e) =>
                      updateRow(row.id, { included: e.target.checked })
                    }
                    aria-label={`Include commodity ${index + 1}`}
                  />{" "}
                  Include
                </label>
                <span className="import-row-source" title="Listing source">
                  {row.source === "inventory"
                    ? "Player inventory"
                    : row.source === "station"
                      ? "Station"
                      : "Manual entry"}
                </span>
                <button
                  aria-label={`Remove commodity ${index + 1}`}
                  disabled={busy}
                  onClick={() => {
                    setRows((current) =>
                      current.filter((r) => r.id !== row.id),
                    );
                    setReviewed(false);
                  }}
                >
                  <X size={16} />
                </button>
              </div>
              <div className="review-grid">
                <label>
                  COMMODITY
                  <select
                    value={row.commodityId}
                    disabled={busy}
                    onChange={(e) =>
                      updateRow(row.id, { commodityId: Number(e.target.value) })
                    }
                  >
                    <option value={0}>Select commodity</option>
                    {commodities.map(([id, name]) => (
                      <option key={id} value={id}>
                        {name}
                      </option>
                    ))}
                  </select>
                </label>
                <label>
                  PLAYER ACTION
                  <select
                    value={row.side}
                    disabled={busy}
                    onChange={(e) =>
                      updateRow(row.id, { side: e.target.value as TradeSide })
                    }
                  >
                    <option value="buy">I buy cargo here</option>
                    <option value="sell">I sell cargo here</option>
                  </select>
                </label>
                <label>
                  PRICE · aUEC PER SCU
                  <input
                    type="number"
                    min="0.01"
                    step="0.01"
                    value={row.price}
                    disabled={busy}
                    placeholder="Confirm unit price"
                    onChange={(e) =>
                      updateRow(row.id, { price: e.target.value })
                    }
                  />
                </label>
                <div className="import-row-note">
                  {row.unavailable
                    ? "Marked unavailable / unsellable in screenshot. Excluded by default; verify before including."
                    : !row.price
                      ? "No unambiguous unit price. Enter a price and select Include to import."
                      : "Check the detected unit price against the screenshot."}
                </div>
              </div>
              {row.evidence && (
                <details>
                  <summary>Text for this commodity</summary>
                  <pre>{row.evidence}</pre>
                </details>
              )}
            </div>
          ))}
        </div>
        {duplicates && (
          <p className="banner warning" role="alert">
            Select only one price per commodity and buy/sell direction.
          </p>
        )}
        <label className="review-check">
          <input
            type="checkbox"
            checked={reviewed}
            disabled={busy}
            onChange={(e) => setReviewed(e.target.checked)}
          />{" "}
          I checked the terminal, date, and every selected commodity’s buy/sell
          direction and price per SCU.
        </label>
        <div className="modal-actions">
          <button className="secondary" onClick={onClose}>
            Cancel
          </button>
          <button
            className="primary"
            disabled={!valid}
            onClick={() => {
              if (!valid) return;
              onSave(
                selectedRows.map((row) => ({
                  id: crypto.randomUUID(),
                  terminalId: terminal,
                  commodityId: row.commodityId,
                  side: row.side,
                  price: Number(row.price),
                  observedAt: timestamp,
                })),
              );
            }}
          >
            <Check size={16} /> Apply {selectedRows.length} reviewed{" "}
            {selectedRows.length === 1 ? "price" : "prices"}
          </button>
        </div>
      </section>
    </div>
  );
}
createRoot(document.getElementById("root")!).render(
  new URLSearchParams(window.location.search).has("overlay") ? (
    <OverlayView />
  ) : (
    <App />
  ),
);
