const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const m = require('../Browser/manifest.json');
const id = crypto.createHash('sha256').update(Buffer.from(m.key,'base64')).digest('hex')
  .slice(0,32).replace(/./g,x=>String.fromCharCode(97+parseInt(x,16)));
assert(require('node:fs').readFileSync(__dirname+'/../BrowserBridge.cs','utf8').includes('chrome-extension://'+id+'/'));
let click,created,auto=false,ok=true;
const events=[],requests=[];let rules={},session={};
global.crypto ??= crypto.webcrypto;
global.chrome={
  runtime:{onInstalled:{addListener(){}},sendNativeMessage:async (host,msg)=>{
    assert.equal(host,"com.relaydownloads.hyperion");events.push(msg.url);requests.push(msg.requestId);
    return {ok,requestId:msg.requestId,name:'test.zip',folder:'Archives',state:'Queued'};
  }},
  downloads:{onCreated:{addListener:f=>created=f},pause:async n=>events.push("pause"),resume:async n=>events.push("resume")},
  storage:{session:{get:async()=>session,set:async v=>Object.assign(session,v)},local:{get:async()=>({auto,...rules}),set:async v=>Object.assign(rules,v)}},
  action:{setBadgeBackgroundColor:async()=>{},setBadgeText:async()=>{}},
  contextMenus:{onClicked:{addListener:f=>click=f}}
};
require('../Browser/worker.js');
(async()=>{
  const url='https://example.invalid/file.zip?label=a';
  const item={state:'in_progress',id:1,url,danger:'safe'};
  await created(item); assert.deepEqual(events,[]);
  await click({menuItemId:'relay',linkUrl:url+'#unused'},{});assert.deepEqual(events,[url]);
  events.length=0;auto=true;
  for(const change of [{incognito:true},{danger:'blocked'},{url:'file:///file.zip'},{url:'https://user:pw@example.invalid/file.zip'},{url:'blob:fake'},{url:'https://example.invalid/x.exe'}]) await created({...item,...change});
  assert.deepEqual(events,[]);
  rules={minKB:100,ignored:"mirror.invalid",groups:{archives:false}};
  await created({...item,totalBytes:200000});
  rules.groups.archives=true;
  for(const totalBytes of [undefined,-1,102399])await created({...item,totalBytes});
  for(const url of ["https://mirror.invalid/p.zip","https://files.mirror.invalid/p.zip"])await created({...item,url,totalBytes:500000});
  await created({...item,totalBytes:500000,referrer:'https://mirror.invalid/home'});
  assert.deepEqual(events,[]);
  const match={...item,url:'https://notmirror.invalid/p.zip',totalBytes:102400};
  await Promise.all([created(match),created(match)]);
  assert.deepEqual(events,['pause',match.url]);events.length=0;rules={};
  const replay={...item,startTime:"2026-12-21T10:00:00.000Z"};
  await created(replay);assert.deepEqual(events,['pause',url]);
  await created(replay);
  assert.equal(requests.at(-1),requests.at(-2));
  assert.equal(session.receipt.folder,"Archives");assert(!JSON.stringify(session).includes("?label"));
  console.log("PASS capture retries reuse the request ID and session receipts omit the URL");
  events.length=0;ok=false;
  await created(item);assert.deepEqual(events,['pause',url,'resume']);
  const vm=require("node:vm");
  const popup=require('node:fs').readFileSync(__dirname+'/../Browser/popup.js','utf8');
  const elems=new Map();
  const document={getElementById:id=>{if(!elems.has(id))elems.set(id,{});return elems.get(id);},
    querySelectorAll:()=>[
      {tagName:'A',href:url,hasAttribute:()=>false},
      {tagName:'A',href:'https://example.invalid/page',hasAttribute:()=>false},
      {tagName:'VIDEO',currentSrc:'https://example.invalid/video.mp4'},
      {tagName:'IMG',src:'blob:ignored'},
      {tagName:'IMG',src:'https://example.invalid/img.jpg'},
      {tagName:'IMG',src:'https://example.invalid/img.jpg'}
    ]};
  const result=vm.runInNewContext(popup+'\nscanPage()',{document,chrome,URL});
  assert.deepEqual(Array.from(result),[url,"https://example.invalid/video.mp4","https://example.invalid/img.jpg"]);
  await Promise.resolve();
  elems.get("minKB").value="64";elems.get("ignored").value="PAGES.invalid, images.invalid";elems.get("media").checked=false;
  await elems.get("saveRules").onclick();
  assert.equal(rules.minKB,64);assert.equal(rules.ignored,"pages.invalid, images.invalid");assert.equal(rules.groups.media,false);
  elems.get("ignored").value="https://invalid/path";await elems.get("saveRules").onclick();
  assert.equal(rules.ignored,"pages.invalid, images.invalid");
  console.log("PASS browser group exclusions, domain boundaries, size limits, concurrent events, preference validation");
  console.log('PASS extension identity, manual send, opt-in capture, exclusions, fallback, page links');
})().catch(e=>{console.error(e); process.exitCode=1;});
