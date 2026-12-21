const native = "com.relaydownloads.hyperion";
chrome.runtime.onInstalled.addListener(() => {
  chrome.contextMenus.removeAll(() => chrome.contextMenus.create({
    id: "relay", title: "Download with Relay", contexts: ["link"],
    targetUrlPatterns: ["http://*/*", "https://*/*"]
  }));
});
function direct(raw) {
  const u = new URL(raw);
  if (!["http:", "https:"].includes(u.protocol) || u.username || u.password || raw.length > 8192)
    throw Error("Unsupported link");
  u.hash = "";
  return u.href;
}
async function send(raw,requestId=crypto.randomUUID()) {
  const result = await chrome.runtime.sendNativeMessage(native, {url:direct(raw),requestId});
  if (!result?.ok || (result.requestId && result.requestId!==requestId)) throw Error("Relay did not accept the link");
  return result;
}
async function status(ok,receipt) {
  await chrome.action.setBadgeBackgroundColor({color:ok ? "#14745d" : "#ae3246"});
  await chrome.action.setBadgeText({text:ok ? "OK" : "!"});
  const last=ok ? "Link received by Relay." : "Handoff unconfirmed. Check both downloads before retrying.";
  await chrome.storage.local.set({last});
  // Keep the destination and name in session storage only. Never save the URL.
  await chrome.storage.session.set({receipt:receipt?.name ?
    {name:receipt.name,folder:receipt.folder,state:receipt.state,at:Date.now()}:null});
}
chrome.contextMenus.onClicked.addListener(async (info,tab) => {
  if(info.menuItemId!=="relay" || tab?.incognito) return;
  let receipt;
  try { receipt=await send(info.linkUrl); } catch { return status(false); }
  return status(true,receipt);
});
// These preferences only narrow the built-in allowlist. Manual sends remain explicit.
function shouldCapture(item, settings, link) {
  const u=new URL(link);
  const kind=/\.(pdf|csv|epub|txt)$/i.test(u.pathname)?"documents":
    /\.(zip|7z|rar|tar|gz|iso)$/i.test(u.pathname)?"archives":
    /\.(mp4|mkv|mov|mp3|flac|wav)$/i.test(u.pathname)?"media":
    /\.(png|jpe?g|webp)$/i.test(u.pathname)?"images":null;
  if(!kind || settings.groups?.[kind]===false)return false;
  const floor=Number(settings.minKB)||0;
  if(floor>0 && !(item.totalBytes>=floor*1024))return false;
  const ignored=String(settings.ignored||"").split(/[\s,]+/).filter(Boolean);
  for(const address of [u.href,item.finalUrl,item.referrer]){
    if(!address)continue;
    let host;
    try{host=new URL(address).hostname.toLowerCase().replace(/\.$/,"");}catch{continue;}
    if(ignored.some(site=>host===site||host.endsWith("."+site)))return false;
  }
  return true;
}
const processing=new Set();
chrome.downloads.onCreated.addListener(async item => {
  if (item.incognito || item.byExtensionId || item.paused || item.state!=="in_progress" || item.danger!=="safe") return;
  if(processing.has(item.id))return;
  processing.add(item.id);
  try{
    const settings=await chrome.storage.local.get(["auto","groups","minKB","ignored"]);
    if(!settings.auto)return;
    let url;
    try{url=direct(item.url);}catch{return;}
    if(!shouldCapture(item,settings,url))return;
    try {await chrome.downloads.pause(item.id);}catch{return;}
    let receipt;
    try{
      const key=item.startTime ? 'capture:'+item.id+':'+item.startTime : crypto.randomUUID();
      receipt=await send(url,key);
    }
    catch{
      try{await chrome.downloads.resume(item.id);}catch{}
      return status(false);
    }
    if(receipt.requestId && item.startTime)
      await chrome.storage.session.set({fallback:{id:item.id,start:item.startTime,key:receipt.requestId,name:receipt.name}});
    return status(true,receipt);
  }finally{processing.delete(item.id);}
});
