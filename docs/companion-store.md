# Relay Companion store listing and release checklist

## Listing

**Name** · Relay Companion

**Category** · Productivity

**Short description** · Send eligible browser downloads to Relay Desktop for Windows and keep a browser copy available for recovery.

**Description** · Use Relay Companion to send direct links to Relay Desktop on Windows. Enable optional automatic capture for eligible downloads, choose file types, and exclude sites. Check handoffs in the toolbar and switch recoverable downloads back to the browser when needed. Requires a compatible Relay Desktop installation and its per-user native messaging host.

**Support** · [GitHub issues](https://github.com/Zephyrex21/relay-download-manager/issues)

## Permission justifications and privacy disclosure

| Permission | Use |
| --- | --- |
| nativeMessaging | Sends explicit or eligible download URLs and request IDs to the locally registered Relay Desktop host. Receives handoff and completion status. |
| downloads | Checks download metadata and pauses or resumes browser copies involved in the optional handoff. |
| storage | Saves capture preferences locally and keeps recent receipts and browser-copy details in browser session storage. |
| contextMenus | Adds a user-invoked action for sending a direct link. |
| activeTab and scripting | Search the current page for direct links when the user selects Find files on this page. |

Companion uses browser download metadata and, on request, links from the active page. Selected URLs go to Relay Desktop on the same computer. Relay Desktop stores jobs in its local download library. Companion can display file names, a destination folder name and transfer status during the browser session. It sends neither cookies nor authorization headers, and requires no Relay account or remote Relay service. Removing the extension clears its settings and session data. Desktop download history is managed in Relay Desktop.

## Submission instructions

1. Use the CI-built **Relay-Companion-9.1.0-rc.1-Store.zip** from the validated main [workflow artifact](https://github.com/Zephyrex21/relay-download-manager/actions/runs/51986768742). The upload ZIP omits the development key. The public preview ZIP has a fixed ID for local testing.
2. In the relevant publisher dashboard, create an extension listing or restricted draft. Add the copy and permission justifications above, current screenshots, and the [public privacy disclosure](https://relay-download-manager.vercel.app/companion-privacy.html). Describe the required Windows installation and supply reviewer setup instructions and a signed installer when available.
3. Record the exact ID assigned by each store and authorize only those origins in the desktop native messaging registration. The preview host currently trusts the fixed unpacked ID. Test capture, duplicate handling and browser fallback with each store-built extension and its matching desktop setup before submission.

## Release gates

- [x] Validated main CI, separate x64/x86 preview setups, unpacked extension, and SHA-256 manifest.
- [x] A separate Manifest V3 upload package with the development key omitted.
- [ ] Store-assigned IDs, corresponding native messaging authorization, store-built smoke tests, and marketplace review.
- [ ] Windows signing, timestamp verification, and approval for stable distribution.
- [ ] Stable upgrade and rollback checks. Validate library, settings, queues, and partial downloads from Relay 9.0.0 and from the isolated RC profile on both architectures. Define how preview data is carried forward before enabling any migration.

No extension has been submitted to a browser store.
