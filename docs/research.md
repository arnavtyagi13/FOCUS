# Research — 19 November 2026

The user asked for an all-round Windows study blocker, including Chrome/Edge support, one or several selected lectures/apps, time per selected activity, optional written tasks, and post-session task completion. Easy/Hard/Extreme exit levels were requested; the specific delays remain adjustable prototype choices. The earlier ROUTINE research report is background, not an approved specification.

## Existing project

Read-only inspection of the earlier local `ROUTINE` project confirmed `Ekagra/main.py -> server.py -> safe_guard.py + site_guard.py`. Useful ideas: selected distraction apps, explicit focus sessions, simple status, and optional session records. The existing dashboard's other features were not carried over automatically.

The active site blocker edits hosts entries, so it cannot distinguish YouTube videos. Its cleanup state is in memory; timer threads can overlap and affect later sessions. The HTTP API reflects Origins and lacks authentication for control requests. The fresh implementation uses browser URL rules, unique session IDs, serialized session mutations, durable deadlines, and an explicitly registered native-messaging host. No old enforcement code was copied.

## Internet and GitHub references

These are implementation references, not independently measured performance rankings or endorsements.

| Reference | What we learned | Boundary |
| --- | --- | --- |
| [LeechBlock NG Chrome](https://github.com/proginosko/LeechBlockNG-chrome) | Explicit site rules and exceptions are a practical browser-layer pattern. | Its wider scheduling/options need not become our scope. |
| [Specific YouTube exception discussion](https://github.com/proginosko/LeechBlockNG/discussions/626) | The maintainer documents allowing individual watch URLs. | We normalize video identities rather than require an identical query string. |
| [Unhook](https://unhook.app/) | Removing suggestions reduces paths into unrelated viewing. | Hiding UI is separate from navigation enforcement. |
| [Cold Turkey features](https://getcoldturkey.com/features/) | Useful benchmark for website exceptions, Windows app selection, and deliberate exit friction. | Vendor feature descriptions do not establish performance or bypass resistance. |
| [ActivityWatch](https://github.com/ActivityWatch/activitywatch) | Activity measurement is a distinct concern from session timers. | We do not embed its full tracking stack. |
| [Focuser](https://github.com/aadeshrao123/Focuser) | Another open-source example combining app/site blocking and browser integration. | Repository overview reviewed; not adopted or security-audited. |
| [Still](https://github.com/limpy183-dev/Still) | Documents Windows plus Chrome/Edge architecture with service/AppLocker enforcement. | Its privileged machinery would add setup and recovery requirements; not copied. |

## Official API checks

- [Declarative request rules](https://developer.chrome.com/docs/extensions/reference/api/declarativeNetRequest): browser-managed network rules avoid a permanent JavaScript URL-polling loop. Dynamic rules persist across browser sessions; the application must clean them up on expiry/recovery.
- [Navigation events](https://developer.chrome.com/docs/extensions/reference/api/webNavigation): history-state navigation needs checks because a single-page site can change URL without a full network navigation.
- [Chrome native messaging](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging) and [Edge native messaging](https://learn.microsoft.com/en-us/microsoft-edge/extensions/developer-guide/native-messaging): communicate through standard input/output, with explicit allowed extension identities. No unauthenticated localhost web API is needed.
- [Development installation](https://developer.chrome.com/docs/extensions/get-started/tutorial/hello-world): unpacked loading is appropriate for the GitHub preview. A broader release would need a separately considered extension distribution process.
- [Manifest key](https://developer.chrome.com/docs/extensions/reference/manifest/key) maintains a consistent unpacked extension identity, removing the need to copy a generated ID during first-run setup. [Edge sideloading](https://learn.microsoft.com/en-us/microsoft-edge/extensions/getting-started/extension-sideloading) confirms the explicit developer-mode Load unpacked step. The launcher guides this step rather than silently changing browser installation settings.
- [WebView2 distribution](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution): a shared runtime can save space but is still a dependency. This prototype uses the user's browser for the UI instead of adding another view runtime.

## Initial implementation choice

The current app uses a native Windows Forms interface plus a small .NET Framework guard and optional Chromium extension. The browser-first launcher was replaced after the user explicitly found it too complicated. Desktop sessions do not require a browser. Browser-specific policy is pushed through native messaging when an extension is connected. The development laptop already has the Framework compiler, avoiding a new SDK download or bundled language runtime for this prototype. This is not a measured claim that C# beats every alternative. Build/output sizes and live resource use must be measured separately, including persistent bridge processes. GitHub source reuse would require license review; this implementation was written from scratch.
