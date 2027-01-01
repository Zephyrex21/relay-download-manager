# Relay Flux visual identity

The Relay Flux mark uses a white download arrow, a slate orbit and a cyan accent on a midnight plate. Keep the original geometry and transparent corners at all sizes.

## Assets

- [SVG master](../website/assets/relay.svg) for the website, favicon, README and release dialogs.
- `app/Surface.cs` mirrors the SVG in WPF for the desktop and its window icon.
- `app/Relay.ico` provides Windows executable, installer, uninstall entry, taskbar, tray and shortcut icons. It contains 16, 20, 24, 32, 40, 48, 64, 96, 128 and 256 px images.
- The Companion PNGs in `app/Browser` are transparent 16, 32, 48 and 128 px exports. The extension key, permissions and native host registrations stay the same.
- The current website and help-center screenshots use the Windows desktop fixture. Historical release files retain their original branding.

To refresh the Windows icon and desktop guide captures, run `python app/tests/run.py --ui --visual --stable94 --guide 3` on Windows. Match the SVG in the WPF renderer before generating these assets.
