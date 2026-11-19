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

## Use

1. Select your current orbit, then the trade terminal where you want to buy cargo. The terminal list is limited to that orbit, including Lagrange point terminals grouped under their parent planet. Changing orbit clears the selected terminal and recommendations until you choose a new terminal. Trade terminal selection is manual. The status bar separately shows the last location detected in Game.log.
2. Enter available SCU and your purchase budget in aUEC. The best route appears above the alternatives; select an alternative to inspect it.
3. Optionally include other star systems. Routes are ranked by total cargo profit, without travel time, fuel, fees, risk, legality, loading constraints, or container packing calculations.
4. Import a screenshot of a commodity terminal to update a price. OCR suggests a commodity, terminal when recognizable, and candidate numbers. Confirm the terminal, commodity, **your** buy/sell direction, observation date, and **price per SCU** before applying. Repeat to capture another commodity or side from the same screenshot.
5. Open **price overrides** to remove a correction and return to the UEX baseline.

OCR uses Tesseract.js locally. Screenshots are neither uploaded nor persisted. English OCR model data downloads on first use and may be cached by the recognition library. The OCR engine is bundled locally. Cropped, high contrast screenshots work best. OCR guesses can mistake balances, cargo quantities, totals, decimal separators, and prices; the confirmation form is mandatory. A manually entered price is also supported.

## Overlay controls

- Drag the title bar to move the window.
- The layers button toggles compact mode.
- `Ctrl+Shift+Space`: show / hide the overlay.
- `Ctrl+Shift+X`: toggle click-through. Press again to regain interaction.

The app requests an always-on-top window. On Linux, window stacking, transparency, click-through and global shortcuts depend on the compositor and game display mode. Borderless/windowed game mode is the recommended starting point. On KDE Wayland, you may need a KWin window rule to **Keep above other windows** and desktop-assigned shortcuts. Shortcut registration may be unavailable under Wayland; the title bar still provides window controls. This version does not inject into the game. Experimental location detection reads Game.log only; trade terminal selection stays manual.

## Experimental game log location

Open **Settings** using the title-bar settings button or the location status bar. Browse to Star Citizen’s `Game.log` or enter its absolute Linux path (including installations inside Proton prefixes), then **Save settings**. The path is saved in Electron’s user data directory and watching starts automatically on subsequent launches. Clear the path and save to disable it.

The watcher reads the current file from the beginning at startup, then follows appended lines every second. It handles incomplete lines, file replacement, and truncation, and retries missing files. The main window status bar shows the last detected inventory location, its log timestamp, and watcher errors. Disconnects mark the player offline while preserving the last detected location; joining a new session clears it. Known location identifiers display bundled English game names, including People’s Service Stations, rest stops, and major cities. Log identifiers are mapped explicitly to localization keys; the numeric inventory IDs observed for Levski and Delta also resolve before a named inventory event arrives. Unknown identifiers are ignored, preserving the last recognized location and its original timestamp until another recognized location is logged or the session resets. Hover the status text to inspect the raw identifier and numeric ID. The name lookup runs offline; its labels come from the [English localization snapshot](https://github.com/Dymerz/StarCitizen-Localization/blob/main/data/Localization/english/global.ini).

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

## Checks

```sh
npm test
npm run build
# Desktop settings, saved log path, status bar, and live log updates
env -u ELECTRON_RUN_AS_NODE npx electron scripts/log-smoke.cjs
# Optional: network-dependent, hidden Electron renderer + OCR smoke test
env -u ELECTRON_RUN_AS_NODE npx electron scripts/smoke.cjs
```

The smoke test fetches UEX data, selects a route, reads a generated sample screenshot through the actual browser OCR worker, and verifies that applying a price requires review. It does not verify stacking above a running game.

Not affiliated with Cloud Imperium Games or UEX.
