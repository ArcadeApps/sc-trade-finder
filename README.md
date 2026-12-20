<img src="assets/icon.svg" width="64" height="64" alt="">

# SC Trade Finder

A desktop trading companion for Star Citizen on Windows and Linux (Proton), written in C# with Avalonia UI and [ShadUI](https://github.com/accntech/shad-ui). Find profitable trades from your current location, compare routes and keep the selected trade visible while you play.

## Run

**Windows x64** · Double-click `TradeFinder.exe` to open the planner. The published executable includes .NET. Run `.\TradeFinder.exe --tray` in PowerShell to start in the notification area.

**Linux x64** · Run outside Proton. The default backend needs X11 or XWayland, the usual Avalonia Linux libraries, libX11, libX11-xcb, libxcb and libXext. The app starts in the tray by default. Pass `--show` to open the planner immediately.

For local screenshot recognition, install Tesseract 5 and its English language data. On Windows the app looks for `%ProgramFiles%\Tesseract-OCR\tesseract.exe` and then tries `tesseract.exe` on `PATH`. Manual corrections work without Tesseract.

To run from source on either platform, install the .NET 10 SDK and run this command from the repository root.

```sh
dotnet run --project src/TradeFinder -- --show
```

The overlay starts enabled by default. Click the tray icon to show or hide the planner. Closing it keeps market updates, telemetry and the overlay running. Use **Quit SC Trade Finder** in the tray menu to exit. If there is no system tray host, the planner opens directly and closing it exits.

### Experimental native Wayland

Enable **Settings → Experimental → Use native Wayland**, save, then quit the app from the tray and relaunch. The same tab shows the active backend. The app falls back to X11 if it cannot connect to Wayland. Run with `--x11 --show` to bypass the preference for one launch.

On a Wayland-only desktop, set `"experimentalWayland": true` in `$XDG_CONFIG_HOME/sc-trade-finder/companion.json` (normally `~/.config/sc-trade-finder/companion.json`) before launching. If the file is new, use `{"experimentalWayland":true}`.

The native overlay requires a compositor with `zwlr_layer_shell_v1`. Without it, the planner still works and reports the missing support. Wayland widgets always pass clicks through. Use the tray or **Settings → Overlay** to toggle visibility. On Linux, global shortcuts and the click-through toggle require X11 or XWayland.

## Publish for Windows x64

With the .NET 10 SDK on Windows or Linux, run the Windows publish profile from the repository root.

```sh
dotnet publish src/TradeFinder -c Release -p:PublishProfile=Windows -o bin/windows
```

Distribute `bin/windows/TradeFinder.exe` on its own. The accompanying debug symbols are optional. Plugins remain separate and load from the user's plugin directory.

## Publish for Linux x64

The app uses managed .NET 10 to load provider assemblies at runtime. Build a self-contained release on Linux x64 with the .NET 10 SDK.

```sh
dotnet publish src/TradeFinder -c Release -r linux-x64 --self-contained -o bin/managed
./bin/managed/TradeFinder --show
```

Distribute the entire `bin/managed` directory together. The target machine needs the desktop libraries listed above and optional Tesseract for OCR. The .NET runtime is included.

### GitLab builds and releases

Branch and merge request pipelines build the solution in Release mode, run the headless tests and package the self-contained Linux x64 app. When a branch has an open merge request, GitLab runs the merge request pipeline only. Download the archive and checksum from the `linux-x64` job artifacts, which expire after one week.

Push a new tag matching `vMAJOR.MINOR.PATCH` (for example, `v1.2.3`) to publish a release. After the same checks pass, the `release` job uploads both files to the GitLab package registry and links them from the project's Releases page. Both jobs use a Linux x64 Docker runner tagged `docker`. Publishing uses the built-in CI job token.

With both files in the same directory, verify the download and start the app.

```sh
sha256sum -c sc-trade-finder-linux-x64.tar.gz.sha256
tar -xzf sc-trade-finder-linux-x64.tar.gz
./sc-trade-finder/TradeFinder --show
```

## Upgrading from Electron

Close the old app before the first launch. The companion reads the original settings and imports the packaged desktop app's local storage from a temporary copy of its LevelDB database. This includes the market cache, manual origin, filters, cargo, budget, appearance and reviewed price reports. Original Electron files remain in place. If you previously selected a specific monitor, reselect it in **Settings → Overlay** because Avalonia identifies displays differently.

The new app stores preferences and corrections in `companion.json` and the last successful market for each source in `market.json` (UEX) or `market-<source-id>.json`, under `%APPDATA%\sc-trade-finder` on Windows or `$XDG_CONFIG_HOME/sc-trade-finder` (normally `~/.config/sc-trade-finder`) on Linux. It uses temporary files and atomic replacement for saves.

