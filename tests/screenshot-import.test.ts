import { test } from "node:test";
import assert from "node:assert/strict";
import {
  detectScreenshotCommodities,
  type OcrWord,
} from "../src/features/screenshot-import/detection.ts";
const catalog: [number, string][] = [
  [1, "Gold"],
  [2, "Laranite"],
  [3, "Gold Ore"],
  [4, "Agricium"],
  [5, "Nitrogen"],
];
function line(text: string, x: number, y: number): OcrWord[] {
  return text.split(" ").map((text) => {
    const x0 = x;
    x += text.length * 10 + 10;
    return { text, bbox: { x0, y0: y, x1: x - 10, y1: y + 20 } };
  });
}
const detect = (
  words: OcrWord[],
  context: "terminal" | "station" | "inventory" = "terminal",
  side: "buy" | "sell" = "buy",
) => detectScreenshotCommodities(words, 1600, catalog, context, side);

test("full terminal separates co-aligned inventory sales and station purchases", () => {
  const rows = detect([
    ...line("Gold 12 SCU", 40, 100),
    ...line("PRICE 1,200.50 aUEC", 40, 130),
    ...line("Laranite 40 SCU", 40, 200),
    ...line("CANNOT SELL", 40, 230),
    ...line("Gold 80 SCU", 900, 100),
    ...line("PRICE 1,300.00 aUEC", 900, 130),
    ...line("Agricium 20 SCU", 900, 200),
    ...line("PRICE 2,400.00 aUEC", 900, 230),
  ]);
  assert.deepEqual(
    rows.map((r) => [r.commodityId, r.source, r.side, r.price, r.unavailable]),
    [
      [1, "inventory", "sell", 1200.5, false],
      [2, "inventory", "sell", null, true],
      [1, "station", "buy", 1300, false],
      [4, "station", "buy", 2400, false],
    ],
  );
});
test("station-only crops use the whole image and the selected station tab", () => {
  const words = [
    ...line("Gold PRICE 1200 aUEC", 20, 100),
    ...line("Laranite PRICE 2300 aUEC", 20, 200),
  ];
  assert.deepEqual(
    detect(words, "station").map((r) => [r.commodityId, r.side, r.price]),
    [
      [1, "buy", 1200],
      [2, "buy", 2300],
    ],
  );
  assert.ok(detect(words, "station", "sell").every((r) => r.side === "sell"));
});
test("inventory-only crops treat right-hand text as inventory and flag unavailable cargo", () => {
  const rows = detect(
    [
      ...line("Gold 1200.00 aUEC", 900, 100),
      ...line("Laranite NOT ACCEPTED", 900, 200),
    ],
    "inventory",
  );
  assert.equal(rows[0].side, "sell");
  assert.equal(rows[0].source, "inventory");
  assert.equal(rows[1].unavailable, true);
});
test("quantities, balances, totals and ambiguous values never become guessed unit prices", () => {
  const rows = detect(
    [
      ...line("Gold 32 SCU", 10, 100),
      ...line("TOTAL 8,000.00 aUEC", 10, 130),
      ...line("BALANCE 500,000.00 aUEC", 10, 160),
      ...line("Laranite 15.00 SCU 60%", 10, 250),
      ...line("Agricium 1200.00 1500.00", 10, 350),
    ],
    "station",
  );
  assert.deepEqual(
    rows.map((r) => r.price),
    [null, null, null],
  );
});
test("unit price headings associate integer prices without confusing stock columns", () => {
  const rows = detect(
    [
      ...line("COMMODITY", 10, 30),
      ...line("STOCK", 400, 30),
      ...line("PRICE", 600, 30),
      ...line("Gold", 10, 100),
      ...line("42", 400, 100),
      ...line("1200", 600, 100),
      ...line("Laranite", 10, 200),
      ...line("50", 400, 200),
      ...line("2500", 600, 200),
    ],
    "station",
  );
  assert.deepEqual(
    rows.map((r) => r.price),
    [1200, 2500],
  );
});
test("longest matching and wrapped commodity names avoid duplicate Gold/Gold Ore entries", () => {
  const rows = detect(
    [
      ...line("GOLD", 20, 100),
      ...line("ORE", 20, 130),
      ...line("PRICE 1 234.50 UEC", 20, 160),
    ],
    "station",
  );
  assert.equal(rows.length, 1);
  assert.equal(rows[0].commodityId, 3);
  assert.equal(rows[0].price, 1234.5);
});
test("distant footer prices and prices belonging to another commodity aren't attached", () => {
  const rows = detect(
    [
      ...line("Gold", 20, 100),
      ...line("Laranite", 20, 200),
      ...line("PRICE 400.00 aUEC", 20, 230),
      ...line("PRICE 900.00 aUEC", 20, 800),
    ],
    "station",
  );
  assert.deepEqual(
    rows.map((r) => r.price),
    [null, 400],
  );
});
test("repeated commodity cards with conflicting prices require manual review", () => {
  const rows = detect(
    [
      ...line("Gold PRICE 1200 aUEC", 20, 100),
      ...line("Gold PRICE 1300 aUEC", 20, 200),
    ],
    "station",
  );
  assert.equal(rows.length, 1);
  assert.equal(rows[0].price, null);
});

test("closely spaced rows never steal the previous commodity's unit price", () => {
  const rows = detect(
    [
      ...line("Gold", 20, 100),
      ...line("PRICE 1200 aUEC", 20, 130),
      ...line("Laranite", 20, 160),
      ...line("PRICE 2300 aUEC", 20, 190),
    ],
    "station",
  );
  assert.deepEqual(
    rows.map((r) => [r.commodityId, r.price]),
    [
      [1, 1200],
      [2, 2300],
    ],
  );
});

test("HUR-L2 example capture detects all five prices despite currency-icon and /5CU OCR errors", async () => {
  const { default: fixture } =
    await import("./fixtures/terminal-example-ocr.json");
  const commodities: [number, string][] = [
    [1, "Compboard"],
    [2, "Party Favors"],
    [3, "Marok Gem"],
    [4, "Laranite"],
    [5, "Nitrogen"],
  ];
  const rows = detectScreenshotCommodities(
    fixture.words,
    fixture.width,
    commodities,
    "terminal",
  );
  assert.deepEqual(
    rows.map((r) => [r.commodityId, r.side, r.price, r.unavailable]),
    [
      [1, "buy", 27000, true],
      [2, "buy", 5000, false],
      [3, "buy", 60000, true],
      [4, "buy", 8500, false],
      [5, "buy", 3300, false],
    ],
  );
});

test("a genuine leading digit 1 in a per-SCU price is preserved", () => {
  const words = [...line("Gold", 20, 100), ...line("18,500/5CU", 20, 130)];
  words[1].symbols = [
    { text: "1", bbox: { x0: 20, y0: 130, x1: 24, y1: 141 } },
    { text: "8", bbox: { x0: 28, y0: 130, x1: 35, y1: 141 } },
  ];
  assert.equal(detect(words, "station")[0].price, 18500);
  assert.equal(
    detect([...line("Gold 18,500/SCU", 20, 100)], "station")[0].price,
    18500,
  );
});

test("cropped panel OCR accepts a cent-shaped C in /SCU without importing cargo buttons", () => {
  const rows = detect(
    [
      ...line("Nitrogen 393 stu", 20, 100),
      ...line("VERY LOW INVENTORY ©3,300/5¢U", 20, 130),
      ...line("AVAILABLE CARGO SIZE (SCU)", 20, 160),
      ...line("1 2 4 8 16 24 32", 20, 190),
    ],
    "station",
  );
  assert.equal(rows[0].price, 3300);
});
