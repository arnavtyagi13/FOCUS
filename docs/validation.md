# Current validation

## Local data audit — 0.7.2

The native data layer is bounded JSON, not a relational database. A mutex-protected, checksum-verified snapshot of the actual root JSON files was taken before changes. A copy migration preserved both stored session records, their fields/null timings and the empty/missing Library, adding only schema version 1 and an explicit empty collection. Recovery and quota files were byte-identical after the copy test. No real duplicate data was found to delete. Legacy desktop/browser histories remain separate to preserve their different semantics.

The new integrity suite covers exact duplicate cleanup, conflicting duplicate rejection, canonical resource identity, malformed types/JSON, invalid timing, unsupported future schemas, missing-app preservation, backup verification, re-migration of restored backups, failed-backup rollback, rejected writes, 12 concurrent native writers and full 30-session/128-event Unicode history. Direct Windows access reads full history; oversized native-message replies return explicit correlated errors. Existing StudyData/RPC checks cover idempotent finish, pause accounting, retention and record-write failure not preventing recovery. Quota tests now cover future-date retention and corrupt-ledger rejection. An initial copy-test expectation assumed a missing collection would remain missing; the migration intentionally makes it empty, and the preservation assertion was corrected to allow only that documented normalization.

Native lifecycle/protocol, policy, passive-hook/watchdog, sidebar/home checks, 54 Node tests, syntax/assets and private-desktop allowlist/lock/shutdown/paused-freeze recovery checks passed during this audit. Full signed-in live-player acceptance is not established by these tests. No ordinary restrictive session was started. One cold process + copy migration sample took about 0.2 seconds on this laptop; this includes process startup and is not a sustained CPU/RAM/disk benchmark. History/quota writes flush before atomic replacement; frequent recovery/bridge writes retain normal buffering.

Read [data storage](data-storage.md) for schema ownership, limits, backup and rollback. No SQL indexes, services, new dependencies, speculative database engine or browser-profile migration were introduced. This is a tested storage-hardening update, not proof of production readiness on every filesystem or laptop.

A second review tightened invalid-UTF-8 handling, directory-versus-file errors and case-insensitive saved-app duplicate comparison; those cases were included in the final integrity run. Version 0.7.2 was installed only after confirming no active session, with checksum-matching binaries and a rollback folder. Live migration preserved both records and the empty Library; comparison against the fresh pre-install snapshot confirmed `session.json` and `emergency-days.json` were byte-identical. The automatic migration backup matched the original history bytes, and installed status reported inactive with the browser connected. No quota or normal session was consumed by maintenance.

## Readable Stats and Sessions — 0.7.1

This update changes native record presentation, not session enforcement or the persisted record schema. Native renders of Stats and Sessions were visually inspected with explicitly labelled sample records. The sidebar UI check exercises mixed completion/early/protection outcomes, correct total/average with missing older timing excluded, human-readable duration boundaries, separate safety/protection categories, pause/exit counts and cancellation wording, missing older event counts, stable selected-session retention and narrow card layout. Existing Library and wait-validation checks still pass. The allowlist home UI check and native StudyData/RPC checks passed, including record-write failure recovery and original failure preservation. No restrictive session was started for this UI change; the 0.7.0 protection evidence and outstanding long-session/platform checks remain as documented below. No runtime resource reduction is claimed from a presentation change.

## Sidebar, records, adjustable waits and study-screen acceptance — 0.7.0

The saved user session confirmed `window-switch-failed` with a whole-site resource: the old guard stopped when Windows denied foreground recovery. Whole-site access intentionally permits other pages/videos on the same site; access to unrelated apps/sites is a distinct protection failure. The allowlist guard now defaults to the study screen, keeping approved original windows between desktop covers and the controls. Original window flags are persisted before mutation; newly opened approved app windows are registered through foreground/window-show events and a PID-aware immutable keyboard snapshot. Recovery restores original flags, including after UI failure. No low-level mouse hook was reintroduced.

Hands-on preview report `interactive-1796225911549.json` recorded both Pause and Resume and successful independent recovery. Final cursor/site report `interactive-1796227228308.json` verified that the allowed browser centre was uncovered, an unrelated app's click targets were covered, two protected clicks left the session active, another page on the whole allowed site remained available, an unrelated website was blocked, and recovery/Chrome cleanup succeeded. These used an isolated synthetic lecture, temporary native-host identity, disposable window and 20-second recovery. They do not establish long signed-in video, all gestures/elevation cases or every hardware configuration.

