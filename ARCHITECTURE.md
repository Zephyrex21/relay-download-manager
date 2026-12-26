# Architecture and decisions

## Relay 9.0 stable integration

The bundled worker is selected by default for a new single HTTPS link entered in the desktop. A fresh redirect can switch to the standard engine before any checkpoint exists. Existing jobs, browser handoff and other protocols continue through their applicable engine. Stable setup compresses the worker for distribution and installs the uncompressed, hash-verified executable.

The installer retains the Hyperion development install and library identifiers for in-place upgrades. Relay 8 stays side by side. The first-launch copy into a fresh Relay 9 library uses a new staging identity for each pending job and copies its saved ranges. It leaves the original library and partial files available for rollback.

## Baseline

WPF and the browser host drive the same 8.x Engine. The queue pump starts job threads. HTTP uses HttpWebRequest, a global network gate, bounded segment threads and an interlocked index. Adaptive mode creates extra fixed pieces, without splitting an active interval. FTP has its own request path. Data lives in an XML-serialized Library. Save writes a sibling .new file then replaces or moves it. Jobs reference .relay-<id> folders containing numbered .part files and sometimes assembled.tmp. A supplied SHA-256 is checked before moving a complete candidate. Recovery of an alternate source uses separate staging.

## Dev 2 desktop integration

Only an explicit selection in New download sets the per-job Hyperion flag. Existing library entries deserialize with that flag off. An unavailable companion leaves the job recoverable. The desktop never silently reinterprets Hyperion staging as numbered parts.

The desktop owns scheduling and accounting. It reserves a bounded group of request slots, checks the packaged worker against its build identity and starts a process for one job. The request travels over redirected input. The worker reports the planned transfer size, revalidated bytes, new payload, committed blocks and retry deadlines. The parent acknowledges each payload charge after applying the existing rate limits. Closing the input cancels outstanding work. Shutdown or a crash can leave the queue's byte counter behind the journal. Only blocks rechecked against the journal count as reused.

The worker reports how many blocks still require a transfer after validating the journal. Each newly committed block reduces that count by one. The queue can shrink the reservation to the remaining count, including zero during final verification. Failed or cancelled transfers release only the slots still held. A fallback stream holds a single slot until completion.

Each new block has one incremental SHA-256 calculation that advances after each successful positional write, including across suffix retries. Reopening a job still hashes the saved bytes from disk. The final whole-file hash is computed independently from disk.

The worker writes directly to one file in the job's temporary directory. It persists a map for strong-validator range transfers. The desktop saves the computed SHA-256 before acknowledging the rename into verified staging. A restart checks this candidate's length and digest before resuming the desktop's normal completion path. The desktop alone picks the final collision-free name. An optional expected SHA-256 is independent of the worker's handoff digest.

See [Dev 2 limits](docs/9.0.0-dev.2.md). A process per transfer and synchronous acknowledgments incur overhead. Measure memory and throughput before expanding the default path.

## Dev 6 scheduling and large transfers

Under a shared rate cap each download queues one pending debit of up to 16 KiB. Other workers on that job wait outside the shared limiter. A queue without its own credit cannot block a different queue. Cancellation removes a waiting debit before releasing its turn.

New Hyperion jobs use 1 MiB blocks below 128 MiB, 2 MiB from 128 MiB, 4 MiB from 512 MiB and 8 MiB from 2 GiB. The 4,096-block maximum still takes precedence. A previously accepted journal keeps the legacy size. Larger blocks reduce requests and journal updates at the cost of redoing more uncommitted work after a stop.

## Pending decisions

| Decision | Direction and reason | Gate |
|---|---|---|
| 001 Runtime | Test .NET 10 LTS WPF alongside Framework 4.8. Retain both legacy targets. | Windows versions, native launch, footprint and browser packaging |
| 002 Compatibility | A separate data root, immutable import inputs and explicit rollback keep older executables usable. | Fixture parity, idempotence and verified rollback |
| 003 Persistence | Compare versioned atomic files with SQLite before adding a database dependency. | Crash consistency and measured write overhead |
| 004 Allocation | Same-volume private staging with positioned writes. Preserve old parts until verified adoption. | Bounds, sparse behavior, disk failures and no merge |
| 005 Transport | Reuse clients, validate validators and redirected origins, cap workers and queue depth. Keep FTP separate. | Controlled transfer, cancellation and protocol matrix |
| 006 IPC | One application boundary for UI and authorized local callers. Keep registration and origin checks separate from transfer logic. | Browser matrix and negative authorization checks |
| 007 Migration | Never infer durable ranges from file length. Quarantine unsupported entries without destructive cleanup. | Legacy restore after a failed import |

See the [.NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) and [Windows support matrix](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md). Runtime availability alone does not establish Relay compatibility.

## Target invariants

Contracts describe explicit job states, errors and cancellation. The orchestrator owns queues and policies. Storage owns staging, durable ranges and finalization. The transfer layer owns transport and exclusive range leases. The UI consumes progress snapshots. Keep these boundaries testable without creating projects for every type.

Validate identity, interval and body length before accepting range data. Never append a full response at an offset. Flush bytes before publishing a checkpoint. Preserve old generations until replacement is durable. Verify length and expected digest before a same-volume, no-overwrite rename. Pause, cancel and finalization must tolerate repetition. Bound retries and respect backoff and bandwidth policy.

## Transport experiment

The 8.x engine remains the only production path. The lab uses a reusable client without proxy, redirects, ambient cookies or automatic decompression. A response must match the requested interval, length and strong validator. Each worker waits for its own write before reading again. This bounds in-flight application buffers without an additional writer queue. The per-server socket limit is eight. It does not ensure fair allocation among jobs.

One rate bucket belongs to each limited transfer. Queue and engine buckets can be shared. The implementation charges body bytes after reads and before writes, in chunks of at most 16 KiB. The burst cap is the larger of one quantum and 100 ms of traffic. Headers, the range probe and socket buffers are outside the accounting. Cancellation can forfeit credit. Limits apply to payload delivery, not instantaneous traffic on the wire.

HTTP 429 and 503 responses set a shared origin deadline. Each request can retry up to four times with exponential delay and jitter. Longer server deadlines win. Waits over 30 seconds return an error to the caller and leave the deadline active. In Dev 4 the desktop worker can retry an interrupted range within the same process. A retry starts at the first unwritten byte, sends the original strong ETag with If-Range and validates the new interval, total length and ETag before writing. Header and body retries share one budget per range. Disk errors and user cancellation bypass this loop. A process restart still requires durable block verification.
