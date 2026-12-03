## 0.6.2 validation — 28 November 2026

Installed binaries/assets were hash-checked against the staged build; installed UI/setup tests pass. The actual Chrome helper is connected with six listed tabs and no active session. A reconnecting old bridge locked its executable during installation; a staged file plus rename handoff replaced it without closing Chrome. Future local updates must use this approach rather than relying on a pause between killing the bridge and copying its file.

42 Node tests pass. Added faults: temporary-tab cleanup despite failed rule removal, current lecture beyond the old tab-cap boundary, listener repair without navigation and fail-open cancellation when listener repair fails. Existing startup cancellation races, URL/site boundaries, quota semantics and worker reconnection coverage remain.

Private non-input Windows desktop: old binary fails ordinary panel Close in Extreme; new binary keeps the session active, hides/restores controls, then independently recovers. Deadline, pause/resume, ready/health and Extreme recovery pass. This uses a separate MTA thread for private-desktop window inspection and SC_CLOSE; no SwitchDesktop/SendInput or normal-desktop lock. Native framed protocol/concurrent RPC/disposable-target and policy/calendar/recovery regression checks pass.

Native home tests: Close during startup keeps the window alive until cancellation/rollback, no session is started, existing checked-tab updates/manual choices remain, Start summarizes time/mode and stays inside its footer on a small window. Default and small-screen renders inspected. Guided browser setup and launcher identity tests pass.

Isolated Chromium: existing-page attachment without refresh, real read-only HWND binding, live inventory, preserved drafts/video geometry, allowed navigation, rejected pages, and failed-start cleanup pass. Actual Chrome testMatchOutcome distinguishes /lesson from /LESSON; an attempted different-case page never reaches the route. The extra feedback permission is isolated-test-only. Helper upgrade/local wake followed by Start preserves the playing lecture and notes; native transport is simulated.

Public signed-out YouTube smoke: decoded 1280x720 video, readyState4, playing at 34.6 seconds, visible geometry unchanged at 989x556. No page refresh or Windows guard; native transport simulated. This does not resolve the historical unexplained pause or prove uninterrupted long sessions.

Still unverified: signed-in Chrome/Edge/PW/PWA, complete normal-desktop switching/OS gestures, multiple monitors, sleep/wake and sustained complete-system performance/battery. A user-level tool cannot be an unbreakable kiosk. These remain preview acceptance gaps, not claims of working support.
## 0.6.1 verification — 26 November 2026

- 38 Node tests pass, including changed-inventory deduplication and real-timer reconnection/backoff/reset/stale-port behavior.
- Isolated Chromium: no declared content script on the initial lecture tab, then Start attaches the real guard in place, returns readiness, keeps performance.timeOrigin/video geometry and unsaved drafts, rejects unrelated links, allows chosen pages and cleans up failed startup. Real OS nonce-to-HWND capture remains read-only in this test. Title changes produce a native inventory report without manual refresh.
- Actual unpacked-helper upgrade from 0.6.0 to 0.6.1 in a distinct profile, with Developer mode enabled: local connection page reloads the extension, native-style wake starts the replacement worker, the original playing video/notes survive, and a subsequent simulated-native session rejects an unrelated link without refreshing the lecture. Early attempts without Developer mode removed the command-line-loaded test extension; the fixture now matches the preview's installation requirement.
- Native home test covers manual entry, live title/URL updates retaining a checked tab, tab closure retaining manual choices and invalid address rejection. Setup navigation/verified acknowledgement tests pass. Render reviewed with the shared palette and controls; this is still a Windows Forms preview, not a production polish claim.
- Real private non-input Windows desktop: new guard ready/health pulse, deadline, pause/resume and independent Extreme recovery pass. Native protocol/readiness validation and calendar/emergency ledger checks pass. No restrictive session was started on the normal user desktop.
- Public signed-out YouTube: player geometry remained 989x556. One initial run unexpectedly paused; an instrumented repeat played with readyState4 and no Focus or page-world pause calls recorded. A subsequent uninstrumented repeat also passed: 1280x720 decoded picture, playing, readyState4, unchanged geometry. The cause of the first pause is not established. This is limited smoke evidence, not proof of uninterrupted long-session or signed-in playback. Native transport is simulated.

