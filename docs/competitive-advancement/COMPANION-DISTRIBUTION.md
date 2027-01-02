# Companion integration and distribution

## Chromium validation

Use a disposable browser profile with Relay's native integration fixture. The fixture registers a unique temporary host. It checks origin authorization, late filename resolution, browser fallback, connection loss, duplicate handling, recovery after worker restart and responsive popup states.

The competitive branch adds native validation on Chrome for Testing 159.0.8154.112. The workflow pins the official Windows x64 archive's SHA-256. That archive contains an unsigned Chrome for Testing executable. Use it for tests in a disposable profile and keep production browser installation instructions unchanged. [Chrome for Testing availability](https://googlechromelabs.github.io/chrome-for-testing/)

## Store preparation

- Keep a stable extension ID and ensure each desktop installer authorizes only that ID. The existing x64/x86 and ARM64 ZIPs select different native hosts. A store listing needs an approved architecture strategy and a confirmed store ID.
- Review `nativeMessaging`, `downloads`, `storage`, `activeTab`, `scripting`, and site-specific permissions with each store. Test automatic capture while disabled, browser safety exclusions, loss of the desktop and permission revocation.
- Supply the Relay Companion privacy disclosure, unpacked installer instructions, and the matching tested desktop version. Runtime status and request IDs should carry the minimum data needed for handoff. Do not send credentials or cookies to Relay.
- Validate the store-issued package and host allowlist in a clean browser profile before requesting public approval. This branch creates development ZIPs for direct testing. Store accounts, signed packages, listings and submissions remain open.

## Firefox feasibility

Firefox native messaging uses an extension ID in `allowed_extensions`, with registration separate from Chromium's `allowed_origins`. The current capture pipeline also depends on Chromium's filename-resolution event. A Firefox adapter needs a separate consent model, an equivalent capture lifecycle, and real restart and fallback testing before distribution. [Mozilla native messaging guide](https://developer.mozilla.org/en-US/docs/Mozilla/Add-ons/WebExtensions/Native_messaging)
