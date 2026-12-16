<img src="assets/icon.svg" width="64" height="64" alt="">

# SC Trade Finder

A Linux desktop trading companion for Star Citizen on Proton, written in C# with Avalonia UI and [ShadUI](https://github.com/accntech/shad-ui). Find profitable trades from your current location, compare routes and keep the selected trade visible while you play.

## Run

Install the .NET 10 SDK and run outside Proton. The default backend needs X11 or XWayland, the usual Avalonia Linux libraries, libX11, libX11-xcb, libxcb and libXext. For local screenshot recognition, install Tesseract 5 and its English language data. Manual corrections work without Tesseract.

```sh
dotnet run --project src/TradeFinder -- --show
```

Omit `--show` for normal tray startup. The overlay starts enabled by default. Click the tray icon to show or hide the planner. Closing it keeps market updates, log monitoring and the overlay running. Use **Quit SC Trade Finder** in the tray menu to exit. If there is no system tray host, the planner opens directly and closing it exits.

### Experimental native Wayland

Enable **Settings → Experimental → Use native Wayland**, save, then quit the app from the tray and relaunch. The same tab shows the active backend. The app falls back to X11 if it cannot connect to Wayland. Run with `--x11 --show` to bypass the preference for one launch.

On a Wayland-only desktop, set `"experimentalWayland": true` in `$XDG_CONFIG_HOME/sc-trade-finder/companion.json` (normally `~/.config/sc-trade-finder/companion.json`) before launching. If the file is new, use `{"experimentalWayland":true}`.

The native overlay requires a compositor with `zwlr_layer_shell_v1`. Without it, the planner still works and reports the missing support. Wayland widgets always pass clicks through. Use the tray or **Settings → Overlay** to toggle visibility. Global shortcuts and the click-through toggle are X11-only.

## Publish for Linux x64

The desktop project uses [Native AOT](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/) by default. Build on Linux x64 with the .NET 10 SDK and Clang installed.

```sh
dotnet publish src/TradeFinder -c Release -r linux-x64
cd src/TradeFinder/bin/Release/net10.0/linux-x64/publish
./TradeFinder --show
```

Distribute `TradeFinder`, `libSkiaSharp.so` and `libHarfBuzzSharp.so` together. Keep `TradeFinder.dbg` separately for debugging. The target machine needs the desktop libraries listed above and optional Tesseract for OCR. It does not need .NET installed.

ShadUI 0.2.4 can produce a compiler message about `OnScreenKeyboard+UIHostNoLaunch`. ShadUI only enables that COM keyboard integration on Windows. To publish a conventional self-contained build, add `-p:PublishAot=false --self-contained -o bin/managed` to the publish command.

## Upgrading from Electron

Close the old app before the first launch. The companion reads the original settings and imports the packaged desktop app's local storage from a temporary copy of its LevelDB database. This includes the market cache, manual origin, filters, cargo, budget, appearance and reviewed price reports. Original Electron files remain in place. If you previously selected a specific monitor, reselect it in **Settings → Overlay** because Avalonia identifies displays differently.

The new app stores preferences and corrections in `companion.json` and the last successful market response in `market.json`, under `$XDG_CONFIG_HOME/sc-trade-finder` (normally `~/.config/sc-trade-finder`). It uses temporary files and atomic replacement for saves.

## Find a trade

- **Simple** follows the latest recognized Game.log location and compares all matching buy terminals in the same system. Choose **Select manually** to start without a log.
- **Advanced** lets you select a star system, orbit and buy terminal. Lagrange points are grouped with their parent planet. You can also follow Game.log, choose between matching terminals, set a minimum ROI and allow other systems. Manual selections are remembered separately.
- Enter cargo capacity in SCU and a purchase budget in aUEC. Select any of the top 30 routes to inspect its costs, revenue, profit, ROI and report ages. The overlay follows the selection. **Compact** toggles the smaller layout.
- **Settings → Appearance** controls text sizes for the planner, headings, supporting details and featured profit.

