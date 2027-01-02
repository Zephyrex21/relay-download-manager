const {chromium}=require('playwright-core'), path=require('node:path'),assert=require('node:assert/strict');
const http=require('node:http'), fs=require('node:fs');
const verifyPopupLayout=require('./popup_layout.cjs');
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
    if (process.env.RELAY_TEST_HANDOFF_TIMING === '1') {
      const medians = await worker.evaluate(async()=>{
        const samples = [[],[]];
        for (let i=0;i<11;i++) {
          for(const mode of [i%2,1-i%2]){
            const start = performance.now();
            if (mode===0 && !(await chrome.runtime.sendNativeMessage(native,{action:'ping'})).running)
              throw Error('Desktop fixture unavailable');
            const receipt = await send('https://example.invalid/bench-'+i+'-'+mode+'.zip',
              'capture:'+crypto.randomUUID(),'capture',{name:'fixture.zip'});
            if (!receipt.ok) throw Error('Queue acceptance failed');
            if (i>0) samples[mode].push(performance.now()-start);
          }
        }
        return samples.map(values=>{values.sort((a,b)=>a-b);return (values[4]+values[5])/2;});
      });
      console.log('Median native handoff milliseconds, Dev 5 ping + capture and Dev 6 capture', ...medians);
      return;
    }
    const page=await browser.newPage();
    await page.goto(origin+'popup.html');
    await page.waitForFunction(()=>document.querySelector('#connection').dataset.ready==='true',null,{timeout:8000});
    assert((await page.textContent('#connection')).includes(arch));
    if(arch!=='x64'){
      assert(await page.locator('#streamFormat option[value=mp4]').isDisabled());
      assert.match(await page.textContent('#streamAvailability'),/Original format only/);
    }
    await page.getByRole('button',{name:'Open Relay'}).press('Enter');
    await page.waitForFunction(()=>document.querySelector('#connection').dataset.ready==='true');
    await page.emulateMedia({colorScheme:'dark'});
    assert.equal(await page.locator('body').evaluate(body=>getComputedStyle(body).backgroundColor),'rgb(16, 23, 38)');
    await page.emulateMedia({colorScheme:'light'});
    assert.equal(await page.locator('body').evaluate(body=>getComputedStyle(body).backgroundColor),'rgb(238, 243, 252)');
    const receipts=await worker.evaluate(async()=>{
      const id='capture:77:test',url='https://example.invalid/sample.pdf?private=test';
      const first=await send(url,id);
      const automatic=await send('https://example.invalid/get?id=2','capture:78:test','capture',{name:'public.zip',size:'10'});
      const duplicate=await send('https://example.invalid/get?id=2','capture:79:test','capture',{name:'public.zip'});
      const malformed=await chrome.runtime.sendNativeMessage(native,{action:'capture',url:'https://example.invalid/test.zip',requestId:3});
      const incompatible=await chrome.runtime.sendNativeMessage(native,{action:'send',protocol:'3',url:'https://example.invalid/test.zip'});
      if(incompatible.code!=='invalid')throw Error('Unknown protocol accepted');
      const media=await send('https://example.invalid/clip.webm','capture:media-test','media',{name:'clip.webm'});
      if(!media.ok || media.engine!=='Hyperion')throw Error('Direct media did not enter the Hyperion queue');
      const secret=await send('https://example.invalid/get?token=2','capture:80:test','capture');
      await status('Accepted by Relay.',first);
      const repeated=await send(url,id);
      const paused=await chrome.runtime.sendNativeMessage(native,{action:'pauseCapture',requestId:id});
      return [first,repeated,paused,automatic,duplicate,malformed,secret];
    });
    assert.deepEqual(receipts[0],receipts[1]);
    assert.equal(receipts[0].name,'sample.pdf');
    assert.equal(receipts[2].state,'Paused');
    assert.equal(receipts[3].name,'public.zip');
    assert.equal(receipts[3].engine,'Hyperion');
    assert.equal(receipts[4].code,'duplicate');
    assert.equal(receipts[5].code,'invalid');
    assert.equal(receipts[6].code,'invalid');
    await page.reload();
    await page.waitForSelector('#receipt:not([hidden])',{timeout:5000});
    assert.equal(await page.textContent('#filename'),'sample.pdf');
    assert(!(await page.textContent('#receipt')).includes('private'));
    await page.waitForFunction(()=>document.querySelector('#queueState').textContent.includes('Paused'));
    assert.notEqual(await page.locator('#liveProgress').getAttribute('value'),null,'Unknown paused progress must be determinate');
    await page.evaluate(()=>{
      const native = chrome.runtime.sendNativeMessage.bind(chrome.runtime);
      window.statusRequests=0;
      chrome.runtime.sendNativeMessage=(host, message)=>{
        if (message.action==='queueStatus') {
          if (++window.statusRequests===1) return Promise.resolve({ok:false,code:'unavailable'});
          if (window.statusRequests===2)
            return new Promise(resolve=>{window.releaseQueueStatus=()=>resolve(native(host,message));});
        }
        return native(host,message);
      };
    });
    await page.locator('#recheck').click();
    await page.waitForFunction(()=>typeof window.releaseQueueStatus==='function');
    await page.getByRole('button',{name:'Resume',exact:true}).click();
    await page.evaluate(()=>window.releaseQueueStatus());
    await page.waitForFunction(()=>document.querySelector('#queueState').textContent.includes('Queued'));
    await page.getByRole('button',{name:'Pause',exact:true}).click();
    await page.waitForFunction(()=>document.querySelector('#queueState').textContent.includes('Paused'));
    page.once('dialog',dialog=>dialog.accept());
    await page.getByRole('button',{name:'Cancel Relay transfer',exact:true}).click();
    await page.waitForFunction(()=>document.querySelector('#queueState').textContent.includes('Canceled'));
    await worker.evaluate(async()=>{
      await chrome.storage.local.set({auto:true,overlay:false});
    });
    const server=http.createServer((req,res)=>{
      if(req.url==='/'){
        res.writeHead(200,{'Content-Type':'text/html'});
        res.end('<a href="/redirect">Redirected attachment</a> <a href="/fetch?token=secret">Private attachment</a> '+
          '<a href="/offline.zip">Offline attachment</a> <a href="/bypass.zip">Bypass attachment</a> '+
          '<p><img width="240" height="130" src="/picture.svg" alt="Relay test image"></p>'+
          '<video height="140" controls preload="none" src="/test.mp4"></video>'+
          '<audio controls preload="none" src="/test.wav"></audio>');
        return;
      }
      if(req.url==='/redirect'){
        res.writeHead(302,{Location:'/fetch?id=12'});res.end();return;
      }
      if(req.url.startsWith('/picture.svg')){
        res.writeHead(200,{'Content-Type':'image/svg+xml'});
        res.end('<svg xmlns="http://www.w3.org/2000/svg" width="240" height="130"><rect width="240" height="130" fill="#3277dd"/></svg>');return;
      }
      const dynamic=req.url==='/dynamic?id=21';
      res.writeHead(200,{'Content-Type':dynamic?'application/x-zip-compressed':'application/zip','Content-Length':2097152,
        'Content-Disposition':dynamic?'attachment; filename="desktop-archive"':'attachment; filename="capture.zip"'});
      let sent=0;
      const tick=()=>{
        const block=Buffer.alloc(16384);sent+=block.length;
        if(sent===2097152)res.end(block);else res.write(block);
      };
      tick();
      const timer=setInterval(tick,100);
      res.on('close',()=>clearInterval(timer));
    });
    await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));
    try {
      const tab=await browser.newPage();
      const cdp=await browser.newCDPSession(tab);
      // Use Chromium's actual Content-Disposition filenames rather than Playwright's GUID names.
      await cdp.send('Browser.setDownloadBehavior',{behavior:'allow',downloadPath:path.join(root,'downloads'),eventsEnabled:true});
      await tab.goto('http://127.0.0.1:'+server.address().port+'/');
      // Enable detection after navigation, as when granting access to an open site.
      await worker.evaluate(async()=>{
        await chrome.storage.local.set({overlay:true});
        await scheduleMedia();
        const sendOriginal = chrome.runtime.sendNativeMessage.bind(chrome.runtime);
        let lostId;
        let missedStatus = false;
        chrome.runtime.sendNativeMessage = async (host, message) => {
          if (message.action === 'queueStatus' && message.requestId === lostId) {
            if (!missedStatus) {
              missedStatus = true;
              return {ok:false, code:'unavailable'};
            }
            chrome.runtime.sendNativeMessage = sendOriginal;
          }
          const reply = await sendOriginal(host, message);
          if (message.action === 'capture' && reply.ok && !lostId) {
            lostId = message.requestId;
            throw Error('Discarded receipt after actual queue acceptance');
          }
          return reply;
        };
      });
      const requestList=()=>worker.evaluate(async()=>chrome.downloads.search({orderBy:['-startTime'],limit:1}));
      const waitDownload=async name=>{
        const previous=(await requestList())[0]?.id;
        await tab.getByRole('link',{name}).click();
        for (let attempt=0;attempt<40;attempt++) {
          const [item]=await requestList();
          if (item && item.id!==previous) return item;
          await new Promise(resolve=>setTimeout(resolve,50));
        }
        throw Error('Chromium did not register '+name);
      };
      await waitDownload('Redirected attachment');
      try { await page.waitForFunction(()=>document.querySelector('#filename').textContent==='capture.zip',null,{timeout:10000}); }
      catch(e) {
        const debug=await worker.evaluate(async()=>({diagnostic:(await chrome.storage.session.get('captureDiagnostic')).captureDiagnostic,
          item:(await chrome.downloads.search({orderBy:['-startTime'],limit:1}))[0]}));
        throw Error(JSON.stringify(debug),{cause:e});
      }
      const [held]=await requestList();
      assert(held.paused && held.finalUrl.endsWith('/fetch?id=12'));
      const before=await worker.evaluate(()=>chrome.storage.session.get(null));
      assert(before['capture.'+held.id]);
      // Stop the MV3 worker, then exercise handback with the session record that survives it.
      const service=await browser.newCDPSession(page);
      await service.send('ServiceWorker.enable');
      await worker.evaluate(()=>{globalThis.fixtureBeforeStop=42;});
      await service.send('ServiceWorker.stopAllWorkers');
      const copy=page.getByRole('button',{name:'Resume in browser'});
      await page.getByRole('button',{name:'Check Relay'}).click();
      await page.waitForFunction(()=>document.querySelector('#last').textContent.includes('Keep the browser copy'));
      await copy.click();
      await page.waitForFunction(()=>document.querySelector('#last').textContent.includes('Resumed in the browser'));
      const [download]=await requestList();
      assert(download && !download.paused);
      const restarted=browser.serviceWorkers()[0] || worker;
      assert.equal(await restarted.evaluate(()=>globalThis.fixtureBeforeStop),undefined);
      assert.deepEqual(await restarted.evaluate(()=>chrome.storage.local.get(['auto','overlay'])),{auto:true,overlay:true});
      await worker.evaluate(id=>chrome.downloads.cancel(id),download.id);
      await tab.evaluate(()=>{
        const link=document.createElement('a');
        link.href='/dynamic?id=21';
        link.textContent='Dynamically inserted attachment';
        document.body.append(link);
      });
      const inserted=await waitDownload('Dynamically inserted attachment');
      await page.waitForFunction(()=>document.querySelector('#filename').textContent==='desktop-archive');
      assert((await requestList())[0].paused);
      await worker.evaluate(id=>chrome.downloads.resume(id),inserted.id);
      await page.waitForFunction(()=>document.querySelector('#last').textContent.includes('Resumed in the browser. Saved Relay parts'));
      assert(!(await requestList())[0].paused);
      const captureKey='capture.'+inserted.id;
      await page.waitForFunction(async key=>!(await chrome.storage.session.get(key))[key],captureKey);
      await worker.evaluate(id=>chrome.downloads.cancel(id),inserted.id);

      const privateItem=await waitDownload('Private attachment');
      await page.waitForFunction(()=>document.querySelector('#diagnostic').textContent.includes('Private or unsupported'));
      assert(!(await requestList())[0].paused);
      await worker.evaluate(id=>chrome.downloads.cancel(id),privateItem.id);

      await page.getByRole('button',{name:'Bypass next download'}).click();
      const bypass=await waitDownload('Bypass attachment');
      await page.waitForFunction(()=>document.querySelector('#diagnostic').textContent.includes('Browser bypass used'));
      assert(!(await requestList())[0].paused);
      await worker.evaluate(id=>chrome.downloads.cancel(id),bypass.id);

      const host=path.join(root,'host.json');
      fs.renameSync(host,host+'.offline');
      try {
        const offline=await waitDownload('Offline attachment');
        await page.waitForFunction(()=>document.querySelector('#diagnostic').textContent.includes('Relay Desktop unavailable'));
        assert(!(await requestList())[0].paused);
        await worker.evaluate(id=>chrome.downloads.cancel(id),offline.id);
      } finally {fs.renameSync(host+'.offline',host);}

      await tab.getByRole('img',{name:'Relay test image'}).hover();
      const overlay=tab.locator('[data-relay-overlay]');
      await overlay.waitFor({state:'visible'});
      const box=await overlay.boundingBox();
      await tab.mouse.click(box.x+35,box.y+box.height/2);
      await page.waitForFunction(()=>document.querySelector('#filename').textContent==='picture.svg');
      await tab.evaluate(()=>{
        const img=document.createElement('img');img.src='/picture.svg?width=120';img.width=120;img.height=60;document.body.append(img);
        const manifest=document.createElement('a');manifest.href='/stream';manifest.download='stream.mp4';
        manifest.type='application/dash+xml'; document.body.append(manifest);
      });
      const items=await tab.evaluate(async()=>{
        // List items via the extension page in the separate messaging round trip below.
        return document.images.length;
      });
      assert.equal(items,2);
      const videos=await worker.evaluate(async()=>{
        const tabs=await chrome.tabs.query({});
        const tests=tabs.find(tab=>tab.url?.startsWith('http://127.0.0.1:'));
        return chrome.tabs.sendMessage(tests.id,{type:'relay.mediaList'});
      });
      await tab.evaluate(()=>{
        const video=document.querySelector('video');
        video.removeAttribute('src');
        for (const [file,type] of [['clip.webm','video/webm'],['clip.mp4','video/mp4']]) {
          const source=document.createElement('source');source.src='/'+file;source.type=type;video.append(source);
        }
        video.load();
      });
      const variants=await worker.evaluate(async()=>{
        const tab=(await chrome.tabs.query({})).find(t=>t.url?.startsWith('http://127.0.0.1:'));
        return (await chrome.tabs.sendMessage(tab.id,{type:'relay.mediaList'})).files;
      });
      assert(variants.some(f=>f.name==='clip.webm' && f.media) && variants.some(f=>f.name==='clip.mp4' && f.media));
      await tab.route('**/embedded.html', route=>route.fulfill({
        contentType:'text/html',body:'<audio preload="none" src="/embedded.wav"></audio><video controlslist="nodownload" preload="none" src="/restricted.mp4"></video>'
      }));
      await tab.evaluate(()=>new Promise(resolve=>{
        const frame=document.createElement('iframe');
        frame.onload=()=>resolve();
        frame.src='/embedded.html';
        document.body.append(frame);
      }));
      const embedded=await worker.evaluate(async()=>{
        const tab=(await chrome.tabs.query({})).find(t=>t.url?.startsWith('http://127.0.0.1:'));
        return (await chrome.tabs.sendMessage(tab.id,{type:'relay.mediaList'},{frameId:0})).files;
      });
      assert(embedded.some(file=>file.name==='embedded.wav'));
      assert(!embedded.some(file=>file.name==='restricted.mp4'));
      await tab.locator('iframe[src="/embedded.html"]').evaluate(frame=>frame.remove());
      assert(!await worker.evaluate(async()=>{
        const tab=(await chrome.tabs.query({})).find(t=>t.url?.startsWith('http://127.0.0.1:'));
        const result=await chrome.tabs.sendMessage(tab.id,{type:'relay.mediaList'},{frameId:0});
        return result.files.some(file=>file.name==='embedded.wav');
      }));
      assert(videos.files.some(x=>x.kind==='video') && videos.files.some(x=>x.kind==='audio'));
      assert(videos.files.some(x=>x.url.endsWith('?width=120') && x.kind==='images'));
      assert(!videos.files.some(x=>x.url.endsWith('/stream')));
      await tab.route('**/other-origin.html', route=>route.fulfill({
        contentType:'text/html',body:'<a download="clip" href="/sample.m3u8">Authorized fixture VOD</a> <a type="application/pdf" href="/manual.pdf">Manual</a>'
      }));
      const frameAddress='http://localhost:'+server.address().port+'/other-origin.html';
      await tab.evaluate(address=>new Promise(resolve=>{
        const frame=document.createElement('iframe');
        frame.onload=resolve;frame.src=address;document.body.append(frame);
      }),frameAddress);
      const tabId=await worker.evaluate(async()=>(await chrome.tabs.query({})).find(t=>t.url?.startsWith('http://127.0.0.1:')).id);
      const showFrames=()=>page.evaluate(id=>chrome.runtime.sendMessage({type:"relay.scanFrames",tabId:id}),tabId);
      let stream;
      for(let i=0;i<10;i++){
        const result=await showFrames();
        stream=result.files.find(file=>file.stream && file.name==='clip');
        if(stream)break;
      }
      assert(stream && stream.page===frameAddress);
      const result=await page.evaluate(({stream,tabId})=>chrome.runtime.sendMessage({
        type:"relay.sendStream",tabId,...stream,requestId:"capture:stream:source:"+crypto.randomUUID()
      }),{stream,tabId});
      assert(result.ok && result.name==='clip.ts' && result.engine==='Media VOD');
      const disallowed=await page.evaluate(({stream,tabId})=>chrome.runtime.sendMessage({
        type:"relay.sendStream",tabId,...stream,url:stream.url+'?token=private',
        requestId:"capture:stream:source:"+crypto.randomUUID()
      }),{stream,tabId});
      assert.equal(disallowed.code,'invalid');
      await page.evaluate(receipt=>{
        const sendNative=chrome.runtime.sendNativeMessage.bind(chrome.runtime);
        chrome.runtime.sendNativeMessage=(host,message)=>message.action==='queueStatus' && message.requestId===receipt.requestId
          ? Promise.resolve({ok:true,requestId:receipt.requestId,state:'Processing',done:32768,total:32768})
          : sendNative(host,message);
        renderReceipt({...receipt,at:Date.now()});
      },result);
      await page.waitForFunction(()=>document.querySelector('#queueAnnouncement').textContent==='Processing local media');
      assert.equal(await page.locator('#liveProgress').getAttribute('value'),null);
    } finally {server.closeAllConnections();server.close();}
    await verifyPopupLayout(browser, origin);
    console.log('PASS',arch,'origin authorization, lost receipt recovery, dynamic attachment, safe redirect, worker restart, fallback, offline and media overlay');
  } finally { await browser.close(); }
})().catch(e=>{console.error(e);process.exitCode=1});
