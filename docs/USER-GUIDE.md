# Relay 8.0

Created by [Zephyrex21](https://github.com/Zephyrex21)

## Install or update

Close Relay, including the tray icon if enabled. Run **Relay-Setup.exe**, choose Install or Update, then Open Relay. Installation is per user on x64 systems. The installer supports the original 1.0, 1.1, 2.0, 3.0, 4.0, 5.0, 5.1, 6.0 and 7.0 builds. Keep your library and download folders in place. For standalone use, run **Relay.exe**. Both builds are unsigned and use the same local library.

## New in 8.0

Choose Guide or press F1 for 33 illustrated topics. Inside Settings, F1 opens the current page’s instructions without closing your edits. From Downloads, search the guide by task and use Open settings to jump directly to a topic. Click an illustration to enlarge it, choose a magnification and drag to pan. Esc closes the image. The illustrations use sample files and example addresses. They are stored in the app and work offline.

The download, queue, archive, browser and transfer windows now share a theme, header, scrolling area and action bar. Settings uses consistent section headings, and file, queue, speed and column menus follow the chosen colors. Copy file path is available from a completed file’s menu.

## Home

- **Downloads** clears filters and selection. Search by filename, source or notes with Ctrl+K. Choose a file category and a queue together, then use a status tab. Missing identifies completed files Relay can no longer find. From the row menu, locate a moved file or download it again.
- **Live speed** opens preset limits. Ctrl+L toggles the remembered rate. A scheduled rate overrides the global rate during its time window. File and queue limits still apply. The peak measures this session.
- **Transfer totals** cover the current library. Click a colored status row to filter the list. Click the ring to open Statistics. The storage card opens the default download folder. The activity button hides or restores the overview.
- **Add download** accepts direct HTTP, HTTPS and anonymous FTP links. FTP is unencrypted and starts over on resume. Use Check link to inspect a web download. Choose a queue, start paused or specify a future local start time. Keep Relay running for schedules.
- **Batch** previews the count and first and last URLs as you type a numbered pattern. Use Ctrl+I for a link list. Review links before starting. Each batch accepts up to 500 links.
- **Queues** controls concurrent transfers, weekly windows, holds and per-queue speed caps. Choosing Every day, Weekdays or Weekends enables the weekly window and sets the days. Check the start and end times, then save the queue. Choose the default under Downloads in Settings. The global and per-site limits also apply.
- **Statistics** includes completed transfers in the current and archived libraries. Older entries without completion dates count toward all-time totals and rankings only.
- **Archive** retains completed transfer details. Search by name, site or note to see matching counts and total size. Restoring a record returns it to the library. Forget removes its record and leaves the downloaded file alone.

## Work with files

Click a filename for details. Click a row to pin its file map. On shorter screens the map stays hidden until pinned. Compact mode also hides the map. Select files with checkboxes or Ctrl-click to reveal group actions. Press Space to pause or resume, Ctrl+C to copy links, or F2 for details of one selection.

Use the grid button to switch views. The columns button controls secondary details. Narrow windows prioritize filename and progress. Scrollbars appear as thin lines when the pointer is over a pane, with a wider drag target. High contrast keeps the system style.

## Preferences

Press Ctrl+, to open Settings. Search for a label or use the setup guide. Save changes applies the page settings. Separate queue, category and browser dialogs save their own changes.

- Appearance includes three theme modes, seven named accents and a custom color. New libraries start in Ocean. Existing libraries keep their chosen accent.
- Categories route files by extension. The first match wins. Removing a category leaves its files in place.
- Connections can use up to 32 ranges per file when supported. Set an overall request limit, response and read timeouts, retries, disk reserve or server timestamps. Some servers only allow a single stream.
- Browser integration is optional. Use Set up to enable the helper and locate the extension folder. In a compatible browser, open the extensions page and load the unpacked folder. Reload after updating. Configure file groups, exclusions and size rules in the popup. Automatic capture keeps a paused browser copy as fallback. Login cookies stay in the browser.
- Repository files accepts a public HTTPS repository address ending in owner/model and a relative file path. The repository must support resolve/main. For other formats, paste a direct file URL into Add download.
- Security & antivirus can request a system scan before publication. Enter an expected SHA-256 in a paused transfer’s properties to verify its contents. A failed check withholds the file.
- Advanced exports preferences, a link list or a diagnostics ZIP. Full download URLs may include private query strings. Keep exports private. Import accepts up to 500 links and 2 MB per file, skips duplicates and adds paused transfers. It does not restore partial bytes. Diagnostics excludes paths, names and URLs.
- About Relay links to the creator profile. Ctrl+Shift+M opens the mini monitor.

## Compatibility

Relay 8 runs independently on x64 Windows with .NET Framework 4.8. The former companion application, its separate library, automation controls and specialized stream and torrent commands are excluded from this release. Older application files and personal data are left alone. The current app handles direct media files like other direct downloads.

## Building

Run `build.ps1` from this directory. The build embeds the 33 PNG files in Guide and the browser extension files in Relay.exe. The setup program includes this exact executable. To refresh help images after interface changes, run `python tests/run.py --ui --visual --guide 3` with an interactive desktop available, inspect the sample captures, then rebuild. Run `python tests/run.py --ui` to test the engine and desktop with the updated guide.
