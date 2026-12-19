<img src="assets/icon.svg" width="64" height="64" alt="">

# SC Trade Finder

A Linux desktop trading companion for Star Citizen on Proton, written in C# with Avalonia UI and [ShadUI](https://github.com/accntech/shad-ui). Find profitable trades from your current location, compare routes and keep the selected trade visible while you play.

## Run

Install the .NET 10 SDK and run outside Proton. The default backend needs X11 or XWayland, the usual Avalonia Linux libraries, libX11, libX11-xcb, libxcb and libXext. For local screenshot recognition, install Tesseract 5 and its English language data. Manual corrections work without Tesseract.

```sh
dotnet run --project src/TradeFinder -- --show
```

Omit `--show` for normal tray startup. The overlay starts enabled by default. Click the tray icon to show or hide the planner. Closing it keeps market updates, telemetry and the overlay running. Use **Quit SC Trade Finder** in the tray menu to exit. If there is no system tray host, the planner opens directly and closing it exits.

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

- **Simple** follows your live Star Citizen location and compares all matching buy terminals in the same system. Choose **Select manually** to start without telemetry.
- **Advanced** lets you select a star system, orbit and buy terminal. Lagrange points are grouped with their parent planet. You can also follow telemetry, choose between matching terminals, set a minimum ROI and allow other systems. Manual selections are remembered separately.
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

## Star Citizen telemetry

1. In Star Citizen 5.0, open **Options → Comms, FOIP, VR & Head Tracking**. Set **Game Telemetry** to **Yes** and **Local Services Access** to **Local Only**. Actions and debug information can stay off.
2. In Trade Finder, open **Settings → Telemetry**. If you previously selected `Game.log`, the app derives the default profile path from its installation directory. Otherwise select `StarCitizen/LIVE/user/client/0/Profiles/default/attributes.xml` inside your Proton prefix. You can also enter the in-game passphrase for this session. It overrides the profile until you quit.
3. Save settings. The status bar shows your location and balance. Hover for the location hierarchy, record ID and flight details. The **Location & flight** overlay shows the ship, fuel levels, quantum destination and ETA when the game supplies them.

Enable **Use my live balance as the trade budget** to calculate routes using your full balance, including zero. The manual budget stays saved and returns when the balance is unavailable. Cargo capacity, stock and commodity prices aren't part of the stream.

The app reads the [Game Telemetry API](https://developers.robertsspaceindustries.com/sc/sdk/5.0.0/telemetry/) over local gRPC at `127.0.0.1:2942`. It sends no game actions. Only the profile path and budget preference are saved. The passphrase and live data stay in memory. Clear both connection fields to disconnect.

The planner uses the most specific visible location, with [English location names](https://github.com/Dymerz/StarCitizen-Localization/blob/main/data/Localization/english/global.ini) for known record IDs and the game's display name for others. A missing location, loading screen or disconnect clears automatic matches. You can still plan manually. The app retries dropped connections and rereads the profile on reconnect. If a passphrase is rejected, update the session override or wait for the game to save a new profile passphrase.

## Overlay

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

The tests cover route calculations, filters, migration, telemetry, overlay placement, screenshot parsing and headless ShadUI controls. The HUR-L2 fixture checks five unit prices and two out-of-stock exclusions. For a real OCR check, set `SC_OCR_SAMPLE` to the absolute path of a high-contrast image containing `GOLD PRICE 1200 aUEC` and run `dotnet test`.

To test against a live character, configure a profile, enter the game and run `SC_TELEMETRY_SMOKE=1 dotnet test`. This optional test reads the configured profile and requires a live actor balance. The client is generated at build time from the read-only subset in `src/TradeFinder/Telemetry/telemetry.proto`. Check field numbers and wire types against the [SDK reference](https://developers.robertsspaceindustries.com/sc/sdk/5.0.0/api/) when updating for a new patch.

The desktop project is in `src/TradeFinder`. Views contain the Avalonia markup and event handlers. Trading, Telemetry, Overlay and Import contain the feature logic. Storage handles local persistence and the one-time Electron import.

Not affiliated with Cloud Imperium Games or UEX.
