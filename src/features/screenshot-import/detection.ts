import type { Observation } from "../trading/trading";

export type ScreenshotContext = "terminal" | "station" | "inventory";
export type TradeSide = Observation["side"];
export interface OcrWord {
  text: string;
  bbox: { x0: number; y0: number; x1: number; y1: number };
  symbols?: { text: string; bbox: OcrWord["bbox"] }[];
}
export interface DetectedCommodity {
  commodityId: number;
  source: "station" | "inventory";
  side: TradeSide;
  price: number | null;
  unavailable: boolean;
  evidence: string;
}
interface OcrRow {
  text: string;
  words: OcrWord[];
  y: number;
  height: number;
}
const normalize = (text: string) =>
  text.toLowerCase().replace(/[^a-z0-9]/g, "");

// Rebuild visual rows across OCR blocks; never join words across the two panels.
function visualRows(words: OcrWord[]): OcrRow[] {
  const rows: OcrRow[] = [];
  for (const word of [...words].sort((a, b) => a.bbox.y0 - b.bbox.y0)) {
    if (!word.text.trim()) continue;
    const height = Math.max(1, word.bbox.y1 - word.bbox.y0);
    const y = (word.bbox.y0 + word.bbox.y1) / 2;
    const row = rows.find(
      (r) => Math.abs(r.y - y) < Math.min(r.height, height) * 0.6,
    );
    if (row) row.words.push(word);
    else rows.push({ text: "", words: [word], y, height });
  }
  return rows
    .sort((a, b) => a.y - b.y)
    .map((row) => {
      row.words.sort((a, b) => a.bbox.x0 - b.bbox.x0);
      row.text = row.words.map((w) => w.text).join(" ");
      return row;
    });
}

// The terminal's square currency icon can be recognized as a wide "1".
// Only remove that prefix when its actual glyph geometry differs from a digit 1;
// never discard a leading digit based on the amount or commodity's expected price.
function priceRowText(row: OcrRow): string {
  if (!/\/\s*[s5]\s*[c¢]+\s*u\b/i.test(row.text)) return row.text;
  return row.words
    .map((word) => {
      const symbols = word.symbols ?? [];
      const first = symbols[0];
      const followingDigits = symbols
        .slice(1)
        .filter((s) => /^\d$/.test(s.text));
      if (word.text.startsWith("1") && first && followingDigits.length) {
        const width = first.bbox.x1 - first.bbox.x0;
        const height = first.bbox.y1 - first.bbox.y0;
        const digitWidths = followingDigits
          .map((s) => s.bbox.x1 - s.bbox.x0)
          .sort((a, b) => a - b);
        const median = digitWidths[Math.floor(digitWidths.length / 2)];
        if (width / height >= 0.8 && width > median * 1.1)
          return `¤${word.text.slice(1)}`;
      }
      return word.text;
    })
    .join(" ")
    .replace(/\/\s*[s5]\s*[c¢]+\s*u\b/gi, "/SCU");
}

// Quantities, balances and transaction totals must not become unit prices.
function unitPrice(rows: OcrRow[], priceColumn?: OcrWord): number | null {
  const labelled: number[] = [];
  const decimals: number[] = [];
  const column: number[] = [];
  const numeric = /\d+(?:(?:,\s*| )\d{3})*(?:\.\d{1,2})?/g;
  for (const row of rows) {
    const text = priceRowText(row);
    if (/\b(total|balance|wallet|transaction)\b/i.test(text)) continue;
    const explicit =
      /(?:price|unit cost)\s*[:=]?\s*([\d][\d, ]*(?:\.\d{1,2})?)/gi;
    const currency =
      /([\d]+(?:(?:,\s*| )\d{3})*(?:\.\d{1,2})?)\s*(?:a?uec|\/\s*scu)/gi;
    for (const pattern of [explicit, currency]) {
      for (const match of text.matchAll(pattern)) {
        const value = Number(match[1].replace(/[, ]/g, ""));
        if (value > 0 && Number.isFinite(value)) labelled.push(value);
      }
    }
    for (const match of text.matchAll(numeric)) {
      const after = text.slice(match.index! + match[0].length);
      if (/^\s*(?:scu|cscu|units?|%|\/)/i.test(after)) continue;
      const value = Number(match[0].replace(/[, ]/g, ""));
      if (value > 0 && /\.\d{1,2}$/.test(match[0])) decimals.push(value);
    }
    if (priceColumn) {
      const center = (priceColumn.bbox.x0 + priceColumn.bbox.x1) / 2;
      for (const word of row.words) {
        if (!/^\d[\d,.]*$/.test(word.text)) continue;
        if (
          center < word.bbox.x0 - row.height ||
          center > word.bbox.x1 + row.height
        )
          continue;
        const value = Number(word.text.replace(/,/g, ""));
        if (value > 0 && Number.isFinite(value)) column.push(value);
      }
    }
  }
  for (const values of [labelled, column, decimals]) {
    const unique = [...new Set(values)];
    if (unique.length) return unique.length === 1 ? unique[0] : null;
  }
  return null;
}

