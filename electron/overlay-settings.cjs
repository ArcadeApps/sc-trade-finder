const widgetIds = ["route", "location", "cargo", "market"];
const defaults = {
  enabled: true,
  displayId: "primary",
  opacity: 90,
  clickThrough: true,
  widgets: {
    route: { enabled: true, anchor: "TopLeft", marginX: 24, marginY: 24 },
    location: { enabled: true, anchor: "BottomLeft", marginX: 24, marginY: 24 },
    cargo: { enabled: false, anchor: "TopRight", marginX: 24, marginY: 24 },
    market: { enabled: false, anchor: "BottomRight", marginX: 24, marginY: 24 },
  },
};
const anchors = new Set([
  "TopLeft",
  "TopCenter",
  "TopRight",
  "CenterLeft",
  "Center",
  "CenterRight",
  "BottomLeft",
  "BottomCenter",
  "BottomRight",
]);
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
        // Older percentage layouts move to the nearest screen anchor.
        const legacy =
          typeof widget?.x === "number" &&
          Number.isFinite(widget.x) &&
          typeof widget?.y === "number" &&
          Number.isFinite(widget.y);
        const horizontal = !legacy
          ? ""
          : widget.x <= 25
            ? "Left"
            : widget.x >= 75
              ? "Right"
              : "Center";
        const vertical = !legacy
          ? ""
          : widget.y <= 25
            ? "Top"
            : widget.y >= 75
              ? "Bottom"
              : "Center";
        const legacyAnchor =
          vertical === "Center" && horizontal === "Center"
            ? "Center"
            : vertical + horizontal;
        const anchor = anchors.has(widget?.anchor)
          ? widget.anchor
          : legacy
            ? legacyAnchor
            : defaults.widgets[id].anchor;
        return [
          id,
          {
            enabled:
              typeof widget?.enabled === "boolean"
                ? widget.enabled
                : defaults.widgets[id].enabled,
            anchor,
            marginX: bounded(
              widget?.marginX,
              24,
              anchor.endsWith("Left") || anchor.endsWith("Right") ? 0 : -10000,
              10000,
            ),
            marginY: bounded(
              widget?.marginY,
              24,
              anchor.startsWith("Top") || anchor.startsWith("Bottom")
                ? 0
                : -10000,
              10000,
            ),
          },
        ];
      }),
    ),
  };
}
module.exports = { normalizeOverlay };
