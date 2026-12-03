# UI reality check

## 0.7.1 readable Stats and Sessions

Stats uses four indigo summary cards, separate outcome categories and a seven-day list grouped by session start date, all bounded to the latest 30 records. Missing older timer measurements are explicitly excluded from the total and average. Sessions has two-line, keyboard-accessible rows, stable selection by session ID, human-readable durations, a structured summary, configured resources and a spaced local-time timeline. Unknown older events are unavailable rather than zero; capped event counts are labelled partial. Cards stack in narrow windows and outcome text expands rather than clipping. Existing artwork, session controls, persistence and protection are unchanged. No charts, animations, polling or dependencies were added.

## 0.7.0 functional sidebar

The user's latest request explicitly adds the five sidebar destinations shown in their reference: Focus, Stats, Sessions, Library and Settings. The former decorative binding now uses real keyboard-accessible buttons with gold icons and a selected state. Stats summarizes recorded focus-timer time; Sessions shows bounded timelines and configured resource summaries; Library explicitly saves/uses/removes chosen links/apps; Settings adjusts Easy/Hard waits before starting. No account, schedule, automatic study-choice saving or new asset pack was added. Settings changes are window-local, and active waits remain immutable.

Native renders of all five pages were inspected, including the sample-data labels. Native UI checks exercise sidebar navigation, preserved Focus choices, narrow layout, explicit library actions and invalid wait ordering. The sidebar remains available when the artwork collapses. Existing floating controls remain the active-session surface; reopening Focus during study reveals that panel. Standard Windows title bars, scrollbars and checkbox rendering remain.

## 0.6.20 — The Scholar's Sanctuary

The user's supplied concept now guides the native home: ink black, walnut, parchment, antique gold and indigo; Georgia serif headings; parchment-gradient choice cards with fine ornamental corners; a lotus-decorated gold Start button; and a still scholar's-study illustration. The illustration contains shoji light, brass lantern, bonsai, books, tea and indigo botanical textiles. It was generated with the built-in image tool; the original prompt and asset provenance are in `assets/sanctuary-study.md`.

The user explicitly chose still artwork for lower resource use. There is no decorative animation, ambient audio, new navigation destination, font download or runtime dependency. The narrow indigo binding is decorative rather than a sidebar of nonworking Stats/Library buttons. The wider home includes artwork only at 960 logical pixels or above; narrower screens retain the focus controls and pinned Start footer. The artwork is embedded in the launcher, loaded when painted and disposed with its home window. The guard does not contain or load the illustration.

Real native renders were inspected for wide/short home, setup and pending-exit controls. A width-change regression initially retained an old horizontal scroll extent; an explicit layout pass after the responsive update corrected it. Tests now exercise collapsing and restoring the artwork, retained choices, narrow-field stacking and footer access. This is an interpretation of the supplied concept, not a pixel-identical replica: title bars, checkboxes and dropdown arrows remain native, and the compact session controls prioritize readability over scenery. Full DPI/accessibility acceptance remains outstanding. Measured resource costs and their limits are in `performance.md`.

## 0.6.19 colour refinement

The user requested a different palette after reviewing 0.6.18. Midnight navy (#171b25), slate surfaces (#222838), ivory text (#f5f0e8) and periwinkle blue (#a9c2ff) replace charcoal/mint across native home/setup/controls and the browser lecture panel. Primary hover/pressed colours now live alongside the other shared native tokens. Layout, session logic and safety behavior were not modified.

Native renders were inspected. Calculated solid-colour contrast is 15.17:1 for main text on the background, 7.21:1 for secondary text on cards, and 8.66:1 for primary-button text. This is a colour-pair check, not a full accessibility audit. The build, home/setup UI checks and syntax/assets checks passed for this palette change.

## 0.6.18 visual refinement

The native home now uses padded page/app surfaces, larger list rows, a clearer heading and quieter section labels. Duration, exit difficulty and Start fit the normal 640×606 logical window. On shorter windows the content scrolls vertically while Start stays in the footer. A narrower layout stacks manual address entry and exit-policy text instead of adding horizontal scrolling. The one-time setup and browser lecture panel now share the native charcoal/mint palette. Shared buttons have outlined secondary states, pressed feedback and keyboard focus cues; selectors draw readable dark text areas while keeping native selection behavior.

Rendered home, short-window home, setup, floating timer and pending-exit timer images were inspected. The first larger layout hid the duration controls and was revised before acceptance. UI checks pass at 600×440 and 400×580 logical sizes, including footer access, manual-field stacking, title fitting and preserved selection. The keyboard order follows pages, apps, manual entry, duration and intensity before Start. Off-screen control renders use inert sample state and start no session or Windows restrictions.

This remains Windows Forms with native title bars, checkboxes, dropdown arrows and scrollbars. The render environment is not proof of every DPI, monitor or accessibility configuration. The UI update does not resolve the separately documented enforcement acceptance gaps. No image/font packs, dependencies or recurring animation timers were added. Compared with 0.6.17, the helper and launcher together grew by 9,728 bytes; this is a storage measurement, not a CPU/RAM/battery benchmark.

## Previous layout

The default interface is a styled Windows Forms preview: checked apps/pages, manual addresses, minutes, exit mode and Start. Open pages update automatically. Start stays in a footer on small screens and summarizes time/mode; choices can scroll. Closing the session panel hides it; Ctrl+Shift+F restores it. Whole-website mode explains that other videos on the same website remain allowed.

The dark palette, mint primary button and shared control painter are consistent across the main surfaces. Standard native lists, inputs and scrollbars remain visible; narrow layouts require scrolling. Fixed logical content width, DPI/accessibility coverage and actual floating-panel ergonomics remain limitations. This is not an exceptionally polished or fully validated daily-use product.

Version 0.6.4 replaces the oversized side-by-side lists with a compact single-column layout, placing open pages first. System shell, input, settings and tool windows are removed from automatic app choices; manually adding apps remains available. Long titles are shortened to fit, with their full title and address on hover. The overlapping update/help row is removed. Selection, minutes and exit difficulty remain visible without adding steps.

UI checks cover long-title fitting, retained selection, control bounds and small-screen Start visibility. These improvements do not change the underlying native controls into a bespoke interface. Actual signed-in players and full normal-desktop enforcement remain acceptance work.

Historical reviews are preserved under `docs/history/` in the source checkout. Current design and behavior are described in architecture.md.
