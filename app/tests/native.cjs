const {chromium}=require('playwright-core'), path=require('node:path'),assert=require('node:assert/strict');
const [root,origin,arch]=process.argv.slice(2);
(async()=>{
  const ext=path.join(root,'Browser');
  const browser=await chromium.launchPersistentContext(path.join(root,'profile'),{
    channel:'chromium',headless:true,executablePath:process.env.RELAY_TEST_CHROMIUM,
    args:['--disable-extensions-except='+ext,'--load-extension='+ext]});
  try {
    const worker=browser.serviceWorkers()[0]||await browser.waitForEvent('serviceworker',{timeout:10000});
    assert(worker.url().startsWith(origin));
    const page=await browser.newPage();
    await page.goto(origin+'popup.html');
    await page.waitForFunction(()=>document.querySelector('#connection').dataset.ready==='true',null,{timeout:8000});
    assert((await page.textContent('#connection')).includes(arch));
    const receipts=await worker.evaluate(async()=>{
      const id='capture:77:test',url='https://example.invalid/sample.pdf?private=test';
      const first=await send(url,id);
      await status(true,first);
      const repeated=await send(url,id);
      const paused=await chrome.runtime.sendNativeMessage(native,{action:'pauseCapture',requestId:id});
      return [first,repeated,paused];
    });
    assert.deepEqual(receipts[0],receipts[1]);
    assert.equal(receipts[0].name,'sample.pdf');
    assert.equal(receipts[2].state,'Paused');
    await page.reload();
    await page.waitForSelector('#receipt:not([hidden])',{timeout:5000});
    assert.equal(await page.textContent('#filename'),'sample.pdf');
    assert(!(await page.textContent('#receipt')).includes('private'));
    console.log('PASS',arch,'unpacked extension, real native messaging, receipt, replay and handback');
  } finally { await browser.close(); }
})().catch(e=>{console.error(e);process.exitCode=1});
