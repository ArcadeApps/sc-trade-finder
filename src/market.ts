import type { Market } from "./trading";
export async function fetchMarket(): Promise<Market> {
  async function get(resource: string) {
    const r = await fetch(`https://api.uexcorp.uk/2.0/${resource}`, {
      signal: AbortSignal.timeout(30000),
    });
    if (!r.ok) throw new Error(`UEX returned HTTP ${r.status}`);
    const body = await r.json();
    if (body.status !== "ok" || !Array.isArray(body.data))
      throw new Error("UEX returned an invalid response");
    return body.data;
  }
  const [terminals, prices] = await Promise.all([
    get("terminals?type=commodity"),
    get("commodities_prices_all"),
  ]);
  if (!terminals.length || !prices.length)
    throw new Error("UEX returned an empty market");
  return { terminals, prices, fetchedAt: Date.now() };
}
export function readStored<T>(key: string, fallback: T): T {
  try {
    return JSON.parse(localStorage.getItem(key) ?? "null") ?? fallback;
  } catch {
    return fallback;
  }
}
export function saveStored(key: string, value: unknown) {
  try {
    localStorage.setItem(key, JSON.stringify(value));
    return true;
  } catch {
    return false;
  }
}
