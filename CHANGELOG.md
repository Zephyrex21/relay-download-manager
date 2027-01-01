# Changes

## 9.4.1 · Relay Flux

- Apply the approved Relay Flux identity across desktop, installers, Companion, the website and the current Help captures.
- Preserve the Relay 9.4 profile, transfer behavior and Companion identity. [Release notes](docs/9.4.1.md)

## 9.4.0 · Hyperion Stable with Companion

- Explain range support, connection recommendations and engine selection before starting a transfer.
- Apply queue and destination rules to eligible Companion handoffs, recognize archived duplicates and give long-waiting jobs a turn.
- Add bounded, origin-aware recovery and clearer guidance for expired links, interrupted reads and local storage failures.
- Preserve adaptive transfer and scheduler improvements and keep install profiles separate for rollback.
- Keep Companion controls reachable in narrow browser popups. Windows installers are unsigned. [Release notes, migration and deferred manual checks](docs/9.4.0.md)

## 9.4.0 RC1 · Feature freeze

- Package the integrated Dev 1–6 implementations in an isolated 9.4 RC1 profile. Keep the stable install and its library available for rollback.
- Build matching Companion ZIPs for x64/x86 and native ARM64. Package verification checks the extension identity, embedded executables, architecture and SHA-256 manifests.
- Prepare unsigned CI artifacts for manual validation. [Installation, release checks and outstanding approval](docs/9.4.0-rc.1.md)

## 9.4.0 Dev 6 · Performance and release readiness

- Combine scheduled-job, window and active-slot checks into one queue pass.
- Retain speed samples only for active transfers and show determinate progress for idle Companion states.
- Package unsigned Dev 6 builds for x64, x86 and native ARM64 in isolated profiles.

## 9.4.0 Dev 5 · Integration and recovery

- Recheck cooldowns when Standard and Hyperion obtain shared connection slots.
- Keep retry deadlines scoped to the original server origin when making a separate recovery copy.
- Test simultaneous same-origin cooldown and independent-origin recovery. [Development notes](docs/9.4.0-dev.6.md)

## 9.4.0 Dev 4 · Recovery and diagnostics

- Share short HTTP 429 cooldowns across downloads to the same origin and retain the affected download’s full retry deadline.
- Retry transient network failures within the configured budget. Explain link, connection and storage failures in transfer details.
- Check saved range paths on recovery. Preserve existing file validators and browser fallback.

## 9.4.0 Dev 3 · Queue scheduling

- Count active queue and host slots once per scheduler pass. Promote long-waiting downloads without changing their configured priority.
- Apply configured routing rules to eligible automatic Companion handoffs. [Development notes and benchmark](docs/9.4.0-dev.4.md)

## 9.3.0 · Hyperion Stable with Companion

- Publish unsigned Windows x64, x86 and native ARM64 installers and matching Companion packages.
- Copy settings, queues, history and compatible partials from the prior Stable, ARM64 Preview or RC1 library. Preserve media recovery proofs during migration.
- Improve queue scheduling and media job visibility. Keep browser downloads recoverable when Companion cannot confirm a handoff.
- Support selected authorized, unencrypted HLS and DASH video-on-demand. [Compatibility, installation and rollback](docs/9.3.0.md)

## 9.3.0 RC1 · Hyperion + Companion prerelease

- Add separate RC1 desktop profiles and matching Companion packages for Windows x64/x86 and native ARM64.
- Keep browser downloads recoverable when a handoff fails or conflicts with a queued request.
- Improve queue scheduling under load, queue-aware search and media processing states.
- Support selected authorized, unencrypted HLS and DASH VOD. Recovery revalidates recorded source versions and saved segment digests before reuse.
- Provide unsigned installers and SHA-256 checksums. [Installation and rollback](docs/9.3.0-rc.1.md)

## 9.2.0 · Hyperion with Companion 2.0

- Improve automatic capture and recoverable browser fallback. The popup shows live progress and controls for the latest accepted transfer.
- Add opt-in page discovery and format selection for eligible direct media, including same-origin embeds.
- Copy a Relay 9.1 Stable or 9.2 RC1 library into the production profile.
- Verify clean installation, migration and rollback on x64 and x86. Publish both unsigned Windows installers and the unpacked Companion ZIP with SHA-256 checksums.
- Support eligible direct media. HLS, DASH and protected streams remain unsupported.

## 9.1.0 · Hyperion Stable with Companion

