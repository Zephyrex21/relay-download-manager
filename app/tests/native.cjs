const {chromium}=require('playwright-core'), path=require('node:path'),assert=require('node:assert/strict');
const http=require('node:http');
const [root,origin,arch,denied]=process.argv.slice(2);
(async()=>{
  const ext=path.join(root,'Browser');
  const browser=await chromium.launchPersistentContext(path.join(root,'profile'),{
    channel:'chromium',headless:true,executablePath:process.env.RELAY_TEST_CHROMIUM,
    args:['--disable-extensions-except='+ext,'--load-extension='+ext]});
  try {
    const worker=browser.serviceWorkers()[0]||await browser.waitForEvent('serviceworker',{timeout:10000});
    assert(worker.url().startsWith(origin));
    await assert.rejects(worker.evaluate(host=>chrome.runtime.sendNativeMessage(host,{action:'ping'}),denied),/access.*forbidden/i);
    const page=await browser.newPage();
    await page.goto(origin+'popup.html');
    await page.waitForFunction(()=>document.querySelector('#connection').dataset.ready==='true',null,{timeout:8000});
    assert((await page.textContent('#connection')).includes(arch));
    await page.getByRole('button',{name:'Open Relay'}).click();
    await page.waitForFunction(()=>document.querySelector('#connection').dataset.ready==='true');
    await page.emulateMedia({colorScheme:'dark'});
    assert.equal(await page.locator('body').evaluate(body=>getComputedStyle(body).backgroundColor),'rgb(16, 23, 38)');
    await page.emulateMedia({colorScheme:'light'});
    assert.equal(await page.locator('body').evaluate(body=>getComputedStyle(body).backgroundColor),'rgb(238, 243, 252)');
    const receipts=await worker.evaluate(async()=>{
      const id='capture:77:test',url='https://example.invalid/sample.pdf?private=test';
      const first=await send(url,id);
      const automatic=await send('https://example.invalid/public.zip','capture:78:test','capture');
      const duplicate=await send('https://example.invalid/public.zip','capture:79:test','capture');
      const malformed=await chrome.runtime.sendNativeMessage(native,{action:'capture',url:'https://example.invalid/test.zip',requestId:3});
      await status('Accepted by Relay.',first);
      const repeated=await send(url,id);
      const paused=await chrome.runtime.sendNativeMessage(native,{action:'pauseCapture',requestId:id});
      return [first,repeated,paused,automatic,duplicate,malformed];
    });
    assert.deepEqual(receipts[0],receipts[1]);
    assert.equal(receipts[0].name,'sample.pdf');
    assert.equal(receipts[2].state,'Paused');
    assert.equal(receipts[3].engine,'Hyperion');
    assert.equal(receipts[4].code,'duplicate');
    assert.equal(receipts[5].code,'invalid');
    await page.reload();
    await page.waitForSelector('#receipt:not([hidden])',{timeout:5000});
    assert.equal(await page.textContent('#filename'),'sample.pdf');
    assert(!(await page.textContent('#receipt')).includes('private'));
    await worker.evaluate(()=>chrome.storage.local.set({auto:true}));
    const server=http.createServer((req,res)=>{
      if(req.url==='/'){
        res.writeHead(200,{'Content-Type':'text/html'});
        res.end('<a href="/capture.zip">Download test file</a>');
        return;
      }
      res.writeHead(200,{'Content-Type':'application/zip','Content-Length':2097152,
        'Content-Disposition':'attachment; filename="capture.zip"'});
      let sent=0;
      const tick=()=>{
        const block=Buffer.alloc(16384);
        sent+=block.length;
        if(sent===2097152)res.end(block);else res.write(block);
      };
      tick();
      const timer=setInterval(tick,100);
      res.on('close',()=>clearInterval(timer));
    });
    await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));
    try{
      const tab=await browser.newPage();
      await tab.goto('http://127.0.0.1:'+server.address().port+'/');
      await tab.getByRole('link',{name:'Download test file'}).click();
      await page.waitForFunction(()=>document.querySelector('#filename').textContent==='capture.zip');
      const copy=page.getByRole('button',{name:'Resume in browser'});
      await page.getByRole('button',{name:'Check Relay'}).click();
      await page.waitForFunction(()=>document.querySelector('#last').textContent.includes('Keep the browser copy'));
      await copy.click();
      await page.waitForFunction(()=>document.querySelector('#last').textContent.includes('Resumed in the browser'));
      const [download]=await worker.evaluate(()=>chrome.downloads.search({urlRegex:'capture[.]zip$'}));
      assert(download && !download.paused);
      await worker.evaluate(id=>chrome.downloads.cancel(id),download.id);
    } finally {server.closeAllConnections();server.close();}
    console.log('PASS',arch,'unpacked extension, light/dark popup, native authorization, open, engine selection, replay, automatic interception and handback');
  } finally { await browser.close(); }
})().catch(e=>{console.error(e);process.exitCode=1});
