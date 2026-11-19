import { mkdir, copyFile } from "node:fs/promises";
import { createRequire } from "node:module";
import { dirname, join } from "node:path";
const require = createRequire(import.meta.url);
const core = dirname(require.resolve("tesseract.js-core/package.json"));
await mkdir("public/ocr", { recursive: true });
for (const name of [
  "tesseract-core-lstm.wasm.js",
  "tesseract-core-simd-lstm.wasm.js",
  "tesseract-core-lstm.wasm",
  "tesseract-core-simd-lstm.wasm",
])
  await copyFile(join(core, name), join("public/ocr", name));
