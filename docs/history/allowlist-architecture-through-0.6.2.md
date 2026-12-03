## 0.6.2 audit — 28 November 2026

Fixed ordinary panel Close/Alt+F4 ending sessions without exit friction. Close now hides controls; a private-desktop SC_CLOSE regression fails against the installed 0.6.1 binary and passes with this build. The test restores the hidden panel and still completes independent Extreme recovery. Direct WM_CLOSE is a different legacy close reason; tests use the actual system Close command. Forced process termination/Windows secure recovery remain outside enforcement, as before.

Startup now defers a normal window close while a transaction is in progress, cancels its own session ID on failure, rolls back the browser preparation and closes only after cleanup. A native UI test requests Close during preparation and verifies no session starts and cancellation/completion commands finish first. An injectable async native call boundary lets this test run without restrictions or launching study apps. Cleanup failures remain visible. Guard-ready timeout is 8 seconds, within the existing 10-second startup grace, to tolerate a slow cold start; it still cancels safely on timeout.

Browser health now checks active pages and the live top-frame navigation-control listener, not merely rule installation/window existence. Missing listeners are reattached in place and verified; unresponsive/unrepairable controls cancel protection. Startup cleanup restores temporary tabs even when rule removal fails, reports cleanup errors and retries orphaned rules later. Inventory prioritizes active/recent tabs before applying its existing 30-tab cap, so a current lecture does not disappear behind old tabs.

Exact-page/YouTube rules explicitly enable case-sensitive matching. Chrome's default is case-insensitive; that did not agree with the URL policy's case-sensitive path/video identity. The browser test uses testMatchOutcome to verify actual Chrome rule matching independently of navigation event handlers. Feedback permission is added only to the isolated test manifest, not the app.

Home automatically fits the available screen with scrollable choices and a fixed footer. Start stays visible and summarizes duration/intensity; whole-website scope is explained before adding it. Native accessibility names identify inputs. Default and 600x440 renders were inspected. No new framework, runtime, analytics or saved study choices.
## 0.6.1 automatic updates — 26 November 2026

Routine use no longer requires refreshing tabs or the home list. Tab/title/create/remove/activation events trigger a 350ms debounced inventory report; identical snapshots are not rewritten. The visible home requests a lease refresh every 30 seconds, polls status once a second without overlap and refreshes native apps when activated. List updates preserve checks, scroll and keyboard selection. Checked browser tabs follow their current URL before Start; the committed session policy remains fixed.

Prepare injects an idempotent navigation guard into already-open HTTP(S) pages before installing restrictions. It verifies readiness in selected tabs. Script initialization installs listeners before returning, without awaiting a worker message that could deadlock the serialized Start operation. A late initial-state reply cannot overwrite a newer pushed policy. This uses the existing scripting permission; no site reload, media resizing or polling is added.

A dropped native port retries from 250ms, doubling to a 30-second cap; a healthy snapshot resets the backoff, and a stale port cannot disconnect its replacement. A Chrome alarm remains a suspension fallback. First connection reports tabs immediately. Connect browser opens a local extension page, which reloads only an outdated helper. Extension reload closes its own pages and can leave its worker dormant; the native app sends a second local wake after 1.2 seconds when still disconnected. Connection is confirmed by native status; failed connection falls back to guided installation. This was tested with Developer mode enabled, as required by this unpacked preview. It does not install a missing extension automatically.

Home/setup/session controls share a small native button painter and palette. Hover/focus painting is event driven; no animation loop, framework or dependency was added. Timer/exit/quota/recovery behavior is retained.