Baseline prices and terminal information come from the public [UEX API](https://uexcorp.space/api/documentation/) endpoints [terminals](https://uexcorp.space/api/documentation/id/get_terminals/) and [commodities_prices_all](https://uexcorp.space/api/documentation/id/get_commodities_prices_all/). No API key is required. The app refreshes on launch, every 30 minutes and when you click **Refresh**. A failed refresh keeps the last successful data available.

```text
quantity = floor(min(cargo SCU, budget / buy price, reported supply, reported demand))
profit = quantity × (sell price − buy price)
ROI = 100 × (sell price − buy price) / buy price
```

Zero stock or demand excludes a route. Missing or negative quantities are flagged as unknown and impose no limit. The calculation excludes travel time, fuel, fees, risk, legality and container packing. Check community reports against your server before trading.

## Review prices

Open **Import screenshot** after loading a market. Choose a full terminal image (inventory left, station right), station-only crop or inventory-only crop, then the station BUY or SELL tab from your perspective. Full images split at the horizontal midpoint. Inventory rows default to selling. Changing the context or tab rebuilds rows from the scan.

Tesseract runs locally on PNG, JPEG, BMP or WebP images up to 20 MB. The companion does not upload or persist screenshots. Inspect detected prices carefully. OCR can confuse prices, balances and quantities. Unavailable or ambiguous rows start unchecked. Correct the shared terminal and local observation time, edit each commodity, direction and price per SCU, or add prices manually. Check the review box to apply selected rows as one batch.

A correction replaces an earlier local report for the same terminal, commodity and direction. It changes the price only while newer than the UEX report. A newly added terminal/commodity pair has unknown stock and demand. **Price overrides** lists saved reports and lets you remove them. Reports stay on this device.

## Game log and overlay

In **Settings → Game log**, select Star Citizen's `Game.log` or enter its absolute Linux path, including any Proton prefix. Save an empty path to disable monitoring. The app checks for StarCitizen.exe under Wine/Proton every second. It reads the current log when the game starts, then follows appended lines, tolerating partial writes, missing files, replacement and truncation. It clears the location on game exit or a new session. Disconnects retain the last location and mark the player offline.

This experimental location follows inventory events and may lag behind travel. Unknown identifiers leave the last recognized location and timestamp unchanged. Hover the status for the raw identifiers. The bundled mapping uses the [English localization snapshot](https://github.com/Dymerz/StarCitizen-Localization/blob/main/data/Localization/english/global.ini). Logs are read locally and never copied to application storage.

**Settings → Overlay** lets you select a monitor, change opacity and input behavior, and place the trade, location, cargo and market widgets. Click a widget in the preview or choose it from the list. Pick one of nine anchors and set pixel margins. Centered axes allow signed offsets. A disconnected screen falls back to the primary display.

On X11 and XWayland, the following controls are available.

- `Ctrl+Shift+Space` toggles overlay visibility while enabled.
- `Ctrl+Shift+X` temporarily toggles click-through. Saving settings or restarting restores the saved preference. Both toggles are also in the tray menu.
- Click-through starts enabled. Turning it off can capture input across the monitor. Double-click the overlay to restore it.

The X11 overlay uses an unmanaged window. On desktops without a compositor its bounds are clipped to visible widgets. Fullscreen stacking and global shortcuts can depend on the compositor and XWayland configuration. Try borderless mode if a fullscreen game covers the widgets. The companion does not inject into the game.

## Development

```sh
dotnet build
dotnet test
```

The tests cover route calculations, filters, migration, log monitoring, overlay placement, screenshot parsing and headless ShadUI controls. The HUR-L2 fixture checks five unit prices and two out-of-stock exclusions. For a real OCR check, set `SC_OCR_SAMPLE` to the absolute path of a high-contrast image containing `GOLD PRICE 1200 aUEC` and run `dotnet test`.

The desktop project is in `src/TradeFinder`. Views contain the Avalonia markup and event handlers. Trading, GameLog, Overlay and Import contain the feature logic. Storage handles local persistence and the one-time Electron import.

Not affiliated with Cloud Imperium Games or UEX.
