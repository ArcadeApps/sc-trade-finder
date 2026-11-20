const { contextBridge, ipcRenderer } = require("electron");
contextBridge.exposeInMainWorld("desktop", {
  getOverlayState: () => ipcRenderer.invoke("overlay-state"),
  saveOverlaySettings: (value) => ipcRenderer.invoke("overlay-save", value),
  publishOverlayData: (value) => ipcRenderer.send("overlay-data", value),
  getOverlayData: () => ipcRenderer.invoke("overlay-data"),
  onOverlayState: (callback) => {
    const listener = (_, value) => callback(value);
    ipcRenderer.on("overlay-state", listener);
    return () => ipcRenderer.removeListener("overlay-state", listener);
  },
  onOverlayData: (callback) => {
    const listener = (_, value) => callback(value);
    ipcRenderer.on("overlay-data", listener);
    return () => ipcRenderer.removeListener("overlay-data", listener);
  },
  getGameLogState: () => ipcRenderer.invoke("game-log-state"),
  browseGameLog: () => ipcRenderer.invoke("game-log-browse"),
  saveGameLogPath: (value) => ipcRenderer.invoke("game-log-save", value),
  onGameLogState: (callback) => {
    const listener = (_, value) => callback(value);
    ipcRenderer.on("game-log-state", listener);
    return () => ipcRenderer.removeListener("game-log-state", listener);
  },
  action: (action) => ipcRenderer.send("window-action", action),
});
