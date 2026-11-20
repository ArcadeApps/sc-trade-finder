const widgetIds = ["route", "location", "cargo", "market"];
const defaults = {
  enabled: false,
  displayId: "primary",
  opacity: 90,
  clickThrough: true,
  widgets: {
    route: { enabled: true, x: 3, y: 5 },
    location: { enabled: true, x: 3, y: 80 },
    cargo: { enabled: false, x: 75, y: 5 },
    market: { enabled: false, x: 75, y: 80 },
  },
};
function normalizeOverlay(value) {
  const input = value && typeof value === "object" ? value : {};
  const bounded = (n, fallback, min, max) =>
    typeof n === "number" && Number.isFinite(n)
      ? Math.min(max, Math.max(min, n))
      : fallback;
  return {
    enabled:
      typeof input.enabled === "boolean" ? input.enabled : defaults.enabled,
    displayId:
      typeof input.displayId === "string" &&
      /^(primary|-?\d+)$/.test(input.displayId)
        ? input.displayId
        : "primary",
    opacity: bounded(input.opacity, defaults.opacity, 20, 100),
    clickThrough:
      typeof input.clickThrough === "boolean" ? input.clickThrough : true,
    widgets: Object.fromEntries(
      widgetIds.map((id) => {
        const widget = input.widgets?.[id];
        return [
          id,
          {
            enabled:
              typeof widget?.enabled === "boolean"
                ? widget.enabled
                : defaults.widgets[id].enabled,
            x: bounded(widget?.x, defaults.widgets[id].x, 0, 100),
            y: bounded(widget?.y, defaults.widgets[id].y, 0, 100),
          },
        ];
      }),
    ),
  };
}
module.exports = { normalizeOverlay };
