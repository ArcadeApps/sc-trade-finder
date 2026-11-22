import type { Market } from "../trading/trading";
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
