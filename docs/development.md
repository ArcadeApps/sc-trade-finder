# Development

Trade Finder uses C#, Avalonia UI, ReactiveUI and [ShadUI](https://github.com/accntech/shad-ui). With the .NET 10 SDK installed, build and test from the repository root.

```sh
dotnet build
dotnet test
```

The tests cover plugin discovery and configuration, ranking across providers, cache recovery, route calculations, filters, Electron migration, telemetry, overlay placement, screenshot parsing and headless ShadUI controls. The HUR-L2 fixture checks five unit prices and verifies that the planner excludes two out-of-stock entries.

## Optional tests

To test Tesseract, set `SC_OCR_SAMPLE` to the absolute path of a high-contrast image containing `GOLD PRICE 1200 aUEC`, then run `dotnet test`.

To test telemetry with a live character, select the StarCitizen base folder in Settings, enter the game and run `SC_TELEMETRY_SMOKE=1 dotnet test`. The test finds the environment’s default profile and needs the game to report your character's balance.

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

[Program](../src/TradeFinder/Program.cs) builds the .NET Generic Host and configures ReactiveUI for Avalonia. Storage, settings, the planner, market and telemetry sessions, and the main window and its view models live for the desktop session. Each settings dialog gets a fresh draft. The host starts before Avalonia and is stopped and disposed when the desktop lifetime ends. [App](../src/TradeFinder/App.axaml.cs) handles the tray and window lifetime.

The [shell view model](../src/TradeFinder/Shell/MainWindowViewModel.cs) coordinates the workflows. For example, a market update changes the planner, which supplies the [route panel view model](../src/TradeFinder/Features/RoutePlanning/RoutePanelViewModel.cs) and overlay summary. Use compiled Avalonia bindings for state and ReactiveUI commands for actions. Keep platform operations such as window ownership, file pickers, pointer capture and control measurement in the views. The [headless tests](../tests/TestApp.cs) resolve windows from the same host registrations with temporary storage.

Use Lucide.Avalonia for interface icons. For a labeled action, keep the button text in `Content` and set `shad:ButtonAssist.Icon="{LucideIconContent RefreshCw, 16}"`. For standalone icons, use `LucideIcon` with a theme brush.

Keep code that belongs to one workflow in its folder. [Shared](../src/TradeFinder/Shared) holds the settings and observation models, local storage, cache serialization and Electron migration. It has no dependency on the shell or features. The [plugin contract](../src/TradeFinder.Plugins) has its own assembly so external providers can use it without referencing Avalonia.

## Publish for Windows x64

With the .NET 10 SDK on Windows or Linux, run the Windows publish profile from the repository root.

```sh
dotnet publish src/TradeFinder -c Release -p:PublishProfile=Windows -o bin/windows
```

Distribute `bin/windows/TradeFinder.exe` on its own. The debug symbols are optional. The app loads plugins separately from the user's plugin directory.

### Verify a Windows release

GitHub and GitLab sign `TradeFinder.exe` on version tag pushes. Local builds and ordinary CI builds are unsigned. The self-signed certificate identifies releases signed with the same key. Windows does not trust it by default.

To check a download with Bash, OpenSSL and `osslsigncode`, run these commands in the download directory. The SHA-256 fingerprint must match the one in the [signing script](../packaging/windows/sign.sh) from a trusted checkout. This check leaves the system trust store unchanged.

```sh
osslsigncode extract-signature -pem -in TradeFinder.exe -out signature.pem &&
openssl pkcs7 -in signature.pem -print_certs -out signer.pem &&
osslsigncode verify -CAfile signer.pem -in TradeFinder.exe \
  -require-leaf-hash sha256:4217ac64bd41f5d6cb8f408616bb5f7f5b23ea3c134ae3772192425c504e65b0
```

### Windows release signing

Both pipelines use the same password-encrypted PKCS#12 file. GitHub Actions reads its Base64 encoding from the repository secret `WINDOWS_SIGNING_PFX_BASE64`. GitLab downloads `trade-finder.pfx` from project Secure Files. Store `WINDOWS_SIGNING_PASSWORD` as a GitHub repository secret and a protected, masked, hidden GitLab variable scoped to `windows-signing`. Keep GitLab tags matching `v*.*.*` protected so the signing job can read the password.

The signing script checks the signature and certificate fingerprint before either pipeline computes the Windows checksum. Missing credentials or a failed check stop publication. The signatures have no trusted timestamp. Rotate the key before the certificate expires on 23 December 2031 by updating both hosts, the fingerprint in the script and the verification example together. The CI settings hide the password after creation. Losing access to it requires a new signing key.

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

To publish a release, push a new protected tag matching `vMAJOR.MINOR.PATCH`, such as `v1.2.3`. The `windows-x64` job builds the Windows executable and `sign-windows` signs it. The `archlinux` job verifies the Linux archive and repackages it for [Arch Linux](../README.md#arch-linux-x86_64). The `release` job verifies all three checksums, uploads the packages and checksums to the GitLab package registry and links all six files on the project's Releases page. All jobs use a Linux x64 Docker runner tagged `docker`. The release job uses the built-in CI job token.
