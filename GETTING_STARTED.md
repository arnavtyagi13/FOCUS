# Set up and use Focus

Focus runs on Windows with a Chrome or Edge companion. Choose allowed apps/pages, minutes, an exit level and Start.

## Which download do you have?

- **Prepared Focus-Windows-…-preview.zip** — right-click, **Extract All**, keep the folder together, then open **Focus Desktop.exe**.
- **GitHub Code → Download ZIP** — extract the source and run **Build.cmd** first. The build uses the Windows .NET Framework compiler and requires Framework 4.8. Then open **Focus Desktop.exe**.

Choose a permanent folder such as Documents\Focus. Moving the folder later changes the helper path, so reconnect the browser after moving it. Ordinary use needs no Node, Python, web server or npm installation. Those are developer tools.

## Connect your browser once

1. Open the Chrome or Edge profile where you study.
2. Open Focus and choose **Browser help**, or run **Setup.cmd**.
3. Choose the browser and profile in the guide.
4. Open Extensions when prompted. Chrome uses `chrome://extensions`, Edge uses `edge://extensions`.
5. Turn on **Developer mode**, then choose **Load unpacked**.
6. Select **dist → extension** inside your extracted Focus folder. It contains `manifest.json`. Select the folder, rather than the ZIP.
7. Return to the guide and wait for verified connection.

Repeat for each browser/profile you use. This unpacked preview requires Developer mode. A managed school/work browser may prohibit installation. App-only sessions need no browser setup.

## First session

1. Open your lecture and any needed study apps/pages.
2. Open Focus and tick what should stay available.
3. Choose **1 minute**, **Easy**, then **Start focus** for your first check.
4. Confirm the lecture stays visible and controllable, distractions are blocked and normal access returns at expiry.

Ticking an open page or adding **Specific page** allows its URL. YouTube timestamps may change while its video ID stays the same. **Whole website** permits that domain and subdomains, including other YouTube videos if you allow youtube.com.

You can paste a link and press **Add**, or use **Choose app…** for a local executable. Pages update automatically. Select browser pages separately instead of the browser executable.

## Sidebar pages

- **Focus:** choose what stays available and start a session.
- **Stats:** total recorded timer time, timed sessions started today, completion count and average timer time from the latest 30 stored sessions. Scroll down for separate exit/protection/recovery counts and a seven-day breakdown grouped by session start date. Missing older timings are excluded from totals and averages. This is not attention or per-app usage measurement, and the 30-session limit means it is not a complete lifetime/week history.
- **Sessions:** select a row to read the outcome, timer time versus planned duration, exit wait, start/end times, allowed resources and local-time event timeline. Scroll the detail area to read more. Timer pauses are excluded; video pauses/buffering are not. Older sessions may lack timing or events; Focus does not invent them. A session retains its start and latest 127 other events, so counts can be partial when that limit is reached.
- **Library:** check resources in Focus, then choose **Save checked Focus choices** here. **Use selected resource** adds an item to your next Focus choices; it does not start a session. Removing an item does not uninstall its app or delete a file.
- **Settings:** adjust Easy and Hard early-exit waits before starting. Values are seconds: **300 = five minutes**, **600 = ten minutes**. Each wait must be 1–3600 seconds, and Hard must be at least as long as Easy. These adjustments apply within the current app window; they are not saved defaults.

During a running session, reopening Focus restores the compact floating controls. The main sidebar returns after the session ends. The new study screen covers the surrounding desktop/taskbar while keeping approved windows and those controls available. Recovery remains independent of the paused timer.

## Timer and controls

