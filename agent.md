# Focus: engineering and product priorities

## Priority order

1. Correctness and reliability.
2. Usefulness.
3. Simplicity and ease of use.
4. Maintainability and measured performance.
5. Aesthetics.

Work as a principal software engineer and architect. Development speed, stronger restrictions, and appearance must not compromise reliable lecture playback, correct session behavior, or safe recovery. Produce the simplest robust solution. Every line, dependency, abstraction, and architectural decision must serve a clear purpose.

## Understand before changing

- Inspect the existing architecture, requirements, state ownership, and working behavior before modifying code.
- Identify and reproduce root causes. Do not layer temporary patches over unexplained failures.
- Preserve working functionality and avoid unnecessary rewrites.
- Follow KISS, DRY, YAGNI, separation of concerns, and pragmatic SOLID principles.
- Use appropriate native APIs and existing functionality instead of reinventing solutions.

## Implementation standards

- Write concise, expressive, production-quality code. Prefer two clear, safe lines over twenty unnecessary ones; do not compress code at the expense of readability or error handling.
- Avoid overengineering, unnecessary abstractions, dependencies, boilerplate, duplicate logic, and dead code.
- Organize files, functions, classes, and modules systematically, with clear responsibilities and consistent naming.
- Maintain a single authoritative source of truth for shared session state. Treat replicas and UI state explicitly; prevent stale snapshots from overwriting newer state.
- Anticipate races, overlapping operations, interrupted startup, crashes, stale connections, sleep/wake, clock changes, memory leaks, security risks, and partial cleanup.
- Never silently hide actionable errors or leave incomplete implementations behind optimistic success indicators.
- Review, simplify, and refactor changes before finalizing them.

## Product scope

- Latest user direction supersedes the earlier single-lecture-only configuration: the user wants an allowlist of selected apps, websites, and specific URLs, with access restricted to that chosen set during a session.
- Do not make automatic current-tab/lecture detection a prerequisite for selecting allowed resources. The user approved both selection methods: ticking open tabs/apps and manually adding websites, URLs, or apps.
- Preserve the established timing, exit levels, emergency allowance, independent safety recovery, state correctness, and performance priorities while adapting to this broader scope. Earlier single-lecture descriptions below describe the existing implementation rather than a limit on the newly requested product.
- Build on the existing Windows app carefully; do not replace the architecture without a demonstrated need.
- Offer checked open apps/tabs and manual apps, websites or URLs. Lecture detection may help selection but must not gate startup. Keep the chosen set, duration, exit intensity and Start clear, after unavoidable first-use browser connection.
- Distinguish verified adapters from experimental compatibility. Never imply that every video site or protected player works.
- Restrict unrelated apps, tabs, websites, and shortcuts without breaking lecture playback or normal lecture controls. Preserve pre-existing work.
- Keep the countdown independent of playing, video pauses, buffering, and video completion. Explicit focus-timer pause/resume is allowed; restrictions remain active while the timer is paused.
- Automatically pause study time during Windows lock and sleep. Resume after both have ended, preserving an earlier manual pause. Save remaining time on normal shutdown and offer continuation when Focus is reopened. The unfinished session is recovery state, not a saved study preference.
- Verify restriction health independently of playback state. A playing video, detected title, connected browser, or running timer does not prove protection is healthy or the picture is visible.
- Provide compact controls that can disappear completely and be restored with Ctrl + Shift + F.
- Provide Easy, Hard, and Extreme modes with progressively harder normal early exits.
- Allow cancellation of a pending normal early-exit request, including after its wait completes. Cancellation preserves the focus timer, restrictions and emergency allowance. A later request starts the full configured wait again (defaults: 30 seconds for Easy, five minutes for Hard).
- Limit voluntary emergency overrides to two per local calendar day. Normal Easy/Hard exits do not consume that allowance.
- Retain dependable independent safety recovery, crash recovery, and automatic unlocking, regardless of quota or intensity. Do not sacrifice recovery for stronger enforcement.
- Use one consistent, minimal, intuitive design. Remove unnecessary steps, visual clutter, and resource consumption.
- Routine use must not require manual list refresh or lecture-page reloads. Keep open resources updated automatically, attach controls to existing pages in place and reconnect an installed helper without disturbing playback. First-time installation and tested upgrade handling must remain explicit.
- Do not add accounts, dashboards, schedules, analytics, tasks, saved study preferences, or other unrequested features. Installation identity and bounded recovery/quota state are necessary operational state, not saved study preferences.
- Latest explicit scope adds functional Focus, Stats, Sessions, Library and Settings sidebar pages. Record session starts, pauses/resumes, exit requests/cancellations, completion and protection failures; summarize recorded timer time without claiming attention. Library resources are saved only through an explicit user action. Easy/Hard exit waits can be adjusted before starting; Extreme remains until timer completion. Keep each active session's chosen wait immutable and restart that full wait after cancelling and re-requesting an exit.
- Do not assume new preferences about frameworks, programming languages, layout, privacy features, or enforcement strength. Explain material tradeoffs and resolve consequential product choices with the user.

## Verification and evidence

- Write meaningful tests for normal behavior, edge cases, races, failed startup, and recovery. Avoid tests that merely mirror the implementation.
- Test actual rendered video, tab/window behavior, cleanup, and emergency recovery. A mock lecture graphic or simulated native response cannot establish live-player or Windows enforcement compatibility.
- Inspect real-world scenarios when access is available. State precisely when browser access, authentication, platform access, or other constraints prevent verification.
- Keep tests isolated from the user's normal desktop, browser profiles, and data wherever possible. Never start a real restrictive session without the user's authorization.
- Measure resource usage against a stated baseline. Report environment, duration, processes included, and limitations. Small binaries and brief startup snapshots are not evidence of low total CPU, RAM, GPU, battery, or storage cost.
- Never promise zero performance impact or an unbreakable Windows kiosk.
- Never claim functionality was verified without testing it. Separate implemented behavior, automated evidence, manual evidence, and remaining acceptance work.
- Report failures and incomplete work candidly. Do not describe the app as polished, premium, production-ready, or reliable beyond the evidence.

## Known failures to guard against

- A real YouTube/Chrome session produced black video with audio and allowed use of another tab.
- Version 0.4.2 addresses reproduced player-ancestor clipping and missing new-tab/window enforcement paths. Isolated regression tests passed, but the user's exact signed-in Chrome lecture was not verified.
- Version 0.5 additionally identifies the zero-height inner video container on the actual public YouTube lecture and verifies the picture in signed-out isolated Chromium. Its native transport is simulated in that live-player check; full signed-in acceptance remains separate.
- Live Physics Wallah/Vimeo compatibility and sustained same-lecture resource comparisons remain acceptance work unless later evidence explicitly resolves them.
- Read the current architecture and validation documents for implementation details. Update their evidence when behavior changes; historical test counts and earlier success claims are not current proof.
