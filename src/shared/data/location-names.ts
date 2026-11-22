// English location labels from the game localization snapshot:
// https://github.com/Dymerz/StarCitizen-Localization/blob/main/data/Localization/english/global.ini
// Only location names are bundled; no runtime download is required.
import names from "./location-names.json";
export const locationNames: Readonly<Record<string, string>> =
  names.locationNames;
export const locationAliases: Readonly<Record<string, string>> =
  names.locationAliases;
// Numeric inventory IDs paired with names in the supplied November 2026 logs.
export const inventoryLocationKeys: Readonly<Record<string, string>> =
  names.inventoryLocationKeys;
