# Overlay

[← Usage guide](README.md)

The overlay is on by default. It follows the route you select in the planner. With [telemetry](telemetry.md) connected, the **Location & flight** widget can also show your ship, fuel levels, quantum destination and ETA.

## Shortcuts and clicks

On Windows, X11 and XWayland, you can use the tray menu or these shortcuts.

| Shortcut | Action |
| --- | --- |
| `Ctrl+Shift+Space` | Show or hide the overlay while it's enabled. |
| `Ctrl+Shift+X` | Toggle click-through until you save settings or restart the app. |

By default, clicks pass through the overlay to the game. Turn click-through off to interact with widgets on Windows. On X11, clicks always pass through while Settings is open. Once you close Settings, disabling click-through allows the overlay to capture clicks anywhere on the monitor. Double-click a widget to restore click-through.

## Customize widget text and colors

In **Settings → Appearance → Overlay text size**, choose a widget and adjust **Title** and **Body** separately. Both start at 100% and range from 80% to 200% in half-percent steps. The sample shows how the text wraps.

Click **Use these sizes for all widgets** to copy both values to every widget. **Reset overlay sizes** returns all widgets to 100% and leaves planner text sizes unchanged. Click **Save settings** to apply your changes.

In **Settings → Appearance → Overlay colors**, choose title, text, background and border colors for all widgets. The sample updates as you edit. Click **Save settings** to apply the colors or **Reset overlay colors** to restore the defaults without changing the planner.

## Customize the layout

Open **Settings → Overlay** to choose a monitor, adjust opacity and change how the widgets handle clicks. If you disconnect that monitor, the overlay moves to the primary display.

Drag a widget in the preview to place it freely. At 0% the widget touches the left or top edge, at 50% it's centered, and at 100% it touches the right or bottom edge. Percentage positions adapt to changes in monitor size and widget content.

In **Free** mode, enter a pixel margin to keep the widget a fixed distance from that edge. Fixed margins appear in bold. You can combine a horizontal margin with a vertical percentage, or vice versa. Edit a percentage to clear the fixed margin on that axis, or drag the widget to return both axes to percentages.

You can also select a widget in the list, pick one of nine anchors and set pixel margins. For a centered widget, use positive or negative offsets along the centered axis. Click **Save settings** to apply your layout.

**Avoid overlapping widgets** is on by default. When widgets at the same anchor collide, they stack vertically with an 8 px gap. Bottom anchors stack upward. Center anchors keep the stack centered.

Select an anchored widget to change **Stack direction** and **Stack gap** for all widgets at that anchor. You can stack in either direction vertically or horizontally, with a gap of 0–100 px. For example, choose **Left to right** at TopLeft to put Route and Location side by side. If the stack only fits along the other axis, the overlay uses that axis until there's room again. If different anchors overlap, the preview highlights both so you can adjust their margins.

Anchored widgets take priority. Drop a free widget over another widget to place it in the nearest open space. **Save settings** keeps the position where the widget landed in the preview. Hold **Shift** as you drop it to allow overlap until you move it again. Turn off **Avoid overlapping widgets** to use all positions as entered.

The preview reserves space for typical widget content. The live overlay measures the text and adjusts spacing as it changes. Your saved margins and percentages stay the same, so widgets can return to their preferred positions when space opens up.

## If the game covers the overlay

Try borderless mode, or windowed mode on Windows. Each Windows widget has its own window that stays on top. The app doesn't inject code into the game.

X11 uses one unmanaged window. Without a compositor, the app clips the window to the visible widgets. Your compositor and XWayland settings can affect global shortcuts and whether the overlay stays above a fullscreen game.

## Experimental native Wayland

Turn on **Settings → Experimental → Use native Wayland** and save. Quit from the tray, then relaunch. Check the same tab to see which backend the app chose. If it can't connect to Wayland, it falls back to X11. Pass `--x11 --show` to use X11 for one launch.

On a Wayland-only desktop, set `"experimentalWayland": true` in `$XDG_CONFIG_HOME/sc-trade-finder/companion.json` before you start the app. The default path is `~/.config/sc-trade-finder/companion.json`. If you're creating the file, use `{"experimentalWayland":true}`.

The native overlay needs a compositor that supports `zwlr_layer_shell_v1`. If yours lacks it, the planner still works and reports the missing support. Native Wayland widgets always pass clicks through. Use the tray or **Settings → Overlay** to show or hide them. Global shortcuts and the click-through toggle require X11 or XWayland on Linux.
