// Hidden Chromium smoke test of the shipped renderer and screenshot OCR pipeline.
const { app, BrowserWindow } = require("electron");
const path = require("node:path");
const { mkdtempSync, rmSync } = require("node:fs");
const { tmpdir } = require("node:os");
const testData = mkdtempSync(path.join(tmpdir(), "sc-trade-smoke-"));
app.setPath("userData", testData);
app.on("quit", () => rmSync(testData, { recursive: true, force: true }));
app.commandLine.appendSwitch("ozone-platform", "headless");
app.commandLine.appendSwitch("disable-gpu");
const timeout = setTimeout(() => {
  console.error("Smoke test timed out");
  app.exit(1);
}, 90000);
app.whenReady().then(async () => {
  const win = new BrowserWindow({
    show: false,
    webPreferences: {
      preload: path.join(__dirname, "../electron/preload.cjs"),
      contextIsolation: true,
      nodeIntegration: false,
      sandbox: true,
    },
  });
  win.webContents.on("console-message", (event) => {
    if (event.level === "warning" || event.level === "error")
      console.log("Renderer:", String(event.message).slice(0, 500));
  });
  try {
    await win.loadFile(path.join(__dirname, "../dist/index.html"));
    const result = await win.webContents.executeJavaScript(`(async()=>{
    const wait=async(fn,ms=45000)=>{const start=Date.now();while(!fn()){if(Date.now()-start>ms)throw Error('Timed out waiting for UI: '+document.body.innerText);await new Promise(r=>setTimeout(r,200));}};
    await wait(()=>document.querySelector('#orbit')?.options.length>1);
    if(!document.querySelector('#location').disabled)throw Error('Terminal selection must wait for an orbit');
    const market=JSON.parse(localStorage.getItem('market'));
    const target=market.terminals.find(t=>/Shubin.*SCD-1/i.test(t.name))??market.terminals.find(t=>/Samson/i.test(t.name));
    if(!target)throw Error('Smoke-test trade terminal unavailable');
    const orbit=document.querySelector('#orbit');
    const targetOrbit=[...orbit.options].find(o=>o.textContent===target.star_system_name+' / '+target.orbit_name);
    if(!targetOrbit)throw Error('Expected orbit not found');
    orbit.value=targetOrbit.value;orbit.dispatchEvent(new Event('change',{bubbles:true}));
    await wait(()=>[...document.querySelector('#location').options].some(o=>o.value===String(target.id)));
    const sel=document.querySelector('#location');
    const options=[...sel.options];
    for(const option of options.slice(1)){
      const terminal=market.terminals.find(t=>t.id===Number(option.value));
      const belongsToPlanet=/lagrange\\s+point/i.test(terminal.orbit_name??'')&&terminal.id_planet===target.id_planet;
      if(terminal.star_system_name!==target.star_system_name||(!belongsToPlanet&&terminal.id_orbit!==target.id_orbit))throw Error('Terminal from another orbit included');
    }
    if([...orbit.options].some(o=>/lagrange point/i.test(o.textContent)))throw Error('Lagrange points should be grouped under planets');
    if(!options.some(o=>/CRU-L/i.test(o.textContent)))throw Error('Crusader Lagrange terminals missing from planet orbit');
    sel.value=String(target.id);sel.dispatchEvent(new Event('change',{bubbles:true}));
    await wait(()=>document.querySelectorAll('tbody tr').length>0);
    const routeCount=document.querySelectorAll('tbody tr').length;
    orbit.value='';orbit.dispatchEvent(new Event('change',{bubbles:true}));
    await wait(()=>document.querySelector('#location').disabled&&document.querySelectorAll('tbody tr').length===0);
    if(document.querySelector('#location').value!=='0')throw Error('Changing orbit must clear the selected terminal');
    orbit.value=targetOrbit.value;orbit.dispatchEvent(new Event('change',{bubbles:true}));
    await wait(()=>document.querySelector('#location').options.length>1);
    sel.value=String(target.id);sel.dispatchEvent(new Event('change',{bubbles:true}));
    await wait(()=>document.querySelectorAll('tbody tr').length>0);
    [...document.querySelectorAll('button')].find(b=>b.textContent.includes('Import screenshot')).click();
    await wait(()=>document.querySelector('input[type=file]'));
    const canvas=document.createElement('canvas');canvas.width=1000;canvas.height=400;const ctx=canvas.getContext('2d');ctx.fillStyle='white';ctx.fillRect(0,0,1000,400);ctx.fillStyle='black';ctx.font='40px Arial';ctx.fillText('GOLD',40,100);ctx.fillText('PRICE 12,345.50 aUEC',40,200);
    const blob=await new Promise(r=>canvas.toBlob(r,'image/png'));const file=new File([blob],'terminal.png',{type:'image/png'});const transfer=new DataTransfer();transfer.items.add(file);const input=document.querySelector('input[type=file]');input.files=transfer.files;input.dispatchEvent(new Event('change',{bubbles:true}));
    await wait(()=>document.querySelector('.ocr-result pre')?.textContent.includes('12,345'),60000);
    await wait(()=>!document.querySelector('.upload.busy'));
    const text=document.querySelector('.ocr-result pre').textContent;
    const buttons=[...document.querySelectorAll('.candidates button')].map(b=>b.textContent);
    if(!buttons.includes('12,345.5'))throw Error('Expected recognized price candidate; got '+JSON.stringify(buttons));
    if(![...document.querySelectorAll('button')].find(b=>b.textContent.includes('Apply reviewed price')).disabled)throw Error('OCR price must require review');
    document.querySelector('.review-check input').click();
    await wait(()=>![...document.querySelectorAll('button')].find(b=>b.textContent.includes('Apply reviewed price')).disabled);
    [...document.querySelectorAll('button')].find(b=>b.textContent.includes('Apply reviewed price')).click();
    await wait(()=>!document.querySelector('.ocr-modal'));
    const reports=JSON.parse(localStorage.getItem('observations'));
    if(reports.length!==1||reports[0].price!==12345.5)throw Error('Reviewed price was not persisted correctly');
    [...document.querySelectorAll('button')].find(b=>b.textContent.includes('price override')).click();
    await wait(()=>document.querySelector('button[title="Remove override and restore UEX price"]'));
    document.querySelector('button[title="Remove override and restore UEX price"]').click();
    await wait(()=>JSON.parse(localStorage.getItem('observations')).length===0);
    return {routeCount,ocrText:text,candidates:buttons,desktopBridge:!!window.desktop,reviewSaveAndRemove:true,orbitFilteringAndReset:true};
  })()`);
    console.log("SMOKE PASS", JSON.stringify(result));
    clearTimeout(timeout);
    app.exit(0);
  } catch (e) {
    console.error(e);
    clearTimeout(timeout);
    app.exit(1);
  }
});
