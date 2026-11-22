import React, { useEffect, useState } from "react";
import {
  Activity,
  ArrowDown,
  ArrowRight,
  ArrowUpRight,
  Camera,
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
import { age } from "../features/trading/trading";
import { locationLabel } from "../features/game-log/game-log";
import { useAppearance } from "../features/appearance/use-appearance";
import { useGameLog } from "../features/game-log/use-game-log";
import { useMarket } from "../features/market/use-market";
import { useTrading, routeKey } from "../features/trading/use-trading";
import { SettingsPage } from "./SettingsPage";
import { OcrDialog } from "../features/screenshot-import/OcrDialog";
import { formatNumber as number } from "../shared/lib/format";

interface AppUiState {
  settingsOpen: boolean;
  compact: boolean;
  dialog: "ocr" | "history" | null;
}

export function App() {
  const [ui, setUi] = useState<AppUiState>({
    settingsOpen: false,
    compact: false,
    dialog: null,
  });
  const { settingsOpen, compact, dialog } = ui;
  function updateUi(patch: Partial<AppUiState>) {
    setUi((current) => ({ ...current, ...patch }));
  }
  const { fontScales, fontScaleSaved, updateFontScale } = useAppearance();
  const { gameLog, setGameLog } = useGameLog();
  const { market, loading, error, notice, refresh, setNotice } = useMarket();
  const {
    filterMode,
    minRoi,
    cargo,
    budget,
    sameSystem,
    automaticLocation,
    detectedLocation,
    detectedTerminals,
    originId,
    origin,
    currentSystem,
    starSystems,
    currentOrbit,
    orbits,
    orbitTerminals,
    routes,
    active,
    observations,
    saveObservations,
    dispatch,
  } = useTrading(market, gameLog, setNotice);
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
  const toggleCompact = () => {
    updateUi({ compact: !compact });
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
            onClick={() => updateUi({ settingsOpen: !settingsOpen })}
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
            onBack={() => updateUi({ settingsOpen: false })}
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
                onClick={() => updateUi({ dialog: "ocr" })}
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
            <div className="filter-heading">
              <span className="eyebrow">TRADE FILTERS</span>
              <div
                className="filter-modes"
                role="group"
                aria-label="Filter mode"
              >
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
              {filterMode === "simple" ? (
                <div className="location-field">
                  <div className="location-heading">
                    <span className="location-caption">
                      <MapPin size={14} /> CURRENT LOCATION
                    </span>
                    <span className="auto-badge">AUTO</span>
                  </div>
                  <output className="terminal-value" aria-live="polite">
                    {detectedLocation ?? "Waiting for location…"}
                  </output>
                  <small>
                    {!window.desktop
                      ? "Auto location requires the desktop app"
                      : !detectedLocation
                        ? locationLabel(gameLog)
                        : !detectedTerminals.length
                          ? "No matching trade terminal in market data"
                          : `Following player location · ${detectedTerminals.length === 1 ? "Terminal detected" : "Best trade terminal selected automatically"}`}
                  </small>
                </div>
              ) : (
                <div className="location-field">
                  <div className="location-heading">
                    <label
                      htmlFor={automaticLocation ? "orbit" : "star-system"}
                    >
                      <MapPin size={14} />{" "}
                      {automaticLocation ? "CURRENT ORBIT" : "STAR SYSTEM"}
                    </label>
                    <button
                      type="button"
                      className="location-mode"
                      role="switch"
                      aria-label="Use detected player location"
                      aria-checked={automaticLocation}
                      onClick={() =>
                        dispatch({
                          type: "set-location-mode",
                          mode: automaticLocation ? "manual" : "auto",
                        })
                      }
                    >
                      <span className="location-mode-track">
                        <span />
                      </span>
                      {automaticLocation ? "AUTO" : "MANUAL"}
                    </button>
                  </div>
                  {!automaticLocation && (
                    <>
                      <div className="select-wrap">
                        <select
                          id="star-system"
                          value={currentSystem}
                          onChange={(e) =>
                            dispatch({
                              type: "select-system",
                              system: e.target.value,
                            })
                          }
                        >
                          <option value="">Select your star system</option>
                          {starSystems.map((system) => (
                            <option key={system} value={system}>
                              {system}
                            </option>
                          ))}
                        </select>
                        <ChevronDown size={16} />
                      </div>
                      <label htmlFor="orbit" className="terminal-label">
                        <MapPin size={14} /> ORBIT
                      </label>
                    </>
                  )}
                  <div className="select-wrap">
                    <select
                      id="orbit"
                      value={currentOrbit}
                      disabled={automaticLocation || !currentSystem}
                      onChange={(e) => {
                        dispatch({
                          type: "select-orbit",
                          orbit: e.target.value,
                        });
                      }}
                    >
                      <option value="">
                        {automaticLocation
                          ? detectedTerminals.length
                            ? "Choose a trade terminal below"
                            : "Waiting for detected location"
                          : currentSystem
                            ? "Select your orbit"
                            : "Choose a star system first"}
                      </option>
                      {orbits.map((orbit) => (
                        <option key={orbit.key} value={orbit.key}>
                          {automaticLocation ? orbit.label : orbit.name}
                        </option>
                      ))}
                    </select>
                    <ChevronDown size={16} />
                  </div>
                  <label htmlFor="location" className="terminal-label">
                    <Navigation size={14} /> TRADE TERMINAL
                  </label>
                  {orbitTerminals.length === 1 ? (
                    <output id="location" className="terminal-value">
                      {orbitTerminals[0].name}
                      {orbitTerminals[0].moon_name
                        ? ` · ${orbitTerminals[0].moon_name}`
                        : ""}
                    </output>
                  ) : (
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
                          dispatch({
                            type: "select-terminal",
                            id: Number(e.target.value),
                            location: detectedLocation ?? "",
                          });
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
                  )}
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
                          : "Choose a star system, orbit, then where you will buy cargo"}
                  </small>
                </div>
              )}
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
                    onChange={(e) =>
                      dispatch({
                        type: "set-cargo",
                        cargo: Number(e.target.value),
                      })
                    }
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
                    onChange={(e) =>
                      dispatch({
                        type: "set-budget",
                        budget: Number(e.target.value),
                      })
                    }
                  />
                  <span>aUEC</span>
                </div>
                <small>Maximum purchase budget</small>
              </div>
              {filterMode === "advanced" && (
                <div className="input-field roi-field">
                  <label htmlFor="min-roi">
                    <TrendingUp size={14} /> MIN. ROI
                  </label>
                  <div>
                    <input
                      id="min-roi"
                      type="number"
                      min="0"
                      step="0.1"
                      value={minRoi}
                      onChange={(e) =>
                        dispatch({
                          type: "set-min-roi",
                          minRoi: Number(e.target.value),
                        })
                      }
                    />
                    <span>%</span>
                  </div>
                  <small>Minimum return on cargo cost</small>
                </div>
              )}
            </section>
            <div className="section-heading">
              <h2>
                <Crosshair size={16} /> Recommended trade
              </h2>
              {filterMode === "advanced" && (
                <label className="checkbox">
                  <input
                    type="checkbox"
                    checked={sameSystem}
                    onChange={(e) => {
                      dispatch({
                        type: "set-same-system",
                        enabled: e.target.checked,
                      });
                      void refresh();
                    }}
                  />{" "}
                  Same system only
                </label>
              )}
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
                    ? filterMode === "simple"
                      ? "Waiting for automatic location detection. Start Star Citizen in the desktop app, or switch to Advanced to choose a location manually."
                      : "Select a terminal above to find your next trade."
                    : filterMode === "advanced"
                      ? "Try lowering minimum ROI, increasing your budget, choosing another terminal, or including other systems. Zero reported stock or demand excludes a route."
                      : "Try increasing your cargo space or capital. Zero reported stock or demand excludes a route."}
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
                        onClick={() =>
                          dispatch({ type: "select-route", key: routeKey(r) })
                        }
                      >
                        <td>
                          <button
                            className="route-choice"
                            onClick={() =>
                              dispatch({
                                type: "select-route",
                                key: routeKey(r),
                              })
                            }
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
                onClick={() => updateUi({ dialog: "history" })}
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
            : automaticLocation
              ? "Automatic location"
              : "Manual location"}{" "}
          <i />{" "}
          {window.desktop ? "Ctrl Shift X · click-through" : "Prices per SCU"}
        </span>
      </footer>
      {dialog === "ocr" && market && (
        <OcrDialog
          market={market}
          originId={originId}
          onClose={() => updateUi({ dialog: null })}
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
            updateUi({ dialog: null });
            setNotice(
              `${batch.length} reviewed ${batch.length === 1 ? "price is" : "prices are"} now used in trade recommendations.`,
            );
          }}
        />
      )}
      {dialog === "history" && (
        <div className="modal-backdrop">
          <section className="modal">
            <div className="modal-heading">
              <div>
                <span className="eyebrow">LOCAL PRICE INTELLIGENCE</span>
                <h2>Your price overrides</h2>
              </div>
              <button
                onClick={() => updateUi({ dialog: null })}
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