- Add directly distributed Companion integration for Chrome, Edge, and Brave. Eligible HTTPS captures use Hyperion and retain a recoverable browser copy.
- Copy one existing Relay 9.0 or RC library on first launch, with separate staging and verified checkpoint recovery. The original libraries and installations remain available for rollback.
- Preserve the RC extension identity and its browser preferences. Carry over the local pairing when importing the RC library.
- Publish unsigned x64 and x86 installers, the unpacked Companion ZIP, and SHA-256 checksums.

## 9.0.0 · Hyperion Stable

- Default to Hyperion when adding a single HTTPS link in the desktop. Fresh redirects can retry through the standard engine.
- Copy a closed Relay 8 library into a fresh Relay 9 profile with private staging directories for imported partial files.
- Carry forward the compact Hyperion installer, verified worker launch and durable recovery from the development builds.

## 9.0.0-dev.7 · Hyperion development

- Use 2 MiB ranges for new transfers from 32 to under 64 MiB and 4 MiB ranges from 64 to under 512 MiB.
- Resume older jobs at their original boundaries. Finish new jobs before downgrading because earlier workers may reject larger blocks.
- Recognize published and local Dev 6 installers during setup.

## [8.2.0 · Stable](https://github.com/Zephyrex21/relay-download-manager/releases/tag/v8.2.0)

- Bring verified link recovery and browser handoff receipts to the stable channel.
- Offer x86 and x64 installers and standalone builds. Both installers recognize the published 8.2 beta packages.
- Keep Hyperion separate. The stable source is tagged `v8.2.0`.

## 9.0.0-dev.6 · Hyperion experimental

- Share capped bandwidth by download instead of allowing multiple workers to claim separate turns.
- Reduce request counts on new large Hyperion jobs. Reuse the original block size when opening older checkpoints.
- Avoid copying the checkpoint dictionary while checking saved blocks. Support local Dev 5 upgrades.

## 9.0.0-dev.5 · Checkpoint efficiency

- Return excess connections after checking a saved file and as the remaining block count drops below the active connection budget.
- Calculate each new block checksum during writes, including retried bytes. Keep the final file hash and recheck saved blocks on resume.
- Support upgrades from the locally distributed x64 and x86 Dev 4 setups.

## 9.0.0-dev.4 · Interrupted connections

- Retry an interrupted Hyperion range from the first unwritten byte while Relay stays open. Recheck the file identity and range bounds on every retry.
- Count server retries and broken range reads against the same per-range retry limit. Single-stream behavior is unchanged.
- Recognize the locally distributed Dev 3 setups during upgrades.

## 9.0.0-dev.3 · Queue efficiency

- Release excess Hyperion connection slots as soon as the server response establishes the usable worker count. Keep the global limit intact on failure and cancellation.
- Accept upgrades from both published and locally distributed Dev 2 setups on x64 and x86.

## 9.0.0-dev.2 · Hyperion experimental

- [Try Hyperion](docs/9.0.0-dev.2.md) for a single direct HTTPS download. The choice follows the job through pauses and restarts. Other jobs keep their current engine.
- Save verified blocks on supported servers, check them again on resume and recover a verified file if the desktop closes during handoff.
- Share queue scheduling, bandwidth limits and final filename selection with the existing engine. Surface checkpoint progress in transfer details.
- Support upgrading the published x64 and x86 Dev 1 setups. Keep the local sample available in Settings.

## 9.0.0-dev.1 · Hyperion experimental

- Added a [side-by-side preview](docs/9.0.0-dev.1.md) for x64 and x86. The experimental setup includes a local four-connection transfer in Settings → About. Ordinary URL downloads retain the established engine.

- Established a separate development line from 8.3.0-dev.1. Documented feature parity, dependencies, compatibility and security review requirements. No production runtime or release channel change.

- Added repeatable loopback measurements and a read-only WPF import experiment with tested rollback for synthetic 8.0, 8.2 and 8.3 libraries.

- Added a loopback-only HTTP prototype with checked parallel writes, opt-in checkpoint recovery, layered rate limits and bounded retries. The first randomized x64 comparison found higher CPU use. The new transport remains disabled for internet transfers.

## Existing 8.x lines

- [8.3 development rules](docs/8.3-download-rules.md)
- [8.2 Beta 1 browser handoff and x86 packages](docs/8.2.0-beta.1.md)
- [8.1 Beta 1 recovery](docs/8.1.0-beta.1.md)
