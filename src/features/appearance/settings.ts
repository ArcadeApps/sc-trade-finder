export const DEFAULT_FONT_SCALE = 100.5;
export const MIN_FONT_SCALE = 80;
export const MAX_FONT_SCALE = 200;
export const fontGroups = [
  {
    id: "body",
    label: "Main text & controls",
    description:
      "Terminal names, route rows, buttons, inputs, and settings text.",
  },
  {
    id: "headings",
    label: "Headings & section labels",
    description:
      "Page titles, commodity names, and labels such as Estimated cargo profit.",
  },
  {
    id: "supporting",
    label: "Supporting text & details",
    description:
      "aUEC per run, purchase cost, sale revenue and their amounts, stock and demand notes, and other small details.",
  },
  {
    id: "profit",
    label: "Featured profit amount",
    description:
      "The large estimated cargo profit number on the recommended trade.",
  },
] as const;
export type FontGroup = (typeof fontGroups)[number]["id"];
export type FontScales = Record<FontGroup, number>;

export function normalizeFontScale(value: unknown): number {
  if (typeof value !== "number" || !Number.isFinite(value))
    return DEFAULT_FONT_SCALE;
  return (
    Math.round(Math.min(MAX_FONT_SCALE, Math.max(MIN_FONT_SCALE, value)) * 2) /
    2
  );
}

export function normalizeFontScales(
  value: unknown,
  legacyScale?: unknown,
): FontScales {
  const source =
    value && typeof value === "object"
      ? (value as Record<string, unknown>)
      : {};
  const fallback = normalizeFontScale(legacyScale);
  return Object.fromEntries(
    fontGroups.map(({ id }) => [
      id,
      normalizeFontScale(source[id] ?? fallback),
    ]),
  ) as FontScales;
}
