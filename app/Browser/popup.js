const native = 'com.relaydownloads.companion92';
const $ = id => document.getElementById(id);
const policy = RelayPolicy;
const checkbox = $('auto');
const overlay = $('overlay');
let activeTab, sitePattern;
async function permissionLabel() {
  if (!sitePattern) { $('sitePermission').textContent = 'Open an HTTP or HTTPS page to allow an overlay.'; return; }
  const allowed = await chrome.permissions.contains({origins: [sitePattern]});
  $('grantSite').disabled = false;
  $('grantSite').textContent = allowed ? 'Remove site access' : 'Allow this site';
  $('grantSite').dataset.allowed = String(allowed);
  $('sitePermission').textContent = allowed ? 'Site access granted.' : 'This site has no overlay access.';
}
async function prepareSite() {
  [activeTab] = await chrome.tabs.query({active: true, currentWindow: true});
  try { sitePattern = policy.sitePattern(activeTab.url); } catch {}
  await permissionLabel();
  if (sitePattern && overlay.checked) await scan(false);
}
async function enableHere() {
  const reply = await chrome.runtime.sendMessage({type: 'relay.configure'});
  if (!reply?.ok) throw Error('Could not register media detection');
  if (activeTab?.id && overlay.checked && $('grantSite').dataset.allowed === 'true') {
    await chrome.scripting.executeScript({target: {tabId: activeTab.id}, files: ['policy.js','resolver.js','media.js']});
    await chrome.tabs.sendMessage(activeTab.id,{type:'relay.mediaEnable'}).catch(() => {});
  }
}
chrome.storage.local.get('overlay').then(async prefs => {
  overlay.checked = !!prefs.overlay;
  overlay.disabled = false;
  await prepareSite();
}).catch(() => {});
overlay.onchange = async () => {
  await chrome.storage.local.set({overlay: overlay.checked});
  await enableHere().catch(() => {});
};
$('grantSite').onclick = async () => {
  if (!sitePattern) return;
  try {
    if ($('grantSite').dataset.allowed === 'true') {
      await chrome.permissions.remove({origins: [sitePattern]});
      // Stop existing scripts on this page even before the next navigation.
      await chrome.tabs.sendMessage(activeTab.id, {type: 'relay.mediaDisable'}).catch(() => {});
    } else {
      if (!await chrome.permissions.request({origins: [sitePattern]})) return;
      overlay.checked = true;
      await chrome.storage.local.set({overlay: true});
    }
    await permissionLabel();
    await enableHere();
    if (overlay.checked) await scan(false);
  } catch { $('sitePermission').textContent = 'Could not change this site’s access.'; }
};
$('bypass').onclick = async () => {
  try {
    const reply = await chrome.runtime.sendMessage({type: 'relay.bypass'});
    if (reply?.ok) $('diagnostic').textContent = 'Next download stays in the browser for 30 seconds. Shortcut: Alt+Shift+D.';
  } catch { $('diagnostic').textContent = 'Could not set the browser bypass.'; }
};
chrome.storage.local.get('auto').then(({auto}) => { checkbox.checked = !!auto; checkbox.disabled = false; });
checkbox.onchange = async () => {
  try { await chrome.storage.local.set({auto: checkbox.checked}); }
  catch { checkbox.checked = !checkbox.checked; $('last').textContent = 'Could not save automatic capture.'; }
};
async function checkConnection() {
  const label = $('connection');
  label.dataset.ready = 'false';
  const format=$('streamFormat');
  const previousFormat=format.value;
  for(const option of format.options)option.disabled=option.value!=='source';
  if(previousFormat!=='source')format.value='source';
  $('openDesktop').disabled = true;
  try {
    const reply = await chrome.runtime.sendNativeMessage(native, {action: 'ping'});
    if (!reply?.ok || !reply.version || reply.protocol !== 2) throw Error();
    label.dataset.ready = String(!!reply.running);
    supportsQueue = !!reply.queue && !!reply.running;
    if(reply.mediaProcessing===true){
      for(const option of format.options)option.disabled=false;
      format.value=previousFormat;
    }
    $('streamAvailability').textContent=reply.mediaProcessing===true?'':'Original format only. Split DASH and conversion require the optional x64 FFmpeg build.';
    label.textContent = (reply.running ? 'Connected' : 'Desktop closed') + ' · ' + reply.version + ' · ' + reply.arch;
    $('openDesktop').disabled = false;
  } catch {
    supportsQueue = false;
    label.textContent = 'Setup needed · Relay Desktop → Browser integration → Enable & open folder';
  }
  trackQueue();
}
$('openDesktop').onclick = async () => {
  $('openDesktop').disabled = true;
  try {
    const reply = await chrome.runtime.sendNativeMessage(native, {action: 'open'});
    if (!reply?.ok) throw Error();
  } catch { $('last').textContent = 'Could not open Relay. Start it from the Windows Start menu.'; }
  await checkConnection();
};
let supportsQueue=false, queueId, timer, queueBusy=false, retriedStatus=false, pendingControl;
checkConnection();
$('recheck').onclick=()=>{retriedStatus=false;checkConnection();};

