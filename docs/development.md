# Development

Trade Finder uses C#, Avalonia UI and [ShadUI](https://github.com/accntech/shad-ui). With the .NET 10 SDK installed, build and test from the repository root.

```sh
dotnet build
dotnet test
```

The tests cover plugin discovery and configuration, ranking across providers, cache recovery, route calculations, filters, Electron migration, telemetry, overlay placement, screenshot parsing and headless ShadUI controls. The HUR-L2 fixture checks five unit prices and verifies that the planner excludes two out-of-stock entries.

## Optional tests

To test Tesseract, set `SC_OCR_SAMPLE` to the absolute path of a high-contrast image containing `GOLD PRICE 1200 aUEC`, then run `dotnet test`.

To test telemetry with a live character, configure a profile, enter the game and run `SC_TELEMETRY_SMOKE=1 dotnet test`. The test reads the configured profile and needs the game to report your character's balance.

## Updating game data

The build generates the telemetry client from the read-only subset in `src/TradeFinder/Features/GameTelemetry/telemetry.proto`. When updating for a new patch, check field numbers and wire types against the [SDK reference](https://developers.robertsspaceindustries.com/sc/sdk/5.0.0/api/).

The [ship catalog](../src/TradeFinder/Features/GameTelemetry/ship-cargo.json) uses class names and cargo grids from [Star Citizen Wiki game data](https://github.com/StarCitizenWiki/scunpacked-data/tree/997c6a2e221c432ab8dfd43cbbca640b4e2e8494), with [5.0 additions](https://everark-sc.com/en/news/game-data-5-0-0-live-13468618) and [module configurations](https://www.citadelsc.com/en/ships/modules). When updating the catalog, use total SCU for each configuration, including permanent storage. The [5.0 Galaxy with the cargo module](https://everark-sc.com/en/ships/rsi-galaxy-temp-cargo) has 792 SCU in total.

## Project structure

Start in [Features](../src/TradeFinder/Features). Each folder holds the UI, logic and resources for one workflow. The [tests](../tests/Features) follow the same layout.

| Workflow | Folder | Responsibilities |
| --- | --- | --- |
| Trade planning | [RoutePlanning](../src/TradeFinder/Features/RoutePlanning) | Route panel, terminal matching, filters, ranking and selection |
| Market updates | [MarketSync](../src/TradeFinder/Features/MarketSync) | Provider discovery, downloads, cancellation and cache fallback |
| Price corrections | [PriceReports](../src/TradeFinder/Features/PriceReports) | Screenshot recognition, provider selection, review and price history |
| Telemetry | [GameTelemetry](../src/TradeFinder/Features/GameTelemetry) | Connection management, gRPC protocol, location names and snapshots |
| Overlay | [Overlay](../src/TradeFinder/Features/Overlay) | Widget rendering and native Windows, X11 and Wayland integration |
| Settings | [Preferences](../src/TradeFinder/Features/Preferences) | Settings drafts, plugin configuration, font scaling and overlay placement preview |

[Program and App](../src/TradeFinder) handle startup and the tray. The [main window](../src/TradeFinder/Shell/MainWindow.axaml.cs) connects the workflows. When a provider finishes a download, the market session publishes an update. The window passes the available markets to the planner, then refreshes the route panel and overlay. Features never call back into the shell directly.

Keep code that belongs to one workflow in its folder. [Shared](../src/TradeFinder/Shared) holds the settings and observation models, local storage, cache serialization and Electron migration. It has no dependency on the shell or features. The [plugin contract](../src/TradeFinder.Plugins) has its own assembly so external providers can use it without referencing Avalonia.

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

Distribute the whole `bin/managed` directory. It includes the .NET runtime. The target machine still needs the [Linux desktop libraries](../README.md#linux-x64) and, for screenshot recognition, Tesseract.

## GitHub builds and releases

The [GitHub Actions workflow](../.github/workflows/ci.yml) runs for pull requests, pushes to `main` and version tags. You can also run it manually from [Actions](https://github.com/ArcadeApps/sc-trade-finder/actions/workflows/ci.yml) to test another branch without publishing a release.

The Ubuntu runner builds the solution in Release mode and runs the headless tests with `-culture en-US` so numeric UI assertions use consistent separators. Each successful run keeps the self-contained Windows x64 executable, Linux x64 archive and SHA-256 checksums in the `packages` artifact for seven days. The `test-results` artifact contains the JUnit report.

When a new tag such as `v1.2.3` reaches the GitHub mirror, the workflow also builds the Arch Linux package from the Linux archive. Only pushes of tags matching `vMAJOR.MINOR.PATCH` trigger publication. The release job verifies the three checksums and publishes all six files to [GitHub Releases](https://github.com/ArcadeApps/sc-trade-finder/releases) using the built-in `GITHUB_TOKEN`. Only this job needs `contents: write`.

For a GitHub prerelease, use an annotated tag with `Prerelease` on the first line and the release notes in the body. Push that tag separately with `-o ci.skip` to skip GitLab's regular release job while still mirroring the tag.

```sh
git tag -a v0.0.1 -m "Prerelease" -m "First preview of SC Trade Finder."
git push -o ci.skip origin refs/tags/v0.0.1
```

## GitLab builds and releases

Branch and merge request pipelines build the solution in Release mode, run the headless tests and package the self-contained Linux x64 app. If a branch has an open merge request, GitLab runs only the merge request pipeline.

Download the archive and checksum from the `linux-x64` job artifacts within one week. Follow the [Linux installation steps](../README.md#linux-x64) to verify and extract the archive.

To publish a release, push a new tag matching `vMAJOR.MINOR.PATCH`, such as `v1.2.3`. Once the same checks pass, the `archlinux` job verifies the archive and repackages it for [Arch Linux](../README.md#arch-linux-x86_64). The `release` job verifies both checksums, uploads the archive, Arch package and their checksums to the GitLab package registry and links all four files on the project's Releases page. All jobs use a Linux x64 Docker runner tagged `docker`. The release job uses the built-in CI job token.
