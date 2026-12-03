# Current architecture

Focus is a Windows allowlist study app with a Chrome/Edge companion. The user chooses allowed apps/pages, minutes and an exit level. Lecture detection is optional compatibility functionality, not a prerequisite.

## Authority and boundaries

The native host owns the session, timer, pause state, exit authorization and emergency ledger. A named mutex protects cross-process operations and state files are replaced atomically. Browser storage is a revisioned replica. The worker serializes session operations; the native transport module handles only connection/retry and correlated requests.

Installation identity, temporary inventory and recovery/quota state are operational data. The five sidebar pages are Focus, Stats, Sessions, Library and Settings. Study choices are not automatically restored as preferences; Library saves only explicit user selections. Stats summarizes recorded timer time, not attention or per-app usage. No account or schedule is added.

## Startup transaction

1. The home validates current choices.
2. Browser preparation checks selected tabs, attaches controls without reloading pages and binds real Chrome/Edge HWND/PID/start identities using a temporary random title marker.
3. Each participating helper installs and reads back URL rules before reporting readiness.
4. Selected desktop apps are opened if needed. A fresh session deadline is committed only after preparation.
5. The independent guard acknowledges readiness. Normal closing during startup waits for cancellation and cleanup; failed startup cancels its own session ID and rolls back browser preparation.

The home exposes these as named preparation, app-opening, commit and cleanup steps. It does not maintain a second authoritative session.

Protocol v7 separates transport `rpcId` from the preparation `requestId`. The persistent host echoes correlation separately, preserving the transaction ID used for readiness and completion. Inventory refresh cannot replace a preparation still in flight; competing start requests are rejected. Browser preparation restores minimized selected windows and activates the selected tab before binding its HWND.

## Restrictions and health

The allowlist guard covers desktop/taskbar surroundings with its own windows and keeps approved windows above those covers and below the controls. It keeps unrelated apps open, avoiding dependence on Windows granting background foreground-activation requests. Foreground events and a 100ms fallback enforce the room; window-show events register newly opened approved app windows. HWND/PID/start identities and original topmost flags are committed before mutation and preserved across refreshes. The keyboard thread reads an immutable HWND/PID snapshot without disk access. Recovery restores original window state and removes covers/hooks. The browser separately filters HTTP(S) main-frame navigation, checks active tabs and verifies the live navigation listener. Failed health checks release protection instead of claiming it is working.

Specific URLs match case-sensitive paths/query strings without fragments. YouTube watch links are matched by case-sensitive video ID and allow timestamp changes. Whole websites include their subdomains. Media/CDN/iframe requests remain available; no player resizing, DOM replacement, forced fullscreen or playback polling is performed by this mode.

The worker reconciles native state before restoring browser policy. Preparation ownership prevents late work from installing orphaned rules; failed rule removal still restores temporary tabs, and orphan cleanup is retried later. Open-tab inventory is event driven and bounded; native app choices update when the home is activated.

## Timing, exits and recovery

System pause reasons are persisted as independent lock, sleep and shutdown flags. Duplicate notifications are idempotent. Automatic resume occurs only after all active reasons clear and only if the system originally paused the timer. A normal shutdown preserves remaining time for explicit continuation from the home screen. Browser replicas apply newer native revisions during status reads as well as native pushes.

Video playback does not control the countdown. Explicit timer pause keeps restrictions active. The input thread has an independent deadline and safety hold; the native guard and browser exchange separate health leases. Closing the floating panel hides it; Ctrl+Shift+F or reopening Focus restores it.

Easy/Hard waits are validated at session creation (1–3600 whole seconds; UI keeps Hard no shorter than Easy). Defaults are 30 seconds and five minutes. A running session retains its immutable `exitWaitMs`; cancellation clears `exitAt`, and requesting again starts that full wait. Hard also requires END; Extreme has no normal early exit. Two voluntary emergency-button exits are permitted per local calendar day. Independent eight-second Ctrl+Alt+Shift+F12 recovery and Recover.cmd remain unlimited. No permanent Windows policy, service or startup relock is installed.

`StudyData` stores at most 30 completed records with 128 events each and 100 explicitly saved library entries in an atomic local JSON file, under the same native state mutex. Focus time accrues across running intervals and excludes manual/system pauses. Legacy sessions without measured timing are marked unknown. Event/storage failures are surfaced but cannot prevent terminal state/recovery writes. Repeated recovery/finish calls preserve an existing failure reason. The prior desktop-history file is retained unchanged.

Version 0.7.2 adds `StudySchema` version-1 validation and a backed-up, idempotent migration of unversioned history/Library data. Exact duplicates alone are collapsed; conflicts, malformed values and future schemas stop writes. `LocalJsonStore` centralizes bounded reads and atomic writes across native stores. History/quota commits explicitly flush; high-frequency runtime state remains buffered. History and Library share a single read per sidebar snapshot. Quota retention always keeps the current local date, including after a clock change. See [data storage](data-storage.md) for file ownership, limits, backup and rollback.

## Compatibility and limits

Older browser/host paths remain for protocol and regression compatibility. The retired native dashboard and lecture home are no longer built. Current source ownership and build instructions are in CONTRIBUTING.md.

This is a user-level aid, not a security boundary. Prepared browser windows are fixed for a session; closing one currently ends it. Elevated apps, secure desktops, administrator actions, alternate users/browsers, extension removal and some OS gestures can bypass enforcement. URL policy cannot distinguish lessons replaced on the same URL or fully isolate embedded web navigation. Multi-process/UWP/PW web apps may require profile- or executable-specific setup.

See [validation](validation.md) and [performance](performance.md) for actual evidence and remaining acceptance work. Historical design notes are retained under `docs/history/` in the source checkout.
