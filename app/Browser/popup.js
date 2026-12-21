const checkbox=document.getElementById("auto");
chrome.storage.local.get(["auto","last"]).then(state=>{
  checkbox.checked=!!state.auto;
  document.getElementById("last").textContent=state.last||"Automatic capture is off by default.";
});
checkbox.onchange=()=>chrome.storage.local.set({auto:checkbox.checked});
chrome.action.setBadgeText({text:""});
const $=id=>document.getElementById(id);
async function checkConnection(){
  const label=$('connection');
  try{
    const reply=await chrome.runtime.sendNativeMessage('com.relaydownloads.hyperion',{action:'ping'});
    if(!reply?.ok || !reply.version)throw Error();
    label.textContent="Connected · "+reply.version+" · "+reply.arch;
    label.dataset.ready="true";
  }catch{label.textContent="Desktop unavailable · Check browser integration in Relay";}
}
checkConnection();
async function pausedCopy(fallback){
  const [copy]=await chrome.downloads.search({id:fallback.id});
  return copy && !copy.incognito && copy.startTime===fallback.start && copy.paused && copy.state==='in_progress';
}
async function showFallback(){
  const {fallback}=await chrome.storage.session.get('fallback');
  if(!fallback || !await pausedCopy(fallback))return;
  $('pausedFile').textContent='Paused browser copy · '+fallback.name;
  $('fallback').hidden=false;
  $('handback').onclick=async()=>{
    $('handback').disabled=true;
    try{
      if(!await pausedCopy(fallback))throw Error();
      const reply=await chrome.runtime.sendNativeMessage('com.relaydownloads.hyperion',{action:'pauseCapture',requestId:fallback.key});
      if(!reply?.ok || reply.requestId!==fallback.key || !['Paused','Failed'].includes(reply.state))throw Error();
      if(!await pausedCopy(fallback))throw Error();
      await chrome.downloads.resume(fallback.id);
      $('fallback').hidden=true;
      $('last').textContent='Browser download resumed. Relay kept the saved parts.';
    }catch{
      $('last').textContent='Could not confirm the switch. Check the transfer in both apps.';
    }finally{$('handback').disabled=false;}
  };
}
showFallback().catch(()=>{$('fallback').hidden=true;});
function renderReceipt(receipt){
  $('receipt').hidden=!receipt?.name;
  if(!receipt?.name)return;
  $('received').textContent="Received at "+new Date(receipt.at).toLocaleTimeString();
  $('filename').textContent=receipt.name;
  $('destination').textContent=[receipt.folder,receipt.state+" at handoff"].filter(Boolean).join(" · ");
}
chrome.storage.session.get("receipt").then(({receipt})=>renderReceipt(receipt));
let files=[],selected=new Set(),sending=false;
const groups=["documents","archives","media","images"];
chrome.storage.local.get(["groups","minKB","ignored"]).then(prefs=>{
  for(const name of groups)$(name).checked=prefs.groups?.[name]!==false;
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
  const queue=[...selected];$('send').disabled=true;
  try{
    for(const [i,file] of queue.entries()){
      $('last').textContent='Sending '+(i+1)+' of '+queue.length;
      file.requestId??=crypto.randomUUID();
      const response=await chrome.runtime.sendNativeMessage('com.relaydownloads.hyperion',{url:file.url,requestId:file.requestId});
      if(!response?.ok || (response.requestId && response.requestId!==file.requestId))throw Error();
      selected.delete(file);
      delete file.requestId;
      const receipt=response.name ? {name:response.name,folder:response.folder,state:response.state,at:Date.now()}:null;
      renderReceipt(receipt);
      await chrome.storage.session.set({receipt});
    }
    $('last').textContent='Sent to Relay.';
    await chrome.storage.local.set({last:'Sent to Relay.'});
  }catch{$('last').textContent='Could not send. Check Relay browser settings.';}
  sending=false;busy(false);render();
};
