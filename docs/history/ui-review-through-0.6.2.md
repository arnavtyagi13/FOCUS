## Current 0.6.2 usability review — 28 November 2026

Start is pinned in a footer and includes the chosen minutes and difficulty. Choices scroll on smaller screens; no small-screen Start button is stranded below the desktop edge. Whole-website mode explicitly explains that other YouTube videos remain available; Specific page prompts for a lecture link. Input accessibility names and native keyboard controls are retained. Closing the session panel hides it instead of accidentally quitting; closing during startup completes cancellation first.

Default and 600x440 renders were inspected. The narrower render requires scrolling to reach parts of the choices; this is a fallback, not an ideal phone-like layout. The native control styling and fixed logical content width remain constraints. No animation timer/dependency or decorative content was added. This is a practical clarity/reliability improvement, not proof of exceptional polish or fully verified accessibility.
## Current 0.6.1 UI — 26 November 2026

Removed manual Refresh. Open tabs/titles update automatically; returning to Focus updates open apps. Changes preserve checked items and scrolling. Start prepares already-open pages without refreshing the player. Connect browser wakes/updates the helper locally before showing installation guidance, and a Start click continues after a successful connection.

The home, connection guide and session buttons now share a muted dark palette, mint primary action, rounded buttons, hover/focus feedback and clearer empty-list guidance. No animation timer or new UI framework. The window remains fixed in size and uses standard native lists/inputs; long titles, mixed native control chrome, DPI/accessibility and real session-panel ergonomics remain limits. This is a concrete usability cleanup, not an exceptionally polished or fully validated product claim.

The earlier explicit-refresh observations below describe 0.6 and are superseded here. First-time unpacked-extension installation still has unavoidable browser installation controls. Signed-in player and full Windows switching acceptance remain outstanding.
## Current 0.6 interface reality check

The default home now has two checked lists for apps and pages, one address field with Specific page/Whole website, Choose app, browser setup, minutes, exit level and Start. No lecture-detection gate or saved study choices. The session panel is a native 314x246 window with pause, hide, early exit and voluntary emergency recovery. Reopening Focus or Ctrl+Shift+F restores hidden controls.

This reduces ambiguity about what is permitted, but it is still a styled Windows Forms preview. Standard white inputs, fixed dimensions, dense lists and a relatively large setup screen are visible limitations. Long titles scroll horizontally; removing a choice means unticking it. Open-item refresh is explicit, not continuously synchronized tab discovery. Browser extension installation still involves Developer mode/Load unpacked. It is not a frictionless installer or an exceptionally polished native design.

The new mode deliberately leaves player layout/fullscreen to the website, avoiding the old forced-layout failure class. Visible recommendations/chat remain on YouTube, although unapproved top-level links are blocked. A full-site allowance intentionally allows navigation within that site. URL rules cannot identify unrelated education within an allowed same-page app. Keep these limits clear in the UI rather than implying content understanding.

The start screen and player were visually inspected in isolated renders/browser tests. Actual floating-panel ergonomics, DPI/keyboard accessibility across common laptop sizes, real Chrome/Edge switching and PW's signed-in player still need acceptance. Reliability and selection clarity improved; production quality and premium polish have not been established.
# UI/UX reality check — 20 November 2026

## Update for 0.5

The panel is now 320 pixels wide with solid surfaces, a smaller sans-serif timer, no repeated percentage, and a separate restriction-health status. The native home window is smaller and the branding is consistently Focus. A real public YouTube picture was verified after fixing a zero-height inner video container; signed-in Chrome/PW acceptance and long-session performance work remain. These changes address parts of the review, not every usability or reliability concern.

## Historical review of 0.4.2

The current product is a styled Windows prototype. It is not a polished, reliably validated daily-use study app. A real YouTube session produced a black picture with sound, and the user could use another tab. Those failures take priority over visual refinements.

## What the interface actually contains

| Surface | Current behavior | Practical weakness |
| --- | --- | --- |
| Windows start window | Detected title, minutes, Easy/Hard/Extreme and Begin focus; setup and shortcut links | Large decorative headings use space that could make the lecture and controls clearer. Fixed layouts and ordinary Windows controls do not match the floating panel completely. |
| Connection guide | Four progressive steps, copied folder location, illustrated switch, live browser acknowledgement | Better than the original form, but local extension installation still requires technical browser buttons and switching between windows. It is not one-click installation. |
| Expanded floating panel | Remaining time, playback badge, progress, mode, pause/resume, hide and early exit | At 470 CSS pixels wide it can cover roughly one third of a 1440-pixel lecture view. The clock, progress and percentage repeat similar information. This is a large control card, not a minimal floating panel. |
| Collapsed or hidden controls | Narrow edge handle, or fully invisible until Ctrl+Shift+F | The handle is hard to discover. Fully hiding controls transfers the burden to remembering a keyboard shortcut. |
| Recovery controls | Normal mode exits, quota-limited voluntary override and independent safety chord | Several similar-sounding exit paths require explanation. A four-key safety chord is awkward. Their differences are technically deliberate but not yet expressed simply enough. |

## Visual design

The restrained lavender palette, spacing and serif timer give a reasonably coherent visual direction. Those are useful foundations, not proof of premium design. “Focus” and “still.” branding are inconsistent. Native title bars, dropdowns, numerical input and browser installation dialogs make the experience feel like several joined parts. Important explanations use very small muted text. Large headings and effects make screenshots look more finished than the interaction really is.

Blur and animation are decorative costs; their CPU/GPU/battery impact has not been measured. Small distribution size does not prove low running resource use.

## State and trust

“Lecture playing” reports the media element's playback state. It does not prove the picture is visible or that tab/app restrictions are healthy. The reported failure is direct evidence of that distinction. Finding a title or video element is also different from successfully displaying and restricting it. A trustworthy interface needs clear, accurate states rather than optimistic success labels.

Focus-timer pause and video pause are separate, as requested, but the current screen makes users infer which one is paused from a button and a playback badge. This distinction should be readable at a glance. The exit levels need their actual consequences close to the choices, rather than relying on the names Easy/Hard/Extreme.

## Validation correction

Earlier browser tests used a synthetic lecture with a separate HTML board graphic over the video. That could look correct while the actual video was clipped. They also tested HTTP navigation and tab reactivation, not the full new-tab/window behavior the user encountered. Passing those tests did not establish real YouTube compatibility or dependable laptop-wide blocking. Previous descriptions overstated readiness.

The 0.4.2 regression adds a transformed, paint-contained ancestor and checks the actual rendered video pixels. The old code fails that clipping test; the fix passes it. New-tab rejection and existing-tab/window retention/focus restoration are exercised in isolated Chromium. These are better tests, still not a verification of the user's live signed-in Chrome lecture, Chrome extensions, ads or every Windows interaction.

## Work order

1. Verify visible video and tab/window enforcement on a real lecture with reliable recovery available.
2. Make timer, media and protection state unambiguous.
3. Reduce the active panel to the small amount of information needed while studying; reveal secondary actions on demand.
4. Use consistent names, readable text and plain exit descriptions.
5. Validate real display scaling, keyboard use and long-session resource impact before calling the app polished or lightweight in operation.

No new schedules, dashboards, accounts or study-preference storage are proposed by this review.
