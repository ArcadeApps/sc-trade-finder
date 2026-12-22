# Settings and local data

[← Usage guide](README.md)

## Show or quit the planner

On Windows, run `.\TradeFinder.exe --tray` in PowerShell to start in the notification area. On Linux, the app starts in the system tray by default. Use `--show` to open the planner immediately.

Click the tray icon to show or hide the planner. Closing the window leaves market updates, telemetry and the overlay running.

Choose **Quit SC Trade Finder** in the tray menu to exit. If your desktop has no system tray, the planner opens on launch and closing the window quits the app. On Arch Linux, you can also open **SC Trade Finder** from the application menu.

## Appearance and preferences

Click **Compact** to shrink the planner. In **Settings → Appearance**, you can adjust text sizes and choose colors for text, controls, the window background, route highlights, profits and warnings. Each [overlay widget](overlay.md#customize-widget-text-and-colors) has its own title and body sizes. The planner and overlay have separate reset buttons for colors and text sizes.

Click **Save settings** to apply changes and keep editing on the same tab. **Close** discards edits made since the last save.

### Import a shadcn theme

In **Settings → Experimental**, paste a [shadcn Create link](https://ui.shadcn.com/create?preset=b3vYglS8no) or its preset code, such as `b3vYglS8no`. Select **Also replace overlay colors** if you want the widgets to match. Click **Import colors** to download the preset’s dark palette from ui.shadcn.com.

Review or adjust the colors in **Appearance**, then click **Save settings**. Trade Finder stores the colors locally and leaves fonts and text sizes unchanged. Use **Reset planner colors** to restore the original theme. Overlay colors have their own reset button.

## Upgrading from Electron

Quit the Electron app before your first launch. Trade Finder reads your settings and imports local storage from a temporary copy of the packaged app's LevelDB database. It leaves the original files in place.

The import includes cached prices, your manual starting location, filters, cargo capacity, budget, appearance and reviewed price reports. If you chose a specific monitor, select it again in **Settings → Overlay**. Avalonia identifies displays differently.

## Where the app saves your data

On Windows, look in `%APPDATA%\sc-trade-finder`. On Linux, look in `$XDG_CONFIG_HOME/sc-trade-finder`, usually `~/.config/sc-trade-finder`.

| File | Contents |
| --- | --- |
| `companion.json` | Preferences and local price corrections |
| `market.json` | Last successful UEX download |
| `market-<source-id>.json` | Last successful download for each other provider |

The app writes each update to a temporary file, then replaces the old file atomically.