Normal-desktop Chrome/Edge switching, signed-in PW/PWA, sleep/wake and a complete sustained study-session resource comparison remain acceptance work. No claim of universal compatibility or unbreakable enforcement.
## Current 0.6 allowlist evidence — 20 November 2026

This section supersedes the historical installation status and single-lecture defaults below. The user's previous preview was installed; the new default selects explicit apps, tabs, websites and URLs. Real signed-in desktop acceptance is still separate.

- 36 Node tests cover existing regressions plus domain/URL boundaries, YouTube identity, selected tabs, manual URLs without player detection, preserved unsaved tabs, cancellation during binding/rule writes and orphaned preparation cleanup.
- Actual isolated Chromium tests cover selected tabs, manually entered sites, real read-only HWND nonce binding, unchanged video geometry, allowed navigation/new tabs, rejected unrelated pages, preserved drafts, failed binding rollback and cleanup. Native session transport is simulated; no Windows restrictions are started on the normal desktop.
- Public signed-out YouTube smoke test passed with the new allowlist mode: actual 1280x720 decoded video, playing, readyState4, visible 989x556 player before and after. Screenshot inspected. Initial comparison ran before page settling and failed; after waiting for the page's own layout to settle, geometry matched. No full Windows guard or signed-in account was involved.
- Real framed native checks cover tab inventory/readiness transactions, stale/completed request rejection, invalid allowlists and missing browser binding. Existing native protocol/concurrent RPC/disposable-target regression and quota/calendar tests passed.
- Actual new Windows guard runs on a private non-input desktop verified ready handshake/health pulse, independent deadline, pause beyond the old deadline, resumed expiry and unlimited Extreme recovery. An intermittent fixture failure was traced to test writes bypassing the native state mutex; the fixture now uses the same mutex. This is not a real-desktop app-switching acceptance test.
- The new native home was rendered and visually inspected; manual site/URL entry works without detection, and malformed addresses are rejected. No session was started by the UI test.

Remaining: normal-desktop Chrome and Edge switching/shortcut acceptance; signed-in YouTube, downloaded PW/PWA and protected players; multiple windows/monitors, sleep/wake, elevated/UWP/multiprocess apps, suspension and long-lecture resource comparison. No claim of unbreakable blocking, universal platform support or premium polish.
# Validation and measurement

The prototype is not installed in the user's normal Chrome or Edge profiles. No real distraction apps were selected or closed, no hosts file was changed, and native-messaging registration has not been run automatically.

## Automated coverage

- Pure rule/session tests: domain normalization, lookalike hosts, video identity/query order, multiple videos, selected app sessions, expiry, unique session IDs, bounded tasks, conflicts, and all three exit policies.
- Worker tests: concurrent start serialization, exit delays, expiry cleanup even if the helper is unavailable, task updates, and rejecting control actions from content scripts/foreign extensions.
- Native self-tests: protected app paths, session validation and inactive/expired state. No enforcement or user state writes.
- Native protocol tests: real framed stdin/stdout messages, isolated data, duplicate starts, exit deadlines, mismatched IDs, startup rollback and recovery. Enforcement is then checked against a newly compiled disposable executable, while a separate unselected disposable executable must remain running. No personal apps are targets.
- Real Chromium browser integration: load the actual extension in a fresh isolated profile, exercise the UI, test blocking and cleanup, tick a task after session end, allow multiple lecture IDs, hide recommendations, block in-page navigation, and check a narrow layout. YouTube pages are synthetic test fixtures; live YouTube compatibility remains to be tested.

## Required hands-on checks before relying on it

Chrome and Edge separately: signed-in YouTube, captions, speed, seeking, fullscreen, paused/background tabs, multiple windows, links with timestamps, login state, back/forward and existing open tabs. Check browser restart, service-worker suspension, sleep/wake, clock changes, deadline expiry, helper crash, unsupported/elevated apps and recovery. Validate desktop app blocking with a disposable app first, not a document containing unsaved work.

