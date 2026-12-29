// Read only the formats explicitly offered by this HTML media element.
globalThis.RelayMedia = {
  size(element, url) {
    // A range response, cache placeholder or opaque response cannot expose full size.
    const timing=element.ownerDocument.defaultView?.performance.getEntriesByName(url,"resource").at(-1);
    return timing?.responseStatus===200 && timing.responseEnd>0 && timing.encodedBodySize>0 &&
      timing.encodedBodySize===timing.decodedBodySize ? timing.encodedBodySize : null;
  },
  sizeLabel(size) {
    return size ? size >= 1048576 ? (size/1048576).toFixed(1)+" MiB" : (size/1024).toFixed(1)+" KiB" : "";
  },
  formats(element, primary, ignored) {
    if (element.mediaKeys || RelayPolicy.protectedPlayer(element.ownerDocument.URL)) return [];
    const options = new Map();
    const sources = element.querySelectorAll(":scope > source[src]");
    const add = (raw, mime) => {
      const url = RelayPolicy.directResource(raw, mime, ignored);
      if (!url || options.has(url.href) || options.size >= 32) return;
      const active = element.currentSrc === url.href;
      const width = active && element.videoWidth || null;
      const height = active && element.videoHeight || null;
      let name = RelayPolicy.leaf(url.pathname);
      try { name = RelayPolicy.leaf(decodeURIComponent(name)); } catch {}
      name = name.slice(0,180) || "download";
      const format = mime?.split(";")[0] || (/\.([a-z0-9]{2,5})$/i.exec(name)?.[1] || "").toUpperCase();
      const size = this.size(element,url.href);
      const detail = [format, width && height && width+" × "+height, this.sizeLabel(size), name].filter(Boolean).join(" · ");
      options.set(url.href,{url:url.href,name,format,width,height,size,detail});
    };
    add(primary.href,[...sources].find(s=>s.src===primary.href)?.type);
    for (const source of sources) add(source.src,source.type);
    return [...options.values()];
  }
};
