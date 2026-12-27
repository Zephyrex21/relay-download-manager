# Relay Companion direct distribution checklist

Relay Companion is distributed through the [Relay website](https://relay-download-manager.vercel.app/#companion), [GitHub Releases](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v9.1.0), and the extension bundled with the matching Relay Desktop setup.

## Package and identity

- Publish the matching x64 and x86 Windows setups, the unpacked Companion ZIP, and SHA-256 checksums covering all public assets.
- Use **Relay-Companion-9.1.0.zip** to install Companion manually. The earlier CI-only **-Store.zip** was prepared with the fixed key removed. It is not a supported installation package and must stay out of public downloads.
- Keep the unpacked package's fixed extension identity. The matching desktop registers the exact allowed extension origin in its per-user native messaging manifest. Keep that allowlist intact and test that unrelated origins are rejected when messaging or packaging changes.
- Keep [manual install, pairing, and update instructions](9.1.0.md#install-and-pair-companion) and the [public privacy disclosure](https://relay-download-manager.vercel.app/companion-privacy.html) available alongside downloads.

## Permissions

| Permission | Use |
| --- | --- |
| nativeMessaging | Sends selected or eligible download URLs and request IDs to the local desktop host. Receives handoff and completion status. |
| downloads | Checks download metadata and pauses or resumes browser copies involved in handoff. |
| storage | Saves capture preferences locally and retains recent receipts and browser-copy details for the browser session. |
| contextMenus | Adds a user-invoked action for sending a direct link. |
| activeTab and scripting | Scans the current page for direct links when the user selects Find files on this page. |

## Release gates

- [x] [Stable candidate CI](https://github.com/Zephyrex21/relay-download-manager/actions/runs/52065451225), x64 and x86 packages, public direct downloads, and verified SHA-256 manifest.
- [x] Installation, update, fallback, and privacy documentation for Chrome, Edge, and Brave.
- [x] Approved unsigned Windows distribution for 9.1.0. Signing and timestamping are deferred until a trusted certificate is available.
- [x] Validate [stable migration and rollback](9.1.0.md) from Relay 9.0.0 and the isolated 9.1 preview on both architectures. Cover settings, queues, partial files and library recovery.
- [x] Stable distribution approved.

[Relay 9.1.0](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v9.1.0) is the latest stable release. [Relay 9.0.0](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v9.0.0) and [9.1 RC 1](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v9.1.0-rc.1) remain available for rollback.
