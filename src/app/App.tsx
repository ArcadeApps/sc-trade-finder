import React, { useEffect, useState } from "react";
import { ArrowUpRight, Crosshair, ScanLine, ShieldCheck } from "lucide-react";
import { TitleBar } from "./components/TitleBar";
import { AppFooter } from "./components/AppFooter";
import { LocationStatus } from "../features/game-log/LocationStatus";
import { TradeFilters } from "../features/trading/TradeFilters";
import { RecommendedTrade } from "../features/trading/RecommendedTrade";
import { TradeEmptyState } from "../features/trading/TradeEmptyState";
import { RoutesTable } from "../features/trading/RoutesTable";
import { PriceOverridesDialog } from "../features/screenshot-import/PriceOverridesDialog";
import { useAppearance } from "../features/appearance/use-appearance";
import { useGameLog } from "../features/game-log/use-game-log";
import { useMarket } from "../features/market/use-market";
import { useTrading, routeKey } from "../features/trading/use-trading";
import { SettingsPage } from "./SettingsPage";
import { OcrDialog } from "../features/screenshot-import/OcrDialog";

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
  const trading = useTrading(market, gameLog, setNotice);
  const {
    filterMode,
    cargo,
    budget,
    sameSystem,
    automaticLocation,
    originId,
    origin,
    routes,
    active,
    observations,
    saveObservations,
    dispatch,
  } = trading;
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
      <TitleBar
        settingsOpen={settingsOpen}
        compact={compact}
        onToggleSettings={() => updateUi({ settingsOpen: !settingsOpen })}
        onToggleCompact={toggleCompact}
      />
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
            <TradeFilters trading={trading} gameLog={gameLog} />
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
              <RecommendedTrade
                active={active}
                isBestRoute={routeKey(active) === routeKey(routes[0])}
              />
            ) : (
              <TradeEmptyState
                hasMarket={!!market}
                hasOrigin={!!origin}
                loading={loading}
                filterMode={filterMode}
              />
            )}
            <RoutesTable
              routes={routes}
              active={active}
              onSelect={(key) => dispatch({ type: "select-route", key })}
            />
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
      <LocationStatus gameLog={gameLog} />
      <AppFooter
        fetchedAt={market?.fetchedAt ?? null}
        loading={loading}
        automaticLocation={automaticLocation}
        onRefresh={() => void refresh()}
      />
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
        <PriceOverridesDialog
          market={market}
          observations={observations}
          onClose={() => updateUi({ dialog: null })}
          onRemove={(id) =>
            saveObservations(observations.filter((o) => o.id !== id))
          }
        />
      )}
    </div>
  );
}
