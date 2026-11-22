export interface Terminal {
  id: number;
  name: string;
  star_system_name: string;
  planet_name: string | null;
  moon_name: string | null;
  id_orbit?: number;
  id_planet?: number;
  orbit_name?: string | null;
  city_name?: string | null;
  space_station_name?: string | null;
  outpost_name?: string | null;
  displayname?: string | null;
  is_available_live: number;
  is_available: number;
  is_nqa: number;
}
export interface Price {
  id_commodity: number;
  id_terminal: number;
  commodity_name: string;
  terminal_name: string;
  price_buy: number;
  price_sell: number;
  scu_buy: number | null;
  scu_sell: number | null;
  date_modified: number;
}
export interface Market {
  terminals: Terminal[];
  prices: Price[];
  fetchedAt: number;
}
export interface Observation {
  id: string;
  terminalId: number;
  commodityId: number;
  side: "buy" | "sell";
  price: number;
  observedAt: number;
}
export interface Route {
  commodityId: number;
  commodity: string;
  origin: Terminal;
  destination: Terminal;
  buy: number;
  sell: number;
  quantity: number;
  profit: number;
  cost: number;
  margin: number;
  buyTime: number;
  sellTime: number;
  local: boolean;
  unknownStock: boolean;
}
export function isAvailableTerminal(terminal: Terminal): boolean {
  return terminal.is_available_live === 1 && terminal.is_available === 1;
}

function isKnownStock(stock: number | null): stock is number {
  return stock !== null && Number.isFinite(stock) && stock >= 0;
}

export function rankRoutes(
  market: Market,
  observations: Observation[],
  originId: number | number[],
  cargo: number,
  budget: number,
  sameSystem: boolean,
  minRoi = 0,
): Route[] {
  if (
    !Number.isFinite(minRoi) ||
    minRoi < 0 ||
    !Number.isFinite(cargo) ||
    !Number.isFinite(budget) ||
    cargo < 1 ||
    budget <= 0
  )
    return [];
  const terminals = new Map(
    market.terminals.filter(isAvailableTerminal).map((t) => [t.id, t]),
  );
  const originIds = new Set(Array.isArray(originId) ? originId : [originId]);
  const overrides = new Map<string, Observation>();
  for (const o of observations) {
    const key = `${o.terminalId}:${o.commodityId}:${o.side}`;
    const old = overrides.get(key);
    if (
      Number.isFinite(o.price) &&
      o.price > 0 &&
      (!old || old.observedAt < o.observedAt)
    )
      overrides.set(key, o);
  }
  const prices = [...market.prices];
  const pairs = new Set(
    prices.map((p) => `${p.id_terminal}:${p.id_commodity}`),
  );
  const commodityNames = new Map<number, string>();
  for (const price of prices) {
    if (!commodityNames.has(price.id_commodity))
      commodityNames.set(price.id_commodity, price.commodity_name);
  }
  // Local reports may cover a terminal/commodity pair that UEX hasn't listed.
  for (const o of overrides.values()) {
    const pair = `${o.terminalId}:${o.commodityId}`;
    if (pairs.has(pair)) continue;
    const name = commodityNames.get(o.commodityId);
    if (!name) continue;
    pairs.add(pair);
    prices.push({
      id_terminal: o.terminalId,
      id_commodity: o.commodityId,
      commodity_name: name,
      terminal_name: terminals.get(o.terminalId)?.name ?? "",
      price_buy: 0,
      price_sell: 0,
      scu_buy: null,
      scu_sell: null,
      date_modified: 0,
    });
  }
  // UEX timestamps use seconds; local observations use milliseconds.
  // Keep UEX when timestamps tie so stale screenshots cannot replace a report.
  const recentOverride = (p: Price, side: Observation["side"]) => {
    const o = overrides.get(`${p.id_terminal}:${p.id_commodity}:${side}`);
    return o && o.observedAt > p.date_modified * 1000 ? o : undefined;
  };
  const pricesByCommodity = new Map<number, Price[]>();
  for (const price of prices) {
    const entries = pricesByCommodity.get(price.id_commodity);
    if (entries) entries.push(price);
    else pricesByCommodity.set(price.id_commodity, [price]);
  }
  const routes: Route[] = [];
  for (const buy of prices.filter((p) => originIds.has(p.id_terminal))) {
    const origin = terminals.get(buy.id_terminal);
    if (!origin) continue;
    const buyObservation = recentOverride(buy, "buy");
    const buyPrice = buyObservation?.price ?? buy.price_buy;
    if (!(buyPrice > 0)) continue;
    for (const sell of pricesByCommodity.get(buy.id_commodity) ?? []) {
      if (sell.id_terminal === origin.id) continue;
      const destination = terminals.get(sell.id_terminal);
      if (
        !destination ||
        (sameSystem && destination.star_system_name !== origin.star_system_name)
      )
        continue;
      const sellObservation = recentOverride(sell, "sell");
      const sellPrice = sellObservation?.price ?? sell.price_sell;
      if (!(sellPrice > buyPrice)) continue;
      const margin = ((sellPrice - buyPrice) / buyPrice) * 100;
      if (margin < minRoi) continue;
      // UEX scu_buy is supply available to purchase; scu_sell is remaining demand.
      const supply = buy.scu_buy;
      const demand = sell.scu_sell;
      const knownSupply = isKnownStock(supply);
      const knownDemand = isKnownStock(demand);
      const quantity = Math.floor(
        Math.min(
          cargo,
          budget / buyPrice,
          knownSupply ? supply : Infinity,
          knownDemand ? demand : Infinity,
        ),
      );
      if (quantity < 1) continue;
      routes.push({
        commodityId: buy.id_commodity,
        commodity: buy.commodity_name,
        origin,
        destination,
        buy: buyPrice,
        sell: sellPrice,
        quantity,
        profit: quantity * (sellPrice - buyPrice),
        cost: quantity * buyPrice,
        margin,
        buyTime: buyObservation?.observedAt ?? buy.date_modified * 1000,
        sellTime: sellObservation?.observedAt ?? sell.date_modified * 1000,
        local: Boolean(buyObservation || sellObservation),
        unknownStock: !knownSupply || !knownDemand,
      });
    }
  }
  return routes.sort(
    (a, b) =>
      b.profit - a.profit ||
      a.destination.name.localeCompare(b.destination.name),
  );
}
export function priceCandidates(text: string): number[] {
  // Prefer currency/price-labelled lines. Ambiguous OCR output always requires review.
  const lines = text.split("\n");
  const labelled = lines.filter((l) =>
    /price|auec|uec|per scu|unit cost/i.test(l),
  );
  const matches =
    (labelled.length ? labelled : lines)
      .join("\n")
      .match(/\d[\d, ]*(?:\.\d{1,2})?/g) ?? [];
  return [
    ...new Set(
      matches
        .map((s) => Number(s.replace(/[, ]/g, "")))
        .filter((n) => Number.isFinite(n) && n > 0),
    ),
  ].slice(0, 20);
}
export function age(time: number): string {
  if (!Number.isFinite(time) || time <= 0) return "Unknown age";
  const m = Math.max(0, Math.floor((Date.now() - time) / 60000));
  return m < 1
    ? "Just now"
    : m < 60
      ? `${m}m ago`
      : m < 1440
        ? `${Math.floor(m / 60)}h ago`
        : `${Math.floor(m / 1440)}d ago`;
}
