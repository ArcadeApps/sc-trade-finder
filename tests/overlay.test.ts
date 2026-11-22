import assert from "node:assert/strict";
import { createRequire } from "node:module";
import test from "node:test";
import { anchors, anchorAxes } from "../src/features/overlay/position";

const { normalizeOverlay } = createRequire(import.meta.url)(
  "../electron/overlay/settings.cjs",
);

test("overlay accepts all nine anchors and preserves signed center offsets", () => {
  for (const anchor of Object.keys(anchors) as (keyof typeof anchors)[]) {
    const axes = anchorAxes(anchor);
    const widget = normalizeOverlay({
      widgets: { route: { enabled: true, anchor, marginX: -15, marginY: -20 } },
    }).widgets.route;
    assert.equal(widget.anchor, anchor);
    assert.equal(widget.marginX, axes.x === 50 ? -15 : 0);
    assert.equal(widget.marginY, axes.y === 50 ? -20 : 0);
  }
});

test("overlay migrates old percentage positions and survives malformed settings", () => {
  const widgets = normalizeOverlay({
    widgets: {
      route: { x: 0, y: 0 },
      location: { x: 50, y: 50 },
      cargo: { x: 100, y: 50 },
      market: { x: 100, y: 100 },
    },
  }).widgets;
  assert.equal(widgets.route.anchor, "TopLeft");
  assert.equal(widgets.location.anchor, "Center");
  assert.equal(widgets.cargo.anchor, "CenterRight");
  assert.equal(widgets.market.anchor, "BottomRight");
  assert.equal(widgets.cargo.marginX, 24);
  const invalid = normalizeOverlay({
    widgets: { route: { anchor: "wrong", marginX: Infinity, marginY: 20000 } },
  }).widgets.route;
  assert.equal(invalid.anchor, "TopLeft");
  assert.equal(invalid.marginX, 24);
  assert.equal(invalid.marginY, 10000);
  assert.doesNotThrow(() => normalizeOverlay(null));
});