- Video pauses, playback, buffering and completion do not control the focus countdown.
- **Pause timer** pauses study time while restrictions stay active.
- Windows lock and sleep automatically pause study time. Unlocking after waking resumes an automatic pause. A manual pause stays paused.
- A normal shutdown saves remaining time. Reopen Focus, accept **Continue studying**, check restored choices and press Start. Changing minutes replaces the saved duration. Sudden power loss cannot run this save.
- X hides the floating panel. **Ctrl + Shift + F** or reopening Focus restores it.
- Selected tabs are pinned temporarily. Closing one through Chrome's menu can reopen its URL and reload the lecture. Closing the entire prepared browser window can end focus.
- A single-browser session allowing specific pages reserves Ctrl+L and Alt+D. Broader app/website sessions allow broader navigation.
- Version 0.6.14's mouse interception remains withdrawn. Version 0.7 uses a study screen rather than relying on Windows allowing a background app to restore focus. The permitted windows remain on their original rendering surfaces. New windows of an approved app are registered before their temporary window state is changed.
- A bounded desktop check verified allowed-browser visibility, covered unrelated app click targets, whole-site navigation, unrelated-site blocking and recovery. The user separately verified Pause/Resume in a timed preview. Long signed-in sessions, arbitrary elevated apps/gestures and physical-key-triggered workstation locking still require acceptance checks.

| Exit level | Normal early exit |
| --- | --- |
| Easy | Request exit, wait the configured delay (default 30 seconds), confirm. |
| Hard | Request exit, wait the configured delay (default five minutes), type END and confirm. |
| Extreme | Until the timer ends, with emergency/recovery available. |

Changed your mind about leaving? Choose **Cancel exit request** while waiting or before confirming. Your study timer and restrictions stay as they were. Requesting an exit again starts your full configured wait. Settings cannot shorten a wait in an active session. Study duration remains the separate **Minutes** field in Focus.

## Recovery

Hold the panel's **Emergency** button for eight seconds. This voluntary override is limited to twice per local calendar day. Normal Easy/Hard exits do not consume that quota.

Independent recovery is unlimited. Hold **Ctrl + Alt + Shift + F12 for eight seconds**, or run **Recover.cmd**. Windows secure recovery remains available.

The independent shortcut records an emergency release without consuming the voluntary button quota. If the control-panel UI stops checking in, a separate input-thread watchdog releases the guard even while the timer is paused. This remains a preview with the acceptance limits described above.

## Troubleshooting

For data backups or schema rollback, see [Data storage and recovery](docs/data-storage.md). Updates preserve records; version 0.7.2 creates a verified original before upgrading an unversioned history/Library file. Corrupt or unsupported data is reported rather than silently reset.

| Problem | Action |
| --- | --- |
| No pages detected | Check that the extension is enabled in the same browser profile as the lecture. Use Browser help and wait for verified connection. |
| Helper missing/disconnected | Extract the complete folder and keep Focus Desktop.exe beside dist. Reconnect after moving it. |
| Windows cannot reserve Ctrl+L | Another app may own that shortcut. Resolve the conflict before relying on this session mode. |
| Focus ends early | Read the exact message. Reopen Focus to inspect choices. Run Recover.cmd if access stays restricted. |
| Windows PIN screen appears | Unlock normally. The cause of physical-key-triggered Windows locking remains unresolved. Record the keys used and Focus's exact message. |
| Black/paused video or unsupported player | Recover first. Record browser, platform and message. Signed-in PW and all protected players have not been verified. |
| Lecture moves to another URL | Select that required page too, or choose Whole website if its wider access is acceptable. |

Update the app and extension together while no session is active. Extract the complete new package and reconnect. Preserve `%LOCALAPPDATA%\FocusStudy`, which stores recovery, emergency quota, session records and your explicitly saved library. Records retain 30 completed sessions and up to 128 events per session; the library holds up to 100 resources.

Run **Uninstall.cmd**, then remove the extension separately in every browser. Uninstall preserves session data and removes registration belonging to this folder.

## Instructions for a coding assistant

Read **AGENTS.md**, **agent.md**, this guide, **CONTRIBUTING.md** and **docs/architecture.md** first. Identify whether this folder contains source or a prepared package. Check its layout and the user's browser/profile before troubleshooting.

Inspect state read-only before replacing files or recovering. Preserve user data. Use isolated browser profiles and private Windows desktops for automated tests. Report what was simulated and what actually exercised Windows enforcement. A prepared package includes instructions but lacks the complete source and developer tests.

See **docs/validation.md** for actual evidence and remaining acceptance work. Signed-in Chrome/Edge, downloaded PW, long sessions, multiple monitors and sustained performance still need verification.
