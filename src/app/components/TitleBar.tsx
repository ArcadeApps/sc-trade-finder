import { Expand, Layers, Minus, Navigation, Settings2, X } from "lucide-react";

interface TitleBarProps {
  settingsOpen: boolean;
  compact: boolean;
  onToggleSettings: () => void;
  onToggleCompact: () => void;
}

export function TitleBar({
  settingsOpen,
  compact,
  onToggleSettings,
  onToggleCompact,
}: TitleBarProps) {
  return (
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
          onClick={() => onToggleSettings()}
        >
          <Settings2 size={16} />
        </button>
        <button title="Toggle compact view" onClick={onToggleCompact}>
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
  );
}