## Find a trade

- **Simple** follows your live Star Citizen location and compares all matching buy terminals in the same system. Choose **Select manually** to start without telemetry.
- **Advanced** lets you select a star system, orbit and buy terminal. Lagrange points are grouped with their parent planet. You can also follow telemetry, choose between matching terminals, set a minimum ROI and allow other systems. Manual selections are remembered separately.
- In **Advanced**, enable **Between two terminals** and choose where to buy and sell. The two terminals can be in different systems. Enable **Compare both directions** to rank trades from A to B and B to A together by total profit. Turn off **Between two terminals** to search all destinations again with your previous **Same system only** setting.
- Enter cargo capacity in SCU and a purchase budget in aUEC. Select any of the top 30 routes to inspect its costs, revenue, profit, ROI and report ages. The overlay follows the selection. **Compact** toggles the smaller layout.
- **Settings → Appearance** controls text sizes for the planner, headings, supporting details and featured profit.

```text
quantity = floor(min(cargo SCU, budget / buy price, reported supply, reported demand))
profit = quantity × (sell price − buy price)
ROI = 100 × (sell price − buy price) / buy price
```

Zero stock or demand excludes a route. Missing or negative quantities are flagged as unknown and impose no limit. The calculation excludes travel time, fuel, fees, risk, legality and container packing. Check community reports against your server before trading.

## Market sources

Open **Settings → Plugins**, check one or more providers, then choose **Save settings**. Each **Configure…** dialog edits a draft. Click **Done** and save the settings window to apply changes. Normal fields are saved locally. Secret fields are masked and kept in memory until you quit.

Active providers refresh independently on launch, after provider changes, every 30 minutes and when you click **Refresh**. A failed provider keeps its own last successful market. Hover over the provider count to see individual sync times. The displayed sync age uses the oldest loaded market.

The planner ranks complete routes from all active providers together and names the provider on each result. Both prices and availability come from the same provider. Manual pickers share a terminal when the system, orbit, moon and terminal names match exactly and unambiguously. Different names stay separate. When importing a screenshot with multiple markets loaded, select which provider to correct. Reports apply only to that provider.