## Resource measurement

No fixed MB/CPU target was adopted from the earlier assistant's report. Count the entire distributed package and any newly required runtime; source size alone is not installed footprint.

Compare the same lecture and browser tabs on this laptop with blocking off/on. Measure browser extension/worker resources separately from native helper resources, with the session UI closed and open. Include a long lecture, multiple tabs, selected desktop distractions, short CPU spikes, average CPU, private memory, disk writes, and battery impact where available. The helper performs no periodic work when no Windows session is active. During an app session it samples once per second; process enumeration occurs approximately every two seconds only when distraction app targets exist, with executable-name filtering before path inspection. App totals checkpoint approximately every ten seconds. The browser UI refreshes only while visible.

Tiny file size does not demonstrate low running CPU, memory or battery use. Report measurements with machine details, duration and baseline. Full performance validation is still outstanding.

## Initial results on the development laptop

19 November 2026: 12 Node rule/worker tests passed; JavaScript syntax and manifest checks passed; 8 native self-tests passed; the real native protocol and disposable-app enforcement checks passed. Real Chromium integration checks passed using an isolated profile and synthetic YouTube fixture. Chrome/Edge daily-use profiles were not modified.

The optimized helper binary is 22,528 bytes. One short snapshot during the disposable-app test reported 30,277,632 bytes working set, 24,399,872 bytes private memory and 0.078125 seconds of cumulative CPU. This is a single brief test observation, not a long-session average, baseline comparison, or complete app resource measurement. Browser and .NET runtime resources must be counted separately where appropriate.

The later ease-of-use update adds Focus.exe, a native first-run setup window, optional desktop shortcut, saved browser/profile selection, and a fixed public extension key. Launcher self-checks validate identity and argument generation without modifying settings. A test shortcut was created only inside the workspace and its setup window rendered for visual inspection. Browser integration checks opening the extension using a separate process with --new-window and the selected profile in an already running, isolated, headed Chromium browser. Headless Chrome did not support that secondary window check, so the launch test uses headed Chromium. Real Chrome/Edge cold starts still need hands-on verification. Actual registration/desktop shortcut creation in the user's Windows account is deferred until they finish guided setup; it has not been run automatically.

## Standalone desktop update (supersedes the browser launcher)

The user rejected the browser-first experience. **Focus Desktop.exe now opens a native Windows Forms session interface immediately**, with no browser or setup wizard. App sessions, all exit levels, elapsed/active time, history, and post-session task ticks use the same native backend as the independent guard. Website/lecture fields appear after optional browser connection. Duration, exit level, and Start remain outside the scrolling optional fields so they stay accessible on a small laptop display.

Verified in isolated state: desktop window session start, natural expiry, persisted native history and a persisted task tick. The desktop window was rendered and visually inspected. The worker suite now has 13 passing tests, including native-pushed desktop policy adoption, navigation enforcement, and cleanup. Native integration checks include a real long-lived watch connection, browser presence, policy pushes on state-file replacement, playback samples, shared history, and post-session task updates. The disposable-app blocking check still passes. Real Chromium browser integration passed after the bridge changes.

The shared desktop policy is pushed through a long-lived native-messaging port rather than an HTTP server or continuous URL polling. Each connected profile keeps a native bridge process and extension worker alive, even when no session is active. The previous helper snapshot is not a total memory measurement for this architecture. Measure desktop UI, guard and all connected-profile bridge processes separately, including idle conditions. Real Chrome/Edge registration and live YouTube remain manual verification items.

## Approved lecture workflow — 0.3

The current product is the lecture-first floating panel and independent Windows guard described in lecture-architecture.md. Earlier sections describe historical previews, not the current requirements.

Checks passed during development: 21 Node policy/controller/worker tests; 28 native lecture policy/hold checks; passive Windows hook deadline/disposal; native framed-protocol playback/deadline/Hard/Extreme/guard-loss checks; actual Windows guard lifecycle on a private non-input desktop; and isolated Chromium floating-panel checks with a synthetic chemistry lecture and stubbed native calls.

