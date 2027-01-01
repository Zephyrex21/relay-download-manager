# Relay visual identity

The Relay mark combines an R monogram with a directional transfer arrow. Its compact, flat silhouette is designed for small Windows and browser icons.

- Midnight: `#172544`
- Frost: `#F7FAFF`
- Signal cyan: `#45D9F5`

## Assets

- `website/assets/relay.svg`: vector master used in website navigation, favicon, release UI, privacy page and README.
- `app/Surface.cs`, `Logo()`: matching WPF geometry. Keep its paths, fill rule and colors in sync with the vector master. Desktop window icons also use `RenderLogo()`.
- `app/Relay.ico`: Windows executable and installer icon, with 16, 20, 24, 32, 40, 48, 64, 96, 128 and 256 pixel images.
- `app/Browser/icon-16.png`, `icon-32.png`, `icon.png` (48 px), `icon-128.png`: transparent PNG companion icons exported from the vector master.

Keep the original browser extension key, manifest identity and native host registrations. Review light/dark backgrounds and 16px recognition. Windows setup, taskbar/tray, Companion toolbar and package checks must be validated on Windows before publishing a new package version.

Published 9.4.0 artifacts are immutable historical release assets; ship the refresh in a new maintenance release after validation. Refresh website and guide screenshots with actual newly built UI rather than editing historical screenshots. 
