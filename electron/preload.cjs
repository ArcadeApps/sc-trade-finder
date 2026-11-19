const { contextBridge, ipcRenderer } = require("electron");
contextBridge.exposeInMainWorld("desktop", {
  getGameLogState: () => ipcRenderer.invoke("game-log-state"),
  browseGameLog: () => ipcRenderer.invoke("game-log-browse"),
  saveGameLogPath: (value) => ipcRenderer.invoke("game-log-save", value),
  onGameLogState: (callback) => {
    const listener = (_, value) => callback(value);
    ipcRenderer.on("game-log-state", listener);
    return () => ipcRenderer.removeListener("game-log-state", listener);
  },
  action: (action) => ipcRenderer.send("window-action", action),
  onPassthrough: (callback) => {
    const listener = (_, value) => callback(value);
    ipcRenderer.on("passthrough", listener);
    return () => ipcRenderer.removeListener("passthrough", listener);
  },
});