function recoverable(item, copy) {
  return item && !item.incognito && item.id === copy.id && item.startTime === copy.start &&
    ((item.state === 'in_progress' && item.paused) || (item.state === 'interrupted' && item.canResume));
}
async function showFallback() {
  const state = await chrome.storage.session.get(null);
  const copies = Object.entries(state).filter(([key]) => key.startsWith('capture.')).map(([, copy]) => copy);
  const candidates = copies.length ? (await Promise.all([
    chrome.downloads.search({state: 'in_progress', paused: true}),
    chrome.downloads.search({state: 'interrupted'})
  ])).flat() : [];
  const list = $('fallbackList');
  list.replaceChildren();
  for (const copy of copies.sort((a, b) => b.at - a.at)) {
    const match = candidates.find(item => recoverable(item, copy));
    if (!match) continue;
    const button = document.createElement('button');
    button.textContent = match.danger === 'safe' ? 'Resume in browser' : 'Review in browser';
    button.disabled = match.danger !== 'safe';
    const name = document.createElement('strong');
    name.textContent = match.filename?.split(/[\\/]/).pop() || 'Paused browser copy';
    const row = document.createElement('div');
    row.className = 'copy';
    const check = document.createElement('button');
    check.textContent = 'Check Relay';
    const actions = document.createElement('div');
    actions.className = 'copy-actions';
    actions.append(check, button);
    row.append(name, actions);
    list.append(row);
    check.onclick = async () => {
      check.disabled = true;
      try {
        const reply = await chrome.runtime.sendNativeMessage(native, {action: 'checkCapture', requestId: copy.key});
        if (!reply?.ok || reply.requestId !== copy.key) throw Error();
        $('last').textContent = reply.completed
          ? 'Relay confirmed the finished file. Your browser copy is still available.'
          : 'Relay has no confirmed finished file. Keep the browser copy.';
      } catch { $('last').textContent = 'Could not confirm the finished file. Keep the browser copy.'; }
      finally { check.disabled = false; }
    };
    button.onclick = async () => {
      button.disabled = true;
      try {
        const ready = await chrome.runtime.sendMessage({type: 'relay.handback', id: copy.id});
        if (!ready?.ok) throw Error();
        const [before] = await chrome.downloads.search({id: copy.id});
        if (!recoverable(before, copy) || before.danger !== 'safe') throw Error();
        const reply = await chrome.runtime.sendNativeMessage(native, {action: 'pauseCapture', requestId: copy.key});
        if (reply?.requestId !== copy.key ||
            !(reply.ok && ['Paused', 'Failed'].includes(reply.state)) && reply.code !== 'missing') throw Error();
        const [current] = await chrome.downloads.search({id: copy.id});
        if (!recoverable(current, copy) || current.danger !== 'safe') throw Error();
        await chrome.downloads.resume(copy.id);
        await chrome.storage.session.remove('capture.' + copy.id);
        const state=await chrome.storage.session.get('receipt');
        await chrome.storage.session.set({last: 'Resumed in the browser. Any saved Relay parts were kept.',
          ...(state.receipt?.requestId===copy.key?{receipt:null}:{})});
      } catch {
        $('last').textContent = 'Could not confirm the switch. Open Relay to check before resuming from browser Downloads.';
      } finally { button.disabled = false; }
    };
  }
  $('fallback').hidden = !list.childElementCount;
}
function renderReceipt(receipt) {
  if (queueId!==receipt?.requestId) {
    queueId=receipt?.requestId;
    pendingControl=undefined;
    retriedStatus=false;
    $('liveQueue').hidden=true;
    $('queueAnnouncement').textContent='';
    trackQueue();
  }
  $('receipt').hidden = !receipt?.name;
  if (!receipt?.name) return;
  $('received').textContent = 'Last accepted · ' + new Date(receipt.at).toLocaleTimeString();
  $('filename').textContent = receipt.name;
  $('destination').textContent = [receipt.folder, receipt.state, receipt.engine].filter(Boolean).join(' · ');
}
function trackQueue(delay=0) {
  clearTimeout(timer);
  if (supportsQueue && queueId && !document.hidden) timer=setTimeout(()=>refreshQueue(),delay);
}
const controls={pauseJob:'queuePause',resumeJob:'queueResume',cancelJob:'queueCancel'};
const bytes=value=>value>=1048576 ? (value/1048576).toFixed(1)+' MiB' :
  value>=1024 ? (value/1024).toFixed(1)+' KiB' : value+' B';
