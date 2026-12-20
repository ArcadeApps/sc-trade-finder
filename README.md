<img src="assets/icon.svg" width="64" height="64" alt="">

# SC Trade Finder

SC Trade Finder ranks Star Citizen cargo runs by how much you can earn with your ship and budget. Pick a route to keep the trade details on screen while you fly.

The planner runs on Windows and Linux. If you play through Proton, start Trade Finder outside Proton.

## Run

### Windows x64

Double-click `TradeFinder.exe` to open the planner. The executable includes .NET. To start in the notification area, run `.\TradeFinder.exe --tray` in PowerShell.

### Linux x64

The app starts in the system tray. Run `./TradeFinder --show` to open the planner right away.

The default Linux backend needs X11 or XWayland, the standard Avalonia desktop libraries, libX11, libX11-xcb, libxcb and libXext. If your desktop only supports Wayland, [enable native Wayland](#experimental-native-wayland) before the first launch.

### Arch Linux x86_64

Download the `.pkg.tar.zst` file and its `.sha256` checksum from the same GitLab release. In the download directory, replace `1.2.3` with the release version and run these commands.

```sh
package=sc-trade-finder-1.2.3-1-x86_64.pkg.tar.zst
sha256sum -c "$package.sha256" && sudo pacman -U "$package"
sc-trade-finder --show
```

You can also open **SC Trade Finder** from the application menu.

### Run from source

Install the .NET 10 SDK on Windows or Linux, then run this command from the repository root.

```sh
dotnet run --project src/TradeFinder -- --show
```

### Show or quit the planner

Click the tray icon to show or hide the planner. Closing the window leaves market updates, telemetry and the overlay running. The overlay is on by default.

Choose **Quit SC Trade Finder** in the tray menu to exit. If your desktop has no system tray, the planner opens on launch and closing the window quits the app.

## Find a trade

1. **Simple** mode requires your [live location](#star-citizen-telemetry). Click **Set up telemetry** for connection instructions. The planner compares all buy terminals that match your location and finds buyers in the same system.
2. Check the cargo capacity in SCU and your budget in aUEC. If the planner detects a modular ship, choose the installed module next to the ship name.
3. Pick one of the top 30 routes to see costs, revenue, profit, ROI and the age of each price report. The overlay follows your selection.

Click **Compact** to shrink the planner. In **Settings → Appearance**, you can adjust text sizes and choose colors for text, controls, the window background, route highlights, profits and warnings. You can reset planner colors, overlay colors and text sizes independently.

Click **Save settings** to apply changes and keep editing on the same tab. **Close** discards edits made since the last save.

### Choose where to buy and sell

In **Advanced** mode, choose a star system, orbit and buy terminal. Look under the parent planet for Lagrange points. You can set a minimum ROI and clear **Same system only** to include other systems.

Turn on **Follow telemetry** to choose among terminals that match your live location. The planner remembers your manual selections separately.

Already have a destination? Turn on **Between two terminals** and pick both stops, even if they're in different systems. **Compare both directions** ranks outbound and return trades together by total profit. Turn off **Between two terminals** to search all destinations with your previous **Same system only** setting.

### How the planner calculates profit

In the [demo market](#write-a-script-plugin), Demo Mine offers 30 SCU of Gold at 100 aUEC per SCU. Demo Port pays 150 aUEC per SCU but only wants 20 SCU. Even with room and money for all 30, you'd buy 20 and earn 1,000 aUEC.

```text
quantity = floor(min(cargo SCU, budget / buy price, reported supply, reported demand))
profit = quantity × (sell price − buy price)
ROI = 100 × (sell price − buy price) / buy price
```

Zero supply or demand rules out a trade. If a quantity is missing or negative, the planner marks it as unknown and skips that limit. Check stock and prices on your server before you load up.

Profit excludes fuel and fees. The planner also ignores travel time, risk, legality and how containers fit in your hold.

## Market sources

UEX is the default provider and needs no API key. It supplies [terminals](https://uexcorp.space/api/documentation/id/get_terminals/) and prices through [commodities_prices_all](https://uexcorp.space/api/documentation/id/get_commodities_prices_all/).

Select providers in **Settings → Plugins**. To edit a provider, click **Configure…**, fill in the fields and click **Done**. Your edits stay in draft until you click **Save settings**. The app saves regular fields locally. It masks secrets and keeps them in memory until you quit.

### Using sc-trade.tools

Enter your API token under **Settings → Plugins → sc-trade.tools → Configure…** each time you start the app.

The planner reads every page of [commodity transactions](https://sc-trade.tools/swagger-ui/index.html#/Commodity%20%2F%20Item/getTransactions_1) and converts shop transactions to the prices you pay or receive per SCU. It estimates demand from the shop's free inventory space.

The transactions have no report timestamps. Prices show an unknown age, and your local corrections stay in effect until you remove them.

### Refreshing and comparing prices

Providers refresh independently at startup, after provider changes, every 30 minutes and when you click **Refresh**. If a refresh fails, the planner keeps that provider's cached prices.

The sync age reflects the oldest market in use. Hover over the provider count to see when each one last synced.

The planner ranks routes across providers and labels each result with its source. Both prices and availability come from one provider per route.

The manual picker combines terminals only when their system, orbit, moon and terminal names match exactly and identify one terminal per provider.

## Review prices

Once a market loads, open **Import screenshot** to correct a price on your device. If you've loaded several markets, choose which provider to correct. Click **+ Add price** to enter a price without Tesseract.

### Scan a screenshot

Install Tesseract 5 and its English language data. On Windows, the app looks for `%ProgramFiles%\Tesseract-OCR\tesseract.exe` first, then tries `tesseract.exe` on `PATH`.

Click **Choose screenshot…** and select a PNG, JPEG, BMP or WebP file up to 20 MB. Tesseract runs locally. The app never uploads or saves your screenshot.

Choose **Full terminal** if the image shows your inventory on the left and the station on the right. The scanner splits the image down the middle. For a crop, choose **Station panel only** or **Player inventory only**.

Choose **BUY** or **SELL** from your perspective. Inventory rows default to selling. Changing the panel or tab rebuilds the rows from the scan, so set both before you edit.

### Check and apply prices

1. Check the terminal and the local time you saw the prices. Both apply to every selected row.
2. Check each commodity, trade direction and price per SCU. Tesseract can mistake your balance or a quantity for a price. The app leaves unavailable or ambiguous rows unchecked.
3. Select the rows you want to keep, tick the review box and click **Apply selected prices**.

A correction replaces your last report for that provider, terminal, commodity and direction. Your price applies only while your report is newer than the provider's. Corrections never change stock or demand. Both start as unknown for a new terminal and commodity pair.

Open **Price overrides** to review or remove saved reports.

## Star Citizen telemetry

1. In Star Citizen 5.0, open **Options → Comms, FOIP, VR & Head Tracking**. Set **Game Telemetry** to **Yes** and **Local Services Access** to **Local Only**. You can leave actions and debug information off.
2. In Trade Finder, open **Settings → Telemetry**. If you previously selected `Game.log`, the app uses the installation directory to find your default profile. Otherwise, click **Browse** and choose `StarCitizen\LIVE\user\client\0\Profiles\default\attributes.xml` in your Windows game installation or the corresponding file in your Linux Proton prefix. You can also enter the in-game passphrase. It overrides the profile until you quit.
3. Save your settings. Look for your location and balance in the status bar. Hover over it to see the location hierarchy, record ID and flight details.

The **Location & flight** overlay shows your ship, fuel levels, quantum destination and ETA when the game supplies them.

With **Use my live balance as the trade budget** on, the planner uses your full balance, even when it's zero. If the balance is unavailable, the planner uses your saved manual budget. Telemetry doesn't include cargo capacity, stock or commodity prices.

### Ship capacity

In either mode, sit in the pilot seat to identify your ship. Trade Finder looks up the ship class in its built-in catalog and fills in **Cargo**. For modular ships, **Select installed module** sets the total capacity and saves your choice for that ship class. Until you choose a module, the planner uses the stock configuration. Check this choice when you change modules or fly another ship of the same class.

The game doesn't report how much cargo is aboard. For a partial load, edit **Cargo** to the space you have left. Click **Use … SCU** to restore the full capacity. **Last ship** keeps your selection and any temporary edit while you walk to a terminal. Switching ship classes clears the edit. An unknown ship, loading screen or disconnect restores your saved manual capacity.

### How the planner finds you

The planner uses the most specific location the game shows. It looks up [English location names](https://github.com/Dymerz/StarCitizen-Localization/blob/main/data/Localization/english/global.ini) for known record IDs and uses the game's display name for the rest.

A missing location, loading screen or disconnect clears automatic matches. **Simple** mode waits for a new location. To pick a terminal manually, switch to **Advanced** and turn off **Follow telemetry**. The app retries dropped connections and rereads your profile on reconnect. If the game rejects the passphrase, enter a new one in settings or wait for the game to update your profile.

The app reads the [Game Telemetry API](https://developers.robertsspaceindustries.com/sc/sdk/5.0.0/telemetry/) over local gRPC at `127.0.0.1:2942`. It sends no game actions. It saves the profile path, budget preference and your module choices. The passphrase and live data stay in memory. Clear both connection fields to disconnect.

## Overlay

In **Settings → Appearance → Overlay colors**, choose title, text, background and border colors for all widgets. The sample updates as you edit. Click **Save settings** to apply the colors or **Reset overlay colors** to restore the defaults without changing the planner.

Open **Settings → Overlay** to choose a monitor, adjust opacity and change how the widgets handle clicks. If you disconnect that monitor, the overlay moves to the primary display.

Drag a widget in the preview to place it freely. At 0% the widget touches the left or top edge, at 50% it's centered, and at 100% it touches the right or bottom edge. Percentage positions adapt to changes in monitor size and widget content.

In **Free** mode, enter a pixel margin to keep the widget a fixed distance from that edge. Fixed margins appear in bold. You can combine a horizontal margin with a vertical percentage, or vice versa. Edit a percentage to clear the fixed margin on that axis, or drag the widget to return both axes to percentages.

You can also select a widget in the list, pick one of nine anchors and set pixel margins. For a centered widget, use positive or negative offsets along the centered axis. Click **Save settings** to apply your layout.

**Avoid overlapping widgets** is on by default. When widgets at the same anchor collide, they stack vertically with an 8 px gap. Bottom anchors stack upward. Center anchors keep the stack centered.

Select an anchored widget to change **Stack direction** and **Stack gap** for all widgets at that anchor. You can stack in either direction vertically or horizontally, with a gap of 0–100 px. For example, choose **Left to right** at TopLeft to put Route and Location side by side. If the stack only fits along the other axis, the overlay uses that axis until there's room again. If different anchors overlap, the preview highlights both so you can adjust their margins.

Anchored widgets take priority. Drop a free widget over another widget to place it in the nearest open space. **Save settings** keeps the position where the widget landed in the preview. Hold **Shift** as you drop it to allow overlap until you move it again. Turn off **Avoid overlapping widgets** to use all positions as entered.

The preview reserves space for typical widget content. The live overlay measures the text and adjusts spacing as it changes. Your saved margins and percentages stay the same, so widgets can return to their preferred positions when space opens up.

### Shortcuts and clicks

On Windows, X11 and XWayland, you can use the tray menu or these shortcuts.

| Shortcut | Action |
| --- | --- |
| `Ctrl+Shift+Space` | Show or hide the overlay while it's enabled. |
| `Ctrl+Shift+X` | Toggle click-through until you save settings or restart the app. |

By default, clicks pass through the overlay to the game. Turn click-through off to interact with widgets on Windows. On X11, clicks always pass through while Settings is open. Once you close Settings, disabling click-through allows the overlay to capture clicks anywhere on the monitor. Double-click a widget to restore click-through.

### If the game covers the overlay

Try borderless mode, or windowed mode on Windows. Each Windows widget has its own window that stays on top. The app doesn't inject code into the game.

X11 uses one unmanaged window. Without a compositor, the app clips the window to the visible widgets. Your compositor and XWayland settings can affect global shortcuts and whether the overlay stays above a fullscreen game.

### Experimental native Wayland

Turn on **Settings → Experimental → Use native Wayland** and save. Quit from the tray, then relaunch. Check the same tab to see which backend the app chose. If it can't connect to Wayland, it falls back to X11. Pass `--x11 --show` to use X11 for one launch.

On a Wayland-only desktop, set `"experimentalWayland": true` in `$XDG_CONFIG_HOME/sc-trade-finder/companion.json` before you start the app. The default path is `~/.config/sc-trade-finder/companion.json`. If you're creating the file, use `{"experimentalWayland":true}`.

The native overlay needs a compositor that supports `zwlr_layer_shell_v1`. If yours lacks it, the planner still works and reports the missing support. Native Wayland widgets always pass clicks through. Use the tray or **Settings → Overlay** to show or hide them. Global shortcuts and the click-through toggle require X11 or XWayland on Linux.

## Upgrading from Electron

Quit the Electron app before your first launch. Trade Finder reads your settings and imports local storage from a temporary copy of the packaged app's LevelDB database. It leaves the original files in place.

The import includes cached prices, your manual starting location, filters, cargo capacity, budget, appearance and reviewed price reports. If you chose a specific monitor, select it again in **Settings → Overlay**. Avalonia identifies displays differently.

### Where the app saves your data

On Windows, look in `%APPDATA%\sc-trade-finder`. On Linux, look in `$XDG_CONFIG_HOME/sc-trade-finder`, usually `~/.config/sc-trade-finder`.

| File | Contents |
| --- | --- |
| `companion.json` | Preferences and local price corrections |
| `market.json` | Last successful UEX download |
| `market-<source-id>.json` | Last successful download for each other provider |

The app writes each update to a temporary file, then replaces the old file atomically.

## Add a market provider

Install only plugins you trust. At startup and during scans, Trade Finder runs the constructors of newly discovered .NET providers with your user permissions, even for disabled providers. Only enabled providers receive market data requests.

The scanner reads script filenames without running the scripts.

### Write a .NET plugin

The [sample project](examples/Sample.TradePlugin/Sample.TradePlugin.csproj) implements [IMarketPlugin](src/TradeFinder.Plugins/IMarketPlugin.cs) and lets you choose a star system. Publish it from the repository root.

On Windows, use PowerShell.

```powershell
dotnet publish examples/Sample.TradePlugin -c Release -o "$env:APPDATA\sc-trade-finder\plugins\sample"
```

On Linux, run these commands.

```sh
plugins="${XDG_CONFIG_HOME:-$HOME/.config}/sc-trade-finder/plugins"
dotnet publish examples/Sample.TradePlugin -c Release -o "$plugins/sample"
```

In **Settings → Plugins**, click **Scan for plugins**, enable **Sample market**, choose a star system and save. You can add plugins while the app runs. Restart after replacing or removing a loaded assembly.

#### Package the assembly

Target .NET 10 and reference the shared `TradeFinder.Plugins` project as the sample does. Name the entry assembly `<name>.TradePlugin.dll`. Put it and its private dependencies in the plugins directory or one level below it. The host supplies the contract assembly.

On Windows, the host reads the entry DLL into memory to avoid locking the file. Its `Assembly.Location` is empty.

#### Implement the provider

Export one public, concrete `IMarketPlugin` class with a public parameterless constructor. Keep the constructor fast so it doesn't delay startup or plugin scans.

| Member | What to provide |
| --- | --- |
| `Id` | A unique, stable ID of 1 to 55 lowercase ASCII letters, digits, underscores or hyphens. Start with a letter or digit. The host reserves the `plugin-` prefix for scripts. |
| `Name` | A display name for the provider. |
| `Website` | An optional HTTPS URL. |
| `Fields` | Text inputs with labels and unique keys. Set `Secret: true` for credentials. |

The app builds the configuration dialog from `Fields` and passes only your provider's configured fields to `DownloadAsync`. Handle missing keys, honor the cancellation token and keep credentials out of error messages.

Return a complete [Market](src/TradeFinder.Plugins/Market.cs) with stable positive IDs and the prices players pay or receive per SCU. Supply and demand are optional, as are report times in Unix seconds. The host validates the data and records the fetch time. Throw an exception on failure to keep cached prices.

### Write a script plugin

On Windows, name your executable `<name>.market.exe` or your command file `<name>.market.cmd`. To install the [Windows demo](examples/demo.market.cmd), run these PowerShell commands from the repository root.

```powershell
$plugins = "$env:APPDATA\sc-trade-finder\plugins"
New-Item -ItemType Directory -Force -Path $plugins
Copy-Item examples/demo.market.cmd $plugins
```

On Linux, name the executable `<name>.market`. Start scripts with a shebang. To install the [Linux demo](examples/demo.market), run these commands from the repository root.

```sh
plugins="${XDG_CONFIG_HOME:-$HOME/.config}/sc-trade-finder/plugins"
install -Dm755 examples/demo.market "$plugins/demo.market"
```

In **Settings → Plugins**, click **Scan for plugins**, enable **demo** and save. Switch to **Advanced**, turn off **Follow telemetry** and choose **Stanton → ArcCorp → Demo Mine**. With the default cargo capacity and budget, you should see a profit of 1,000 aUEC for selling 20 SCU of Gold at Demo Port.

Use 1 to 48 lowercase ASCII letters, digits, underscores or hyphens for `<name>`. Start with a letter or digit. Keep the name stable because the app uses it to find the provider's cache and price reports.

#### How the app runs your script

On refresh, the app runs the plugin in its own directory with one argument, `--market-v1`. It runs executables directly and Windows command files through `cmd.exe /d /c`. It closes standard input and passes no game data or API tokens as arguments. Your script handles configuration and authentication.

Write one UTF-8 JSON object to stdout, send diagnostics to stderr and exit with code 0. The app allows 60 seconds and up to 32 MiB of output. It keeps the cached market if the plugin times out, exits with a nonzero code or returns invalid data.

#### Market JSON

Return two nonempty arrays, `terminals` and `prices`. Use stable positive 32-bit integers for IDs.

Each terminal needs a unique `id`, a `name` and a `star_system_name`. Include `orbit_name` so players can select the terminal manually. The optional fields `city_name`, `space_station_name`, `outpost_name` and `displayname` help the planner match the terminal to a live location.

Return one price row per `id_terminal` and `id_commodity` pair. Keep `commodity_name` consistent for each commodity ID. Each row needs at least one positive price. Omit an unavailable price or set it to zero.

| Field | Meaning |
| --- | --- |
| `price_buy` | What the player pays in aUEC per SCU |
| `price_sell` | What the player receives in aUEC per SCU |
| `scu_buy` | Supply in SCU, if known |
| `scu_sell` | Demand in SCU, if known |
| `date_modified` | Report time in Unix seconds. Omit it if the age is unknown. The app records the refresh time separately. |

## Development

Trade Finder uses C#, Avalonia UI and [ShadUI](https://github.com/accntech/shad-ui). With the .NET 10 SDK installed, build and test from the repository root.

```sh
dotnet build
dotnet test
```

The tests cover plugin discovery and configuration, ranking across providers, cache recovery, route calculations, filters, Electron migration, telemetry, overlay placement, screenshot parsing and headless ShadUI controls. The HUR-L2 fixture checks five unit prices and verifies that the planner excludes two out-of-stock entries.

### Optional tests

To test Tesseract, set `SC_OCR_SAMPLE` to the absolute path of a high-contrast image containing `GOLD PRICE 1200 aUEC`, then run `dotnet test`.

To test telemetry with a live character, configure a profile, enter the game and run `SC_TELEMETRY_SMOKE=1 dotnet test`. The test reads the configured profile and needs the game to report your character's balance.

The build generates the telemetry client from the read-only subset in `src/TradeFinder/Features/GameTelemetry/telemetry.proto`. When updating for a new patch, check field numbers and wire types against the [SDK reference](https://developers.robertsspaceindustries.com/sc/sdk/5.0.0/api/).

The [ship catalog](src/TradeFinder/Features/GameTelemetry/ship-cargo.json) uses class names and cargo grids from [Star Citizen Wiki game data](https://github.com/StarCitizenWiki/scunpacked-data/tree/997c6a2e221c432ab8dfd43cbbca640b4e2e8494), with [5.0 additions](https://everark-sc.com/en/news/game-data-5-0-0-live-13468618) and [module configurations](https://www.citadelsc.com/en/ships/modules). When updating the catalog, use total SCU for each configuration, including permanent storage. The [5.0 Galaxy with the cargo module](https://everark-sc.com/en/ships/rsi-galaxy-temp-cargo) has 792 SCU in total.

### Project structure

Start in [Features](src/TradeFinder/Features). Each folder holds the UI, logic and resources for one workflow. The [tests](tests/Features) follow the same layout.

| Workflow | Folder | Responsibilities |
| --- | --- | --- |
| Trade planning | [RoutePlanning](src/TradeFinder/Features/RoutePlanning) | Route panel, terminal matching, filters, ranking and selection |
| Market updates | [MarketSync](src/TradeFinder/Features/MarketSync) | Provider discovery, downloads, cancellation and cache fallback |
| Price corrections | [PriceReports](src/TradeFinder/Features/PriceReports) | Screenshot recognition, provider selection, review and price history |
| Telemetry | [GameTelemetry](src/TradeFinder/Features/GameTelemetry) | Connection management, gRPC protocol, location names and snapshots |
| Overlay | [Overlay](src/TradeFinder/Features/Overlay) | Widget rendering and native Windows, X11 and Wayland integration |
| Settings | [Preferences](src/TradeFinder/Features/Preferences) | Settings drafts, plugin configuration, font scaling and overlay placement preview |

[Program and App](src/TradeFinder) handle startup and the tray. The [main window](src/TradeFinder/Shell/MainWindow.axaml.cs) connects the workflows. When a provider finishes a download, the market session publishes an update. The window passes the available markets to the planner, then refreshes the route panel and overlay. Features never call back into the shell directly.

Keep code that belongs to one workflow in its folder. [Shared](src/TradeFinder/Shared) holds the settings and observation models, local storage, cache serialization and Electron migration. It has no dependency on the shell or features. The [plugin contract](src/TradeFinder.Plugins) has its own assembly so external providers can use it without referencing Avalonia.

## Publish for Windows x64

With the .NET 10 SDK on Windows or Linux, run the Windows publish profile from the repository root.

```sh
dotnet publish src/TradeFinder -c Release -p:PublishProfile=Windows -o bin/windows
```

Distribute `bin/windows/TradeFinder.exe` on its own. The debug symbols are optional. The app loads plugins separately from the user's plugin directory.

## Publish for Linux x64

The app uses managed .NET 10 to load provider assemblies at runtime. To build a self-contained release, run these commands on Linux x64 with the .NET 10 SDK.

```sh
dotnet publish src/TradeFinder -c Release -r linux-x64 --self-contained -o bin/managed
./bin/managed/TradeFinder --show
```

Distribute the whole `bin/managed` directory. It includes the .NET runtime. The target machine still needs the [Linux desktop libraries](#linux-x64) and, for screenshot recognition, Tesseract.

### GitLab builds and releases

Branch and merge request pipelines build the solution in Release mode, run the headless tests and package the self-contained Linux x64 app. If a branch has an open merge request, GitLab runs only the merge request pipeline.

Download the archive and checksum from the `linux-x64` job artifacts within one week. Save both files in the same directory, then verify the archive before you extract it.

```sh
sha256sum -c sc-trade-finder-linux-x64.tar.gz.sha256
tar -xzf sc-trade-finder-linux-x64.tar.gz
./sc-trade-finder/TradeFinder --show
```

To publish a release, push a new tag matching `vMAJOR.MINOR.PATCH`, such as `v1.2.3`. Once the same checks pass, the `archlinux` job verifies the archive and repackages it for [Arch Linux](#arch-linux-x86_64). The `release` job verifies both checksums, uploads the archive, Arch package and their checksums to the GitLab package registry and links all four files on the project's Releases page. All jobs use a Linux x64 Docker runner tagged `docker`. The release job uses the built-in CI job token.

---

SC Trade Finder has no affiliation with Cloud Imperium Games, UEX or sc-trade.tools.
