<img src="assets/icon.svg" width="64" height="64" alt="">

# SC Trade Finder

A Linux desktop trading companion for Star Citizen / Proton. Select your current orbit and trade terminal to see which commodity to buy and where to sell it, ranked by estimated profit for your cargo capacity and budget.

## Run

Requires Node.js 22.12+ (or 20.19+) and npm. This is a native Linux app; run it outside Proton.

```sh
npm install
npm run desktop
```

If your npm installation blocks dependency install scripts, approve Electron's install script or run `node node_modules/electron/install.js` to download its runtime. Electron needs the usual Linux desktop libraries and a working Chromium sandbox.

For browser development, run `npm run dev` and open the local URL printed by Vite. Desktop window controls and global shortcuts are available only in Electron.

The desktop app starts in the system tray with the main window hidden and the overlay enabled by default. Left-click the tray icon to show or hide the main window. Right-click for **Show main window** or **Quit SC Trade Finder**, which exits the entire app and closes the overlay. The main window's close button hides it to the tray; market refreshes and overlay updates continue while hidden. On Linux, tray activation follows the desktop's conventions and may require a double-click on some desktops ([Electron tray behavior](https://www.electronjs.org/docs/latest/api/tray#platform-considerations)).

## Use

1. Select your current orbit, then the trade terminal where you want to buy cargo. The terminal list is limited to that orbit, including Lagrange point terminals grouped under their parent planet. Changing orbit clears the selected terminal and recommendations until you choose a new terminal. Switch **Manual** to **Auto** beside Current Orbit to use the last location detected in Game.log and follow new detections automatically. Auto selects the matching orbit and terminal; if several terminals share the detected location, choose one from the list. Without a matching location, Auto waits instead of using your manual selection. Switching back to Manual restores your manual selection, and the mode is remembered across restarts. Auto requires the desktop app and a configured Game.log.
2. Enter available SCU and your purchase budget in aUEC. The best route appears above the alternatives; select an alternative to inspect it.
3. Optionally include other star systems. Routes are ranked by total cargo profit, without travel time, fuel, fees, risk, legality, loading constraints, or container packing calculations.
4. Import a screenshot and choose its **context**: full terminal (inventory left, station right), station panel only, or player inventory only. For station images, select the visible **BUY** tab (you buy) or **SELL** tab (you sell); BUY is the default. OCR detects multiple known commodities and associates nearby unit prices with each. Review the shared terminal and observation date, correct each row’s commodity, **your** buy/sell direction, and **price per SCU**, then apply all selected rows together. Unsellable/unavailable cargo and rows without a clear price start unchecked. You can exclude rows or add missed commodities manually. Changing context or station tab rebuilds the detected rows and resets review. Full terminal images are split at their horizontal midpoint; use a panel-only context for cropped screenshots.
5. Open **price overrides** to remove a correction and return to the UEX baseline.

OCR uses Tesseract.js locally. Screenshots are neither uploaded nor persisted. English OCR model data downloads on first use and may be cached by the recognition library. The OCR engine is bundled locally. Cropped, high contrast screenshots work best. OCR guesses can mistake balances, cargo quantities, totals, decimal separators, and prices; the confirmation form is mandatory. A manually entered price is also supported.

## Overlay controls

Open **Settings → Overlay** to configure the separate transparent widget overlay. Select a monitor (or follow the primary monitor), enable the selected trade route, last detected location, cargo/budget, and market status widgets, and choose one of nine screen locations for each widget (such as Top Left or Center Right). Fine-tune placement with horizontal and vertical margins in pixels; centered axes accept signed offsets. Click a widget in the monitor preview to select it. Margins scale with the preview and keep widgets inside the screen. Older percentage positions migrate to the nearest screen location with 24 px margins. **Apply overlay settings** saves and activates the layout, opacity, and click-through preference. The overlay starts enabled by default; saved settings, including an explicitly disabled overlay, are restored on launch. A disconnected monitor falls back to the primary display and switches back when reconnected. Widgets update from the companion’s selected route, cargo, budget, market data, and Game.log status.

- Drag the companion’s title bar to move it; the layers button toggles its compact view.
- `Ctrl+Shift+Space`: show / hide the widget overlay while enabled.
- `Ctrl+Shift+X`: temporarily toggle overlay click-through. Applying settings or restarting restores the saved preference.
- Click-through is enabled by default so mouse input reaches the game. Disabling it captures mouse input across the selected monitor; use the shortcut to restore click-through.
- Closing or minimizing the companion keeps the overlay running. Use the tray menu's **Quit SC Trade Finder** to close both windows and exit.

The overlay uses an always-on-top window; the companion is a normal desktop window. On Linux/X11, the overlay is non-focusable and unmanaged so KWin can display it above an active fullscreen game; a normal managed “Keep Above” window sits below KWin’s active fullscreen layer. The overlay does not accept keyboard focus and may appear on all virtual desktops. On Linux desktops with an X11 display available, the app defaults to X11 (XWayland on a Wayland session). Native Wayland does not support the Electron positioning and always-on-top APIs used by the overlay. XWayland must be installed and enabled on Wayland desktops. An explicit `--ozone-platform` argument overrides this default, but native Wayland cannot provide these overlay controls. Fullscreen stacking is verified against a focused Electron test window on KWin; Star Citizen and other compositors still need in-game verification. If your compositor still covers the overlay, try borderless/windowed game mode. This version does not inject into the game. Experimental location detection reads Game.log only; Auto mode follows the last recognized location, which may be stale during travel.

## Experimental game log location

Open **Settings** using the title-bar settings button or the location status bar. Browse to Star Citizen’s `Game.log` or enter its absolute Linux path (including installations inside Proton prefixes), then **Save settings**. The path is saved in Electron’s user data directory and monitoring starts automatically whenever Star Citizen is running. Clear the path and save to disable it.

On Linux, the app checks for the StarCitizen.exe process (including Wine/Proton) every second. It waits without reading Game.log while the game is closed. When the game starts, the watcher reads the current file from the beginning, then follows appended lines every second. When the game exits, monitoring pauses and the detected location is cleared; it resumes automatically on the next launch. It handles incomplete lines, file replacement, and truncation, and retries missing files. The main window status bar shows the last detected inventory location, its log timestamp, and watcher errors. Disconnects mark the player offline while preserving the last detected location; joining a new session clears it. Known location identifiers display bundled English game names, including People’s Service Stations, rest stops, and major cities. Log identifiers are mapped explicitly to localization keys; the numeric inventory IDs observed for Levski and Delta also resolve before a named inventory event arrives. Unknown identifiers are ignored, preserving the last recognized location and its original timestamp until another recognized location is logged or the session resets. Hover the status text to inspect the raw identifier and numeric ID. The name lookup runs offline; its labels come from the [English localization snapshot](https://github.com/Dymerz/StarCitizen-Localization/blob/main/data/Localization/english/global.ini).

This is a last-known location experiment, not continuous coordinates or guaranteed arrival/departure detection. Inventory location events may lag travel. The supplied sample identifies `Nyx_Levski`; ARC-L1 and Ruin identifiers and arrival behavior still need real log samples. Logs are read locally and are not uploaded or copied into application storage.

## Market data and calculations

Baseline data comes from the public [UEX API](https://uexcorp.space/api/documentation/), using [`terminals`](https://uexcorp.space/api/documentation/id/get_terminals/) and [`commodities_prices_all`](https://uexcorp.space/api/documentation/id/get_commodities_prices_all/). No API token is required for these endpoints. It refreshes at startup, on request, and every 30 minutes. The last successful response is cached for offline use, with its sync time displayed. Community reports can be stale or differ from your server; buy and sell report ages are shown separately.

For each origin commodity and destination with a higher sale price:

```text
quantity = floor(min(cargo SCU, budget / buy price, reported supply, reported demand))
profit = quantity × (sell price − buy price)
```

UEX prices are aUEC per SCU. Zero reported supply or demand excludes a route. Missing stock/demand is treated as unknown, flagged, and does not impose a limit. A screenshot correction changes only price, never stock or demand. New terminal/commodity combinations can be added by a screenshot report; stock and demand for those combinations are unknown.

Reviewed observations are stored only on this device. A correction is applied only while its observation timestamp is newer than UEX's report for that terminal/commodity; a newer UEX timestamp restores the baseline. Reports remain visible for removal. The app does not submit corrections to UEX. Orbit, terminal, budget, capacity, cached market data, and reviewed corrections are saved in local storage.

## Project structure

- `src/main.tsx`: renderer entry point; mounts the companion or overlay.
- `src/app/`: application composition, settings page, and global styles.
- `src/features/`: appearance, game log, market, overlay, screenshot import, and trading. Each feature keeps its components, hooks, and logic together.
- `src/shared/`: reusable formatting and storage helpers, desktop bridge types, and location data shared with Electron.
- `electron/`: desktop startup, preload bridge, and tray; `game-log/` handles process detection and log watching, and `overlay/` handles overlay settings.
- `tests/`: unit tests and OCR fixtures.
- `scripts/`: development helpers and Electron smoke checks.
- `assets/`: application and tray icons.

## Checks

```sh
npm test
npm run build
# Location dropdown placement, mouse selection, and keyboard controls (no network)
env -u ELECTRON_RUN_AS_NODE npx electron scripts/dropdown-smoke.cjs
# Tray startup, window visibility, overlay updates while hidden, and full quit
env -u ELECTRON_RUN_AS_NODE npx electron scripts/tray-smoke.cjs
# Desktop settings, saved log path, status bar, and live log updates
env -u ELECTRON_RUN_AS_NODE npx electron scripts/log-smoke.cjs
# Overlay settings, persistence, monitor fallback, and live widget updates
env -u ELECTRON_RUN_AS_NODE npx electron scripts/overlay-smoke.cjs
# Optional: actual monitors and stacking above a focused fullscreen test window
# Requires xprop, Python 3, and libX11; briefly shows test windows
env -u ELECTRON_RUN_AS_NODE npx electron scripts/overlay-smoke.cjs --ozone-platform=x11 --live
# Optional: network-dependent, hidden Electron renderer + OCR smoke test
env -u ELECTRON_RUN_AS_NODE npx electron scripts/smoke.cjs
# Supplied HUR-L2 example: full capture + station-only crop, real OCR and batch save
env -u ELECTRON_RUN_AS_NODE npx electron scripts/screenshot-smoke.cjs /path/to/hur-l2-capture.png
```

The smoke test fetches UEX data, selects a route, reads generated full-terminal and cropped screenshots through the actual browser OCR worker, verifies batch price detection, context/tab changes, unsellable inventory exclusion, mandatory review, and saving/replacing/removing multiple prices. The HUR-L2 screenshot test uses a fixed market catalog, reads the supplied image through the renderer OCR worker, and checks all five unit prices, the two out-of-stock exclusions, and batch saves for both a full capture and a station-only crop. It requires the original screenshot path; the ordinary test suite uses a compact OCR fixture from that capture. Neither test verifies stacking above a running game.

Not affiliated with Cloud Imperium Games or UEX.
