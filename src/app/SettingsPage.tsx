import { useEffect, useState } from "react";
import { AppearanceSettingsTab } from "../features/appearance/AppearanceSettingsTab";
import { OverlaySettingsTab } from "../features/overlay/Overlay";
import type { FontScales } from "../features/appearance/settings";
import type { GameLogState } from "../features/game-log/game-log";

export function SettingsPage({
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
