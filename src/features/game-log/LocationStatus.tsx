import { MapPin } from "lucide-react";
import { locationLabel, type GameLogState } from "./game-log";

export function LocationStatus({ gameLog }: { gameLog: GameLogState | null }) {
  return (
    <div className="location-status" role="status" aria-live="polite">
      <MapPin size={15} />
      <div
        title={
          [
            gameLog?.location,
            gameLog?.locationId ? `Inventory ID: ${gameLog.locationId}` : null,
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
  );
}