Earlier automated Pause clicks failed even though diagnostic native windows existed. Temporary input traces found no delivered button events. A separate nonrestrictive calibration delivered clicks to ordinary and styled buttons; it did not prove the room controls. The hands-on result supplies that missing control evidence, rather than counting synthetic failures as passes. One supervised attempt aborted before restrictions because browser binding timed out. Binding now filters titles before querying process metadata, reducing unrelated process queries. One cursor/site run passed its protection checks but failed outer cleanup because the test had created two extra tabs; the harness now removes only those test-created tabs, and the full run passed. A private-desktop fixture read raced atomic state replacement; fixture reads now honor the same state mutex as writes.

Verified: 54 Node tests; build and syntax/assets; native protocol/lifecycle, policy, emergency quota and stale-guard recovery; sidebar save/use/remove/settings UI; bounded record/pause accounting and record-write failure recovery; private-desktop timer/lock/shutdown/UI-freeze recovery; newly opened allowed-window registration and restoration of original topmost flags; home/setup/launcher UI checks. Record tests preserve original failure reasons after repeated finish/recovery, reject exit requests after ending, and avoid fabricating older timings. Native records retain 30 sessions and 128 events each; Library holds 100 explicitly saved entries. Easy/Hard waits are validated, fixed at session creation, and restart in full after cancellation; Extreme remains unchanged.

The sidebar is Focus, Stats, Sessions, Library and Settings. Records include configured resource summaries, not inferred per-app attention/use. Settings values apply to the next session within the current window. Existing recovery/quota/history data is preserved. Two isolated home-only resource samples are documented in `performance.md`; this is not a full active-study performance benchmark.

0.7.0 was installed after native status confirmed no active session. Installed binaries and extension files matched the tested stage by hash; a rollback backup was retained. The installed helper reconnected (`browserConnected: true`, `active: false`), and installed home/sidebar UI checks passed. No ordinary focus session or emergency allowance was consumed by installation.

## Scholar's Sanctuary, 0.6.20

The build, 53 Node tests, syntax/assets checks, native home/setup checks, isolated browser lecture checks and private-desktop allowlist/shortcut/recovery suites passed. Native home checks cover wide artwork visibility, collapse at narrow widths, no horizontal scrolling, selection preservation, cancellation and reachable Start controls. Native renders of the actual home, setup, short-window home and floating controls were inspected; they use sample choices and do not start a session. The browser suite uses simulated native transport. No normal-desktop restrictive session was started for this visual update.

The first narrow-width test found a stale horizontal scroll extent after adding the outer artwork container. Recalculating layout after the responsive update resolved that regression. The artwork is embedded in the launcher by the build command; standalone packaging therefore requires no extra art path or download. Two isolated home resource samples were recorded against the old and new builds; see `performance.md` for the observed memory increase and measurement limits. Static artwork and no audio follow the user's explicit choice. Existing real-desktop enforcement acceptance gaps remain unresolved by this visual change.

0.6.20 was installed with no active session and a rollback backup. Binaries and extension assets matched the tested stage; the updated helper reconnected, and installed launcher/home checks passed. The shareable preview ZIP contains the illustrated launcher and setup/recovery guide. No session or emergency allowance was consumed by the update.

## Visual refinement, 0.6.18

The build, all 53 Node tests, syntax/assets, native launcher/home/setup checks, private-desktop allowlist and shortcut/recovery suites, and isolated lecture-browser UI checks passed. The browser suite uses simulated native transport; private-desktop tests do not establish physical input compatibility on the user's normal desktop. No real restrictive session was started for this visual change.

Native renders were inspected for the home, a shorter window, setup, floating controls and pending-exit controls. The first draft overflowed the normal window and was corrected. The home tests now cover narrow-width stacking and reject horizontal scrolling/clipped manual controls. Timer/restriction policy and emergency accounting are unchanged; the existing cancellation regressions still pass. See `ui-review.md` for visual limits and measured binary size.

0.6.18 was installed with no active session and a rollback backup. Installed binaries/assets matched the tested stage. The replacement helper reconnected to one browser profile, and installed launcher/home checks passed. The study-screen prototype remains disabled by default.

## Cancel early-exit requests, 0.6.17

The native authority now supports idempotent `cancelExit` for the active session. It clears only `exitAt`; stale session IDs and ended sessions are rejected. The native floating panel and browser controls expose Cancel exit request during both the waiting and confirmation stages, and clear any typed confirmation when cancelled. A later request starts the full mode-specific wait again. Emergency recovery and its allowance are unchanged.

0.6.17 was installed after confirming no active session. Installed binaries/assets matched the tested stage, the old inactive browser helper was restarted, the new helper reconnected to one profile, and the installed launcher self-test passed. Recovery/quota data was preserved. The study-screen prototype remains disabled by default.

The 53 Node tests, asset/syntax checks, build, isolated native protocol tests and private-desktop allowlist tests passed. Tests cover cancellation after the delay is ready, continued blocking, rejection of finishing a cancelled request, owner checks, stale IDs, repeated cancellation, preserved running/paused study time, and a fresh Hard-mode countdown through the native panel handlers. An isolated browser test also clicked the actual lecture-panel Cancel button and verified clearing, continued rules and a full new Hard wait; its native transport was simulated. These tests do not establish real-desktop click reliability for the separate study-screen prototype. The first private test attempt exposed a missing `exitAt` fixture field; that fixture was corrected and the test rerun.

