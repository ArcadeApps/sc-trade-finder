# Add a market provider

Install only plugins you trust. At startup and during scans, Trade Finder runs the constructors of newly discovered .NET providers with your user permissions, even for disabled providers. Only enabled providers receive market data requests.

The scanner reads script filenames without running the scripts.

## Write a .NET plugin

The [sample project](../examples/Sample.TradePlugin/Sample.TradePlugin.csproj) implements [IMarketPlugin](../src/TradeFinder.Plugins/IMarketPlugin.cs) and lets you choose a star system. Publish it from the repository root.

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

### Package the assembly

Target .NET 10 and reference the shared `TradeFinder.Plugins` project as the sample does. Name the entry assembly `<name>.TradePlugin.dll`. Put it and its private dependencies in the plugins directory or one level below it. The host supplies the contract assembly.

On Windows, the host reads the entry DLL into memory to avoid locking the file. Its `Assembly.Location` is empty.

### Implement the provider

Export one public, concrete `IMarketPlugin` class with a public parameterless constructor. Keep the constructor fast so it doesn't delay startup or plugin scans.

| Member | What to provide |
| --- | --- |
| `Id` | A unique, stable ID of 1 to 55 lowercase ASCII letters, digits, underscores or hyphens. Start with a letter or digit. The host reserves the `plugin-` prefix for scripts. |
| `Name` | A display name for the provider. |
| `Website` | An optional HTTPS URL. |
| `Fields` | Text inputs with labels and unique keys. Set `Secret: true` for credentials. |

The app builds the configuration dialog from `Fields` and passes only your provider's configured fields to `DownloadAsync`. Handle missing keys, honor the cancellation token and keep credentials out of error messages.

Return a complete [Market](../src/TradeFinder.Plugins/Market.cs) with stable positive IDs and the prices players pay or receive per SCU. Supply and demand are optional, as are report times in Unix seconds. The host validates the data and records the fetch time. Throw an exception on failure to keep cached prices.

## Write a script plugin

On Windows, name your executable `<name>.market.exe` or your command file `<name>.market.cmd`. To install the [Windows demo](../examples/demo.market.cmd), run these PowerShell commands from the repository root.

```powershell
$plugins = "$env:APPDATA\sc-trade-finder\plugins"
New-Item -ItemType Directory -Force -Path $plugins
Copy-Item examples/demo.market.cmd $plugins
```

On Linux, name the executable `<name>.market`. Start scripts with a shebang. To install the [Linux demo](../examples/demo.market), run these commands from the repository root.

```sh
plugins="${XDG_CONFIG_HOME:-$HOME/.config}/sc-trade-finder/plugins"
install -Dm755 examples/demo.market "$plugins/demo.market"
```

In **Settings → Plugins**, click **Scan for plugins**, enable **demo** and save. Switch to **Advanced**, turn off **Follow telemetry** and choose **Stanton → ArcCorp → Demo Mine**. With the default cargo capacity and budget, you should see a profit of 1,000 aUEC for selling 20 SCU of Gold at Demo Port.

Use 1 to 48 lowercase ASCII letters, digits, underscores or hyphens for `<name>`. Start with a letter or digit. Keep the name stable because the app uses it to find the provider's cache and price reports.

### How the app runs your script

On refresh, the app runs the plugin in its own directory with one argument, `--market-v1`. It runs executables directly and Windows command files through `cmd.exe /d /c`. It closes standard input and passes no game data or API tokens as arguments. Your script handles configuration and authentication.

Write one UTF-8 JSON object to stdout, send diagnostics to stderr and exit with code 0. The app allows 60 seconds and up to 32 MiB of output. It keeps the cached market if the plugin times out, exits with a nonzero code or returns invalid data.

### Market JSON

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
