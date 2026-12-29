globalThis.RelayPolicy = (() => {
  const formats = {
    documents: /\.(pdf|csv|epub|txt|rtf|docx?|xlsx?|pptx?|odt|ods|odp|odg|md|tsv|azw3|mobi)$/i,
    archives: /\.(zip|7z|rar|tar|gz|tgz|bz2|xz|iso|zst|lz4|cab|tbz2|txz)$/i,
    video: /\.(mp4|mkv|mov|webm|avi|m4v|ogv|mpeg|mpg)$/i,
    audio: /\.(mp3|flac|wav|m4a|aac|ogg|opus|oga|aiff?|alac)$/i,
    images: /\.(png|jpe?g|webp|gif|avif|bmp|tiff?|heic|heif|ico|jxl|svg)$/i,
    software: /\.(exe|msi|msp|msix(?:bundle)?|appx(?:bundle)?|dmg|pkg|deb|rpm)$/i
  };
  const queryRules = {
    id: /^\d{1,12}$/, download: /^(1|true|yes)$/i, raw: /^(1|true)$/i,
    attachment: /^(1|true)$/i, format: /^(pdf|zip|png|jpe?g|webp|mp4|webm|mp3|wav|csv)$/i,
    width: /^\d{1,5}$/, height: /^\d{1,5}$/, v: /^\d{1,12}$/, version: /^\d{1,5}(\.\d{1,5}){0,3}$/
  };
  function queryAllowed(u) {
    if (!u.search) return true;
    if (u.search.slice(1).split("&").some(part => !part.includes("="))) return false;
    const seen = new Set();
    for (const [key, value] of u.searchParams) {
      if (!Object.hasOwn(queryRules, key) || seen.has(key) || !queryRules[key].test(value)) return false;
      seen.add(key);
    }
    return seen.size > 0;
  }
  function direct(raw) {
    const u = new URL(raw);
    if (!["http:", "https:"].includes(u.protocol) || u.username || u.password || u.href.length > 8192)
      throw Error("Unsupported URL");
    u.hash = "";
    return u;
  }
  const host = u => u.hostname.toLowerCase().replace(/\.$/, "");
  function excluded(ignored, ...urls) {
    const rules = String(ignored || "").toLowerCase().split(/[\s,]+/).filter(Boolean);
    return urls.some(raw => {
      try {
        const name = host(direct(raw));
        return rules.some(rule => name === rule || name.endsWith("." + rule));
      } catch { return false; }
    });
  }
  function sitePattern(raw) {
    const u = direct(raw);
    return u.protocol + "//" + u.hostname + "/*";
  }
  function protectedPlayer(raw) {
    try { return excluded("youtube.com youtu.be youtube-nocookie.com googlevideo.com", raw); }
    catch { return true; }
  }
  const streamType = type => /^(?:application\/(?:dash\+xml|(?:vnd\.apple\.|x-)mpegurl)|audio\/(?:x-)?mpegurl)(?:\s*;|$)/i.test(type || "");
  function kind(name, mime = "") {
    mime = mime.toLowerCase().split(";")[0].trim();
    // A dangerous filename must not be reclassified by a misleading MIME type.
    for (const [group, pattern] of Object.entries(formats)) if (pattern.test(name)) return group;
    if (/^image\/(?:avif|bmp|gif|heic|jpeg|png|svg\+xml|tiff|webp)$/.test(mime)) return "images";
    if (/^video\/(?:mp4|webm|quicktime|x-matroska|x-msvideo|mpeg|ogg)$/.test(mime)) return "video";
    if (/^audio\/(?:mpeg|mp4|aac|flac|ogg|opus|oga|aiff?|alac|wav|x-wav|webm)$/.test(mime)) return "audio";
    if (/^(?:application\/(?:pdf|epub\+zip|rtf|msword|vnd\.ms-(?:excel|powerpoint))|text\/(?:plain|csv|tab-separated-values|rtf))$/.test(mime) ||
        /^application\/vnd\.openxmlformats-officedocument\.(?:wordprocessingml\.document|spreadsheetml\.sheet|presentationml\.presentation)$/.test(mime) ||
        /^application\/vnd\.oasis\.opendocument\.(?:text|spreadsheet|presentation)$/.test(mime)) return "documents";
    if (/^application\/(?:zip|x-zip-compressed|gzip|x-gzip|x-bzip2|x-xz|zstd|x-7z-compressed|x-rar-compressed|vnd\.rar|x-tar)$/.test(mime)) return "archives";
    return null;
  }
  const leaf = name => String(name || "").split(/[\\/]/).pop();
  // Only an observed, direct resource can become a format choice.
  function directResource(raw, type, ignored) {
    let url;
    try { url = direct(raw); } catch { return null; }
    if (protectedPlayer(url.href) || excluded(ignored, url.href) || !queryAllowed(url) ||
        streamType(type) || /\.(m3u8|mpd|ism|m4s)(?:$|\/)/i.test(url.pathname)) return null;
    return url;
  }
  function streamSource(raw, page, ignored) {
    let url, origin;
    try { url=direct(raw); origin=direct(page); } catch { return null; }
    const local=["127.0.0.1","localhost","[::1]"].includes(url.hostname);
    if (url.origin!==origin.origin || url.protocol!=="https:" && !local || url.search ||
        protectedPlayer(page) || excluded(ignored,page,url.href) ||
        !/\.(m3u8|mpd)$/i.test(url.pathname)) return null;
    return url;
  }
  function classify(item, settings) {
    if (item.danger !== "safe") return {reason: "Browser safety check"};
    let first, last;
    try { first = direct(item.url); last = direct(item.finalUrl || item.url); }
    catch { return {reason: "Unsupported link"}; }
    if (!queryAllowed(first) || !queryAllowed(last)) return {reason: "Private or unsupported link parameters"};
    if ((first.protocol === "https:" && last.protocol !== "https:") ||
        (host(first) !== host(last) && (!publicHost(host(first)) || !publicHost(host(last)) ||
          first.protocol !== "https:" || last.protocol !== "https:")))
      return {reason: "Redirect needs the browser"};
    if (excluded(settings.ignored, first.href, last.href, item.referrer)) return {reason: "Excluded site"};
    if (streamType(item.mime) || /^(?:text\/html|application\/(?:xhtml\+xml|json))\b/i.test(item.mime || ""))
      return {reason: "Page response or unsupported media"};
    const filename = leaf(item.filename);
    if (!filename || filename.endsWith(".crdownload")) return {reason: "Waiting for browser filename", wait: true};
    let path = last.pathname;
    try { path = decodeURIComponent(path); } catch {}
    const urlLeaf = leaf(path);
    if (/\.(?:js|jse|cmd|bat|com|scr|vbs|vbe|wsf|ps1|hta|lnk|url|reg|html?)$/i.test(filename) ||
        [filename, urlLeaf].some(name => /\.(?:m3u8|mpd|ism|m4s)$/i.test(name)))
      return {reason: "Unsupported download type"};
    const binaryMime = /^application\/octet-stream(?:\s*;|$)/i.test(item.mime || "");
    const binaryName = name => !name.includes(".") || /\.(?:bin|dat|safetensors|gguf|onnx|parquet|arrow|sqlite3?)$/i.test(name);
    const installer = formats.software.test(filename) || formats.software.test(urlLeaf);
    const actualKind = (installer ? "software" : kind(filename, item.mime) || kind(urlLeaf)) ||
      (binaryMime && binaryName(filename) && binaryName(urlLeaf) ? "binary" : null);
    if (actualKind === "binary" && settings.groups?.binary !== true)
      return {reason: "Binary data capture requires opt-in"};
    const group = actualKind === "audio" || actualKind === "video" ? "media" : actualKind;
    // Chromium may expose MIME or basename only during filename resolution.
    if (!group) return {reason: "Unknown download type", wait: true};
    if (settings.groups?.[group] === false) return {reason: "File category excluded"};
    if (group === "software" && (last.protocol !== "https:" || settings.groups?.software !== true ||
        !/^application\/(?:octet-stream|vnd\.microsoft\.portable-executable|x-(?:msdownload|msi|msdos-program|apple-diskimage|newton-compatible-pkg|debian-package|rpm)|vnd\.(?:ms-appx(?:\.bundle)?|debian\.binary-package|rpm))(?:\s*;|$)/i.test(item.mime || "")))
      return {reason: "Installer capture requires opt-in and a safe HTTPS response"};
    const size = Number.isSafeInteger(item.totalBytes) && item.totalBytes >= 0 ? item.totalBytes : null;
    if (Number(settings.minKB) > 0 && (size === null || size < settings.minKB * 1024))
      return {reason: "Below minimum size or size unavailable", wait: size === null};
    const name = filename && !/[<>:"|?*\u0000-\u001f]/.test(filename) && filename.length <= 255 &&
      filename !== "." && filename !== ".." && !/^[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/i.test(filename) ? filename : null;
    return {url: last.href, name, size};
  }
  function publicHost(name) {
    // IP literals and local names are never a cross-host automatic redirect.
    return /[a-z]\.[a-z]/i.test(name) && !name.endsWith(".local") && !name.endsWith(".localhost") &&
      !name.endsWith(".internal") && !name.endsWith(".lan") && !name.endsWith(".home");
  }
  return {direct,directResource,queryAllowed,excluded,sitePattern,protectedPlayer,streamType,streamSource,kind,leaf,classify};
})();