## Earlier study-screen prototype failures (historical)

During the cancellation update this prototype was gated behind `FOCUS_STUDY_WORKSPACE=1` and disabled by default. Those failures were not acceptance; the later bounded 0.7 checks above are the basis for enabling it.

The user reported never seeing the supervised preview. The test setup had omitted the workspace opt-in from the direct startup RPC child. That environment is now propagated to both the native connection proxy and direct RPC helper. The guard launcher also requests a normal window style instead of a hidden one. Neither correction establishes that the preview is usable.

The corrected real-input-desktop preview still failed to verify Pause/Resume. A subsequent diagnostic found the guard panel and full-screen cover marked visible at on-screen bounds on the Default desktop, but the synthesized Pause click did not change authoritative timer state. The exact cause remains unresolved. Independent recovery returned success. These are failed acceptance checks, not passes. No unlimited on-screen safety-exit button is included; existing independent keyboard recovery remains.

Private-desktop allowlist tests pass against `.test-output/room-visible/dist/FocusHost.exe`, including actual Pause/Resume button-handler messages, hidden startup, timer deadline, hidden-panel restoration and independent recovery. The shortcut/recovery suite also passed, including simulated lock/sleep overlap, shutdown persistence and recovery from a suspended UI thread while paused. Button messages on a non-input desktop do not verify physical clicks or user visibility. The 51 Node tests and asset/syntax checks also passed. Interactive test summaries now persist in `.test-output/interactive-*.json` after temporary browser/profile cleanup, so failed runs retain their evidence.

## Foreground recovery, 0.6.16

Browser refocus requests previously waited behind serialized page-health operations and were discarded after 1.5 seconds. They now run on a separate path, deduplicate by session/request timestamp and cancel when the native session ends. Native safety recovery and the paused-UI watchdog remain active. No mouse interception was reintroduced.

The user authorized a short test on the normal input desktop. An isolated Chrome profile, unique temporary native-host registration, isolated session data, a disposable GUI and an independent 20-second recovery process were used. Two actual synthesized cursor clicks activated the disposable app, Chrome regained focus and native session state stayed active. Explicit recovery then stopped the guard. Initial attempts safely aborted because the harness hid its own click target. Those attempts are failures, not passes. This is narrower evidence than long-session or arbitrary-app compatibility.

## Safety rollback, 0.6.15

The user reported that 0.6.14 made controls unusable after the timer paused. The persisted session ended through the independent emergency shortcut and was stopped. Its mouse interception has been removed, including the mouse-hook test/debug command. The exact physical control failure was not reproduced. Foreground recovery remains unreliable on the user's desktop.

An input-thread watchdog now checks the panel's UI heartbeat independently of the paused countdown. A stalled UI stops the session and terminates its own guard process so Windows releases hooks, hotkeys and windows. The private-desktop regression suspends only the disposable guard UI thread, waits for automatic exit, and checks the recorded reason and hotkey release. System sleep gaps give the UI a fresh lease after wake. The old mouse-hook version is withdrawn from the distributable folder.

0.6.14 addresses cursor switching in browser-only sessions by installing a checked low-level mouse hook. The hook tests the clicked window against prepared browser roots and Focus's own process without reading files or process paths in its callback. Private-desktop tests directly exercise the installed hook handler with lecture/outside coordinates and verify matching button-up suppression, timer expiry and recovery. They do not inject a physical mouse click into the user's desktop. Mixed desktop-app sessions retain foreground recovery and remain an acceptance gap.

## Repository audit, 0.6.13

The audit fixed duplicate system notifications changing timer ownership, expiration racing an automatic pause, stale-guard detection during a system pause, an array-index argument leaking into startup checks, indefinite page notifications during cleanup, loss of tab-unpin recovery state after transient errors, non-finite native start timestamps and state reads retaining an older browser replica. A separate second review pass found the state-read issue after the initial changes.

50 Node tests cover the browser fixes. The compiled native tests cover policy, emergency quotas, framed RPC and disposable targets. Private-desktop tests cover duplicate lock notifications, lock/sleep overlap, manual pause ownership, shutdown cancellation/save, shortcut reservations and release, deadline and independent recovery. Browser integration covers page blocking, draft/video geometry preservation, restoration, helper update and actual Chrome/native startup. Browser session enforcement is simulated in those browser tests. The first native run failed because its quota fixture reused a heartbeat that had expired during the suite. The fixture now supplies a fresh heartbeat for that simulated live guard, while the dedicated stale-guard failure test remains.

