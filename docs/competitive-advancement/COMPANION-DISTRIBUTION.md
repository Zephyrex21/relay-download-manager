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

## Recovery after a link expires

Open the failed or paused job's recovery dialog and paste a fresh authorized URL in **Replacement link**. Standard can check and resume against saved state when its source-verification requirements are met. With a saved expected SHA-256 it checks the assembled result before publishing. For a Hyperion job with a different URL, select **Start separate copy**. The new copy starts from zero and the original checkpoint stays on disk. Retrying the original Hyperion URL still verifies saved pieces. An automatic refresh would need a supported provider or an explicit fresh URL and an identity-verification design before it could reuse partial data.

Store readiness also needs a maintainer decision about distribution. A store-issued ID must be tested with its matching native host authorization across x64, x86 and ARM64 before a package can be considered usable. Keep the existing direct package and identity available for rollback.

Pass 3 checked both verified development ZIPs. Their MV3 background worker and popup were present, and their public key derived the same Chromium origin as the desktop allowlist. This verifies the direct package identity. Store-assigned identity and native handoff still require an authorized store package.
