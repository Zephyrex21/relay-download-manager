const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const fs = require('node:fs');
const manifest = require('../Browser/manifest.json');
const id = crypto.createHash('sha256').update(Buffer.from(manifest.key, 'base64')).digest('hex')
  .slice(0, 32).replace(/./g, x => String.fromCharCode(97 + parseInt(x, 16)));
assert(fs.readFileSync(__dirname + '/../BrowserBridge.cs', 'utf8').includes('chrome-extension://' + id + '/'));
assert.equal(manifest.host_permissions, undefined);
assert.equal(manifest.incognito, 'not_allowed');

let created, filename, changed, erased, click, command;
let prefs = {auto: false}, running = true, outcome = 'accept', afterPause, afterPausePrefs;
let afterBrowserResumeLookup;
const events = [], session = {}, downloads = new Map();
const noListener = {addListener() {}};
global.crypto ??= crypto.webcrypto;
global.importScripts = name => require('../Browser/' + name);
global.chrome = {
  runtime: {
    onInstalled: noListener, onMessage: noListener,
    sendNativeMessage: async (host, msg) => {
      assert.equal(host, 'com.relaydownloads.companion92');
      if (msg.action === 'ping') {
        return {ok: true, protocol: 2, running};
      }
      if (msg.action === 'open') {running=true;events.push('open');return {ok: true};}
      if (msg.action === 'pauseCapture') {
        events.push('stop Relay');
        if (outcome === 'offline-resume') throw Error('Host unavailable');
        return {ok: true, requestId: msg.requestId, state: 'Paused'};
      }
      events.push(msg);
      if (msg.action === 'queueStatus' && outcome === 'lost-then-reconnected') {
        outcome = 'lost-accepted';
        return {ok:false,code:'unavailable'};
      }
      if (msg.action === 'queueStatus') return outcome === 'lost-accepted'
        ? {ok:true,requestId:msg.requestId,state:'Queued',done:0,total:0}
        : {ok:false,requestId:msg.requestId,code:'missing'};
      if(msg.action==="capture" && !running)return {ok:false,code:"unavailable"};
      if (outcome.startsWith('lost')) throw Error('Lost response');
      if (outcome === 'conflict') return {ok: false, code: 'conflict', requestId: msg.requestId};
      if (outcome === 'duplicate') return {ok: false, code: 'duplicate', requestId: msg.requestId};
      if (outcome === 'unavailable') return {ok: false, code: 'unavailable'};
      return {ok: true, requestId: msg.requestId, name: 'test.zip', state: 'Queued'};
    }
  },
  contextMenus: {onClicked: {addListener: listener => click = listener}},
  commands: {onCommand: {addListener: listener => command = listener}},
  permissions: {onAdded: noListener, onRemoved: noListener},
  storage: {
    onChanged: noListener,
    session: {get: async key => typeof key === 'string' ? {[key]: session[key]} : Array.isArray(key)
        ? Object.fromEntries(key.map(name => [name, session[name]])) : session,
      set: async values => Object.assign(session, values), remove: async key => delete session[key]},
    local: {get: async () => prefs}
  },
  downloads: {
    onCreated: {addListener: listener => created = listener},
    onDeterminingFilename: {addListener: listener => filename = listener},
    onChanged: {addListener: listener => changed = listener},
    onErased: {addListener: listener => erased = listener},
    search: async ({id}) => {
      if (afterBrowserResumeLookup && events.includes('stop Relay')) afterBrowserResumeLookup();
      return downloads.has(id) ? [downloads.get(id)] : [];
    },
    pause: async id => {events.push('pause');Object.assign(downloads.get(id),{paused:true},afterPause);if(afterPausePrefs)prefs=afterPausePrefs;},
    resume: async id => {events.push('resume');downloads.get(id).paused=false;}
  }
};
require('../Browser/worker.js');
(async () => {
  const url = 'https://example.invalid/archive.zip';
  const offer = {id: 1, state: 'in_progress', filename:'archive.zip', url, danger: 'safe', startTime: new Date().toISOString()};
  const defaultPrefs = {auto:true};
  const binary = {...offer,url:'https://example.invalid/get?id=42',filename:'weights.gguf',mime:'application/octet-stream'};
  assert.match(RelayPolicy.classify(binary,defaultPrefs).reason,/opt-in/);
  const opted={auto:true,groups:{binary:true}};
  assert.equal(RelayPolicy.classify(binary,opted).name,'weights.gguf');
  assert.equal(RelayPolicy.classify({...binary,filename:'payload.ps1'},opted).url,undefined);
  const attachment = {...offer,filename:'attachment',url:'https://example.invalid/get?id=42'};
  for (const mime of ['application/x-zip-compressed', 'application/vnd.openxmlformats-officedocument.wordprocessingml.document']) {
    assert.equal(RelayPolicy.classify({...attachment,mime},defaultPrefs).url,attachment.url);
  }
  assert.match(RelayPolicy.classify({...offer, url:url+'?id=12&'},defaultPrefs).reason,/parameters/);
  assert.match(RelayPolicy.classify({...offer, url:'https://example.invalid/installer%2Eexe', mime:'image/png'},defaultPrefs).reason,/Installer/);
  assert.equal(RelayPolicy.classify({...offer, url:'https://example.invalid/stream.mpd',mime:'video/mp4'},defaultPrefs).url,undefined);
  const manifestUrl='https://example.invalid/vod.m3u8';
  assert.equal(RelayPolicy.streamSource(manifestUrl,'https://example.invalid/page','').href,manifestUrl);
  assert.equal(RelayPolicy.streamSource(manifestUrl+'?token=x','https://example.invalid/page',''),null);
  assert.equal(RelayPolicy.streamSource(manifestUrl,'https://another.invalid/page',''),null);
  assert.equal(RelayPolicy.streamSource(manifestUrl,'https://example.invalid/page','example.invalid'),null);
  assert.equal(RelayPolicy.classify({...offer,url:manifestUrl,filename:'vod.m3u8'},defaultPrefs).url,undefined);
  assert.equal(RelayPolicy.directResource('https://example.invalid/file','application/dash+xml',''),null);
  const create = async overrides => {
    downloads.set(1,{...offer,...overrides});
    return created(downloads.get(1));
  };
  const expect = list => assert.deepEqual(events.splice(0).map(x=>x.action || x),list);
  const reset = () => {erased(1);downloads.clear();afterPause=afterPausePrefs=afterBrowserResumeLookup=null;};
  await create();expect([]);
  await click({menuItemId:'relay',linkUrl:url+'?manual=1'},{});expect(['send']);
  prefs = defaultPrefs;
  for (const invalid of [
    {url:'blob:test'}, {url:'https://user:pass@example.invalid/a.zip'}, {url:url+'?token=opaque'},
    {url:url+'?id=12&id=13'}, {finalUrl:'http://127.0.0.1/file.zip'},
    {danger:'uncommon'}, {mime:'text/html'}, {mime:'audio/x-mpegurl'},
    {url:'https://example.invalid/app.exe',filename:'app.exe'}
  ]) {
    reset();
    await create(invalid);
    expect([]);
    assert(session.captureDiagnostic.reason);
  }
  reset();
  prefs = {auto:true, ignored:'ignored.invalid', minKB:64};
  await create({totalBytes:128000,referrer:'https://files.ignored.invalid/page'});expect([]);
  await create({totalBytes:1024});expect([]);
  prefs = defaultPrefs;

  reset();
  const extensionless={...offer,filename:'',url:'https://example.invalid/go',finalUrl:'https://cdn.example.invalid/get?id=12'};
  downloads.set(1,extensionless);
  await created(extensionless);expect([]);
  Object.assign(extensionless,{filename:'C:\\Downloads\\resolved.zip',mime:'application/zip',totalBytes:102400});
  let suggested = 0;
  filename(extensionless,()=>suggested++);
  await new Promise(resolve=>setImmediate(resolve));
  assert.equal(suggested,1);
  assert.equal(events[1].name,'resolved.zip');
  assert.equal(events[1].size,'102400');
  assert.equal(events[1].url,extensionless.finalUrl);
  expect(['pause','capture']);
  await Promise.all([created(extensionless),created(extensionless)]);
  expect([]);
  assert(!JSON.stringify(session).includes('cdn.example.invalid'));

  reset();
  await create({mime:'text/html'});expect([]);
  Object.assign(downloads.get(1),{mime:'application/zip',filename:'resolved.zip'});
  changed({id:1,filename:{current:'resolved.zip'}});
  await new Promise(resolve=>setImmediate(resolve));
  expect(['pause','capture']);

  reset();
  await create({danger:'asyncScanning'});expect([]);
  downloads.get(1).danger='safe';
  changed({id:1,danger:{current:'safe'}});
  await new Promise(resolve=>setImmediate(resolve));
  expect(['pause','capture']);

  reset();
  await command('bypass-next');
  await create();expect([]);
  assert.match(session.captureDiagnostic.reason,/bypass/);
  running=false;
  reset();
  await create();expect(['pause','capture','resume']);
  assert.match(session.captureDiagnostic.reason,/unavailable/);
  prefs={auto:true,startDesktop:true};
  reset();await create();
  assert.equal(events[1].requestId,events[3].requestId);
  expect(['pause','capture','open','capture']);
  running=true;
  prefs=defaultPrefs;
  for(const result of ['duplicate','unavailable']){
    reset();outcome=result;
    await create();expect(['pause','capture','resume']);
    assert(!session['capture.1']);
  }
  reset();outcome='conflict';
  await create();expect(['pause','capture']);
  assert(downloads.get(1).paused && session['capture.1']);
  assert.match(session.captureDiagnostic.reason,/conflicting/);
  reset();outcome='lost';
  await create();expect(['pause','capture','queueStatus']);
  assert(downloads.get(1).paused && session['capture.1']);
  assert.match(session.captureDiagnostic.reason,/Unconfirmed/);
  reset();outcome='lost-accepted';
  await create();
  assert.equal(events[1].requestId,events[2].requestId);
  expect(['pause','capture','queueStatus']);
  assert.equal(session.receipt.name,'archive.zip');
  assert.equal(session.receipt.state,'Queued');
  assert(downloads.get(1).paused);
  reset();outcome='lost-then-reconnected';
  await create();
  assert.equal(events[1].requestId,events[3].requestId);
  expect(['pause','capture','queueStatus','queueStatus']);
  assert.equal(session.receipt.state,'Queued');
  assert(downloads.get(1).paused);
  reset();outcome='accept';afterPausePrefs={auto:false};
  await create();expect(['pause','resume']);
  assert.match(session.captureDiagnostic.reason,/turned off/);
  assert(!downloads.get(1).paused);
  reset();prefs=defaultPrefs;afterPause={danger:'uncommon'};
  await create();expect(['pause']);
  reset(); await create();expect(['pause','capture']);
  downloads.get(1).paused=false;
  await changed({id:1,paused:{current:false,previous:true}});
  expect(['stop Relay']);
  assert(!session['capture.1'] && !session.receipt);
  assert.match(session.last,/resumed in the browser/i);
  reset(); await create();expect(['pause','capture']);
  downloads.get(1).paused=false;
  afterBrowserResumeLookup=()=>{session.receipt={requestId:'capture:other'};};
  await changed({id:1,paused:{current:false,previous:true}});
  expect(['stop Relay']);
  assert.equal(session.receipt.requestId,'capture:other');
  reset(); await create();expect(['pause','capture']);
  outcome='offline-resume';
  downloads.get(1).paused=false;
  await changed({id:1,paused:{current:false,previous:true}});
  expect(['stop Relay']);
  assert(session['capture.1'] && session.receipt);
  assert.match(session.last,/Check Relay Desktop/);
  console.log('PASS capture events, resolved metadata, safe redirect/query policy, bypass, optional launch and recoverable handoff');
})().catch(e=>{console.error(e); process.exitCode=1;});
