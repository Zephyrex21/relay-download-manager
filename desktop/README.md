# Relay for macOS · Hyperion Dev 1

This branch adds an Avalonia desktop app on .NET 10. The published Windows version and its release downloads remain separate.

## Use the development build

Choose the CI package for **Apple Silicon (arm64)** or **Intel (x64)**. Compare the ZIP or DMG with its accompanying SHA-256 manifest. Extract the ZIP or open the DMG, then use the Relay application bundle. This is a development build without Developer ID signing or notarization. macOS may restrict its launch according to your security policy. Receiver-side security controls remain in place.

Start with a direct HTTP or HTTPS file link and an owned local destination folder. Enter an expected SHA-256 checksum if you have one. Relay records the computed hash for completed files. Downloads run one at a time, with up to four simultaneous ranges per file. Pause keeps committed blocks. Cancel discards that transfer’s staging files and keeps its history entry. Resume or Retry restarts a job using the same destination. Choose System, Light, or Dark in the toolbar.

## Architecture

- **Desktop.** Avalonia owns the window, folder picker, theme and queue controls. Queue history lives in the private application support directory, protected by a process lease. Queue metadata is flushed to a temporary file and atomically replaced. An interrupted queue reopens paused for review.
- **Transport.** The same Hyperion core handles validated byte ranges, retries, checkpoints, block verification and final SHA-256. The macOS desktop explicitly enables direct HTTP. Other entry points keep their existing protocol policy. The Windows executable identity and native messaging paths stay unchanged.
- **Storage.** The macOS adapter canonicalizes destination directories, checks ancestor ownership and shared-write permissions, and uses no-follow opens and Darwin handle inspection for existing files. It rejects multi-link staging and journals. A persistent lock file with a kernel-held lease allows restart after process termination. Windows retains its existing handle and lease checks. Each job stages beside its destination, so the final exclusive rename stays within one filesystem. The app records the digest before publication and applies macOS quarantine metadata to the file before the final rename.
- **Portability.** The queue, UI, and transport use managed code. The native adapter and packaging are the boundaries for a future Linux port. Linux is outside this build.

## Build and verify

On an Apple Silicon or Intel Mac with a matching .NET 10 SDK, run:

    bash desktop/build-macos.sh arm64
    bash desktop/build-macos.sh x64

Run only the command that matches the Mac. The dedicated workflow uses native runners, verifies the Mach-O architecture, runs fixtures, launches the app, then produces a self-contained app ZIP and, when the runner permits it, a DMG. The existing Windows workflow covers the shared engine separately.

Dev 1 supports direct links with a known length. Parallel resume requires a strong server validator and byte ranges. An interrupted single-stream download restarts. Redirects, authenticated downloads, FTP, Companion, scheduling, and importing Windows libraries are outside this build. Shared or unsupported destination filesystems can be refused by design. Full compatibility across macOS versions, external disks, and physical power-loss behavior remains unverified.