export function detectScreenshotCommodities(
  words: OcrWord[],
  imageWidth: number,
  commodities: [number, string][],
  context: ScreenshotContext,
  stationSide: TradeSide = "buy",
): DetectedCommodity[] {
  const catalog = commodities
    .map(([id, name]) => ({ id, name: normalize(name) }))
    .filter((c) => c.name)
    .sort((a, b) => b.name.length - a.name.length);
  const sources: ("station" | "inventory")[] =
    context === "terminal" ? ["inventory", "station"] : [context];
  const detected: DetectedCommodity[] = [];
  for (const source of sources) {
    const panelWords = words.filter((word) => {
      if (context !== "terminal") return true;
      const onLeft = (word.bbox.x0 + word.bbox.x1) / 2 < imageWidth / 2;
      return onLeft === (source === "inventory");
    });
    const rows = visualRows(panelWords);
    const anchors: { index: number; end: number; commodityId: number }[] = [];
    for (let index = 0; index < rows.length; index++) {
      // Commodity names sometimes wrap over two adjacent lines.
      const next = rows[index + 1];
      const canWrap = next && next.y - rows[index].y < rows[index].height * 2.5;
      const current = normalize(rows[index].text);
      const wrapped = current + (canWrap ? normalize(next.text) : "");
      const found = catalog.find((c) => {
        if (current.includes(c.name)) return true;
        const start = wrapped.indexOf(c.name);
        // A wrapped name must actually cross the line boundary. Looking ahead
        // for a whole name would steal the previous commodity's price row.
        return (
          start >= 0 &&
          start < current.length &&
          start + c.name.length > current.length
        );
      });
      if (!found) continue;
      const end = current.includes(found.name) ? index : index + 1;
      anchors.push({ index, end, commodityId: found.id });
      index = end;
    }
    const firstAnchor = anchors[0]?.index ?? rows.length;
    const priceColumn = rows
      .slice(0, firstAnchor)
      .flatMap((r) => r.words)
      .find((w) => /^(?:price|cost)$/i.test(w.text));
    for (let i = 0; i < anchors.length; i++) {
      const anchor = anchors[i];
      const nextIndex = anchors[i + 1]?.index ?? rows.length;
      const section = rows
        .slice(anchor.index, nextIndex)
        .filter(
          (r, index) =>
            index === 0 ||
            r.y - rows[anchor.end].y < rows[anchor.end].height * 6,
        );
      const evidence = section.map((r) => r.text).join("\n");
      const unavailable =
        /\b(cannot sell|can['’]?t sell|not sellable|not accepted|cannot buy|unavailable|[o0]ut\s+of\s+stock|no (?:demand|stock)|insufficient demand)\b/i.test(
          evidence,
        );
      const item: DetectedCommodity = {
        commodityId: anchor.commodityId,
        source,
        side: source === "inventory" ? "sell" : stationSide,
        price: unitPrice(section, priceColumn),
        unavailable,
        evidence,
      };
      const previous = detected.find(
        (d) => d.commodityId === item.commodityId && d.source === source,
      );
      if (!previous) detected.push(item);
      else {
        // Repeated cards/details with conflicting values need manual resolution.
        previous.price = previous.price === item.price ? previous.price : null;
        previous.unavailable ||= item.unavailable;
        previous.evidence += `\n${item.evidence}`;
      }
    }
  }
  return detected;
}
