// Test the supplied HUR-L2 capture through the actual renderer OCR worker.
// Usage: env -u ELECTRON_RUN_AS_NODE npx electron scripts/screenshot-smoke.cjs /path/to/capture.png
const { app, BrowserWindow } = require("electron");
const path = require("node:path");
const { mkdtempSync, readFileSync, rmSync } = require("node:fs");
const { tmpdir } = require("node:os");
const screenshotPath = process.argv[2];
if (!screenshotPath) throw Error("Pass the HUR-L2 example screenshot path.");
const screenshot = readFileSync(screenshotPath).toString("base64");
const expected = [
  ["Compboard", 27000, false],
  ["Party Favors", 5000, true],
  ["Marok Gem", 60000, false],
  ["Laranite", 8500, true],
  ["Nitrogen", 3300, true],
];
const testData = mkdtempSync(path.join(tmpdir(), "sc-screenshot-smoke-"));
app.setPath("userData", testData);
app.on("quit", () => rmSync(testData, { recursive: true, force: true }));
app.commandLine.appendSwitch("ozone-platform", "headless");
app.commandLine.appendSwitch("disable-gpu");
const timeout = setTimeout(() => app.exit(1), 90000);
app.whenReady().then(async () => {
  const win = new BrowserWindow({ show: false });
  win.webContents.on("console-message", (event) => {
    console.log("Renderer:", String(event.message).slice(0, 500));
  });
  // This verifies OCR and import independently of the live market API.
  win.webContents.session.webRequest.onBeforeRequest(
    { urls: ["https://api.uexcorp.uk/*"] },
    (_details, callback) => callback({ cancel: true }),
  );
  try {
    await win.loadFile(path.join(__dirname, "../dist/index.html"));
    const market = {
      fetchedAt: Date.now(),
      terminals: [
        {
          id: 1,
          name: "HUR-L2 Faithful Dream Station",
          star_system_name: "Stanton",
          planet_name: "Hurston",
          moon_name: null,
          orbit_name: "HUR-L2",
          id_orbit: 1,
          is_available_live: 1,
          is_available: 1,
          is_nqa: 0,
        },
      ],
      prices: expected.map(([name], index) => ({
        id_commodity: index + 1,
        id_terminal: 1,
        commodity_name: name,
        terminal_name: "HUR-L2 Faithful Dream Station",
        price_buy: 1,
        price_sell: 0,
        scu_buy: null,
        scu_sell: null,
        date_modified: 0,
      })),
    };
    await win.webContents.executeJavaScript(
      `localStorage.setItem('market', ${JSON.stringify(JSON.stringify(market))});localStorage.setItem('origin','1');`,
    );
    await win.loadFile(path.join(__dirname, "../dist/index.html"));
    const result = await win.webContents.executeJavaScript(`(async () => {
      const expected = ${JSON.stringify(expected)};
      const wait = async (fn) => {
        const start = Date.now();
        while (!fn()) {
          if (Date.now()-start>60000) throw Error('Timed out: '+document.body.innerText);
          await new Promise(r=>setTimeout(r,100));
        }
      };
      const img = new Image(); img.src = 'data:image/png;base64,${screenshot}'; await img.decode();
      const results = [];
      for (const context of ['terminal', 'station']) {
        console.log('Checking screenshot context: '+context);
        [...document.querySelectorAll('button')].find(b=>b.textContent.includes('Import screenshot')).click();
        await wait(()=>document.querySelector('.ocr-modal'));
        const select = document.querySelector('.ocr-modal select');
        select.value = context; select.dispatchEvent(new Event('change',{bubbles:true}));
        const canvas = document.createElement('canvas');
        const x = context === 'station' ? 1315 : 0;
        const y = context === 'station' ? 235 : 0;
        canvas.width = context === 'station' ? 480 : img.naturalWidth;
        canvas.height = context === 'station' ? 760 : img.naturalHeight;
        canvas.getContext('2d').drawImage(img,x,y,canvas.width,canvas.height,0,0,canvas.width,canvas.height);
        const blob = await new Promise(r=>canvas.toBlob(r));
        const transfer = new DataTransfer(); transfer.items.add(new File([blob],'capture.png',{type:'image/png'}));
        const input = document.querySelector('input[type=file]');
        input.files = transfer.files; input.dispatchEvent(new Event('change',{bubbles:true}));
        await wait(()=>document.querySelector('.ocr-result pre')?.textContent.includes('NITROGEN')&&!document.querySelector('.upload.busy'));
        const rows = [...document.querySelectorAll('.import-row')].map(row=>{
          const commodity = row.querySelector('select');
          return [commodity.selectedOptions[0].text, Number(row.querySelector('input[type=number]').value), row.querySelector('input[type=checkbox]').checked];
        });
        if (JSON.stringify(rows)!==JSON.stringify(expected)) throw Error(context+' unexpected rows: '+JSON.stringify(rows)+' OCR: '+document.querySelector('.ocr-result pre').textContent);
        // A panel-only crop contains no location name; choose the shared terminal.
        const terminal = [...document.querySelectorAll('.ocr-modal label')].find(l=>l.textContent.trim().startsWith('TRADE TERMINAL')).querySelector('select');
        terminal.value = '1'; terminal.dispatchEvent(new Event('change',{bubbles:true}));
        const apply = ()=>[...document.querySelectorAll('button')].find(b=>b.textContent.includes('Apply 3 reviewed'));
        if (!apply()?.disabled) throw Error('Prices must require review');
        document.querySelector('.review-check input').click();
        await wait(()=>!apply().disabled); apply().click();
        await wait(()=>!document.querySelector('.ocr-modal'));
        const saved = JSON.parse(localStorage.getItem('observations'));
        if (saved.length!==3||saved.some(o=>o.side!=='buy')) throw Error('Expected three available station prices to save');
        results.push({ context, rows, saved: saved.length });
      }
      return results;
    })()`);
    console.log("SCREENSHOT SMOKE PASS", JSON.stringify(result));
    clearTimeout(timeout);
    app.exit(0);
  } catch (error) {
    console.error(error);
    clearTimeout(timeout);
    app.exit(1);
  }
});
