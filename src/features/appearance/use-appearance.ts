import { useState } from "react";
import { normalizeFontScales, type FontScales } from "./settings";
import { readStored, saveStored } from "../../shared/lib/storage";

export function useAppearance() {
  const [appearance, setAppearance] = useState(() => ({
    scales: normalizeFontScales(
      readStored("fontScales", null),
      readStored("fontScale", null),
    ),
    saved: true,
  }));
  function updateFontScale(value: FontScales) {
    const next = normalizeFontScales(value);
    setAppearance({ scales: next, saved: saveStored("fontScales", next) });
  }
  return {
    fontScales: appearance.scales,
    fontScaleSaved: appearance.saved,
    updateFontScale,
  };
}
