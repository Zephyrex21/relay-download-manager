# Relay Companion direct distribution checklist

Relay Companion is distributed through the [Relay website](https://relay-download-manager.vercel.app/#companion), [GitHub Releases](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v9.1.0-rc.1), and the extension bundled with the matching Relay Desktop setup.

## Package and identity

- Publish the matching x64 and x86 Windows setups, the unpacked Companion ZIP, and SHA-256 checksums covering all public assets.
- Use **Relay-Companion-9.1.0-rc.1.zip** to install the current preview manually. The earlier CI-only **-Store.zip** was prepared with the fixed key removed. It is not a supported installation package and must stay out of public downloads.
- Keep the unpacked package's fixed extension identity. The matching desktop registers the exact allowed extension origin in its per-user native messaging manifest. Keep that allowlist intact and test that unrelated origins are rejected when messaging or packaging changes.
- Keep [manual install, pairing, and update instructions](9.1.0-dev.1.md) and the [public privacy disclosure](https://relay-download-manager.vercel.app/companion-privacy.html) available alongside downloads.

## Permissions

| Permission | Use |
| --- | --- |
| nativeMessaging | Sends selected or eligible download URLs and request IDs to the local desktop host. Receives handoff and completion status. |
| downloads | Checks download metadata and pauses or resumes browser copies involved in handoff. |
| storage | Saves capture preferences locally and retains recent receipts and browser-copy details for the browser session. |
| contextMenus | Adds a user-invoked action for sending a direct link. |
| activeTab and scripting | Scans the current page for direct links when the user selects Find files on this page. |

## Release gates

- [x] Preview CI, x64 and x86 packages, public direct downloads, and verified SHA-256 manifest.
- [x] Installation, update, fallback, and privacy documentation for Chrome, Edge, and Brave.
- [ ] Sign and timestamp both stable Windows installers and verify the signatures.
- [ ] Validate [stable migration and rollback](9.1.0.md) from Relay 9.0.0 and the isolated 9.1 preview on both architectures. Cover settings, queues, partial files and library recovery.
- [ ] Obtain stable approval before changing the default release or production download buttons.

[Relay 9.0.0](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v9.0.0) remains the latest stable release.
