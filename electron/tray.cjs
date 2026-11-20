const { app, Menu, Tray } = require("electron");
const path = require("node:path");

function createAppTray(window) {
  function showWindow() {
    if (window.isDestroyed()) return;
    if (window.isMinimized()) window.restore();
    window.show();
    window.focus();
  }
  const tray = new Tray(path.join(__dirname, "../assets/tray-icon.png"));
  tray.setToolTip("SC Trade Finder");
  const menu = Menu.buildFromTemplate([
    { label: "Show main window", click: showWindow },
    { type: "separator" },
    { label: "Quit SC Trade Finder", click: () => app.quit() },
  ]);
  // A native context menu is required for right-click menus on Linux's
  // StatusNotifierItem tray, which does not emit Electron's right-click event.
  tray.setContextMenu(menu);
  tray.on("click", () => {
    if (window.isDestroyed()) return;
    if (window.isVisible() && !window.isMinimized()) window.hide();
    else showWindow();
  });
  return { tray, menu };
}

module.exports = { createAppTray };
