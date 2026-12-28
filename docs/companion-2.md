# Relay Companion 2 release candidate

Use the matching Windows 9.2 RC setup for x64 or x86. It installs separately from Relay 9.1 Stable. Open **Relay 9.2 Release Candidate**, go to Browser integration and use **Enable & open folder** to register its native host and locate the extension. Alternatively, extract the Companion ZIP to a permanent folder. See the [RC1 migration and rollback guide](9.2.0-rc.1.md).

In Chrome open `chrome://extensions`, in Edge open `edge://extensions`, or in Brave open `brave://extensions`. Turn on **Developer mode**, select **Load unpacked**, and choose the folder containing `manifest.json`. Pin Companion and choose **Check Relay** with the development desktop running. Use a separate browser profile if you use Stable alongside this preview. Both copies have the same extension ID. To update an unpacked copy, replace its files from the new ZIP and select **Reload** on the browser’s extensions page.

## Automatic capture and fallback

Enable **Automatic capture** in the popup. Companion waits for Chromium to resolve the filename and checks the filename, MIME, size, URL and browser safety status before handoff. Software installers require a separate opt-in. To leave the next download in the browser, choose **Bypass next download** or press **Alt+Shift+D**. Use site exclusions for a permanent exception. The popup offers a separate option to start Relay during automatic capture.

**Recent handoff** and **Capture diagnostics** show the latest outcome. The diagnostic records a reason and time. Companion keeps the original browser copy recoverable when Relay accepts the handoff or the outcome is uncertain. Use **Resume in browser** in the popup to return to the original. Check Relay before manually resuming a paused original through the browser.

## Page detection

Enable **Media overlay**, then choose **Allow this site** in the popup. Hover or focus an eligible item to see **Save with Relay**. The popup lists detected resources for the active page with filtering and batch selection. Revoke access in the popup or browser settings. Escape dismisses the overlay, and it stays hidden in fullscreen.

Companion detects direct image, audio, video and attachment links on approved sites. It can indicate that a video player is present while leaving protected or unsupported playback alone. Page detection uses browser document metadata. Stream extraction, intercepted network traffic and downloads requiring browser credentials are outside this preview. Companion sends no cookies or browser authentication headers.

## Implementation reference

### Dev 3 handoff and media interfaces

Companion labels new native download requests with protocol `"2"`. The host rejects unknown protocol versions before queue insertion. Existing version-2 callers can omit the field. The desktop flushes the new queue record to disk and atomically publishes it before returning the receipt. The browser retains its recoverable copy during uncertain delivery. Enable **Binary data** to capture extensionless octet-stream data and formats such as GGUF, safetensors and Parquet. Software has a separate preference.

For a browser capture with a known byte length, the desktop checks Hyperion's transfer plan against the browser's observation before approving the first block. A mismatch stops the job and preserves the original browser copy.

The direct-resource resolver accepts an observed URL, declared media type and site exclusions. It returns an eligible HTTP(S) URL or no result. The page detector supplies the displayed filename, media kind and any observed dimensions. Both popup scanning and overlay dispatch use the resolver. A selected file enters the existing desktop queue through the native bridge. Existing range negotiation and checkpoint validation stay with the transfer engine.

### Dev 4 media engine

On an approved site, hover a direct audio or video player. A format selector appears when the element offers multiple eligible sources. Each format is a separate choice in the popup for batch selection. The resolver reports the selected URL, filename, format and observed playback dimensions. Unknown dimensions and sizes are left empty. Discovery makes no extra requests for metadata. Manual media transfers use the persistent capture queue and its existing progress, pause, retry and integrity checks. The original site controls remain available. On YouTube, the popup can open YouTube Studio for the owner to download their own uploads.

**Optional audio inspection.** Enable **Read PCM WAV details after download** and save a direct WAV through the overlay or page list. The queue reads bounded RIFF headers from the staged file and records sample rate, channel count, bit depth and duration in the download history. The original file is preserved. This built-in step works on x86 and x64 without a codec installation.

