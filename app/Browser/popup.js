const native = 'com.relaydownloads.companion';
const $ = id => document.getElementById(id);
const checkbox = $('auto');
chrome.storage.local.get('auto').then(({auto}) => { checkbox.checked = !!auto; checkbox.disabled = false; });
checkbox.onchange = async () => {
  try { await chrome.storage.local.set({auto: checkbox.checked}); }
  catch { checkbox.checked = !checkbox.checked; $('last').textContent = 'Could not save automatic capture.'; }
};
async function checkConnection() {
  const label = $('connection');
  label.dataset.ready = 'false';
  $('openDesktop').disabled = true;
  try {
    const reply = await chrome.runtime.sendNativeMessage(native, {action: 'ping'});
    if (!reply?.ok || !reply.version) throw Error();
    label.dataset.ready = String(!!reply.running);
    label.textContent = (reply.running ? 'Connected' : 'Desktop closed') + ' · ' + reply.version + ' · ' + reply.arch;
    $('openDesktop').disabled = false;
  } catch { label.textContent = 'Setup needed · Enable the connection in Relay Desktop'; }
}
$('openDesktop').onclick = async () => {
  $('openDesktop').disabled = true;
  try {
    const reply = await chrome.runtime.sendNativeMessage(native, {action: 'open'});
    if (!reply?.ok) throw Error();
  } catch { $('last').textContent = 'Could not open Relay. Start it from the Windows Start menu.'; }
  await checkConnection();
};
checkConnection();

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
        const [before] = await chrome.downloads.search({id: copy.id});
        if (!recoverable(before, copy) || before.danger !== 'safe') throw Error();
        const reply = await chrome.runtime.sendNativeMessage(native, {action: 'pauseCapture', requestId: copy.key});
        if (reply?.requestId !== copy.key ||
            !(reply.ok && ['Paused', 'Failed'].includes(reply.state)) && reply.code !== 'missing') throw Error();
        const [current] = await chrome.downloads.search({id: copy.id});
        if (!recoverable(current, copy) || current.danger !== 'safe') throw Error();
        await chrome.downloads.resume(copy.id);
        await chrome.storage.session.remove('capture.' + copy.id);
        await chrome.storage.session.set({last: 'Resumed in the browser. Any saved Relay parts were kept.'});
      } catch {
        $('last').textContent = 'Could not confirm the switch. Open Relay to check before resuming from browser Downloads.';
      } finally { button.disabled = false; }
    };
  }
  $('fallback').hidden = !list.childElementCount;
}
function renderReceipt(receipt) {
  $('receipt').hidden = !receipt?.name;
  if (!receipt?.name) return;
  $('received').textContent = 'Last accepted · ' + new Date(receipt.at).toLocaleTimeString();
  $('filename').textContent = receipt.name;
  $('destination').textContent = [receipt.folder, receipt.state, receipt.engine].filter(Boolean).join(' · ');
}
function updateStatus(state) {
  $('last').textContent = state.last || 'No handoffs in this browser session.';
  renderReceipt(state.receipt);
  showFallback().catch(() => { $('fallback').hidden = true; });
}
async function refreshStatus() { updateStatus(await chrome.storage.session.get(['last', 'receipt'])); }
refreshStatus();
chrome.storage.onChanged.addListener((changes, area) => {
  if (area === 'session') refreshStatus();
});
let files=[],selected=new Set(),sending=false;
const groups=["documents","archives","media","images","software"];
chrome.storage.local.get(["groups","minKB","ignored"]).then(prefs=>{
  for(const name of groups)$(name).checked=name==='software' ? prefs.groups?.software===true : prefs.groups?.[name]!==false;
  $('minKB').value=prefs.minKB||0;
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
    await chrome.storage.local.set({minKB,ignored:[...new Set(domains)].join(', '),groups:Object.fromEntries(groups.map(x=>[x,$(x).checked]))});
    $('feedback').textContent='Saved. Rules apply to automatic capture only.';
  }catch{$('feedback').textContent='Could not save preferences.';}
};
function scanPage(){
  const urls=new Set();
  for(const el of document.querySelectorAll('a[href],img[src],video,audio,source[src]')){
    if(urls.size>=300)break;
    try{
      const link=new URL(el.href||el.currentSrc||el.src);
      if(!['http:','https:'].includes(link.protocol)||link.username||link.password||link.href.length>8192)continue;
      if(el.tagName==='A' && !el.hasAttribute("download") && !/\.(?:jpe?g|webp|png|gif|svg|avif|bmp|mp[34]|mkv|mpg|mov|webm|wav|ogg|flac|m4a|zip|tar|gz|7z|rar|iso|txt|csv|xlsx?|docx?|pptx?|pdf|epub)$/i.test(link.pathname))continue;
      link.hash='';urls.add(link.href);
    }catch{}
  }
  return [...urls];
}
function visible(){
  return files.filter(f=>($('type').value==='All files'||f.kind===$('type').value) && f.name.toLowerCase().includes($('query').value.toLowerCase()));
}
function count(){
  const countVisible=visible().length, sites=new Set([...selected].map(f=>new URL(f.url).hostname)).size;
  $('summary').textContent=countVisible+' of '+files.length+' unique links · '+selected.size+' selected across '+sites+' '+(sites===1?'site':'sites');
  $('send').textContent='Send '+selected.size+' to Relay';
  $('send').disabled=sending||selected.size===0;
}
function render(){
  $('list').replaceChildren();
  for(const f of visible()){
    const label=document.createElement('label'),input=document.createElement('input'),title=document.createElement('span');
    title.textContent=f.name;label.title=f.url;
    input.type='checkbox';input.checked=selected.has(f);
    input.onchange=()=>{if(input.checked)selected.add(f);else selected.delete(f);count();};
    const host=document.createElement('small');host.textContent=new URL(f.url).hostname;
    label.append(input,title,host);$('list').append(label);
  }
  count();
}
$('scan').onclick=async()=>{
  try{
    const [tab]=await chrome.tabs.query({active:true,currentWindow:true});
    const [out]=await chrome.scripting.executeScript({target:{tabId:tab.id},func:scanPage});
    files=[...new Set(out.result)].map(url=>{
      const u=new URL(url),name=u.pathname.split('/').pop()||u.hostname;
      const kind=/\.(mp[34]|mkv|mpg|mov|webm|wav|ogg|flac|m4a)$/i.test(name)?'Media':
        /\.(jpe?g|png|webp|gif|svg|bmp|avif)$/i.test(name)?'Images':
        /\.(pdf|txt|csv|docx?|xlsx?|pptx?|epub)$/i.test(name)?'Documents':'Other';
      return {url,name,kind};
    });
    selected.clear();$('panel').hidden=false;$('last').textContent=files.length+' direct links found. Keep this panel open while sending.';render();
  }catch{$('last').textContent='Open a regular web page to find direct links.';}
};
$('type').onchange=render;$('query').oninput=render;
$('all').onclick=()=>{visible().forEach(f=>selected.add(f));render();};
$('none').onclick=()=>{selected.clear();render();};
$('send').onclick=async()=>{
  if(sending||!selected.size)return;
  sending=true;
  const busy=flag=>{for(const key of ['scan','all','none','type','query'])$(key).disabled=flag;$('list').inert=flag;};
  busy(true);
  let already=0;const queue=[...selected];$('send').disabled=true;
  try{
    for(const [i,file] of queue.entries()){
      $('last').textContent='Sending '+(i+1)+' of '+queue.length;
      file.requestId??=crypto.randomUUID();
      const response=await chrome.runtime.sendNativeMessage(native,{action:'send',url:file.url,requestId:file.requestId});
      if(response?.requestId!==file.requestId || (!response.ok && response.code!=="duplicate"))throw Error();
      if(response.code==="duplicate")already++;
      selected.delete(file);
      delete file.requestId;
      const receipt=response.name ? {name:response.name,folder:response.folder,state:response.state,engine:response.engine,at:Date.now()}:null;
      renderReceipt(receipt);
      await chrome.storage.session.set({receipt});
    }
    await chrome.storage.session.set({last:already ? (queue.length-already)+' accepted · '+already+' already in Relay.' : 'Sent to Relay.'});
  }catch{$('last').textContent='Could not send. Check Relay browser settings.';}
  sending=false;busy(false);render();
};
