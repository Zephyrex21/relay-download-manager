# Relay 8.0 verification

The release is a local unsigned x64 build. Tests used temporary libraries and folders. No personal queue or live installation was modified.

## Passed

| Area | Coverage |
|---|---|
| Home | Rendered empty, active, completed, narrow, dark and card views. Checked combined category and queue filtering, selection commands, counts, overview collapse and restore, search, sorting, archive and recovery. Parsed 98 icon keys including aliases. Checked the menu template and selection indicator. |
| Settings | Visited all 19 pages at two sizes, including a 919 × 574 dialog. Checked the creator profile target and enabled button, guide, search, invalid values, theme and accent selection, layout, persistence and custom categories. |
| Guide | Opened 33 topics, loaded each illustration and checked search, empty results, 3× zoom and a link into Downloads settings. |
| Dialogs | Tested queue day presets, numbered link endpoints and the 500-link boundary, archive search and reset, link inspection and pause in transfer details. Rendered browser setup, properties, category editor and mini monitor. |
| Scrolling | Checked hidden idle state, two-unit grips, wide hit areas and scrolling to both ends vertically and horizontally. |
| Transfer engine | Tested ranges, adaptive scheduling, single streams, pause and resume, interruptions, changed files, rejected ranges, unknown length, redirects, empty files, error handling, timestamps, proxy and anonymous FTP. Verified a public HTTPS file from the release engine against a separate download. |
| Limits and scheduling | Checked global, queue and file caps, daily and overnight windows, priority, concurrency, holding, disk reserve, scheduled starts and restart behavior. |
| Files | Checked missing-file detection, relinking by size and digest, withheld checksum failures, internet zone marking, extension matching, repeated transfers and preservation of originals. All six filename and editing regression checks passed. |
| Data | Checked history restoration, statistics date boundaries, limiter memory, diagnostics ZIP, link and preference round trips, malformed preferences, batch expansion, duplicates and public repository path validation. |
| Browser extension | Ran popup tests in two temporary browser profiles with simulated extension APIs. Tested rule persistence, exclusions, file filtering, selection, message fallback, a local named pipe and rejection of local file URLs. |
| Upgrade | Used actual 4.0, 5.0, 5.1, 6.0 and 7.0 executables to create isolated libraries. Rendered the 8.0 release and verified a queue, note, color and saved partial bytes after reload. |
| Setup | Tested clean install and upgrades from nine builds spanning 1.0 to 7.0. Repeated installation, checked the payload, shortcuts and uninstall registration, then tested removal with temporary registry keys and folders. |

## Limits

The interface suite uses a separate build with test hooks. Release migration, regression and HTTPS tests use the packaged app. The tests do not cover every click or machine. Physical pointer dragging, live browser capture, actual antivirus execution, audible playback, notification delivery, tray interaction, clipboard, file pickers, opening the profile in a browser and all display scales remain unverified.

## Build identifiers

The 13,307,392-byte installer includes the 13,236,736-byte application with its offline illustrations.

- Relay-Setup.exe SHA-256  D5856490C5E86010F059EAE9DD6B9D022B2069770F728B3B757C84032D4B23E3
- Relay.exe SHA-256  88EA82A30A4AD62594B3418194093487992E474A46EEC141C68C00B76DC853B2