For an additional decoded-audio SHA-256 check on 64-bit Windows, obtain the **9.1 essentials ZIP** from the [FFmpeg Windows build distributor](https://github.com/GyanD/codexffmpeg/releases/tag/9.1). Compare the ZIP's SHA-256 with `b9bbbb3acece000cbeec994f856649354e52c773807841e78908374b24d658fd`. Keep the upstream license and notices. Put only its static `bin/ffmpeg.exe` in `%LOCALAPPDATA%\RelayCompanion92RC\Tools\ffmpeg-9.1\`. Relay verifies the executable against `ed8f66cb877087a96f5bbb40a2944f0e764f2ad8870d5cb647360d912e62bc07` before each invocation. The child reads the local PCM WAV through stdin, accepts only the pipe protocol and writes its digest to stdout. Pause or cancellation stops the decoder. A failed check withholds publication. Correct the dependency and retry. Remove the optional executable to return to header inspection.

The tested Windows archive includes the GPLv3 license. Relay distributes neither the third-party executable nor its archive. External-tool acquisition and upgrades are manual. yt-dlp was evaluated for site-specific resolution. The direct-source workflow needs no extractor, account credentials or player scripts, so yt-dlp is not loaded. Transcoding and stream extraction remain outside this build.

### Dev 5 embedded media

On an approved site, Companion discovers direct resources in same-origin frames and can show its overlay inside those frames. The page list deduplicates resources across frames. Search accepts the filename, hostname and known format or resolution. Selection is preserved by URL when discovery refreshes. YouTube embeds can show the Studio link for the user's own uploads. Cross-origin player playback remains controlled by its publisher.

The size hint is used only for complete responses with equal encoded and decoded sizes. Hyperion continues to split eligible direct files into validated HTTP ranges and reuse existing checkpoints. HLS and DASH manifests remain excluded. The optional checksum-pinned FFmpeg path still verifies local PCM output after download.

### Dev 6 capture latency

Automatic capture submits the descriptor immediately after pausing and revalidating the browser copy. The native host already checks desktop availability. If it explicitly reports that it did not deliver the request and startup is enabled, Companion opens Relay, revalidates the copy and retries with the same request ID. A lost or ambiguous reply leaves the original recoverable and never triggers a second submission. The queue still flushes its acceptance to disk before responding.

The native benchmark alternates status-plus-capture and capture-only against the same isolated Windows native host and persisted queue. The transfer benchmark uses a 64 MiB loopback file, four connections, immediate acknowledgments and checksum verification. The first worker message measures startup to observable progress, including any setup before that message.

Median native handoff time across ten measured pairs was 1,761 → 899 ms in Brave with the x64 native host and 1,587 → 885 ms in Chromium with the x86 native host. The test covers validation and persisted queue acceptance. It excludes browser download event timing and desktop launch. The x64 worker control used the same executable for both five-sample groups. Medians were 29.8 and 25.6 MiB/s, 670 and 785 ms to the first message, 2.61 and 2.47 CPU seconds, and 42.13 and 42.29 MiB peak working set. These differences are baseline variation.

Dev 6 leaves the Hyperion worker and its checkpoint format intact. The existing queue tracks byte ranges within one verified representation. HLS or DASH would need a bounded manifest resolver, a durable segment ledger and a separately verified assembly step. Sending a manifest directly to FFmpeg would let the decoder choose and fetch URLs outside Relay's transfer checks. Manifest capture stays disabled. Direct media, HTTP ranges and local PCM verification remain available.

### Dev 7 live transfers

Install the matching desktop build and reload the unpacked Companion. If the popup shows **Setup needed**, open **Browser integration → Enable & open folder** in Relay Desktop to repair the host registration and replace the bundled extension files. Reload the extension from your browser's extensions page, then select **Check connection**.

The most recent accepted transfer shows live bytes, progress, speed and state while the popup is visible. Relay authorizes transfer controls for the exact request ID shared at acceptance. The native host sends no download URL or local file path in the live status. Pause preserves checkpoints. Resume continues the Relay job. Cancel confirms before discarding Relay's partial files and preserves any browser copy. To switch back to the browser without discarding Relay's saved data, use **Resume in browser**. Older compatible desktop versions still accept handoffs and omit live controls.

The Dev 3 reference review used [Prism revision 849ec12](https://github.com/FortoGraphy/prism-download-manager/tree/849ec124a7446867b5a786fd44fc3786b10431ce). Its extension observes Chromium filename events, its native host separates framing from IPC, and its processing code lives outside the browser. Relay keeps its own direct-resource policy, UI and recovery contract.

The design review covered Chromium filename events, optional page detection, native-host boundaries and browser integration tests in a public project. Relay implements these workflows within its own browser and desktop code. [Extension architecture](https://github.com/FortoGraphy/prism-download-manager/tree/main/extension) · [Native host architecture](https://github.com/FortoGraphy/prism-download-manager/tree/main/crates/prism-native-host)
