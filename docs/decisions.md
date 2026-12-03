## Latest approved direction — 0.6

The user approved both explicit selection methods: checked open apps/tabs and manual apps/websites/URLs. Default startup no longer depends on current-lecture detection. The existing native app/helper architecture is extended rather than replaced. Fullscreen/player DOM changes are omitted in this mode to preserve playback and free switching between approved resources; normal site fullscreen remains available. Existing timing, exit levels, quota and independent safety remain. See allowlist-architecture.md for implementation and validation.md for evidence; real signed-in Windows acceptance is not complete.
# Current approved design

The user's latest specification supersedes the earlier all-round dashboard prototype.

- Open a supported lecture, launch the native app, auto-detect its player, then start. No source picker.
- Choose each duration and Easy/Hard/Extreme mode explicitly. Do not restore saved study choices.
- Keep the countdown running through video pauses, buffering and completion. Explicit focus-timer pause/resume is allowed; laptop restrictions remain active while paused.
- Preserve normal lecture controls while restricting unrelated apps, pages and common switching shortcuts.
- Fullscreen lecture surface with a minimal floating panel/edge handle. It can disappear completely; Ctrl+Shift+F restores it.
- Two voluntary emergency exits per local calendar day; normal mode exits are separate. Independent safety recovery and automatic unlock.
- Small distribution, measured performance, modular code and meaningful recovery tests.
- No tasks, schedules, breaks, history or additional features in this lecture flow.

Implementation details subject to feedback:

- Easy 30-second wait; Hard five-minute wait plus END; Extreme waits for expiry.
- Voluntary emergency buttons require an eight-second hold and consume quota. The independent keyboard safety chord requires eight seconds and remains unlimited.
- Factory UI defaults and duration buttons are fixed presentation choices, not remembered preferences.
- Native user-level window/input controls and an explicitly installed Chrome/Edge extension. This cannot provide administrator-proof or secure-desktop-proof enforcement.

Technical installation identity and bounded live recovery state are retained as needed for reliable operation. Old source/data are preserved rather than deleted; they are not reused as study defaults.
