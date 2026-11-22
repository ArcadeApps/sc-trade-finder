import type { GameLogState } from "../../features/game-log/game-log";
import type {
  OverlaySettings,
  OverlayState,
  OverlayData,
} from "../../features/overlay/Overlay";

// Only Electron's preload exposes this bridge; browser builds have no desktop API.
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
