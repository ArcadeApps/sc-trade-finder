import { useEffect, useMemo, useRef, useState } from "react";
import { Check, ScanLine, X } from "lucide-react";
import { createWorker, PSM } from "tesseract.js";
import workerUrl from "tesseract.js/dist/worker.min.js?url";
import type { Market, Observation } from "../trading/trading";
import { isAvailableTerminal } from "../trading/trading";
import {
  detectScreenshotCommodities,
  type OcrWord,
  type ScreenshotContext,
  type TradeSide,
} from "./detection";

interface ImportRow {
  id: string;
  commodityId: number;
  side: TradeSide;
  price: string;
  included: boolean;
  source: "station" | "inventory" | "manual";
  unavailable: boolean;
  evidence: string;
}

export function OcrDialog({
  market,
  originId,
  onClose,
  onSave,
}: {
  market: Market;
  originId: number;
  onClose: () => void;
  onSave: (observations: Observation[]) => void;
}) {
  const [preview, setPreview] = useState("");
  const [text, setText] = useState("");
  const [progress, setProgress] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [context, setContext] = useState<ScreenshotContext>("terminal");
  const [stationSide, setStationSide] = useState<TradeSide>("buy");
  const [scanData, setScanData] = useState<{
    words: OcrWord[];
    width: number;
  } | null>(null);
  const [rows, setRows] = useState<ImportRow[]>([]);
  const [terminal, setTerminal] = useState(originId);
  const [reviewed, setReviewed] = useState(false);
  const [observedAt, setObservedAt] = useState(() => {
    const d = new Date();
    return new Date(d.getTime() - d.getTimezoneOffset() * 60000)
      .toISOString()
      .slice(0, 16);
  });
  const mounted = useRef(true);
  const workerRef = useRef<Awaited<ReturnType<typeof createWorker>> | null>(
    null,
  );
  const previewRef = useRef("");
  useEffect(() => {
    mounted.current = true;
    return () => {
      mounted.current = false;
      void workerRef.current?.terminate();
      URL.revokeObjectURL(previewRef.current);
    };
  }, []);
  const commodities = useMemo(
    () =>
      Array.from(
        new Map(
          market.prices.map((p) => [p.id_commodity, p.commodity_name]),
        ).entries(),
      ).sort((a, b) => a[1].localeCompare(b[1])),
    [market],
  );
  useEffect(() => {
    if (!scanData) return;
    setRows(
      detectScreenshotCommodities(
        scanData.words,
        scanData.width,
        commodities,
        context,
        stationSide,
      ).map((item) => ({
        ...item,
        id: crypto.randomUUID(),
        price: item.price === null ? "" : String(item.price),
        included: item.price !== null && !item.unavailable,
      })),
    );
    setReviewed(false);
  }, [scanData, commodities, context, stationSide]);

  function updateRow(id: string, changes: Partial<ImportRow>) {
    setRows((current) =>
      current.map((row) => (row.id === id ? { ...row, ...changes } : row)),
    );
    setReviewed(false);
  }
  function addRow() {
    setRows((current) => [
      ...current,
      {
        id: crypto.randomUUID(),
        commodityId: 0,
        side: context === "inventory" ? "sell" : stationSide,
        price: "",
        included: true,
        source: "manual",
        unavailable: false,
        evidence: "",
      },
    ]);
    setReviewed(false);
  }
  async function scan(file?: File) {
    if (!file) return;
    if (
      !["image/png", "image/jpeg", "image/webp", "image/bmp"].includes(
        file.type,
      )
    ) {
      setError("Choose a PNG, JPG, WebP, or BMP screenshot.");
      return;
    }
    if (file.size > 20 * 1024 * 1024) {
      setError("Choose an image smaller than 20 MB.");
      return;
    }
    URL.revokeObjectURL(previewRef.current);
    const url = URL.createObjectURL(file);
    previewRef.current = url;
    setPreview(url);
    setBusy(true);
    setError("");
    setText("");
    setScanData(null);
    setRows([]);
    setReviewed(false);
    let worker: Awaited<ReturnType<typeof createWorker>> | undefined;
    try {
      const bitmap = await createImageBitmap(file);
      const width = bitmap.width;
      bitmap.close();
      worker = await createWorker("eng", 1, {
        workerPath: new URL(workerUrl, document.baseURI).href,
        corePath: new URL("./ocr/", document.baseURI).href,
        logger: (m) => {
          if (mounted.current)
            setProgress(`${m.status} ${Math.round((m.progress ?? 0) * 100)}%`);
        },
      });
      // Closing during worker startup still reaches finally and releases it.
      if (!mounted.current) return;
      workerRef.current = worker;
      await worker.setParameters({ tessedit_pageseg_mode: PSM.SPARSE_TEXT });
      const result = await worker.recognize(file, {}, { blocks: true });
      if (!mounted.current) return;
      setText(result.data.text);
      const words = (result.data.blocks ?? []).flatMap((block) =>
        block.paragraphs.flatMap((paragraph) =>
          paragraph.lines.flatMap((line) => line.words),
        ),
      );
      setScanData({ words, width });
      const lower = result.data.text.toLowerCase();
      const detectedTerminal = [...market.terminals]
        .filter(isAvailableTerminal)
        .sort((a, b) => b.name.length - a.name.length)
        .find((t) => lower.includes(t.name.toLowerCase()));
      if (detectedTerminal) setTerminal(detectedTerminal.id);
    } catch (e) {
      if (mounted.current)
        setError(
          `OCR failed: ${e instanceof Error ? e.message : "Could not read image"}. You can still add prices manually.`,
        );
    } finally {
      if (worker) await worker.terminate();
      workerRef.current = null;
      if (mounted.current) {
        setBusy(false);
        setProgress("");
      }
    }
  }
  const selectedRows = rows.filter((row) => row.included);
  const keys = selectedRows.map((row) => `${row.commodityId}:${row.side}`);
  const duplicates = new Set(keys).size !== keys.length;
  const timestamp = new Date(observedAt).getTime();
  const valid =
    market.terminals.some((t) => t.id === terminal && isAvailableTerminal(t)) &&
    selectedRows.length > 0 &&
    selectedRows.every(
      (row) =>
        commodities.some(([id]) => id === row.commodityId) &&
        Number(row.price) > 0 &&
        Number.isFinite(Number(row.price)),
    ) &&
    !duplicates &&
    Number.isFinite(timestamp) &&
    timestamp <= Date.now() + 60000 &&
    reviewed &&
    !busy;
  return (
    <div className="modal-backdrop">
      <section
        className="modal ocr-modal"
        role="dialog"
        aria-modal="true"
        aria-labelledby="ocr-title"
      >
        <div className="modal-heading">
          <div>
            <span className="eyebrow">SCREENSHOT → MARKET INTELLIGENCE</span>
            <h2 id="ocr-title">Import terminal prices</h2>
          </div>
          <button onClick={onClose} aria-label="Close screenshot import">
            <X size={20} />
          </button>
        </div>
        <p className="muted">
          Choose what your screenshot shows, then review all detected
          commodities and save them together. Prices are aUEC per SCU; stock and
          demand remain from UEX.
        </p>
        <div className="review-grid">
          <label>
            SCREENSHOT CONTEXT
            <select
              value={context}
              disabled={busy}
              onChange={(e) => {
                setContext(e.target.value as ScreenshotContext);
                setReviewed(false);
              }}
            >
              <option value="terminal">
                Full terminal · inventory left, station right
              </option>
              <option value="station">Station panel only</option>
              <option value="inventory">Player inventory only</option>
            </select>
          </label>
          {context !== "inventory" && (
            <label>
              STATION TAB SHOWN
              <select
                value={stationSide}
                disabled={busy}
                onChange={(e) => {
                  setStationSide(e.target.value as TradeSide);
                  setReviewed(false);
                }}
              >
                <option value="buy">BUY · station sells, I buy</option>
                <option value="sell">SELL · station buys, I sell</option>
              </select>
            </label>
          )}
        </div>
        <p className="privacy">
          For a full terminal, the image is split down the middle. Use a
          panel-only context for cropped images. Changing context or tab after
          scanning rebuilds the detected rows.
        </p>
        <label className={`upload ${busy ? "busy" : ""}`}>
          <ScanLine size={25} />
          <strong>{busy ? progress : "Choose a terminal screenshot"}</strong>
          <span>PNG, JPG, WebP, BMP · up to 20 MB</span>
          <input
            type="file"
            accept="image/png,image/jpeg,image/webp,image/bmp"
            disabled={busy}
            onChange={(e) => {
              void scan(e.target.files?.[0]);
              e.target.value = "";
            }}
          />
        </label>
        <p className="privacy">
          OCR runs on your device. First use downloads the English recognition
          model. Screenshots are not uploaded or saved.
        </p>
        {error && (
          <div className="banner warning" role="alert">
            {error}
          </div>
        )}
        {preview && (
          <div className="ocr-result">
            <details className="screenshot-preview">
              <summary>View screenshot</summary>
              <img
                src={preview}
                alt="Your selected trading terminal screenshot"
              />
            </details>
            <details>
              <summary>
                Recognized text {text ? "· inspect OCR output" : ""}
              </summary>
              <pre>{text || "No text recognized yet."}</pre>
            </details>
          </div>
        )}
        <div className="review-grid">
          <label>
            TRADE TERMINAL
            <select
              value={terminal}
              disabled={busy}
              onChange={(e) => {
                setTerminal(Number(e.target.value));
                setReviewed(false);
              }}
            >
              <option value={0}>Select terminal</option>
              {market.terminals
                .filter(
                  (t) => t.is_available_live === 1 && t.is_available === 1,
                )
                .map((t) => (
                  <option key={t.id} value={t.id}>
                    {t.name}
                  </option>
                ))}
            </select>
          </label>
          <label className="observed-label">
            PRICES OBSERVED AT
            <input
              type="datetime-local"
              value={observedAt}
              disabled={busy}
              onChange={(e) => {
                setObservedAt(e.target.value);
                setReviewed(false);
              }}
            />
          </label>
        </div>
        <div className="import-list-heading">
          <strong>Review commodities · {selectedRows.length} selected</strong>
          <button className="secondary" onClick={addRow} disabled={busy}>
            Add commodity
          </button>
        </div>
        {scanData && !rows.length && (
          <p className="banner">
            No known commodities detected. Check the context, try a clearer
            crop, or add commodities manually.
          </p>
        )}
        <div className="import-rows">
          {rows.map((row, index) => (
            <div
              className={`import-row ${row.included ? "" : "excluded"}`}
              key={row.id}
            >
              <div className="import-row-heading">
                <label>
                  <input
                    type="checkbox"
                    checked={row.included}
                    disabled={busy}
                    onChange={(e) =>
                      updateRow(row.id, { included: e.target.checked })
                    }
                    aria-label={`Include commodity ${index + 1}`}
                  />{" "}
                  Include
                </label>
                <span className="import-row-source" title="Listing source">
                  {row.source === "inventory"
                    ? "Player inventory"
                    : row.source === "station"
                      ? "Station"
                      : "Manual entry"}
                </span>
                <button
                  aria-label={`Remove commodity ${index + 1}`}
                  disabled={busy}
                  onClick={() => {
                    setRows((current) =>
                      current.filter((r) => r.id !== row.id),
                    );
                    setReviewed(false);
                  }}
                >
                  <X size={16} />
                </button>
              </div>
              <div className="review-grid">
                <label>
                  COMMODITY
                  <select
                    value={row.commodityId}
                    disabled={busy}
                    onChange={(e) =>
                      updateRow(row.id, { commodityId: Number(e.target.value) })
                    }
                  >
                    <option value={0}>Select commodity</option>
                    {commodities.map(([id, name]) => (
                      <option key={id} value={id}>
                        {name}
                      </option>
                    ))}
                  </select>
                </label>
                <label>
                  PLAYER ACTION
                  <select
                    value={row.side}
                    disabled={busy}
                    onChange={(e) =>
                      updateRow(row.id, { side: e.target.value as TradeSide })
                    }
                  >
                    <option value="buy">I buy cargo here</option>
                    <option value="sell">I sell cargo here</option>
                  </select>
                </label>
                <label>
                  PRICE · aUEC PER SCU
                  <input
                    type="number"
                    min="0.01"
                    step="0.01"
                    value={row.price}
                    disabled={busy}
                    placeholder="Confirm unit price"
                    onChange={(e) =>
                      updateRow(row.id, { price: e.target.value })
                    }
                  />
                </label>
                <div className="import-row-note">
                  {row.unavailable
                    ? "Marked unavailable / unsellable in screenshot. Excluded by default; verify before including."
                    : !row.price
                      ? "No unambiguous unit price. Enter a price and select Include to import."
                      : "Check the detected unit price against the screenshot."}
                </div>
              </div>
              {row.evidence && (
                <details>
                  <summary>Text for this commodity</summary>
                  <pre>{row.evidence}</pre>
                </details>
              )}
            </div>
          ))}
        </div>
        {duplicates && (
          <p className="banner warning" role="alert">
            Select only one price per commodity and buy/sell direction.
          </p>
        )}
        <label className="review-check">
          <input
            type="checkbox"
            checked={reviewed}
            disabled={busy}
            onChange={(e) => setReviewed(e.target.checked)}
          />{" "}
          I checked the terminal, date, and every selected commodity’s buy/sell
          direction and price per SCU.
        </label>
        <div className="modal-actions">
          <button className="secondary" onClick={onClose}>
            Cancel
          </button>
          <button
            className="primary"
            disabled={!valid}
            onClick={() => {
              if (!valid) return;
              onSave(
                selectedRows.map((row) => ({
                  id: crypto.randomUUID(),
                  terminalId: terminal,
                  commodityId: row.commodityId,
                  side: row.side,
                  price: Number(row.price),
                  observedAt: timestamp,
                })),
              );
            }}
          >
            <Check size={16} /> Apply {selectedRows.length} reviewed{" "}
            {selectedRows.length === 1 ? "price" : "prices"}
          </button>
        </div>
      </section>
    </div>
  );
}
