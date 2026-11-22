import { RefreshCw } from "lucide-react";
import { age } from "../../features/trading/trading";

interface AppFooterProps {
  fetchedAt: number | null;
  loading: boolean;
  automaticLocation: boolean;
  onRefresh: () => void;
}

export function AppFooter({
  fetchedAt,
  loading,
  automaticLocation,
  onRefresh,
}: AppFooterProps) {
  return (
    <footer>
      <span>
        <span className={`status-dot ${fetchedAt !== null ? "" : "offline"}`} />
        {fetchedAt !== null
          ? `UEX synced ${age(fetchedAt)}`
          : "UEX not connected"}
        <button
          className={loading ? "spin" : ""}
          title="Refresh UEX market data"
          disabled={loading}
          onClick={onRefresh}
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
  );
}
