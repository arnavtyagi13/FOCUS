# Data storage, integrity and recovery

Focus has no SQL server or relational database. Its small, bounded local stores fit JSON without a database dependency, indexes or a new background process. Native mutations and migrations hold the same per-data-directory named Windows mutex. Browser storage is a recovery replica for native sessions, not the authority for their timer or emergency quota.

| Store | Purpose and lifetime |
| --- | --- |
| `%LOCALAPPDATA%\FocusStudy\session.json` | Current/last authoritative session, revision, pause state and original window flags for recovery. Never deduplicate or reset this as history. |
| `study-data.json` | Versioned session summaries and explicit Library saves. Latest 30 sessions, up to 128 events each, 20 resource labels per summary, 100 Library entries. |
| `emergency-days.json` | Voluntary exit IDs per local date. Two distinct uses per date; retain today and up to 31 other dates. Independent recovery does not consume it. |
| `desktop-records.json` | Older desktop-mode history/tasks, retained for compatibility. Not merged into newer records: measurements and behavior differ. |
| `bridge-request.json`, `bridge-candidates.json`, `browser-profiles.json`, `allowlist-ready.json` | Bounded, short-lived connection/preparation state. Existing request IDs and expiry checks prevent reuse. These are not study history. |
| Chrome/Edge extension local storage | Installation identity, live recovery replica and older browser-mode history. Existing serialized updates, revision checks and cleanup remain; never copy another person's browser profile. |
| `.focus-launch.json` and native-host manifest/registration | Installation/browser identity, not study preferences. Setup recreates these on another laptop. |

## Schema version 1

`study-data.json` has `schemaVersion: 1`, `sessions: []` and `library: []`. Session IDs are unique; Library IDs and canonical `(kind, value)` identities are unique. Numeric fields must be finite, nonnegative and bounded; recorded time cannot exceed a known planned duration. Resource kinds, URL credentials, array/object shapes, title lengths, event limits and history bounds are checked. Missing older timings/events stay missing. Saved apps are not deleted just because their executables no longer exist. Unknown fields are preserved for compatibility.

On first access, the unversioned store is validated in memory. Only provably identical duplicate sessions or equivalent Library entries with identical metadata are collapsed. Different titles/measurements for the same identity are ambiguous and stop migration rather than losing data. URLs use the existing allowlist canonicalization. Missing collections become explicit empty arrays. No existing session/recovery/quota file is migrated or reset.

Before committing a migration, Focus creates an exact, SHA-256-verified, flushed original at `FocusStudy\backups\study-data-<id>.json`. Migration then atomically replaces only `study-data.json`. A failed validation, backup or write leaves the original untouched. Reopening an already-versioned store does not repeat migration or create another migration backup. Unsupported future versions and corrupt JSON produce errors rather than an empty replacement. Keep backups until the migrated records have been checked.

## Atomic writes and errors

`LocalJsonStore` owns bounded reads, unique temporary files and atomic replace/move. Readers allow replacement while holding an older open file. Session/bridge writes retain normal buffering to avoid synchronous disk flushes on each heartbeat. Study history and emergency-quota commits explicitly flush before replacement. This improves commit ordering; it does not guarantee survival of every hardware/filesystem failure. Failed temporary writes are cleaned up when the process survives; a killed process may leave a uniquely named `.tmp` file, which is never treated as committed data.

Record-save failures remain visible and cannot prevent session termination. Invalid quota data disables voluntary overrides, reports `quotaIssue` and leaves independent recovery available. The full Windows UI reads records directly. Native-message responses over 1 MiB return a correlated size error instead of breaking the transport; large Unicode history is still available through the Windows UI. Records are bounded to two million JSON characters; this is not an unlimited archive.

## Back up and roll back

From the project folder, run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/backup-data.ps1
```

The script holds Focus's state mutex and copies root JSON files into a new private `.test-output\data-backup-…` directory with a SHA-256 manifest. It does not overwrite previous backups. For another data directory or destination, pass `-DataDirectory` / `-Destination`. Keep that folder private: it can contain lecture titles, URLs and local app paths. `.test-output` and AppData are not release/source assets.

For rollback, finish the session, close Focus and its native helper, and retain a fresh backup of the current store first. Restore the prior tested binaries from the installation rollback folder, then restore **only `study-data.json`** from its verified pre-migration backup. Version 0.7.1 understands that original unversioned format. Restart Focus and check Stats, Sessions and Library. A version 0.7.2 reopen migrates it again. Do not restore stale `session.json`, browser bridge files or the emergency ledger merely to roll back the history schema; doing so rewinds operational state. Restoring complete disaster-recovery snapshots needs a separate review of their timestamps and active-session state.

## Audit evidence and limits

The actual data snapshot contained two session records and no saved Library entries. Copy migration preserved all existing fields, values and null historical timings, adding only the version and missing empty Library collection. Recovery and quota files were byte-identical before/after that copy test.

Tests cover reversible and idempotent migration, checksummed originals, exact duplicates, ambiguous conflicts, invalid types/numbers, malformed JSON, future schema versions, failed backups, missing app preservation, rejected-write atomicity, concurrent writers, full 30-session/128-event Unicode history, transport size errors and quota clock-change retention. Existing history, UI, protocol and private-desktop recovery checks remain necessary. No migration of Chrome's underlying browser databases, SQL tuning, encryption, cloud synchronization or unlimited history was introduced. The stores inherit the Windows user's directory permissions; they do not defend against that same user deliberately editing files.
