# Security

If you discover a vulnerability, use GitHub's private vulnerability reporting feature when enabled, or contact the repository maintainer privately. Include the affected version and a reproducible description. Avoid posting private URLs, credentials or exploit details in public issues.

Relay downloads files from user-provided URLs. Only run files from sources you trust. Compare SHA-256 values against a trusted reference when available.

## HYPERION threat model

Protect user-selected files, partial downloads, job metadata, credentials, browser sessions and the update path. Consider network responses, URLs, archives, browser messages and local imports untrusted. A same-user process is a distinct caller. A checksum distributed next to a file detects mismatches but does not establish a publisher identity.

| Boundary | Existing behavior | Required evidence before release |
|---|---|---|
| Origin, redirects and proxies | HTTP(S) and anonymous FTP. Legacy checks the final response scheme. | Explicit local/private policy per redirect, bounded responses, no credential forwarding, valid TLS, no automatic downgrade. |
| Filenames and storage | Names sanitized, collision suffixes and some reparse checks. | Constrain every write and cleanup to owned paths, test device names, links, races, media removal, malformed metadata and failed final moves. Never execute downloads automatically. |
| Part data and remote identity | Conditional requests and optional digest checks. | Validate exact ranges, body size and source. Preserve previous state on mismatch. Recover only flushed bytes. |
| Browser host and pipe | Manifest origin allowlist, current-user pipe ACL, capped JSON frames and capture IDs. | Authenticate caller, restrict actions and schema, bound replay state and test duplicate, fallback and cancellation flows. |
| Privacy and backups | Source URLs and preferences can be present in local XML and exported lists. | Avoid logging signed queries or authentication material. Use Windows protection for secrets and test sanitized diagnostics. No mandatory telemetry. |
| Installer and dependencies | Known upgrade hashes, published checksums, unsigned builds. | Verify provenance, pin dependencies, publish SBOM, review license and signing status. No release with unresolved high or critical issues. |
| Future archive, CLI and media modules | Outside the core migration. | Require opt-in, path containment, least privilege, reviewed dependencies and no imported command execution. |

Use synthetic loopback fixtures and temporary libraries. Report defects privately with sanitized reproductions. This model records review requirements, not a completed security audit.

### Experimental recovery boundary

The lab accepts only loopback requests and uses private test directories. A resume lease excludes other cooperating writers. Reopening requires the original map and staging file, a matching source, strong validator, final digest and fixed bounds. Handle checks reject multiple links to either file on Windows. A conflict at final rename must preserve both the user file and verified staging. Tests use temporary fixtures only.

The lease does not exclude unrelated processes manipulating parent directories or replacing paths after handle closure. Resolve directory ownership, link races and protected storage before exposing this path to the application or treating externally supplied state as trusted.