The private-desktop test verifies readiness acknowledgement after hook installation, automatic expiry, independent recovery from Extreme, closed-target recovery, topmost cleanup and unchanged user input desktop. It never calls SwitchDesktop or SendInput and terminates only disposable child processes it created. The browser test checks fresh choices, small-screen bounds, fullscreen, unrelated navigation blocking, owner-tab retention, playback states, fixed deadline, deliberate exit, failed-start rollback, browser restoration and absence of saved preferences/history. Synthetic DOM clicks cannot start a session.

One short guard startup snapshot was approximately 36 MB working set and 27 MB private memory, with about 0.67 seconds cumulative CPU at that instant. It is not an average CPU measure, a long-session result or a baseline comparison; it excludes bridge, browser and home-window costs. The full distribution and shared-runtime costs are reported separately when packaged.

Remaining manual acceptance: live signed-in YouTube and ads/player variations; actual Chrome and Edge installation; normal player shortcuts/captions/speed/fullscreen across displays; touch/virtual-desktop gestures; sleep/wake, secure desktop, and degraded browser/native-bridge conditions. Windows secure recovery intentionally remains available. This is a thoroughly exercised preview, not a claim of complete kiosk enforcement or zero resource use.

## Current preview — 0.4, 20 November 2026

This supersedes earlier descriptions of the normal interface: the native app now detects the most recently accessed supported lecture automatically and offers duration/mode/start. No dashboard or saved study preferences.

Passed: 24 Node tests; JavaScript syntax/manifest checks; 31 native policy checks; passive hook lifecycle; native discovery/report/start-request/completion roundtrip; quota restart/midnight/duplicate checks; framed native pause/resume and exhausted-quota safety recovery; legacy native lifecycle/process-target/push-bridge regression.

The real private-desktop guard test verifies pausing past the original deadline without lifting restrictions, resumed automatic unlock, Extreme recovery, target loss and topmost cleanup. It never switches the input desktop or sends synthetic input to the user. An atomic fixture file-replacement sampling race was corrected with bounded read retries.

Isolated headed Chromium passed with actual extension code and stubbed native calls: UI at laptop/small-window sizes, trusted start controls, fullscreen, unrelated navigation, media states, countdown independence, focus pause/resume, complete panel hiding and Ctrl+Shift+F restore, deliberate Hard exit, startup rollback and window restoration. A cross-origin embedded HTML5 fixture under a PW URL passed automatic discovery/start through the desktop request handler, ancestor fullscreen, selected-frame state and recovery cleanup. The fixture uses no account and proves no live PW/DRM compatibility.

Visual review covered native launch UI and floating setup/active/paused states. The hidden-host bug caused by shadow CSS resetting the browser hidden style was fixed with an explicit :host([hidden]) rule; the browser regression verifies it is actually invisible, not merely marked hidden. Interrupted voluntary emergency holds cancel on pointer capture loss or hiding.

A short real guard snapshot in the private-desktop run showed about 36 MB working set and 27 MB private memory. This is a startup observation, not a long-session or same-lecture baseline comparison. Complete CPU/RAM/battery testing remains open, as do real Chrome/Edge profile installation, live signed-in YouTube/PW/Vimeo, secure-screen and touch/virtual-desktop cases. No real user desktop lock was started by automated tests.

## Guided setup — 0.4.1

Replaced the technical all-at-once form with four progressive screens, plain language, a browser-switch illustration, automatic location copying, and live connection verification. Browser-person selection uses readable names and is collapsed by default; the last-used person is selected for installation only. No study preferences are saved.

A request nonce verifies a live acknowledgement from the chosen browser family. Unrelated/stale replies do not finish setup. The native UI test drives Forward/Back and waiting/verified states through an injected transport, opening no browser and changing no installation settings. The Node suite has 25 passing tests including wrong-browser, expired and duplicate setup acknowledgements. Native protocol tests cover verifyBrowser validation and stale completion rejection. All five visual states were rendered and reviewed. Existing isolated lecture-browser checks passed.

Browser installation labels follow official documentation: https://developer.chrome.com/docs/extensions/get-started/tutorial/hello-world and https://learn.microsoft.com/en-us/microsoft-edge/extensions/getting-started/extension-sideloading. Local preview installation still needs these manual browser clicks.

