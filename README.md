# Focus — choose what stays available

## Download and start

**Windows · Chrome or Microsoft Edge · preview 0.7.2**

1. Download **Focus-Windows-0.7.2-preview.zip** from [GitHub Releases](https://github.com/arnavtyagi13/FOCUS/releases).
2. Right-click the ZIP and choose **Extract All**. Keep the complete folder in a permanent location.
3. Open **Focus Desktop.exe**. Use **Browser help** to connect Chrome or Edge once: enable Developer mode in Extensions, choose **Load unpacked**, and select the package's **dist/extension** folder.
4. Open your study pages/apps, tick what stays available, choose minutes and intensity, then Start. For the first check, use **1 minute / Easy**.

The prepared download needs no programming tools. **Code → Download ZIP** contains source instead: run **Build.cmd** first on Windows with .NET Framework 4.8. See the [step-by-step setup, recovery and troubleshooting guide](GETTING_STARTED.md).

Open **Focus Desktop.exe**, tick the apps and pages you need, choose minutes and an exit level, then press **Start focus**.

You can select currently open apps/tabs, type a specific page or whole website, or use **Choose app…**. These choices are not saved for the next session. A detected lecture is no longer required.

Start with [GETTING_STARTED.md](GETTING_STARTED.md) for installation, daily use, recovery, troubleshooting and instructions for a friend's coding assistant.

Storage formats, integrity checks, verified backups and schema rollback are documented in [Data storage](docs/data-storage.md). Personal records live in Windows LocalAppData and must not be added to the repository or release download.

## Using the current preview

Keep the complete folder together. Open your lecture first, then open Focus. Apps refresh when you return to the window; browser tabs and titles update automatically. There is no Refresh button. Start attaches controls to already-open pages without reloading them, so the lecture and unsaved work stay in place. Both components use protocol v7; update the app and browser helper together.

For app-only sessions, no browser setup is needed. For websites, use **Connect browser** once in each browser/profile you use. The app wakes the installed helper and can reload an older helper through a local connection page without refreshing study tabs. This local preview still requires the browser's Developer mode and Load unpacked controls. The guide walks through them; installation is not yet one click.

## Choose the right scope

- **Tick an open page** or add a **Specific page** to allow that URL. For YouTube, this permits the chosen video and normal timestamp changes, while other video URLs are blocked.
- Choose **Whole website** to permit its domain and subdomains. Allowing youtube.com therefore allows other YouTube videos too.
- Tick or choose a desktop app to allow windows from that executable. Select browser pages separately instead of allowing the entire browser executable.

During focus you can switch between your chosen apps and pages. A study screen covers the surrounding desktop/taskbar while approved windows and the floating controls remain accessible. Unrelated apps are kept open rather than terminated. Existing unapproved browser tabs are preserved and redirected away from focus. Newly opened unapproved tabs show the allowed-links page.

The app does not resize, reparent, or force fullscreen on the player. Use the lecture's normal fullscreen control if you want it. Playback, captions, speed and seeking remain the site's responsibility. Only top-level navigation is filtered; media/CDN requests and embedded frames remain available to avoid breaking playback.

## Timer and controls

The countdown runs independently of video pauses, buffering or completion. **Pause timer** pauses only the countdown; restrictions remain active. **Resume timer** continues it. The compact Windows panel can be hidden completely. Its X/Alt+F4 hides it while focus continues; **Ctrl + Shift + F** restores it. Reopening Focus during a session also restores the panel.

| Level | Normal early exit |
| --- | --- |
| Easy | Request exit, wait the configured delay (default 30 seconds), then confirm. |
| Hard | Request exit, wait the configured delay (default five minutes), then type END and confirm. |
| Extreme | Until the timer ends. |

The restriction policy is the same across levels; only normal early-exit effort changes. Closing the setup window during startup cancels preparation and waits for cleanup. Start remains visible on smaller screens and shows the selected time and mode.

Adjust Easy/Hard exit waits in **Settings** before starting; the active session keeps its chosen wait. Cancelling an exit and requesting again restarts the full wait. **Stats** summarizes recorded timer time, **Sessions** shows outcomes and events, and **Library** saves only resources you explicitly choose to save.

## Safety and automatic release

**Voluntary emergency:** hold the panel's emergency button for eight seconds. Two per local calendar day on this Windows account, shared across sessions. Normal Easy/Hard exits do not use this allowance.

**Independent safety:** hold **Ctrl + Alt + Shift + F12 for eight seconds**, or run **Recover.cmd**. Safety recovery remains unlimited in every mode, including when controls are hidden or the voluntary allowance is exhausted. Windows secure recovery remains available. A user-level app cannot determine whether use of its safety path is a genuine emergency.

The native guard checks its input thread and browser health separately from playback. The session ends if its approved resources close or protection fails. Rules are removed after the browser receives the stop; an unresponsive browser or interrupted bridge can delay that cleanup. Disconnects retry after 250ms and back off up to 30 seconds on repeated failure, with a browser alarm as a suspension fallback. Browser startup also reconciles orphaned rules with native state. No Windows policies, services or permanent keyboard restrictions are installed.

## Preview limits — read before relying on it

This is a user-level focus aid, not an unbreakable kiosk. Administrator/elevated apps, Windows secure screens, extension removal, alternate users, gestures and other OS surfaces can bypass it. Real Chrome/Edge app switching, sleep/wake, multiple monitors, window dialogs and signed-in players still need hands-on acceptance testing.

You can use allowed tabs in the browser windows prepared at Start. New browser windows are not enrolled mid-session. Closing a prepared browser window currently ends the session, even if other selected apps remain open.

Specific page matching preserves the query string (apart from the YouTube video special case) and ignores fragments. Login redirects, changing lesson URLs or course navigation may require choosing the whole provider website. Embedded players are allowed; embedded web navigation is not a complete content security boundary. Same-URL lesson changes need provider-specific support. The downloaded PW app may be a Chrome web app in another profile: connect that profile too. Its signed-in player has not been verified.

## Storage and performance

Uses existing Chrome/Edge and .NET Framework. No browser engine, Node, Python or web server is bundled. A native bridge runs per connected profile and a guard runs during focus. Small files do not mean zero runtime impact. See [measurements](docs/performance.md) for scope and limitations.

No accounts or schedules are required. Session records are stored locally for the last 30 sessions; they measure timer time, not attention. Library saves are explicit, and study choices are not saved automatically. Installation identity, recovery state, short-lived tab inventory and the local emergency ledger are operational state.

An unfinished session is saved on normal shutdown so you can restore its choices and exact remaining time after reopening Focus. Lock and sleep automatically pause study time. Unlocking after waking resumes an automatic pause while preserving a manual pause.

## Build and test

For GitHub source, run **Build.cmd** once. For the complete prebuilt ZIP, open **Focus Desktop.exe**. Node and Playwright are developer test tools only.

```powershell
npm.cmd test
npm.cmd run check
node scripts/lecture-native-test.mjs
node scripts/native-test.mjs
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/guard-desktop-test.ps1 -Allowlist
```

Browser checks: `node scripts/allowlist-browser-test.mjs`, with FOCUS_PLAYWRIGHT and FOCUS_CHROMIUM pointing to installed test tools. Public signed-out YouTube: `node scripts/live-lecture-check.mjs "https://www.youtube.com/watch?v=9EGXs98Encw" --allowlist`. These use isolated profiles and simulated session transport; they never start restrictions on your normal Windows desktop.

See [architecture](docs/architecture.md), [validation](docs/validation.md) and [UI reality check](docs/ui-review.md). Older lecture and general-blocker components remain for compatibility/regression; they are not the default interface.

For the source layout, build/release workflow and contribution rules, see [CONTRIBUTING.md](CONTRIBUTING.md).
