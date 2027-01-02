importScripts("policy.js");
const policy = RelayPolicy;
const native = "com.relaydownloads.companion92";
const mediaScript = "relay-media-2";
const settingsKeys = ["auto", "groups", "minKB", "ignored", "startDesktop"];
const active = new Map();
const recent = new Map();
let bypassLock = Promise.resolve();
const frameScans = new Map();

chrome.runtime.onInstalled.addListener(() => {
  chrome.contextMenus.removeAll(() => chrome.contextMenus.create({
    id: "relay", title: "Download with Relay", contexts: ["link"],
    targetUrlPatterns: ["http://*/*", "https://*/*"]
  }));
  scheduleMedia().catch(() => {});
});
async function configureMedia(activateOpenTabs) {
  const {overlay} = await chrome.storage.local.get("overlay");
  const {origins = []} = await chrome.permissions.getAll();
  const matches = origins.filter(origin => /^https?:\/\//.test(origin));
  const script = {id: mediaScript, matches, js: ["policy.js","resolver.js","media.js"], runAt: "document_idle", allFrames: true};
  const existing = (await chrome.scripting.getRegisteredContentScripts({ids: [mediaScript]})).length;
  if (!overlay || !matches.length) {
    if (existing) await chrome.scripting.unregisterContentScripts({ids: [mediaScript]});
    return;
  }
  if (existing) await chrome.scripting.updateContentScripts([script]);
  else await chrome.scripting.registerContentScripts([script]);
  if (activateOpenTabs) {
    const tabs = await chrome.tabs.query({url: matches});
    await Promise.allSettled(tabs.filter(tab => tab.id && !tab.incognito).map(async tab => {
      await chrome.scripting.executeScript({target:{tabId:tab.id},files:script.js});
      await chrome.tabs.sendMessage(tab.id,{type:"relay.mediaEnable"});
    }));
  }
}
let mediaUpdate = Promise.resolve();
function scheduleMedia(activateOpenTabs = false) {
  mediaUpdate = mediaUpdate.catch(() => {}).then(() => configureMedia(activateOpenTabs));
  return mediaUpdate;
}
chrome.permissions.onAdded.addListener(() => { scheduleMedia(true).catch(() => {}); });
chrome.permissions.onRemoved.addListener(({origins}) => {
  scheduleMedia().catch(() => {});
  if (origins?.length) chrome.tabs.query({}).then(tabs => Promise.all(tabs.map(tab =>
    chrome.tabs.sendMessage(tab.id,{type:"relay.mediaRemoved",origins}).catch(() => {})))).catch(() => {});
});
chrome.storage.onChanged.addListener((change, area) => {
  if (area === "local" && change.overlay) scheduleMedia(!!change.overlay.newValue).catch(() => {});
});

async function send(raw, requestId = crypto.randomUUID(), action = "send", metadata = {}) {
  const result = await chrome.runtime.sendNativeMessage(native, {
    action, protocol:"2", url: policy.direct(raw).href, requestId, ...metadata
  });
  if (result?.requestId === requestId && (result.ok === true || result.code === "duplicate" || result.code === "conflict")) return result;
  const code = ["unavailable", "invalid"].includes(result?.code) ? result.code : "unconfirmed";
  return {ok: false, code};
}
function status(message, receipt) {
  const update = {last: message};
  if (receipt?.name) update.receipt = {
    requestId:receipt.requestId, name:receipt.name, folder:receipt.folder, state:receipt.state, engine:receipt.engine, at:Date.now()
  };
  return chrome.storage.session.set(update);
}
function diagnostic(reason) {
  return chrome.storage.session.set({captureDiagnostic: {reason, at: Date.now()}});
}
chrome.contextMenus.onClicked.addListener(async (info, tab) => {
  if (info.menuItemId !== "relay" || tab?.incognito) return;
  try {
    const reply = await send(info.linkUrl);
    if (reply.ok) return status("Accepted by Relay Desktop.", reply);
    if (reply.code === "duplicate") return status("This link is already in Relay.");
  } catch {}
  return status("Could not confirm the handoff. Check Relay before retrying.");
});
function armBypass() {
  return chrome.storage.session.set({bypassUntil: Date.now() + 30000});
}
chrome.commands.onCommand.addListener(command => { if (command === "bypass-next") armBypass(); });
function consumeBypass() {
  const attempt = bypassLock.catch(() => {}).then(async () => {
    const {bypassUntil} = await chrome.storage.session.get("bypassUntil");
    if (!(bypassUntil > Date.now())) return false;
    await chrome.storage.session.remove("bypassUntil");
    return true;
  });
  bypassLock = attempt;
  return attempt;
}

const slot = id => "capture." + id;
function remember(item) {
  recent.set(item.id, item.startTime);
  if (recent.size > 160) recent.delete(recent.keys().next().value);
}
function currentItem(id) {
  return chrome.downloads.search({id}).then(([item]) => item);
}
function sameDownload(item, copy) {
  return item && item.startTime === copy.start && !item.incognito;
}
async function browserCopy(copy) {
  const item = await currentItem(copy.id);
  return sameDownload(item, copy) && (
    item.state === "in_progress" && item.paused || item.state === "interrupted" && item.canResume
  ) ? item : null;
}
async function capture(item, retries) {
  if (!item?.startTime || item.incognito || item.byExtensionId || item.paused ||
      item.state !== "in_progress" || recent.get(item.id) === item.startTime) return;
  const settings = await chrome.storage.local.get(settingsKeys);
  if (!settings.auto) return;
  const key = slot(item.id);
  const prior = (await chrome.storage.session.get(key))[key];
  if (prior?.start === item.startTime) return;
  if (!retries.bypassChecked) {
    retries.bypassChecked = true;
    if (await consumeBypass()) {
      remember(item);
      return diagnostic("Browser bypass used");
    }
  }
  const offer = policy.classify(item, settings);
  if (!offer.url) {
    return diagnostic(offer.reason);
  }

  // Hold an eligible transfer before launching the native host. Short downloads
  // can finish while a separate host process answers the status request.
  const current = await currentItem(item.id);
  const copy = {id: item.id, start: item.startTime, key: "capture:" + crypto.randomUUID(), at: Date.now()};
  if (!sameDownload(current, copy) || current.state !== "in_progress" || current.paused) return;
  const checked = policy.classify(current, settings);
  if (!checked.url) return diagnostic(checked.reason);
  await chrome.storage.session.set({[key]: copy});
  try {
    await chrome.downloads.pause(item.id);
  } catch {
    await chrome.storage.session.remove(key);
    return diagnostic("Browser download completed or could not pause");
  }
  remember(item);
  const resume = async reason => {
    try {
      if ((await browserCopy(copy))?.danger === "safe") {
        await chrome.downloads.resume(copy.id);
        await chrome.storage.session.remove(key);
      }
    } catch {}
    return diagnostic(reason);
  };

  const paused = await browserCopy(copy);
  if (!paused || paused.state !== "in_progress") {
    if (!paused) await chrome.storage.session.remove(key);
    return diagnostic("Browser download changed before handoff");
  }
  if (paused.danger !== "safe") return diagnostic("Browser safety check");
  const latestSettings = await chrome.storage.local.get(settingsKeys);
  if (!latestSettings.auto) return resume("Automatic capture turned off");
  let final = policy.classify(paused, latestSettings);
  if (!final.url) return resume(final.reason);
  // The host checks registration and the running desktop before writing to the pipe.
  // Avoid a second native process and only launch after a definite non-delivery.
  const submit = async decision => {
    const metadata = {};
    if (decision.name) metadata.name = decision.name;
    if (decision.size !== null) metadata.size = String(decision.size);
    try { return await send(decision.url, copy.key, "capture", metadata); }
    catch (error) {
      const missing = /^Specified native messaging host not found\.?$/i.test(error?.message || "");
      return {code: missing ? "unavailable" : "unconfirmed", missing};
    }
  };
  let receipt = await submit(final);
  if (receipt.code === "unavailable" && !receipt.missing && latestSettings.startDesktop) {
    if ((await browserCopy(copy))?.danger !== "safe") return diagnostic("Browser download changed before handoff");
    const open = await chrome.runtime.sendNativeMessage(native, {action: "open"}).catch(() => null);
    if (!open?.ok) return resume("Relay Desktop could not start");
    const held = await browserCopy(copy);
    if (!held || held.danger !== "safe") return diagnostic("Browser download changed before handoff");
    const refreshed = await chrome.storage.local.get(settingsKeys);
    if (!refreshed.auto) return resume("Automatic capture turned off");
    const confirmed = policy.classify(held, refreshed);
    if (!confirmed.url) return resume(confirmed.reason);
    final = confirmed;
    receipt = await submit(final);
  }
  // A broken receipt can still mean the desktop persisted the job. Read
  // its state by request ID without sending a second download descriptor.
  if (receipt.code === "unconfirmed") {
    for (let attempt = 0; attempt < 2; attempt++) {
      if ((await browserCopy(copy))?.danger !== "safe") break;
      const queued = await chrome.runtime.sendNativeMessage(native, {
        action: "queueStatus", protocol:"2", requestId:copy.key
      }).catch(() => null);
      if (queued?.ok === true && queued.requestId === copy.key && typeof queued.state === "string") {
        receipt = {ok:true, requestId:copy.key, state:queued.state, name:final.name || "Browser download"};
        break;
      }
      if (attempt || queued?.code !== "unavailable" && queued?.code !== "unconfirmed") break;
      await new Promise(resolve => setTimeout(resolve, 250));
    }
  }
  if (receipt.code === "conflict") {
    await diagnostic("Relay has a conflicting handoff; browser copy retained");
    return status("Check the existing job in Relay. Your recoverable browser copy is still available.");
  }
  const retained = await browserCopy(copy);
  if ((receipt.ok || receipt.code === "unconfirmed") && (!retained || retained.danger !== "safe")) {
    await chrome.runtime.sendNativeMessage(native, {action: "pauseCapture", requestId: copy.key}).catch(() => {});
    if (!retained) await chrome.storage.session.remove(key);
    return diagnostic("Browser download changed during handoff");
  }
  if (receipt.ok) {
    await diagnostic("Accepted by Relay");
    return status("Accepted by Relay. The browser copy is available below.", receipt);
  }
  if (["duplicate", "unavailable", "invalid"].includes(receipt.code))
    return resume(receipt.code === "duplicate" ? "Already in Relay" :
      receipt.code === "invalid" ? "Desktop rejected download metadata" : "Relay Desktop unavailable");
  await diagnostic("Unconfirmed handoff; browser copy retained");
  return status("Handoff could not be confirmed. Your recoverable browser copy is still available.");
}

function evaluate(id, offered) {
  const running = active.get(id);
  if (running) {
    running.again = true;
    return running.task;
  }
  const state = {again: false, bypassChecked: false};
  active.set(id, state);
  state.task = (async () => {
    let item = offered;
    do {
      state.again = false;
      await capture(item || await currentItem(id), state);
      item = null;
    } while (state.again);
  })().catch(() => diagnostic("Could not check the browser download").catch(() => {}))
    .finally(() => active.delete(id));
  return state.task;
}
chrome.downloads.onCreated.addListener(item => evaluate(item.id, item));
chrome.downloads.onDeterminingFilename.addListener((item, suggest) => {
  // Observe the browser's choice without replacing it.
  suggest();
  evaluate(item.id, item);
});
function discard(id) {
  recent.delete(id);
  if (!active.has(id)) chrome.storage.session.remove(slot(id)).catch(() => {});
}
chrome.downloads.onErased.addListener(discard);
async function browserResumed(id) {
  await active.get(id)?.task;
  const key = slot(id);
  const copy = (await chrome.storage.session.get(key))[key];
  if (!copy) return;
  const item = await currentItem(id);
  if (!sameDownload(item, copy) || item.paused || item.state !== "in_progress") return;
  // The browser Downloads page can resume the original outside Relay's popup.
  const reply = await chrome.runtime.sendNativeMessage(native, {
    action: "pauseCapture", requestId: copy.key
  }).catch(() => null);
  const current = await currentItem(id);
  const state = await chrome.storage.session.get([key, "receipt"]);
  if (state[key]?.key !== copy.key) return;
  const confirmed = reply?.requestId === copy.key &&
    (reply.ok && ["Paused", "Failed"].includes(reply.state) || reply.code === "missing");
  if (!confirmed) return status("Browser transfer resumed. Check Relay Desktop for an active copy.");
  await chrome.storage.session.set({
    last: "Resumed in the browser. Saved Relay parts were kept.",
    ...(state.receipt?.requestId === copy.key ? {receipt: null} : {})
  });
  if (sameDownload(current, copy) && !current.paused) await chrome.storage.session.remove(key);
}
chrome.downloads.onChanged.addListener(delta => {
  if (delta.state?.current === "complete") discard(delta.id);
  else if (delta.danger?.current && delta.danger.current !== "safe") {
    const settle = active.get(delta.id)?.task;
    Promise.resolve(settle).then(async () => {
      const key = slot(delta.id), copy = (await chrome.storage.session.get(key))[key];
      if (!copy || !await browserCopy(copy)) return;
      await chrome.runtime.sendNativeMessage(native, {action:"pauseCapture",requestId:copy.key}).catch(() => {});
      await diagnostic("Browser safety check; review the original download");
    }).catch(() => {});
  } else if (delta.paused?.current === false) {
    return browserResumed(delta.id).catch(() => {});
  } else if (delta.filename || delta.finalUrl || delta.danger || delta.totalBytes) {
    currentItem(delta.id).then(item => {
      if (item && Date.now() - Date.parse(item.startTime) < 30000) return evaluate(delta.id, item);
    }).catch(() => {});
  }
});

chrome.runtime.onMessage.addListener((message, sender, reply) => {
  if (sender.id !== chrome.runtime.id) return;
  if (message.type === "relay.frameFiles") {
    const scan=frameScans.get(message.token);
    if (!scan || scan.tabId!==sender.tab?.id || !sender.frameId || !Array.isArray(message.files))return;
    (async()=>{
      const {ignored,overlay}=await chrome.storage.local.get(["ignored","overlay"]);
      const top=sender.tab.url || scan.url;
      if(!overlay || sender.tab.incognito || policy.protectedPlayer(top) || policy.protectedPlayer(sender.url) ||
         policy.excluded(ignored,top,sender.url) ||
         !await chrome.permissions.contains({origins:[policy.sitePattern(top),policy.sitePattern(sender.url)]}))return;
      for(const item of message.files.slice(0,80)){
        if(scan.files.size>=160)break;
        const url=item.stream?policy.streamSource(item.url,sender.url,ignored):policy.directResource(item.url,"",ignored);
        if(url && !scan.files.has(url.href))scan.files.set(url.href,{...item,url:url.href,page:sender.url});
      }
    })().catch(()=>{});
    return;
  }
  if (sender.url === chrome.runtime.getURL("popup.html")) {
    if (message.type === "relay.scanFrames") {
      (async()=>{
        const tab=await chrome.tabs.get(message.tabId);
        if(tab.incognito || !tab.url || policy.protectedPlayer(tab.url))return [];
        const token=crypto.randomUUID(), scan={tabId:tab.id,url:tab.url,files:new Map()};
        frameScans.set(token,scan);
        chrome.tabs.sendMessage(tab.id,{type:"relay.frameProbe",token}).catch(()=>{});
        await new Promise(resolve=>setTimeout(resolve,500));
        frameScans.delete(token);
        return [...scan.files.values()];
      })().then(files=>reply({files}),()=>reply({files:[]}));
      return true;
    }
    if (message.type === "relay.sendStream") {
      (async()=>{
        const tab=await chrome.tabs.get(message.tabId);
        const {ignored}=await chrome.storage.local.get("ignored");
        const url=policy.streamSource(message.url,message.page,ignored);
        if(!url || !tab.url || tab.incognito || policy.protectedPlayer(tab.url) || policy.excluded(ignored,tab.url) ||
            !await chrome.permissions.contains({origins:[policy.sitePattern(tab.url),policy.sitePattern(message.page)]}) ||
            !/^capture:stream:(source|mp4|mkv|m4a):[0-9a-f-]{36}$/i.test(message.requestId))
          return {ok:false,code:"invalid"};
        return send(url.href,message.requestId,"stream",{name:policy.leaf(message.name).slice(0,180)||"media"});
      })().then(reply,()=>reply({ok:false,code:"unavailable"}));
      return true;
    }
    if (message.type === "relay.bypass") { armBypass().then(() => reply({ok: true})); return true; }
    if (message.type === "relay.handback") { reply({ok: !active.has(message.id)}); }
    if (message.type === "relay.configure") {
      scheduleMedia().then(() => reply({ok: true}), () => reply({ok:false}));
      return true;
    }
    return;
  }
  if (message.type !== "relay.saveMedia" || !sender.tab || sender.tab.incognito) return;
  (async () => {
    const page = sender.url;
    const {overlay, ignored, inspectWave} = await chrome.storage.local.get(["overlay", "ignored", "inspectWave"]);
    const url = policy.directResource(message.url, "", ignored);
    if (!url || !overlay || policy.protectedPlayer(page) || policy.excluded(ignored, page,sender.tab.url) ||
        (sender.frameId !== 0 && (!sender.tab.url || new URL(page).origin !== new URL(sender.tab.url).origin)) ||
        !await chrome.permissions.contains({origins: [policy.sitePattern(page)]}))
      return {ok: false, message: "This page or link is excluded."};
    if (!/^capture:[a-f0-9-]{36}$/i.test(message.requestId)) return {ok:false,message:"Invalid media request."};
    const key = inspectWave && /\.wav$/i.test(message.name) ? message.requestId.replace("capture:","capture:wave:") : message.requestId;
    const descriptor={name:policy.leaf(message.name) || "download"};
    if(Number.isSafeInteger(message.size) && message.size>0)descriptor.size=String(message.size);
    const result = await send(url.href,key,"media",descriptor);
    if (result.ok) await status("Media link accepted by Relay.", result);
    return {ok: result.ok, message: result.ok ? "Sent to Relay" : result.code==="duplicate" ? "Already in Relay" : "Check the Relay Desktop connection."};
  })().then(reply, () => reply({ok: false, message: "Could not send this link."}));
  return true;
});
