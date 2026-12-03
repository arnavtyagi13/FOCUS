Historical single-lecture architecture. The 0.6 default is described in [allowlist-architecture.md](allowlist-architecture.md).

# Lecture focus architecture

The current flow is: open a supported lecture, launch the native Windows app, inspect the automatically detected title, select time and mode, then start. The app handles both connection and session choices; the floating panel provides in-session controls.

## Boundaries

| Component | Responsibility |
| --- | --- |
| `extension/lecture-panel.js` | Shadow DOM panel, accessibility, ephemeral duration/mode selection, countdown and state display. No storage access. |
| `extension/lecture.js` | Pure session creation, playback classification, fixed-deadline formatting. |
| `extension/lecture-controller.js` | Authoritative tab lookup, fullscreen transaction, native startup, ownership checks, cancellation and restoring previous window state. |
| `extension/youtube.js` | Player observation and lecture-only page surface; 1-second visible clock and 5-second active-session heartbeat. No background timer when inactive. |
| `extension/worker.js` / `core.js` | Serialized mutations, browser-owned navigation rules, tab ownership, native bridge and deadline reconciliation. |
| `native/LectureTarget.cs` | Bind to a specific foreground Chrome/Edge window, PID and process start identity. Restore temporary topmost changes. |
| `native/LecturePolicy.cs` | Pure shortcut mapping, monotonic/UTC lifetime, deliberate emergency-hold policy. |
| `native/LectureShortcutFilter.cs` | Dedicated Windows message thread. The hook never performs file IO or waits for a session mutex. Its own timer releases filtering at the deadline or emergency chord even if the guard UI is busy. |
| `native/LectureGuard.cs` | Temporary foreground restriction, other-monitor covers, always-available emergency badge, browser/heartbeat health checks, cleanup. |
| `native/FocusHost.cs` | Explicit-extension native messaging, bounded current-session state, serialized file updates, guard-ready handshake and independent recovery command. |
| `native/LectureHome.cs` | Small Windows connection/launch window. No saved study choices, task dashboard or history interface. |

Older desktop/general-blocking components remain in source for regression tests and migration. They are not the new product's normal interface.

## Startup and unlock

1. Read the current tab URL through the browser API; do not trust a supplied lecture link or video title.
2. Capture the foreground browser identity. Bind the session to the initiating extension-profile identity and tab/window IDs.
3. Enter browser fullscreen, waiting for the window transition.
4. Start the Windows guard. It validates the target and installs temporary window/input controls.
5. A named ready event acknowledges successful guard initialization. The host waits outside the session mutex, preventing a startup deadlock.
6. Install browser navigation rules and publish current-session state. Failure cancels the guard, removes new rules and restores the browser.

Normal expiry, deliberate early exit, target closure, missing guard, stale browser heartbeat and emergency recovery all converge on cleanup. Input restrictions are removed before any best-effort state write. No hosts file, Windows policy, service, scheduled task or permanent keyboard restriction is installed.

The countdown is based on the chosen deadline, never playback position or buffering. The guard also bounds lifetime using a monotonic stopwatch, so an in-process clock rollback cannot extend its original lifetime. A missing lecture guard is marked stopped rather than restarted unexpectedly.

## Trust and data

Native-host registration permits only this extension ID. Content control messages are restricted to a top-level YouTube document; the selected owner tab is checked again for playback and exit actions. Start/exit controls require real trusted UI events. Text from the page is inserted as text, not executable HTML.

Only current-session/recovery state and installation connection identity are required. Lecture sessions do not save drafts, study preferences or session history. Existing records created by older previews are preserved and are not used as defaults. The connection's browser/profile choice is installation configuration, not a remembered study choice.

## Safety and limits

This is user-level focus enforcement, not a Windows security boundary. Secure desktop recovery (Ctrl+Alt+Delete), administrator control, extension removal, alternate user sessions and some OS surfaces remain outside its authority. Existing unrelated applications are kept open; access is restricted rather than their unsaved work being terminated.

