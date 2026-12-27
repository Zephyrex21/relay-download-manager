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

The design review covered Chromium filename events, optional page detection, native-host boundaries and browser integration tests in a public project. Relay implements these workflows within its own browser and desktop code. [Extension architecture](https://github.com/FortoGraphy/prism-download-manager/tree/main/extension) · [Native host architecture](https://github.com/FortoGraphy/prism-download-manager/tree/main/crates/prism-native-host)