No ordinary-desktop restrictive session or physical Ctrl+L test was performed. The physical-key-triggered workstation lock remains unresolved. This audit does not establish production readiness.

Prioritized follow-up work is hands-on signed-in Windows/Chrome/Edge acceptance including the reported physical shortcut, sustained lecture and sleep/wake tests, downloaded PW compatibility, and a browser-store/signed-installer distribution path. Preserve those as acceptance work instead of adding features before reliability is established.

0.6.12 adds automatic pause for lock and sleep, independent overlapping reasons, preservation of manual pause, cancelled-shutdown recovery and saved remaining time on normal shutdown. Private-desktop notification tests cover lock, overlapping sleep/wake, unlock, manual pause preservation and shutdown persistence. These simulate Windows messages without locking or suspending the user's machine. Hard power loss is outside the normal-shutdown save path.

This summarizes the current allowlist app. Historical results through 0.6.2 are preserved under `docs/history/` in the source checkout; old counts are not current verification.

## Coverage

- 45 Node tests: URL/site boundaries, session state, preparation cancellation/cleanup faults, control-listener repair, inventory selection, minimized-window restoration, worker revision/expiry reconciliation, retry/backoff, concurrent native request correlation, host error messages and missing/escaping asset references.
- Native UI self-tests: choices, current-tab updates, invalid input, small-screen Start visibility, startup cancellation/rollback and guided connection acknowledgement. No session is started by these UI checks.
- Native framed protocol and disposable-target tests: session lifecycle, RPC concurrency, timer pause/resume, exit rules, emergency-ledger persistence/calendar reset and missing/stale guard recovery. Personal apps are never enforcement targets.
- Private non-input Windows desktop: actual guard readiness/health, deadline, paused expiry/resume, panel Close hiding without bypassing Extreme, restoration and independent recovery. Tests do not switch the user's input desktop or inject input.
- Isolated Chromium: existing-page attachment without refresh, read-only real HWND binding, URL rules, live inventory, preserved video geometry/drafts, rollback and helper upgrade/wake. Native session transport is simulated; this is not proof of actual Windows enforcement.
- Actual Chromium/native integration: temporary unique test-host registration, real persistent native connection, preparation delivery/readiness, real HWND binding, minimized-window restoration, preserved video geometry/notes and rollback. Synthetic video, isolated state, no session commit or Windows restrictions.

## Startup repair: 0.6.4

The reported timeout was reproduced against the installed 0.6.3 helper using the actual persistent native transport: its RPC correlation overwrote the preparation request ID, so readiness never reached the transaction. Existing tests exercised a one-shot fallback and missed that path. A second regression reproduced automatic inventory replacing the pending preparation. Both regressions pass against 0.6.4. Transport correlation and business request IDs are separate; inventory preserves in-flight preparation.

The selected browser window is restored/focused before binding. The home is a smaller, single-column layout with long-title fitting, hover details, filtered shell/tool app choices and a fixed Start footer. Native checks cover title fitting, retained checks, layout bounds, small-screen Start visibility and cancellation rollback.

The staged artifact passed 45 Node tests and asset checks, launcher/home/setup checks, native policy/calendar/framed-RPC/disposable-target checks, persistent bridge transactions, private-desktop guard checks, current allowlist browser integration, helper update and legacy lecture integration. Actual Chrome/native preparation and rollback passed separately. No restrictive session was started on the normal desktop.

Installed binaries and extension files were hash-checked against the tested stage. Installed launcher/home/setup checks passed; Chrome reconnected on protocol v7 with one profile and five tabs. The updated home was reopened without starting a session. Temporary native integration registry entries were confirmed removed.

Initial browser runs exposed test timing limits: a blocked-navigation wait failed on an expected aborted intermediate navigation; it now waits for the final allowed-links content and asserts its URL. The legacy lecture test timed out once during simultaneous browser testing and passed on retry. The first test-only native proxy buffered frames without flushing; explicit flushing corrected that harness issue before the real Chrome/native pass. These failures are not counted as passes or proof of long-session stability.

Run commands and test prerequisites are in CONTRIBUTING.md. Browser upgrade tests use Developer mode, matching this unpacked preview's installation. Integration results must be recorded against the built artifact before installing it; no normal-desktop restrictive session is authorized as an automated check.

## Known acceptance gaps

Signed-in Chrome/Edge/PW/PWA, all Windows switching/gesture/elevation cases, multiple monitors, sleep/wake, sustained same-lecture CPU/RAM/battery comparisons and uninterrupted long sessions remain unverified. Earlier public signed-out YouTube checks showed a visible, playing picture with unchanged geometry; one historical unexplained pause remains unresolved. Those observations do not establish signed-in or long-session compatibility.

This remains a user-level preview, not an unbreakable kiosk. See architecture.md and performance.md for scope.
