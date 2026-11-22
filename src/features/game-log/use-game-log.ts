import { useEffect, useState } from "react";
import type { GameLogState } from "./game-log";

export function useGameLog() {
  const [gameLog, setGameLog] = useState<GameLogState | null>(null);
  useEffect(() => {
    const desktop = window.desktop;
    if (!desktop) return;
    let active = true;
    // Live updates take precedence over a slower initial IPC snapshot.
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
  return { gameLog, setGameLog };
}