async function refreshQueue(action='queueStatus') {
  if (queueBusy || !queueId || !supportsQueue || document.hidden) return;
  clearTimeout(timer);
  queueBusy=true;
  const requestId=queueId;
  try {
    const data=await chrome.runtime.sendNativeMessage(native,{action,protocol:'2',requestId});
    if (requestId!==queueId) {trackQueue();return;}
    if (data?.requestId!==requestId || !data.ok) {
      if (data?.code==='blocked') {trackQueue();return;}
      if (data?.code==='unavailable' || data?.code==='unconfirmed') throw Error('Queue unreachable');
      $('liveQueue').hidden=true;
      return;
    }
    retriedStatus=false;
    $('liveQueue').hidden=false;
    const media=requestId.startsWith('capture:stream:');
    const processing=media && ['Processing','Assembling','Scanning'].includes(data.state);
    const stage=processing?'Processing local media':media && data.state==='Failed'?'Media failed · see Relay Desktop':data.state;
    const label=[stage,Number.isSafeInteger(data.done)?bytes(data.done):null,
      data.speed>0 ? bytes(data.speed)+'/s' : null].filter(Boolean).join(' · ');
    if ($('queueState').textContent!==label) $('queueState').textContent=label;
    if ($('queueAnnouncement').textContent!==stage) $('queueAnnouncement').textContent=stage;
    const bar=$('liveProgress');
    bar.hidden=['Canceled','Failed'].includes(data.state);
    const known = data.total>0 && Number.isSafeInteger(data.done);
    const percent = processing ? null : data.state==='Completed' ? 100 :
      known ? Math.max(0,Math.min(100,data.done/data.total*100)) : data.state==='Downloading' ? null : 0;
    if (percent===null) {
      if (bar.hasAttribute('value')) bar.removeAttribute('value');
    } else if (!bar.hasAttribute('value') || bar.value!==percent) bar.value=percent;
    for (const id of Object.keys(controls)) $(id).hidden=!data[id.replace('Job','')];
    if (!['Completed','Canceled'].includes(data.state)) trackQueue(action!=='queueStatus'?150:['Paused','Failed','Scheduled'].includes(data.state)?5000:2400);
  } catch {
    if (requestId !== queueId) {trackQueue();return;}
    if (action === 'queueStatus' && !retriedStatus) {
      retriedStatus = true;
      trackQueue(1200);
    } else $('liveQueue').hidden = true;
  } finally {
    queueBusy=false;
    const control=pendingControl;
    pendingControl=undefined;
    if (control && control.requestId===queueId) refreshQueue(control.action);
  }
}
for (const [id,action] of Object.entries(controls)) $(id).onclick=()=>{
  if (action==='queueCancel' && !confirm('Cancel this Relay transfer and discard its saved parts? Any browser copy is kept.')) return;
  if (queueBusy) pendingControl ??= {action,requestId:queueId};
  else refreshQueue(action);
};
document.addEventListener('visibilitychange',()=>trackQueue());
function updateStatus(state) {
  $('last').textContent = state.last || 'No handoffs in this browser session.';
  renderReceipt(state.receipt);
  if (state.captureDiagnostic) $('diagnostic').textContent = 'Capture · ' + state.captureDiagnostic.reason;
  showFallback().catch(() => { $('fallback').hidden = true; });
}
async function refreshStatus() { updateStatus(await chrome.storage.session.get(['last', 'receipt', 'captureDiagnostic'])); }
refreshStatus();
chrome.storage.onChanged.addListener((changes, area) => {
  if (area === 'session' && (changes.last || changes.receipt || changes.captureDiagnostic || Object.keys(changes).some(key=>key.startsWith('capture.')))) refreshStatus();
});
let files=[],selected=new Set(),sending=false;
const groups=["documents","archives","media","images","software","binary"];
chrome.storage.local.get(["groups","minKB","ignored","startDesktop","inspectWave"]).then(prefs=>{
  for(const name of groups)$(name).checked=(name==='software'||name==='binary') ? prefs.groups?.[name]===true : prefs.groups?.[name]!==false;
  $('minKB').value=prefs.minKB||0;
  $('inspectWave').checked=!!prefs.inspectWave; $('startDesktop').checked=!!prefs.startDesktop;
  $('ignored').value=prefs.ignored||'';
});
$('saveRules').onclick=async()=>{
  const minKB=Number($('minKB').value);
  if(!Number.isSafeInteger(minKB)||minKB<0||minKB>100000000){
    $('feedback').textContent='Enter a minimum from 0 to 100000000 KB.';return;
  }
  const domains=$('ignored').value.toLowerCase().split(/[\s,]+/).filter(Boolean).map(x=>x.replace(/\.$/,''));
  if(domains.some(x=>x.length>253||x.split('.').some(part=>!/^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$/.test(part)))){
    $('feedback').textContent='Enter domain names without paths or URL prefixes.';return;
  }
  try{
    await chrome.storage.local.set({minKB,inspectWave:$('inspectWave').checked,startDesktop:$('startDesktop').checked,ignored:[...new Set(domains)].join(', '),groups:Object.fromEntries(groups.map(x=>[x,$(x).checked]))});
    $('feedback').textContent='Saved. Site exclusions apply to automatic capture and media overlays.';
  }catch{$('feedback').textContent='Could not save preferences.';}
};
function scanPage(){
  const links=[];
  for(const el of document.querySelectorAll('a[href],img,video,audio')){
    if(links.length>=300)break;
    if(el.mediaKeys || el.controlsList?.contains('nodownload'))continue;
    const sources=el.querySelectorAll('source[src]');
    const url=el.href||el.currentSrc||el.src||sources[0]?.src;
    if(!url)continue;
    const type=el.getAttribute('type')||[...sources].find(source=>source.src===url)?.type;
    links.push({url,type,tag:el.tagName,download:el.getAttribute('download')});
  }
  return links;
}
function visible(){
  const query=$('query').value.trim().toLowerCase();
  return files.filter(f=>($('type').value==='All files'||f.kind===$('type').value) &&
    [f.name,f.detail,f.format,new URL(f.url).hostname].some(value=>value?.toLowerCase().includes(query)));
}
function count(){
  const countVisible=visible().length, sites=new Set([...selected].map(f=>new URL(f.url).hostname)).size;
  $('summary').textContent=countVisible+' of '+files.length+' unique links · '+selected.size+' selected across '+sites+' '+(sites===1?'site':'sites');
  $('send').textContent='Send '+selected.size+' to Relay';
  $('send').disabled=sending||selected.size===0;
  $('streamOptions').hidden=![...selected].some(file=>file.stream);
}
function render(){
  $('list').replaceChildren();
  for(const f of visible()){
    const label=document.createElement('label'),input=document.createElement('input'),title=document.createElement('span');
    title.textContent=f.name;label.title=f.url;
    input.type='checkbox';input.checked=selected.has(f);
    input.onchange=()=>{if(input.checked)selected.add(f);else selected.delete(f);count();};
    const host=document.createElement('small');host.textContent=f.detail||new URL(f.url).hostname;
    label.append(input,title,host);$('list').append(label);
  }
  count();
}
const labels = {video:'Video', audio:'Audio', images:'Images', documents:'Documents'};
async function scan(manual = true) {
  try {
    const tab = activeTab || (await chrome.tabs.query({active:true,currentWindow:true}))[0];
    const media = await chrome.tabs.sendMessage(tab.id,{type:'relay.mediaList'},{frameId:0}).catch(() => null);
    $('studio').hidden = !media?.youtube;
    if (policy.protectedPlayer(tab.url)) {
      if (manual || media?.protectedPlayer) {
        const [result] = media ? [{result:media.protectedPlayer}] :
          await chrome.scripting.executeScript({target:{tabId:tab.id},func:()=>!!document.querySelector('video')});
        if (result.result) { $('last').textContent = 'Player detected. Use the publisher’s download options.'; $('studio').hidden = !/(^|\.)youtube\.com$/.test(new URL(tab.url).hostname); }
      }
      return;
    }
    let detected = media?.files || [];
    if(manual && overlay.checked){
      const frames=await chrome.runtime.sendMessage({type:"relay.scanFrames",tabId:tab.id}).catch(()=>null);
      if(frames?.files?.length){
        const unique=new Map(detected.map(file=>[file.url,file]));
        for(const file of frames.files)if(!unique.has(file.url))unique.set(file.url,file);
        detected=[...unique.values()].slice(0,400);
      }
    }
    if (manual && !media?.enabled && !detected.length) {
      const prefs = await chrome.storage.local.get('ignored');
      if (policy.excluded(prefs.ignored, tab.url)) {
        $('last').textContent = 'This site is excluded.'; return;
      }
      const [out] = await chrome.scripting.executeScript({target:{tabId:tab.id},func:scanPage});
      const unique = new Map();
      for (const candidate of out.result) {
        try {
          const u = policy.directResource(candidate.url,candidate.type,prefs.ignored);
          if (!u) continue;
          const name = policy.leaf(decodeURIComponent(candidate.download || u.pathname)) || u.hostname;
          const kind = {IMG:'images',VIDEO:'video',AUDIO:'audio'}[candidate.tag] || policy.kind(name,candidate.type);
          if (kind || candidate.download !== null) unique.set(u.href,{url:u.href,name,kind,media:kind==="audio" || kind==="video"});
        } catch {}
      }
      detected = [...unique.values()];
    }
    if (!manual && !detected.length) return;
    files = detected.map(f => ({...f,kind:labels[f.kind] || 'Other'}));
    const wanted=new Set([...selected].map(file=>file.url));
    selected=new Set(files.filter(file=>wanted.has(file.url))); $('panel').hidden=false;
    if (manual) $('last').textContent=files.length+' direct links found.';
    render();
  } catch {
    if (manual) $('last').textContent='Open a regular web page to find direct links.';
  }
}
$('scan').onclick=()=>scan();
$('type').onchange=render;$('query').oninput=render;
$('all').onclick=()=>{visible().forEach(f=>selected.add(f));render();};
$('none').onclick=()=>{selected.clear();render();};
$('send').onclick=async()=>{
  if(sending||!selected.size)return;
  const format=$('streamFormat').value;
  if([...selected].some(file=>file.stream) &&
      !confirm("Download only VOD media you are authorized to save. Relay will fetch public, unencrypted segments without browser sign-in. Continue?"))return;
  sending=true;
  const busy=flag=>{for(const key of ['scan','all','none','type','query','streamFormat'])$(key).disabled=flag;$('list').inert=flag;};
  busy(true);
  let already=0;const queue=[...selected];$('send').disabled=true;
  try{
    for(const [i,file] of queue.entries()){
      $('last').textContent='Sending '+(i+1)+' of '+queue.length;
      if(file.stream && file.output!==format){delete file.requestId;file.output=format;}
      const prefix=file.stream?'capture:stream:'+format+':':
        file.media ? ($("inspectWave").checked && /\.wav$/i.test(file.name) ? "capture:wave:" : "capture:") : "";
      file.requestId??=prefix+crypto.randomUUID();
      const response=file.stream
        ? await chrome.runtime.sendMessage({type:"relay.sendStream",tabId:activeTab?.id,
            page:file.page,url:file.url,name:file.name,requestId:file.requestId})
        : await chrome.runtime.sendNativeMessage(native,{action:file.media?'media':'send',protocol:'2',
            url:file.url,requestId:file.requestId,...(file.media?{name:file.name}:{}),
            ...(file.media && file.size>0?{size:String(file.size)}:{})});
      if(response?.requestId!==file.requestId || (!response.ok && response.code!=="duplicate"))throw Error();
      if(response.code==="duplicate")already++;
      selected.delete(file);
      delete file.requestId;
      const receipt=response.name ? {requestId:response.requestId,name:response.name,folder:response.folder,state:response.state,engine:response.engine,at:Date.now()}:null;
      renderReceipt(receipt);
      await chrome.storage.session.set({receipt});
    }
    await chrome.storage.session.set({last:already ? (queue.length-already)+' accepted · '+already+' already in Relay.' : 'Sent to Relay.'});
  }catch{$('last').textContent=queue.some(file=>file.stream) ?
    'VOD handoff failed. Check desktop connection and site access. Use the publisher’s download option if needed.' :
    'Could not send. Check Relay browser settings.';}
  sending=false;busy(false);render();
};
