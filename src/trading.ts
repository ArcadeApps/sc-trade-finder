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
export function rankRoutes(
  market: Market,
  observations: Observation[],
  originId: number,
  cargo: number,
  budget: number,
  sameSystem: boolean,
): Route[] {
  if (
    !Number.isFinite(cargo) ||
    !Number.isFinite(budget) ||
    cargo < 1 ||
    budget <= 0
  )
    return [];
  const terminals = new Map(
    market.terminals
      .filter((t) => t.is_available_live === 1 && t.is_available === 1)
      .map((t) => [t.id, t]),
  );
  const origin = terminals.get(originId);
  if (!origin) return [];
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
  for (const o of observations) {
    if (
      prices.some(
        (p) =>
          p.id_terminal === o.terminalId && p.id_commodity === o.commodityId,
      )
    )
      continue;
    const name = market.prices.find(
      (p) => p.id_commodity === o.commodityId,
    )?.commodity_name;
    if (!name) continue;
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
  const recentOverride = (p: Price, side: "buy" | "sell") => {
    const o = overrides.get(`${p.id_terminal}:${p.id_commodity}:${side}`);
    return o && o.observedAt > p.date_modified * 1000 ? o : undefined;
  };
  const routes: Route[] = [];
  for (const buy of prices.filter((p) => p.id_terminal === originId)) {
    const bo = recentOverride(buy, "buy"),
      buyPrice = bo?.price ?? buy.price_buy;
    if (!(buyPrice > 0)) continue;
    for (const sell of prices) {
      if (
        sell.id_commodity !== buy.id_commodity ||
        sell.id_terminal === originId
      )
        continue;
      const destination = terminals.get(sell.id_terminal);
      if (
        !destination ||
        (sameSystem && destination.star_system_name !== origin.star_system_name)
      )
        continue;
      const so = recentOverride(sell, "sell"),
        sellPrice = so?.price ?? sell.price_sell;
      if (!(sellPrice > buyPrice)) continue;
      // UEX scu_buy is supply available to purchase; scu_sell is remaining demand.
      const supply = buy.scu_buy,
        demand = sell.scu_sell;
      const knownSupply =
        typeof supply === "number" && Number.isFinite(supply) && supply >= 0;
      const knownDemand =
        typeof demand === "number" && Number.isFinite(demand) && demand >= 0;
      const quantity = Math.floor(
        Math.min(
          cargo,
          Math.floor(budget / buyPrice),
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
        margin: ((sellPrice - buyPrice) / buyPrice) * 100,
        buyTime: bo ? bo.observedAt : buy.date_modified * 1000,
        sellTime: so ? so.observedAt : sell.date_modified * 1000,
        local: !!(bo || so),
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
