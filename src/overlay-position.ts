export const anchors = {
  TopLeft: "Top left",
  TopCenter: "Top center",
  TopRight: "Top right",
  CenterLeft: "Center left",
  Center: "Center",
  CenterRight: "Center right",
  BottomLeft: "Bottom left",
  BottomCenter: "Bottom center",
  BottomRight: "Bottom right",
} as const;
export type WidgetAnchor = keyof typeof anchors;
export interface WidgetPlacement {
  anchor: WidgetAnchor;
  marginX: number;
  marginY: number;
}

export function anchorAxes(anchor: WidgetAnchor) {
  return {
    x: anchor.endsWith("Left") ? 0 : anchor.endsWith("Right") ? 100 : 50,
    y: anchor.startsWith("Top") ? 0 : anchor.startsWith("Bottom") ? 100 : 50,
  };
}

// Percentages keep preview margins proportional to the selected monitor.
// Clamp to the available travel so large margins cannot hide a widget.
export function placementStyle(
  placement: WidgetPlacement,
  width: number,
  height: number,
) {
  const { x, y } = anchorAxes(placement.anchor);
  const axis = (
    anchor: number,
    margin: number,
    size: number,
    dimension: "width" | "height",
  ) => {
    const inset = (margin / Math.max(1, size)) * 100;
    const position = anchor === 100 ? 100 - inset : anchor + inset;
    const widgetSize = `var(--widget-${dimension})`;
    return `clamp(0px, calc(${position}% - ${anchor / 100} * ${widgetSize}), calc(100% - ${widgetSize}))`;
  };
  return {
    left: axis(x, placement.marginX, width, "width"),
    top: axis(y, placement.marginY, height, "height"),
  };
}
