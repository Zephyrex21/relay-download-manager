# Changes

## 9.0.0-dev.1 · Hyperion experimental

- Added a [side-by-side preview](docs/9.0.0-dev.1.md) for x64 and x86. The experimental setup includes a local four-connection transfer in Settings → About. Ordinary URL downloads retain the established engine.

- Established a separate development line from 8.3.0-dev.1. Documented feature parity, dependencies, compatibility and security review requirements. No production runtime or release channel change.

- Added repeatable loopback measurements and a read-only WPF import experiment with tested rollback for synthetic 8.0, 8.2 and 8.3 libraries.

- Added a loopback-only HTTP prototype with checked parallel writes, opt-in checkpoint recovery, layered rate limits and bounded retries. The first randomized x64 comparison found higher CPU use. The new transport remains disabled for internet transfers.

## Existing 8.x lines

- [8.3 development rules](docs/8.3-download-rules.md)
- [8.2 Beta 1 browser handoff and x86 packages](docs/8.2.0-beta.1.md)
- [8.1 Beta 1 recovery](docs/8.1.0-beta.1.md)