The independent emergency chord is Ctrl+Alt+Shift+F12 held for 8 seconds. The native badge provides an 8-second mouse hold as a second route. Both override every difficulty. The independent Recover.cmd is a backup. Browser window restoration depends on a responsive browser/bridge; Windows input and temporary topmost restrictions can still be released independently.

## Resource design

No web server or bundled browser runtime. A native bridge remains per connected browser profile, and an additional guard exists only during a session. Active hooks/timers, bridge memory, desktop window memory and page-script cost need to be counted separately. Startup snapshots and small binary sizes are not substitutes for a long lecture baseline/battery comparison.

## Version 0.4

LectureBridge sends expiring discovery/start requests over the existing native watch connection. Each profile probes up to six supported tabs on demand. The desktop picks the most recently accessed usable candidate across profiles; the browser revalidates its identity before starting. A completion acknowledgement closes the launch window only after startup succeeds. No continuous page scan or saved study defaults.

platforms.js defines explicit HTTPS adapters. The player runtime runs in the selected video frame and ancestors. Ancestors expand the chosen iframe using session-bound postMessage; playback comes only from the selected frame. YouTube binds a video ID; generic adapters bind a canonical page. Providers that change lessons without changing URL need dedicated adapters. Live PW remains experimental.

Pause stores remaining milliseconds while retaining active restrictions beyond the old deadline. Resume sets a new deadline. A guard file watcher applies revision-ordered updates to a lock-free lifetime; hook callbacks never wait for storage. Browser alarms follow the same clock. Playback never changes it.

Panel visibility lives only in the current session. Hiding removes both the shadow host and native badge. Ctrl+Shift+F restores via the hook/guard and browser fallback; duplicate delivery is idempotent.

EmergencyBudget atomically stores up to two distinct voluntary emergency session IDs per native local calendar date under the shared state mutex. Repeated calls for one session are idempotent. It retains up to 32 dates; corrupt quota state disables voluntary overrides. Normal mode exits, safety chord, Recover.cmd, guard failure and target loss remain independent of quota. This is deliberate focus friction, not an administrator-proof kiosk.

## Version 0.5: authoritative state and independent checks

Protocol v5 multiplexes native replies (requestId) and unsolicited snapshots over the existing framed watch connection. RPC replies resolve pending requests directly; snapshots and user actions enter the same browser mutation queue. The native reader serializes commands; writes share an output lock; serializers are not shared across concurrent frame operations. Disconnects reject pending operations and a bounded timeout prevents indefinite waits. One-shot native messaging is a disconnected fallback, not an automatic retry of a possibly completed mutation.

The native session file owns timer/pause/exit state. Browser storage is a replica used for navigation enforcement. A local expired deadline must reconcile with native state before clearing restrictions. State mutexes are scoped to the data directory so isolated tests do not contend with normal session state. Session revisions order snapshots and a closed-session ID rejects delayed reactivation.

The guard records a lease every two seconds after checking its keyboard loop and window control. A stale lease fails open; PID/start identity prevents process reuse from masquerading as the guard. Browser health checks every five seconds read installed rules, selected tab, fullscreen state, media-frame geometry and native guard responsiveness. They run independently of media events and remain active while the focus timer is paused or controls hidden. Timed-out/failed checks end the session and display the reason. No health label guarantees an unbreakable kiosk or proves non-black video content.

The player stays in its existing DOM. Focus styling neutralises clipping ancestors and sizes intermediate video containers; removing the session markers restores original site styles. YouTube-only unrelated controls are hidden without removing player controls. Platform selectors remain adapter-dependent and PW/Vimeo are experimental.

The solid 320-pixel floating panel uses the same Focus name, sans-serif typography and restrained colours as the smaller native window and connection guide. It has no backdrop blur or repeated percentage display. Visual changes follow the functional checks.