Chrome APIs: [script injection](https://developer.chrome.com/docs/extensions/reference/api/scripting), [native messaging](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging). See validation.md for evidence and unresolved acceptance work.
# Allowlist architecture — 0.6 preview

This supersedes the default single-lecture flow in lecture-architecture.md. Existing components are retained for compatibility; the default Windows entry point is AllowlistHome.

## Authority and startup

FocusHost owns the authoritative native session under a named interprocess mutex with atomic file replacement. The browser stores a revisioned replica. New selections are ephemeral; installation identity, recovery state, short-lived browser inventory and quota records remain operational data.

AllowlistHome gathers checked open windows/tabs and manual apps, domains or URLs. Native validation rejects missing executables, whole-browser executable allowance, invalid domains/URLs, credentials, empty choices and missing/stale browser bindings. App-only sessions need no browser.

For browser sessions, a short-lived preparation request is sent to connected profiles. Each relevant helper validates selected tabs, activates an approved tab and temporarily marks its title with a random nonce. DesktopResources verifies the Chrome/Edge HWND, PID and process start identity using that marker; it never chooses an arbitrary foreground window by title. Manual URLs can bind a local allowed-links page without detecting a player. Titles are restored afterward.

The helper installs and reads back declarative navigation rules before reporting ready. Only after readiness does the native app commit a fresh countdown and start the independent guard. Failed/cancelled/expired preparation restores previous active tabs, closes only newly created control tabs and removes temporary rules. An ownership token prevents delayed binding/rule installation from surviving cancellation; native state reconciliation clears orphaned rules after service-worker restart. Completed/expired native requests reject late ready replies.

## Restriction mechanism

AllowlistGuard uses a foreground-window WinEvent hook plus a 100ms fallback check. It accepts the control panel, verified browser HWNDs/owned dialogs and selected native executable paths. A short HWND/PID cache reduces process-module reads. It returns focus to an approved window when another app is foreground. It never terminates unrelated apps or changes their topmost state. Windows refusal to restore focus ends the session instead of claiming successful protection.

Chrome/Edge DNR filters only HTTP(S) main-frame navigation. Whole sites include subdomains; specific pages match their URL without fragments, with a video-ID exception for YouTube timestamps. Media/CDN/iframe requests remain untouched. Content scripts intercept unapproved links/forms and pause media only in disallowed tabs/frames. Existing unapproved tabs are preserved and switched away from; newly created unapproved tabs show the local allowed-links page. History/API navigation is checked by webNavigation events. Allowed tabs can switch normally in prepared windows.

No player DOM replacement, forced sizing, window reparenting, fullscreen injection or video polling is used by this mode. Users may fullscreen through the player normally. Same-page embedded navigation and lesson changes on the same URL are outside this URL policy's guarantees.

## Timing, health and recovery

The countdown is independent of media state. The native panel can explicitly pause/resume it while restrictions remain. The local lifetime pauses before committing a pause to avoid expiring during that transaction; failed commits restore the previous lifetime. Revision checks reject stale snapshots.

A dedicated input thread tracks its own deadline, safety hold and responsiveness. It captures panel restoration and leaves normal app/tab switching available for the foreground and URL policies to evaluate. Safety requests queue native cancellation independently of the GUI thread. The guard emits a health pulse every two seconds. Each participating browser verifies installed rules and bound window presence and sends a separate heartbeat; a stale heartbeat ends the native session. Playback is never used as evidence of protection.

Deadline, native errors, missing resources, lost guard or browser connection end the session. Input filtering is removed before cleanup writes. Guard exceptions persist lastIssue rather than disappearing into a generic success state. A stopped native state removes browser rules on the next state push/reconnection. A crashed browser cannot clear its rules until it responds/restarts; startup reconciles native state.

Normal exits: Easy wait30s/confirm, Hard wait5m/type END, Extreme deadline only. Two voluntary eight-second emergency holds per local date use the existing persistent quota. Independent eight-second Ctrl+Alt+Shift+F12 and Recover.cmd are unlimited. No lasting OS policy is installed.

## Boundaries

This is a user-level focus aid, not an OS security boundary. Prepared browser windows are fixed for a session; closing one currently ends the session. Elevated apps, secure desktops, alternate browsers/users, extension removal, OS gestures and administrator tools are outside reliable enforcement. Browser helpers must be connected in every selected profile, including a PW PWA's profile. Signed-in PW/Edge and full real-desktop switching acceptance remain unverified. Multi-process desktop apps may require more than one executable and are not automatically expanded.

See validation.md for actual evidence and performance.md for measurement scope.
