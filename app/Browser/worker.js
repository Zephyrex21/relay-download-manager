const native = "com.relaydownloads.companion";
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
async function send(raw, requestId = crypto.randomUUID(), action = "send") {
  const reply = await chrome.runtime.sendNativeMessage(native, {action, url: direct(raw), requestId});
  if (reply?.requestId === requestId && (reply.ok === true || reply.code === "duplicate")) return reply;
  return {ok: false, code: reply?.code === "unavailable" ? "unavailable" : "unconfirmed"};
}
function status(message, receipt) {
  return chrome.storage.session.set({last: message, receipt: receipt?.name ? {
    name: receipt.name, folder: receipt.folder, state: receipt.state, engine: receipt.engine, at: Date.now()
  } : null});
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
function shouldCapture(item, settings, link) {
  const u = new URL(link);
  // Browser sessions, expiring links, and redirected responses stay with the browser.
  if (u.search || (item.finalUrl && direct(item.finalUrl) !== link)) return false;
  if (/^(?:text\/html|application\/(?:xhtml\+xml|json))\b/i.test(item.mime || "")) return false;
  const kind = /\.(pdf|csv|epub|txt|rtf|docx?|xlsx?|pptx?|odt|ods|odp)$/i.test(u.pathname) ? "documents" :
    /\.(zip|7z|rar|tar|gz|tgz|bz2|xz|iso)$/i.test(u.pathname) ? "archives" :
    /\.(mp4|mkv|mov|webm|avi|m4v|mp3|flac|wav|m4a|aac|ogg|opus)$/i.test(u.pathname) ? "media" :
    /\.(png|jpe?g|webp|gif|avif|bmp|tiff?|heic)$/i.test(u.pathname) ? "images" :
    /\.(exe|msi|msp|msix(?:bundle)?|appx(?:bundle)?|dmg|pkg|deb|rpm)$/i.test(u.pathname) ? "software" : null;
  if (!kind || settings.groups?.[kind] === false) return false;
  if (kind === "software" && (u.protocol !== "https:" || settings.groups?.software !== true ||
      !/^application\/(?:octet-stream|vnd\.microsoft\.portable-executable|x-(?:msdownload|msi|msdos-program|apple-diskimage|newton-compatible-pkg|debian-package|rpm)|vnd\.(?:ms-appx(?:\.bundle)?|debian\.binary-package|rpm))(?:\s*;|$)/i.test(item.mime || ""))) return false;
  const floor = Number(settings.minKB) || 0;
  if (floor > 0 && !(item.totalBytes >= floor * 1024)) return false;
  const ignored = String(settings.ignored || "").split(/[\s,]+/).filter(Boolean);
  for (const address of [link, item.referrer]) {
    if (!address) continue;
    let host;
    try { host = new URL(address).hostname.toLowerCase().replace(/\.$/, ""); } catch { continue; }
    if (ignored.some(site => host === site || host.endsWith("." + site))) return false;
  }
  return true;
}
const processing = new Set();
const slot = id => "capture." + id;
async function browserCopy(copy) {
  const [item] = await chrome.downloads.search({id: copy.id});
  return item && item.startTime === copy.start && !item.incognito &&
    ((item.state === "in_progress" && item.paused) || (item.state === "interrupted" && item.canResume)) ? item : null;
}
async function capture(item) {
  if (item.incognito || item.byExtensionId || item.paused || item.state !== "in_progress" ||
      item.danger !== "safe" || !item.startTime || processing.has(item.id)) return;
  processing.add(item.id);
  const storageKey = slot(item.id);
  try {
    const settings = await chrome.storage.local.get(["auto", "groups", "minKB", "ignored"]);
    if (!settings.auto) return;
    const url = direct(item.url);
    if (!shouldCapture(item, settings, url)) return;
    const prior = (await chrome.storage.session.get(storageKey))[storageKey];
    if (prior?.start === item.startTime) return;
    const ready = await chrome.runtime.sendNativeMessage(native, {action: "ping"}).catch(() => null);
    if (!ready?.ok || !ready.running) return status("Relay Desktop is unavailable. The download stayed in your browser.");

    const [current] = await chrome.downloads.search({id: item.id});
    if (!current || current.startTime !== item.startTime || current.state !== "in_progress" ||
        current.paused || current.danger !== "safe" || direct(current.url) !== url || !shouldCapture(current, settings, url)) return;
    const copy = {id: item.id, start: item.startTime, key: "capture:" + crypto.randomUUID(), at: Date.now()};
    await chrome.storage.session.set({[storageKey]: copy});
    try { await chrome.downloads.pause(item.id); } catch {
      await chrome.storage.session.remove(storageKey);
      return;
    }
    const paused = await browserCopy(copy);
    if (!paused || paused.state !== "in_progress" || paused.danger !== "safe") {
      await chrome.storage.session.remove(storageKey);
      return;
    }
    let stillEligible = false;
    try { stillEligible = shouldCapture(paused, settings, url); } catch {}
    if (!stillEligible) {
      await chrome.downloads.resume(copy.id);
      await chrome.storage.session.remove(storageKey);
      return;
    }

    const receipt = await send(url, copy.key, "capture").catch(() => ({code: "unconfirmed"}));
    if ((receipt.ok || receipt.code === "unconfirmed") && !await browserCopy(copy)) {
      // Also request a pause after a lost receipt. Relay may have accepted the job.
      await chrome.runtime.sendNativeMessage(native, {action: "pauseCapture", requestId: copy.key}).catch(() => {});
      await chrome.storage.session.remove(storageKey);
      return status("The browser download changed during handoff. Check both download lists.", receipt);
    }
    if (receipt.ok) return status("Accepted by Relay. The browser copy is available below.", receipt);
    if (receipt.code === "duplicate" || receipt.code === "unavailable") {
      try {
        if ((await browserCopy(copy))?.danger === "safe") await chrome.downloads.resume(copy.id);
        await chrome.storage.session.remove(storageKey);
        return status(receipt.code === "duplicate" ?
          "Already in Relay. The browser download was kept." :
          "Relay Desktop was unavailable. The browser download was kept.");
      } catch {}
    }
    return status("Handoff could not be confirmed. Your recoverable browser copy is still available.");
  } finally { processing.delete(item.id); }
}
chrome.downloads.onCreated.addListener(item => capture(item).catch(() => {}));
function discard(id) {
  if (!processing.has(id)) chrome.storage.session.remove(slot(id)).catch(() => {});
}
chrome.downloads.onErased.addListener(discard);
chrome.downloads.onChanged.addListener(change => {
  if (change.state?.current === "complete") discard(change.id);
});
