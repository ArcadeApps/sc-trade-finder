import { test } from "node:test";
import assert from "node:assert/strict";
import {
  rankRoutes,
  priceCandidates,
  type Market,
  type Observation,
} from "../src/features/trading/trading.ts";
const terminal = (id: number, system = "Stanton") => ({
  id,
  name: `Terminal ${id}`,
  star_system_name: system,
  planet_name: null,
  moon_name: null,
  is_available_live: 1,
  is_available: 1,
  is_nqa: 0,
});
const price = (terminal: number, buy: number, sell: number) => ({
  id_commodity: 1,
  id_terminal: terminal,
  commodity_name: "Gold",
  terminal_name: `Terminal ${terminal}`,
  price_buy: buy,
  price_sell: sell,
  scu_buy: 100,
  scu_sell: 100,
  date_modified: 100,
});
const market: Market = {
  terminals: [terminal(1), terminal(2), terminal(3, "Pyro")],
  prices: [price(1, 100, 0), price(2, 0, 150), price(3, 0, 200)],
  fetchedAt: 100000,
};
const override = (
  side: "buy" | "sell",
  price: number,
  observedAt = 200000,
): Observation => ({
  id: "report",
  terminalId: side === "buy" ? 1 : 2,
  commodityId: 1,
  side,
  price,
  observedAt,
});
test("profit uses affordable whole SCU, cargo and stock limits", () => {
  const [r] = rankRoutes(market, [], 1, 80, 3050, true);
  assert.equal(r.quantity, 30);
  assert.equal(r.cost, 3000);
  assert.equal(r.profit, 1500);
  const m = structuredClone(market);
  m.prices[0].scu_buy = 8;
  m.prices[1].scu_sell = 5;
  assert.equal(rankRoutes(m, [], 1, 80, 10000, true)[0].quantity, 5);
});
test("zero supply and zero demand exclude routes; missing data is flagged", () => {
  const m = structuredClone(market);
  m.prices[1].scu_sell = 0;
  assert.equal(rankRoutes(m, [], 1, 80, 10000, true).length, 0);
  m.prices[1].scu_sell = null!;
  assert.equal(rankRoutes(m, [], 1, 80, 10000, true)[0].unknownStock, true);
  m.prices[0].scu_buy = 0;
  assert.equal(rankRoutes(m, [], 1, 80, 10000, true).length, 0);
});
test("new OCR observations change pricing; newer UEX reports supersede them", () => {
  const [r] = rankRoutes(
    market,
    [override("buy", 120), override("sell", 180)],
    1,
    10,
    10000,
    true,
  );
  assert.equal(r.profit, 600);
  assert.equal(r.local, true);
  const [old] = rankRoutes(
    market,
    [override("buy", 120, 50000)],
    1,
    10,
    10000,
    true,
  );
  assert.equal(old.buy, 100);
  assert.equal(old.local, false);
});
test("screenshots add a terminal/commodity pair missing from UEX", () => {
  const m = structuredClone(market);
  m.prices = m.prices.filter((p) => p.id_terminal !== 1);
  const [r] = rankRoutes(m, [override("buy", 100)], 1, 10, 10000, true);
  assert.equal(r.profit, 500);
  assert.equal(r.unknownStock, true);
});
test("cross-system filtering and descending total profit", () => {
  assert.equal(rankRoutes(market, [], 1, 10, 10000, true).length, 1);
  const routes = rankRoutes(market, [], 1, 10, 10000, false);
  assert.equal(routes.length, 2);
  assert.equal(routes[0].destination.id, 3);
});
test("invalid inputs and unprofitable trades do not produce recommendations", () => {
  for (const [cargo, budget] of [
    [0, 1000],
    [10, 0],
    [NaN, 1000],
    [10, Infinity],
  ])
    assert.equal(rankRoutes(market, [], 1, cargo, budget, true).length, 0);
  assert.equal(
    rankRoutes(market, [override("buy", 160)], 1, 10, 10000, true).length,
    0,
  );
});
test("OCR candidates prefer price-labelled lines and normalize thousands separators", () => {
  assert.deepEqual(
    priceCandidates("Gold 32 SCU\nPRICE 12,345.50 aUEC\nBALANCE 500000"),
    [12345.5],
  );
  assert.deepEqual(priceCandidates("UNIT COST 1 234.00 UEC"), [1234]);
  assert.deepEqual(priceCandidates("no numbers found"), []);
});

test("route matching keeps commodity prices separate without mutating the market", () => {
  const mixed = structuredClone(market);
  mixed.prices.push(
    { ...price(1, 20, 0), id_commodity: 2, commodity_name: "Iron" },
    { ...price(2, 0, 30), id_commodity: 2, commodity_name: "Iron" },
  );
  const before = structuredClone(mixed);
  const routes = rankRoutes(mixed, [], 1, 10, 10000, true);
  assert.deepEqual(
    routes.map((route) => [
      route.commodity,
      route.buy,
      route.sell,
      route.profit,
    ]),
    [
      ["Gold", 100, 150, 500],
      ["Iron", 20, 30, 100],
    ],
  );
  assert.deepEqual(mixed, before);
});

test("repeated reports add a missing pair once and use the latest valid price per side", () => {
  const missingOrigin = structuredClone(market);
  missingOrigin.prices = missingOrigin.prices.filter(
    (p) => p.id_terminal !== 1,
  );
  const routes = rankRoutes(
    missingOrigin,
    [
      override("buy", 90, 300000),
      override("buy", 110, 200000),
      override("buy", NaN, 400000),
      { ...override("sell", 95, 350000), terminalId: 1 },
    ],
    1,
    10,
    10000,
    true,
  );
  assert.equal(routes.length, 1);
  assert.equal(routes[0].buy, 90);
  assert.equal(routes[0].buyTime, 300000);
  assert.equal(routes[0].profit, 600);
  assert.equal(routes[0].unknownStock, true);
});

test("minimum ROI includes exact matches and uses updated purchase cost", () => {
  assert.equal(rankRoutes(market, [], 1, 10, 10000, true, 50).length, 1);
  assert.equal(rankRoutes(market, [], 1, 10, 10000, true, 50.1).length, 0);
  const routes = rankRoutes(market, [], 1, 10, 10000, false, 75);
  assert.deepEqual(
    routes.map((r) => r.destination.id),
    [3],
  );
  assert.equal(
    rankRoutes(market, [override("buy", 120)], 1, 10, 10000, true, 30).length,
    0,
  );
  for (const minRoi of [-1, NaN, Infinity]) {
    assert.equal(rankRoutes(market, [], 1, 10, 10000, true, minRoi).length, 0);
  }
});

test("automatic location ranks all matching origins by profit", () => {
  const multiple = structuredClone(market);
  multiple.prices[1].price_buy = 80;
  const routes = rankRoutes(multiple, [], [1, 2], 10, 10000, false);
  assert.equal(routes[0].origin.id, 2);
  assert.equal(routes[0].destination.id, 3);
  assert.ok(routes.some((route) => route.origin.id === 1));
  assert.ok(routes.every((route) => route.origin.id !== route.destination.id));
  assert.equal(rankRoutes(multiple, [], [], 10, 10000, true).length, 0);
});