- **UEX** is the default and needs no API key. It uses [terminals](https://uexcorp.space/api/documentation/id/get_terminals/) and [commodities_prices_all](https://uexcorp.space/api/documentation/id/get_commodities_prices_all/).
- **sc-trade.tools** requires an API token for [commodity transactions](https://sc-trade.tools/swagger-ui/index.html#/Commodity%20%2F%20Item/getTransactions_1). Enter it under **Settings → Plugins → sc-trade.tools → Configure…** each session. The token stays in memory. The app reads all pages, converts shop actions to player buy and sell prices per SCU and estimates demand from free inventory capacity. Transactions have no report timestamp, so prices show an unknown age and local corrections remain in effect until removed.

### Write a .NET plugin

Install only trusted code. On startup and when scanning, the app loads managed plugins and constructs their public provider classes with your user permissions, even if the provider is disabled. Only enabled providers are called for market data.

The [sample project](examples/Sample.TradePlugin/Sample.TradePlugin.csproj) implements [IMarketPlugin](src/TradeFinder.Plugins/IMarketPlugin.cs) with a configurable star system. Publish it from the repository root. On Windows use PowerShell.

```powershell
dotnet publish examples/Sample.TradePlugin -c Release -o "$env:APPDATA\sc-trade-finder\plugins\sample"
```

On Linux use a shell.

```sh
plugins="${XDG_CONFIG_HOME:-$HOME/.config}/sc-trade-finder/plugins"
dotnet publish examples/Sample.TradePlugin -c Release -o "$plugins/sample"
```

In **Settings → Plugins**, select **Scan for plugins**, enable **Sample market**, configure the star system if desired and save. New plugins can be added while the app runs. Restart after replacing or removing a loaded assembly.

- Target .NET 10, reference the shared `TradeFinder.Plugins` project as in the sample and name the entry assembly `<name>.TradePlugin.dll`. Keep it and its private dependencies in the plugin directory or one subdirectory. The host supplies the contract assembly. On Windows the host reads the entry DLL into memory to avoid locking it, so its `Assembly.Location` is empty.
- Export one public, concrete `IMarketPlugin` class with a public parameterless constructor. Keep construction fast. Give it a unique, stable ID of 1–55 lowercase letters, digits, underscores or hyphens starting with a letter or digit. The prefix `plugin-` is reserved for scripts. A display name is required and an HTTPS website is optional.
- Declare text inputs in `Fields` using unique keys. Use `Secret: true` for credentials. The app builds the configuration dialog and passes only your provider's configured fields to `DownloadAsync`. Handle missing keys, honor the cancellation token and keep credentials out of errors.
- Return a complete [Market](src/TradeFinder.Plugins/Market.cs) with stable positive IDs, player-side prices per SCU and optional supply, demand and report times in Unix seconds. The host validates the snapshot and sets its fetch time. Throw on failure to retain cached prices.

### Write a script plugin

On Windows, use a `<name>.market.exe` executable or a `<name>.market.cmd` command file. To install the [Windows demo](examples/demo.market.cmd), run these PowerShell commands from the repository root.

```powershell
$plugins = "$env:APPDATA\sc-trade-finder\plugins"
New-Item -ItemType Directory -Force -Path $plugins
Copy-Item examples/demo.market.cmd $plugins
```

On Linux, use a `<name>.market` executable or a script with a shebang. To install the [Linux demo](examples/demo.market), run these commands from the repository root.

```sh
plugins="${XDG_CONFIG_HOME:-$HOME/.config}/sc-trade-finder/plugins"
install -Dm755 examples/demo.market "$plugins/demo.market"
```

Click **Scan for plugins** under **Settings → Plugins**, enable **demo**, save, then choose **Advanced → Stanton → ArcCorp → Demo Mine** with manual location enabled. With default cargo and budget, selling 20 SCU of Gold at Demo Port earns 1,000 aUEC.

- For `<name>`, use 1–48 lowercase ASCII letters, digits, underscores or hyphens, starting with a letter or digit. The name identifies the source, including its cache and reports. Keep it stable. Scanning reads script filenames without running scripts.
- On refresh the app runs the selected plugin in its directory with one argument, `--market-v1`. Windows command files run through `cmd.exe /d /c`. Executables run directly. Standard input is closed. Handle your own configuration and authentication. The app passes no game data or API tokens as arguments.
- Write a single UTF-8 JSON object to stdout and exit with code 0. Send diagnostics to stderr. The timeout is 60 seconds and the output limit is 32 MiB. A nonzero exit, invalid market or timeout leaves cached data intact.
- Return nonempty `terminals` and `prices` arrays as in the demo. Use stable positive 32-bit integer IDs. Each terminal needs a unique `id`, `name` and `star_system_name`. Supply `orbit_name` for the manual picker. Optional `city_name`, `space_station_name`, `outpost_name` and `displayname` help telemetry match locations.
- Supply one price row per `id_terminal` and `id_commodity` pair, with a consistent `commodity_name`. Use player-side `price_buy` and `price_sell` in aUEC per SCU. Include at least one positive price. Omit an unavailable side or set it to zero. Optional `scu_buy` and `scu_sell` are supply and demand in SCU. Optional `date_modified` is the report time in Unix seconds. Omit it for unknown age. The app records the refresh time separately.

## Review prices

Open **Import screenshot** after loading a market. Choose a full terminal image (inventory left, station right), station-only crop or inventory-only crop, then the station BUY or SELL tab from your perspective. Full images split at the horizontal midpoint. Inventory rows default to selling. Changing the context or tab rebuilds rows from the scan.

Tesseract runs locally on PNG, JPEG, BMP or WebP images up to 20 MB. The companion does not upload or persist screenshots. Inspect detected prices carefully. OCR can confuse prices, balances and quantities. Unavailable or ambiguous rows start unchecked. Correct the shared terminal and local observation time, edit each commodity, direction and price per SCU, or add prices manually. Check the review box to apply selected rows as one batch.

A correction replaces an earlier local report for the same terminal, commodity and direction. It changes the price only while newer than the selected source’s report. A newly added terminal/commodity pair has unknown stock and demand. **Price overrides** lists saved reports and lets you remove them. Reports stay on this device.

## Star Citizen telemetry

1. In Star Citizen 5.0, open **Options → Comms, FOIP, VR & Head Tracking**. Set **Game Telemetry** to **Yes** and **Local Services Access** to **Local Only**. Actions and debug information can stay off.
2. In Trade Finder, open **Settings → Telemetry**. If you previously selected `Game.log`, the app derives the default profile path from its installation directory. Otherwise use **Browse** to select `StarCitizen\LIVE\user\client\0\Profiles\default\attributes.xml` under your game installation on Windows, or the corresponding file inside your Proton prefix on Linux. You can also enter the in-game passphrase for this session. It overrides the profile until you quit.
3. Save settings. The status bar shows your location and balance. Hover for the location hierarchy, record ID and flight details. The **Location & flight** overlay shows the ship, fuel levels, quantum destination and ETA when the game supplies them.

Enable **Use my live balance as the trade budget** to calculate routes using your full balance, including zero. The manual budget stays saved and returns when the balance is unavailable. Cargo capacity, stock and commodity prices aren't part of the stream.

The app reads the [Game Telemetry API](https://developers.robertsspaceindustries.com/sc/sdk/5.0.0/telemetry/) over local gRPC at `127.0.0.1:2942`. It sends no game actions. Only the profile path and budget preference are saved. The passphrase and live data stay in memory. Clear both connection fields to disconnect.

The planner uses the most specific visible location, with [English location names](https://github.com/Dymerz/StarCitizen-Localization/blob/main/data/Localization/english/global.ini) for known record IDs and the game's display name for others. A missing location, loading screen or disconnect clears automatic matches. You can still plan manually. The app retries dropped connections and rereads the profile on reconnect. If a passphrase is rejected, update the session override or wait for the game to save a new profile passphrase.

## Overlay

**Settings → Overlay** lets you select a monitor, change opacity and input behavior, and place the trade, location, cargo and market widgets. Click a widget in the preview or choose it from the list. Pick one of nine anchors and set pixel margins. Centered axes allow signed offsets. A disconnected screen falls back to the primary display.

On Windows, X11 and XWayland, the following controls are available.

- `Ctrl+Shift+Space` toggles overlay visibility while enabled.
- `Ctrl+Shift+X` temporarily toggles click-through. Saving settings or restarting restores the saved preference. Both toggles are also in the tray menu.
- Click-through starts enabled. Turning it off lets widgets receive clicks on Windows and can capture input across the monitor on X11. Double-click a widget to restore click-through.

On Windows each widget is a separate topmost window. Use borderless or windowed mode if an exclusive fullscreen game covers the widgets.

The X11 overlay uses an unmanaged window. On desktops without a compositor its bounds are clipped to visible widgets. Fullscreen stacking and global shortcuts can depend on the compositor and XWayland configuration. Try borderless mode if a fullscreen game covers the widgets. The companion does not inject into the game.

## Development

```sh
dotnet build
dotnet test
```

The tests cover runtime plugin discovery, configuration, multi-provider ranking, cache recovery, route calculations, filters, migration, telemetry, overlay placement, screenshot parsing and headless ShadUI controls. The HUR-L2 fixture checks five unit prices and two out-of-stock exclusions. For a real OCR check, set `SC_OCR_SAMPLE` to the absolute path of a high-contrast image containing `GOLD PRICE 1200 aUEC` and run `dotnet test`.

To test against a live character, configure a profile, enter the game and run `SC_TELEMETRY_SMOKE=1 dotnet test`. This optional test reads the configured profile and requires a live actor balance. The client is generated at build time from the read-only subset in `src/TradeFinder/Features/GameTelemetry/telemetry.proto`. Check field numbers and wire types against the [SDK reference](https://developers.robertsspaceindustries.com/sc/sdk/5.0.0/api/) when updating for a new patch.

### Project structure

The desktop app uses vertical slices. Start with the workflow you want to change in [Features](src/TradeFinder/Features). Its UI, logic and feature-specific resources live together. [Tests](tests/Features) follow the same folders.

| Workflow | Where to start | Responsibilities |
| --- | --- | --- |
| Plan a trade | [RoutePlanning](src/TradeFinder/Features/RoutePlanning) | Route panel, terminal matching, filters, ranking and selection |
| Refresh prices | [MarketSync](src/TradeFinder/Features/MarketSync) | Provider discovery, downloads, cancellation and cache fallback |
| Import or remove a correction | [PriceReports](src/TradeFinder/Features/PriceReports) | Screenshot recognition, provider selection, review and price history |
| Follow the player | [GameTelemetry](src/TradeFinder/Features/GameTelemetry) | Connection lifetime, gRPC protocol, location names and snapshots |
| Display widgets | [Overlay](src/TradeFinder/Features/Overlay) | Widget rendering and native Windows, X11 and Wayland integration |
| Configure the app | [Preferences](src/TradeFinder/Features/Preferences) | Settings drafts, plugin configuration, font scaling and overlay placement preview |

[Program and App](src/TradeFinder) handle startup and the tray. The [main window](src/TradeFinder/Shell/MainWindow.axaml.cs) connects the slices. For example, when a provider finishes downloading, the market session publishes an update. The window passes the available markets to the planner, then refreshes the route panel and overlay. Features never call back into the shell directly.

Keep code specific to a workflow in its slice. [Shared](src/TradeFinder/Shared) holds the settings and observation models, local storage, cache serialization and Electron migration. It has no dependency on the shell or features. The [plugin contract](src/TradeFinder.Plugins) stays in its own assembly so external providers can use it without referencing Avalonia.

Not affiliated with Cloud Imperium Games, UEX or sc-trade.tools.
