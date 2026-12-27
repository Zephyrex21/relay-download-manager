# Relay Companion 2 development preview

Use the matching Windows development setup for x64 or x86. It installs separately from Relay 9.1 Stable. Open Relay Companion 2 Dev, go to Browser integration and use **Enable & open folder** to register its native host and locate the extension. Alternatively, extract the Companion ZIP to a permanent folder.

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

Future resolvers may return multiple explicitly available formats for a user to select. Each choice must carry its own authorized direct URL and pass the same validation. Player detection alone supplies no download URL. A future optional FFmpeg stage would consume a verified local input after transfer and publish a separate output. No FFmpeg integration or player-specific extraction ships in Dev 3.

The Dev 3 reference review used [Prism revision 849ec12](https://github.com/FortoGraphy/prism-download-manager/tree/849ec124a7446867b5a786fd44fc3786b10431ce). Its extension observes Chromium filename events, its native host separates framing from IPC, and its processing code lives outside the browser. Relay keeps its own direct-resource policy, UI and recovery contract.

The design review covered Chromium filename events, optional page detection, native-host boundaries and browser integration tests in a public project. Relay implements these workflows within its own browser and desktop code. [Extension architecture](https://github.com/FortoGraphy/prism-download-manager/tree/main/extension) · [Native host architecture](https://github.com/FortoGraphy/prism-download-manager/tree/main/crates/prism-native-host)
