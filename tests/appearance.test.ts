import { test } from "node:test";
import assert from "node:assert/strict";
import { normalizeFontScales } from "../src/features/appearance/settings.ts";

test("text groups preserve the previous global scale on migration", () => {
  assert.deepEqual(normalizeFontScales(null, 125), {
    body: 125,
    headings: 125,
    supporting: 125,
    profit: 125,
  });
  assert.deepEqual(normalizeFontScales(null), {
    body: 100.5,
    headings: 100.5,
    supporting: 100.5,
    profit: 100.5,
  });
});

test("saved groups stay independent and invalid values stay within safe limits", () => {
  assert.deepEqual(
    normalizeFontScales({
      body: 110,
      headings: 300,
      supporting: 150.3,
      profit: -10,
    }),
    { body: 110, headings: 200, supporting: 150.5, profit: 80 },
  );
  assert.deepEqual(
    normalizeFontScales(
      { supporting: 150, body: "120", profit: Infinity },
      120,
    ),
    {
      body: 100.5,
      headings: 120,
      supporting: 150,
      profit: 100.5,
    },
  );
});
