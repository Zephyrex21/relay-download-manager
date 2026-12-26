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

## Before approving the candidate

- [x] Provide Win64 and Win32 setups, an unpacked extension ZIP, and a checksum manifest.
- [x] Prepare a separate Manifest V3 upload ZIP with store icon sizes and the unpacked development key omitted.
- [x] Document the local desktop dependency, permission use, fallback, and Windows installation.
- [ ] Confirm the candidate's Windows CI is green and review the PR before merging.
- [ ] Approve release signing and distribution. The candidate Windows setups are unsigned.
- [ ] Confirm the store-assigned IDs per target store, add only those exact origins to the desktop manifest, and smoke-test each store-built extension with the matching installer. The current desktop host trusts the fixed unpacked ID.
- [ ] Publish the privacy disclosure at a public URL, confirm support details and marketplace disclosures, and capture current listing screenshots before store submission.

The store ZIP is for upload preparation. For local handoff tests, use the ZIP with the fixed unpacked ID.