## User-reported failure and regression correction — 0.4.2

The user reported black video with audible playback on YouTube in Chrome and could stay on another tab. Their recovered native session confirms a YouTube lecture bound to frame 0. Live Chrome inspection was denied by the computer-use approval check. No live repair verification was performed.

A new isolated regression with a transformed, paint-contained player ancestor fails against 0.4.1: the video is clipped outside its parent despite a fullscreen-sized bounding box. The fix neutralises ancestor clipping/containing blocks for the current session while retaining the player in its original DOM. It restores those markers on cleanup. The fixture now paints its lecture into an actual video stream; its playing-state screenshot is checked for non-black video pixels, rather than relying on an HTML board overlay. This reproduces a plausible mechanism, not proof that it is the sole cause on the user's page. CSS containing-block behavior: https://developer.mozilla.org/en-US/docs/Web/CSS/Reference/Properties/position .

Tab enforcement now rejects new tabs (including blank/internal new-tab pages), preserves pre-existing tabs, restores focus after activation/window changes, and ignores queued tab-creation events predating the session. Chrome events are asynchronous; this is not a secure kiosk. Browser event reference: https://developer.chrome.com/docs/extensions/reference/api/tabs .

The Node suite has 26 passing tests. The updated isolated browser run passed actual video pixel checks, blank/internal/HTTP new-tab rejection, existing-tab and existing-window focus restoration, preservation of those pre-existing windows, cleanup, and post-session tab creation. See ui-review.md for the candid usability assessment and remaining acceptance work.

## Reliability and compact controls — 0.5.0

The public Haloalkanes/Haloarenes lecture was loaded signed out in an isolated Chromium profile with a distinct extension key and simulated native transport. Initial live screenshots were black despite decoded playback. Inspection found the inner .html5-video-container and video had height zero after the previous percentage-height override. The repair sizes intermediate video containers explicitly without reparenting the player. The real lecture was subsequently visible (1280×720 decoded video, 1440×1000 video element), with non-black picture pixel checks and a reviewed screenshot. This is public signed-out Chromium evidence, not signed-in Chrome/Edge or PW account acceptance. The first sandbox network attempt was denied; the test ran with approved network execution.

The regression fixture now includes both an ancestor clipping container and the zero-height inner container. Browser checks cover actual pixels, navigation, new-tab rejection, pre-existing tabs/windows, explicit timer pause, fully hidden controls/hotkey restoration, iframe playback, failed startup, damaged DNR rules causing safe termination, and cleanup.

Native state remains authoritative. An expired local replica first reconciles with the native session, retaining an acknowledged pause instead of dropping rules after a rejected finish. Closed-session tombstones prevent delayed snapshots from reviving restrictions. New tests cover this case.

Independent health reads installed DNR rules, selected tab/window, player geometry and a responsive guard lease. It does not infer protection from playback. Read operations have deadlines so an unresponsive renderer cannot permanently block the worker queue. Native guard pulses follow a responsive keyboard-message loop and window checks; stale leases and lost guards fail open. This does not prove every Windows shortcut or security surface is blocked.

Protocol v5 reuses the existing native port for request/reply messages with unique IDs, request timeouts, disconnect rejection, synchronized frame output and per-message serializers. Native tests verify concurrent responses, same-process execution, errors and a state-changing request alongside pushed snapshots. No mutating command is automatically retried after a timeout. Player selection prefers the largest lecture surface over a smaller playing advert, and YouTube watch pages bind the main frame; this has a separate regression test.

The Node suite has 29 passing tests. Native policy, passive-hook lifecycle, daily quota, stale lease, framed protocol and private non-input desktop guard tests pass. The native setup flow also passes its injected-transport UI test. Resource observations and limitations are in performance.md.

PW/Vimeo remain experimental pending live account/player tests. Signed-in Chrome/Edge, ads, sleep/wake, display changes and long-session CPU/RAM/GPU/battery measurements remain acceptance work. No restrictive session was started on the user's input desktop by these tests.
