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
let prefs = {auto: false}, running = true, outcome = 'accept', afterPause, duringPing;
const events = [], session = {}, downloads = new Map();
const noListener = {addListener() {}};
global.crypto ??= crypto.webcrypto;
global.importScripts = name => require('../Browser/' + name);
global.chrome = {
  runtime: {
    onInstalled: noListener, onMessage: noListener,
    sendNativeMessage: async (host, msg) => {
      assert.equal(host, 'com.relaydownloads.companiondev');
      if (msg.action === 'ping') {
        duringPing?.();
        return {ok: true, protocol: 2, running};
      }
      if (msg.action === 'open') {events.push('open');return {ok: true};}
      if (msg.action === 'pauseCapture') {events.push('stop Relay');return {ok: true};}
      events.push(msg);
      if (outcome === 'lost') throw Error('Lost response');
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
    session: {get: async key => typeof key === 'string' ? {[key]: session[key]} : session,
      set: async values => Object.assign(session, values), remove: async key => delete session[key]},
    local: {get: async () => prefs}
  },
  downloads: {
    onCreated: {addListener: listener => created = listener},
    onDeterminingFilename: {addListener: listener => filename = listener},
    onChanged: {addListener: listener => changed = listener},
    onErased: {addListener: listener => erased = listener},
    search: async ({id}) => downloads.has(id) ? [downloads.get(id)] : [],
    pause: async id => {events.push('pause');Object.assign(downloads.get(id),{paused:true},afterPause);},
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
  assert.equal(RelayPolicy.directResource('https://example.invalid/file','application/dash+xml',''),null);
  const create = async overrides => {
    downloads.set(1,{...offer,...overrides});
    return created(downloads.get(1));
  };
  const expect = list => assert.deepEqual(events.splice(0).map(x=>x.action || x),list);
  const reset = () => {erased(1);downloads.clear();afterPause=null;duringPing=null;};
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
  duringPing=()=>{if(!downloads.get(1).paused)downloads.get(1).state='complete';};
  await create();expect(['pause','capture']);
  reset();
  duringPing=()=>{downloads.get(1).danger='uncommon';};
  await create();expect(['pause']);
  assert(downloads.get(1).paused && session['capture.1']);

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
  await create();expect(['pause','resume']);
  assert.match(session.captureDiagnostic.reason,/unavailable/);
  prefs={auto:true,startDesktop:true};
  reset();await create();expect(['pause','open','capture']);
  running=true;
  prefs=defaultPrefs;
  for(const result of ['duplicate','unavailable']){
    reset();outcome=result;
    await create();expect(['pause','capture','resume']);
    assert(!session['capture.1']);
  }
  reset();outcome='lost';
  await create();expect(['pause','capture']);
  assert(downloads.get(1).paused && session['capture.1']);
  assert.match(session.captureDiagnostic.reason,/Unconfirmed/);
  reset();outcome='accept';afterPause={danger:'uncommon'};
  await create();expect(['pause']);
  console.log('PASS capture events, resolved metadata, safe redirect/query policy, bypass, optional launch and recoverable handoff');
})().catch(e=>{console.error(e); process.exitCode=1;});
