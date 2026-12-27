(() => {
  if (globalThis.relayMediaLoaded || !globalThis.RelayPolicy) return;
  globalThis.relayMediaLoaded = true;
  const policy = RelayPolicy;
  const selector = "img,video,audio,a[href],source[src]";
  const found = new Map();
  const pending = new Set();
  const protectedMedia = new WeakSet();
  let revoked = false, enabled = false, ignored = "", scanTimer = 0, frame = 0, closeTimer = 0;
  let current, dismissed, mount, button, details;

  function sourceOwner(element) {
    const parent = element.parentElement;
    return parent?.tagName === "PICTURE" ? parent.querySelector("img") : parent;
  }

  function detect(element) {
    if (!element?.isConnected) return null;
    if (element.tagName === "SOURCE") element = sourceOwner(element);
    const tag = element?.tagName;
    const media = tag === "VIDEO" || tag === "AUDIO";
    if (media && (element.mediaKeys || protectedMedia.has(element))) return null;
    const pictureSource = tag === "IMG" && (element.currentSrc || element.src);
    const raw = pictureSource || (media && (element.currentSrc || element.src ||
      element.querySelector("source[src]")?.src)) || (tag === "A" && element.href);
    if (!raw) return null;
    let url;
    try { url = policy.direct(raw); } catch { return null; }
    if (policy.protectedPlayer(url.href) || policy.excluded(ignored, url.href) ||
        !policy.queryAllowed(url) || /\.(m3u8|mpd|ism|m4s)(?:$|\/)/i.test(url.pathname)) return null;
    const declaredType = element.getAttribute("type") || [...element.querySelectorAll("source[type]")].find(source => source.src === url.href)?.type;
    if (policy.streamType(declaredType)) return null;
    const sourceName = policy.leaf(url.pathname);
    let name;
    try { name = decodeURIComponent(element.getAttribute("download") || sourceName || url.hostname); }
    catch { name = sourceName; }
    name = policy.leaf(name).slice(0, 180) || url.hostname;
    const typed = policy.kind(name, declaredType);
    if (tag === "A" && !typed && !element.hasAttribute("download")) return null;
    const kind = tag === "IMG" ? "images" : media ? tag.toLowerCase() : typed || "files";
    const width = tag === "VIDEO" ? element.videoWidth : tag === "IMG" ? element.naturalWidth : 0;
    const height = tag === "VIDEO" ? element.videoHeight : tag === "IMG" ? element.naturalHeight : 0;
    const format = typed && /\.[a-z0-9]{2,7}$/i.test(sourceName) ? sourceName.split(".").pop().toUpperCase() : "";
    const quality = width && height ? width + " × " + height : "";
    return {element, url: url.href, kind, name, detail: [format, quality].filter(Boolean).join(" · ")};
  }
  function index(element) {
    if (!element?.matches(selector)) return;
    const key = element.tagName === "SOURCE" ? sourceOwner(element) : element;
    const item = detect(element);
    if (!item) { found.delete(key); return; }
    found.set(key, item);
    if (found.size > 240) found.delete(found.keys().next().value);
  }
  function scan(root, budget = 240) {
    if (root.matches?.(selector)) index(root);
    if (!root.querySelectorAll) return;
    for (const node of root.querySelectorAll(selector)) {
      if (budget-- <= 0) break;
      index(node);
    }
  }
  function mutations(changes) {
    for (const event of changes) {
      if (pending.size >= 64) break;
      if (event.type === "attributes") {
        if (event.target.matches(selector)) pending.add(event.target);
      } else {
        const owner = event.target.tagName === "PICTURE" ? event.target.querySelector("img") : event.target;
        if (owner?.matches?.("video,audio,img")) pending.add(owner);
        for (const node of event.addedNodes) {
          if (node.nodeType === 1) pending.add(node);
          if (pending.size >= 64) break;
        }
      }
    }
    if (pending.size && !scanTimer) scanTimer = setTimeout(() => {
      scanTimer = 0;
      for (const root of pending) scan(root, 32);
      pending.clear();
      if (current) {
        const latest = detect(current.element);
        if (!latest) hide();
        else {
          current = latest;
          details.textContent = latest.detail;
          pingPlacement();
        }
      }
    }, 100);
  }
  const observer = new MutationObserver(mutations);

  function build() {
    mount = document.createElement("div");
    mount.setAttribute("data-relay-overlay", "");
    const root = mount.attachShadow({mode: "closed"});
    const css = document.createElement("style");
    css.textContent = ":host{all:initial;position:fixed;z-index:2147483646;display:none}" +
      ".wrap{display:flex;align-items:center;max-width:calc(100vw - 16px);gap:5px;padding:5px;border-radius:12px;" +
      "background:#101b2e;color:#f6f7ff;border:1px solid #526585;box-shadow:0 6px 24px #0005;font:13px system-ui,sans-serif}" +
      "button{font:inherit;border:0;border-radius:8px;padding:6px 9px;color:inherit;cursor:pointer}button:focus-visible{outline:2px solid #a5c9ff}" +
      ".save{background:#245eda;font-weight:650}.close{background:transparent}.save:disabled{opacity:.65}small{padding:0 3px;color:#c7d6ee}";
    const bar = document.createElement("div");
    bar.className = "wrap";
    bar.addEventListener("pointerenter", () => clearTimeout(closeTimer));
    bar.addEventListener("pointerleave", leave);
    button = document.createElement("button");
    button.className = "save"; button.type = "button"; button.textContent = "↓ Save with Relay";
    details = document.createElement("small");
    details.role = "status";
    const close = document.createElement("button");
    close.className = "close"; close.type = "button"; close.textContent = "×";
    close.setAttribute("aria-label", "Dismiss Relay");
    close.onclick = event => { if (event.isTrusted) dismiss(); };
    button.onclick = async event => {
      if (!event.isTrusted || !current) return;
      const item = detect(current.element);
      if (!item) return hide();
      button.disabled = true;
      try {
        const result = await chrome.runtime.sendMessage({type: "relay.saveMedia", url: item.url});
        if (current?.url === item.url) details.textContent = result?.message || "No response from Relay.";
      } catch {
        if (current?.url === item.url) details.textContent = "Could not contact Relay.";
      } finally { button.disabled = false; }
    };
    bar.append(button, details, close);
    root.append(css, bar);
    document.documentElement.append(mount);
  }
  function place() {
    frame = 0;
    if (!current || !mount) return;
    if (!current.element.isConnected || document.fullscreenElement) return hide();
    const rect = current.element.getBoundingClientRect();
    if (rect.bottom < 0 || rect.top > innerHeight || rect.right < 0 || rect.left > innerWidth) return hide();
    const width = mount.offsetWidth, height = mount.offsetHeight;
    mount.style.left = Math.max(8, Math.min(innerWidth - width - 8, rect.right - width - 8)) + "px";
    mount.style.top = Math.max(8, Math.min(innerHeight - height - 8, rect.top + 8)) + "px";
  }
  function pingPlacement() {
    if (current && !frame) frame = requestAnimationFrame(place);
  }
  function hide() {
    if (mount) mount.style.display = "none";
    current = null;
  }
  function leave(event) {
    if (event?.relatedTarget === mount) return;
    clearTimeout(closeTimer);
    closeTimer = setTimeout(hide, 180);
  }
  function dismiss() {
    dismissed = current?.element;
    hide();
  }
  function show(event) {
    if (!enabled || document.fullscreenElement || !event.isTrusted) return;
    const element = event.target instanceof Element && event.target.closest(selector);
    if (!element || element === dismissed || element === current?.element) return;
    const item = detect(element);
    if (!item || item.kind === "files" || item.kind === "documents" || item.kind === "archives" || item.kind === "software") return;
    if (!mount?.isConnected) build();
    clearTimeout(closeTimer);
    dismissed = null;
    current = item;
    details.textContent = item.detail;
    button.disabled = false;
    mount.style.display = "block";
    place();
  }
  async function refresh() {
    const prefs = await chrome.storage.local.get(["overlay", "ignored"]);
    ignored = prefs.ignored || "";
    const on = !revoked && prefs.overlay && !policy.protectedPlayer(location.href) && !policy.excluded(ignored, location.href);
    if (enabled === !!on) {
      if (enabled) scan(document);
      return;
    }
    enabled = !!on;
    if (enabled) {
      scan(document);
      observer.observe(document.documentElement, {subtree: true, childList: true, attributes: true,
        attributeFilter: ["src", "srcset", "href", "type", "download", "poster"]});
    } else {
      observer.disconnect();
      clearTimeout(scanTimer);
      scanTimer = 0;
      pending.clear();
      found.clear();
      hide();
      mount?.remove();
    }
  }
  for (const name of ["load", "loadedmetadata", "emptied", "encrypted"]) {
    document.addEventListener(name, event => {
      if (!enabled || !event.target.matches?.("img,video,audio")) return;
      if (name === "encrypted") {
        protectedMedia.add(event.target);
        if (current?.element === event.target) hide();
      }
      index(event.target);
    }, true);
  }
  document.addEventListener("pointerover", show, {passive: true});
  document.addEventListener("focusin", show);
  document.addEventListener("pointerout", event => {
    if (event.target === current?.element && !current.element.contains(event.relatedTarget)) {
      if (dismissed === current.element) dismissed = null;
      leave(event);
    } else if (event.target === dismissed) dismissed = null;
  }, {passive: true});
  document.addEventListener("keydown", event => { if (event.key === "Escape" && current) dismiss(); });
  document.addEventListener("fullscreenchange", hide);
  window.addEventListener("scroll", pingPlacement, {passive: true, capture: true});
  window.addEventListener("resize", pingPlacement, {passive: true});
  chrome.storage.onChanged.addListener((change, area) => {
    if (area === "local" && (change.overlay || change.ignored)) {
      found.clear();
      hide();
      refresh().catch(() => {});
    }
  });
  chrome.runtime.onMessage.addListener((message, sender, reply) => {
    if (sender.id !== chrome.runtime.id) return;
    if (message.type === "relay.mediaDisable" ||
        message.type === "relay.mediaRemoved" && message.origins?.includes(policy.sitePattern(location.href))) {
      revoked = true; refresh().catch(() => {}); return;
    }
    if (message.type === "relay.mediaEnable") {
      revoked = false; refresh().catch(() => {}); return;
    }
    if (message.type !== "relay.mediaList") return;
    if (policy.protectedPlayer(location.href)) {
      reply({files: [], protectedPlayer: !!document.querySelector("video")});
      return;
    }
    if (!enabled) { reply({files: []}); return; }
    scan(document);
    const unique = new Map();
    for (const [element, item] of found) {
      if (!element.isConnected) found.delete(element);
      else if (!unique.has(item.url)) unique.set(item.url, {url: item.url, kind: item.kind, name: item.name, detail: item.detail});
    }
    reply({files: [...unique.values()]});
  });
  refresh().catch(() => {});
})();
