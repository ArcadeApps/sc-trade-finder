<p align="center">
  <img src="assets/icon.svg" width="80" height="80" alt="">
</p>

<h1 align="center">SC Trade Finder</h1>

<p align="center">A Star Citizen cargo route planner and in-game overlay for Windows and Linux.</p>

<p align="center">
  <a href="https://github.com/ArcadeApps/sc-trade-finder/releases"><strong>GitHub Releases</strong></a> ·
  <a href="https://git.nstrassburger.de/arcade-apps/sc-trade-finder/-/releases">GitLab Releases</a> ·
  <a href="#install">Install</a> ·
  <a href="docs/usage/README.md">Usage</a> ·
  <a href="docs/plugins.md">Plugins</a> ·
  <a href="docs/development.md">Development</a>
</p>

## What you can do

- [Compare cargo runs](docs/usage/README.md) by profit and return on investment for your available cargo space and budget.
- [Connect to Star Citizen](docs/usage/telemetry.md) to fill in your location, ship and balance automatically.
- [Check prices](docs/usage/prices.md) from UEX, sc-trade.tools or bring your own via custom plugins and correct them locally from terminal screenshots.
- [Keep your route on screen](docs/usage/overlay.md) alongside fuel levels and your estimated arrival time.

## Install

### Windows x64

Download `TradeFinder.exe` from GitHub or GitLab Releases and double-click it to open the planner. The executable includes .NET. To build it yourself, see [Publish for Windows](docs/development.md#publish-for-windows-x64).

New Windows releases are self-signed. Windows may still show an unknown publisher or SmartScreen warning. You can [verify the signature](docs/development.md#verify-a-windows-release) without installing a root certificate.

### Linux x64

The default Linux backend needs X11 or XWayland, the standard Avalonia desktop libraries, libX11, libX11-xcb, libxcb and libXext. On Wayland-only desktops, [enable native Wayland](docs/usage/overlay.md#experimental-native-wayland) before the first launch.

Download the archive and its `.sha256` file from the same release on GitHub or GitLab. Run these commands in the download directory, outside Proton.

```sh
sha256sum -c sc-trade-finder-linux-x64.tar.gz.sha256 &&
tar -xzf sc-trade-finder-linux-x64.tar.gz &&
./sc-trade-finder/TradeFinder --show
```

### Arch Linux x86_64

Download the Arch package and its `.sha256` file from the same release on GitHub or GitLab. Replace `1.2.3` with the release version.

```sh
package=sc-trade-finder-1.2.3-1-x86_64.pkg.tar.zst
sha256sum -c "$package.sha256" && sudo pacman -U "$package" &&
sc-trade-finder --show
```

### Run from source

Install the .NET 10 SDK on Windows or Linux, then run this command from the repository root.

```sh
dotnet run --project src/TradeFinder -- --show
```

---

SC Trade Finder has no affiliation with Cloud Imperium Games, UEX or sc-trade.tools.
