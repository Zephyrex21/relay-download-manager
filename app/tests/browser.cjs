const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const fs = require('node:fs');
const vm = require('node:vm');
const manifest = require('../Browser/manifest.json');
const id = crypto.createHash('sha256').update(Buffer.from(manifest.key, 'base64')).digest('hex')
  .slice(0, 32).replace(/./g, x => String.fromCharCode(97 + parseInt(x, 16)));
assert(fs.readFileSync(__dirname + '/../BrowserBridge.cs', 'utf8').includes('chrome-extension://' + id + '/'));
assert.equal(manifest.host_permissions, undefined);
assert.equal(manifest.incognito, 'not_allowed');

let click, created, erased, changed, afterPause, auto = false, running = true, outcome = 'accepted';
const events = [], session = {}, downloads = new Map();
let rules = {};
global.crypto ??= crypto.webcrypto;
global.chrome = {
  runtime: {onInstalled: {addListener() {}}, sendNativeMessage: async (host, msg) => {
    assert.equal(host, 'com.relaydownloads.companion');
    if (msg.action === 'ping') return {ok: true, running};
    events.push(msg.action);
    if (msg.action === 'pauseCapture') return {ok: true};
    if (outcome === 'lost-canceled') downloads.delete(1);
    if (outcome === 'lost' || outcome === 'lost-canceled') throw Error('Disconnected after dispatch');
    if (outcome === 'canceled') downloads.delete(1);
    if (outcome === 'duplicate') return {ok: false, code: 'duplicate', requestId: msg.requestId};
    if (outcome === 'unavailable') return {ok: false, code: 'unavailable'};
    return {ok: true, requestId: msg.requestId, name: 'test.zip', folder: 'Archives', state: 'Queued'};
  }},
  downloads: {
    onCreated: {addListener: f => created = f}, onErased: {addListener: f => erased = f},
    onChanged: {addListener: f => changed = f},
    search: async ({id}) => id && downloads.has(id) ? [downloads.get(id)] : [],
    pause: async id => { events.push('pause'); downloads.get(id).paused = true; Object.assign(downloads.get(id), afterPause); },
    resume: async id => { events.push('resume'); downloads.get(id).paused = false; }
  },
  storage: {
    onChanged: {addListener() {}},
    session: {get: async () => session, set: async v => Object.assign(session, v), remove: async k => delete session[k]},
    local: {get: async () => ({auto, ...rules}), set: async v => Object.assign(rules, v)}
  },
  contextMenus: {onClicked: {addListener: f => click = f}}
};
require('../Browser/worker.js');
(async () => {
  const url = 'https://example.invalid/file.zip';
  const item = {state: 'in_progress', id: 1, url, danger: 'safe', startTime: '2026-12-21T10:00:00.000Z'};
  const create = async change => {
    const candidate = {...item, ...change};
    downloads.set(candidate.id, candidate);
    return created(candidate);
  };
  const expect = names => assert.deepEqual(events.splice(0), names);
  await create(); expect([]);
  await click({menuItemId: 'relay', linkUrl: url + '?label=a#anchor'}, {}); expect(['send']);
  auto = true;
  for (const change of [
    {incognito: true}, {danger: 'blocked'}, {url: 'file:///file.zip'},
    {url: 'https://u:p@example.invalid/file.zip'}, {url: 'blob:fake'},
    {url: url + '?token=1'}, {finalUrl: 'https://example.invalid/login'},
    {mime: 'text/html'}, {url: 'https://example.invalid/x.exe'}
  ]) await create(change);
  expect([]);
  const installer = {url: 'https://example.invalid/app.EXE', mime: 'application/x-msdownload'};
  await create(installer); expect([]);
  rules = {groups: {software: true}};
  for (const variant of [{mime: ''}, {mime: 'text/plain'}, {url: 'http://example.invalid/app.msi'},
    {danger: 'uncommon'}, {url: installer.url + '?session=1'}]) await create({...installer, ...variant});
  expect([]);
  await create(installer); expect(['pause', 'capture']); erased(1);
  await create({url: 'https://example.invalid/report.xlsx'}); expect(['pause', 'capture']); erased(1);
  afterPause = {finalUrl: 'https://example.invalid/login'};
  await create(); expect(['pause', 'resume']);
  afterPause = {danger: 'uncommon'};
  await create(); expect(['pause']);
  afterPause = undefined;
  rules = {minKB: 100, ignored: 'mirror.invalid', groups: {archives: false}};
  await create({totalBytes: 200000});
  rules.groups.archives = true;
  for (const totalBytes of [undefined, -1, 102399]) await create({totalBytes});
  for (const url of ['https://mirror.invalid/p.zip', 'https://files.mirror.invalid/p.zip'])
    await create({url, totalBytes: 500000});
  await create({totalBytes: 500000, referrer: 'https://mirror.invalid/home'});
  expect([]);
  running = false;
  await create({totalBytes: 102400}); expect([]);
  assert.match(session.last, /unavailable/);
  running = true;
  const matched = {...item, url: 'https://notmirror.invalid/p.zip', totalBytes: 102400};
  downloads.set(1, matched);
  await Promise.all([created(matched), created({...matched})]); expect(['pause', 'capture']);
  const key = session['capture.1'].key;
  await created({...matched, paused: false}); expect([]);
  assert.equal(session['capture.1'].key, key);
  assert(!JSON.stringify(session).includes(matched.url));
  erased(1); assert.equal(session['capture.1'], undefined);

  rules = {};
  for (const failure of ['unavailable', 'duplicate']) {
    outcome = failure;
    await create(); expect(['pause', 'capture', 'resume']);
    assert.equal(session['capture.1'], undefined);
  }
  outcome = 'lost';
  await create(); expect(['pause', 'capture']);
  assert(downloads.get(1).paused && session['capture.1']);
  changed({id: 1, state: {current: 'interrupted'}});
  assert(session['capture.1'], 'interruption keeps the recovery association');
  erased(1);
  for (const canceled of ['canceled', 'lost-canceled']) {
    outcome = canceled;
    await create(); expect(['pause', 'capture', 'pauseCapture']);
    assert.equal(session['capture.1'], undefined);
  }

  const popup = fs.readFileSync(__dirname + '/../Browser/popup.js', 'utf8');
  const elems = new Map();
  const document = {
    getElementById: id => {
      if (!elems.has(id)) elems.set(id, {dataset: {}, replaceChildren() {}});
      return elems.get(id);
    },
    querySelectorAll: () => [
      {tagName: 'A', href: url, hasAttribute: () => false},
      {tagName: 'A', href: 'https://example.invalid/page', hasAttribute: () => false},
      {tagName: 'IMG', src: 'https://example.invalid/image.jpg'},
      {tagName: 'IMG', src: 'https://example.invalid/image.jpg'}
    ]
  };
  const result = vm.runInNewContext(popup + '\nscanPage()', {document, chrome, URL});
  assert.deepEqual(Array.from(result), [url, 'https://example.invalid/image.jpg']);
  await Promise.resolve();
  elems.get('minKB').value = '64';
  elems.get('ignored').value = 'PAGES.invalid, images.invalid';
  elems.get('media').checked = false;
  await elems.get('saveRules').onclick();
  assert.equal(rules.minKB, 64);
  assert.equal(rules.ignored, 'pages.invalid, images.invalid');
  assert.equal(rules.groups.media, false);
  elems.get('ignored').value = 'https://invalid/path';
  await elems.get('saveRules').onclick();
  assert.equal(rules.ignored, 'pages.invalid, images.invalid');
  console.log('PASS capture eligibility, offline handling, duplicates, lost acknowledgment, cancellation and preferences');
})().catch(e => { console.error(e); process.exitCode = 1; });
