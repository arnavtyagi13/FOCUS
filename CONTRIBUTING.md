# Working on Focus

These instructions require the source checkout. The prebuilt ZIP is for running the app, not development.

Read [agent.md](agent.md), then [architecture](docs/architecture.md). Preserve recovery and playback before optimizing or restyling anything. Do not start a restrictive session on someone's normal desktop as an automated test.

## Source map

| Location | Responsibility |
| --- | --- |
| `native/FocusLauncher.cs`, `BrowserSetup.cs` | Windows entry point, browser registration and first-use connection |
| `native/AllowlistHome.cs` | Choices, UI and explicit startup/rollback sequence |
| `native/FocusHost.cs`, `AllowlistSession.cs` | Authoritative session state, validation, native commands and interprocess locking |
| `native/StudyData.cs`, `StudySchema.cs`, `LocalJsonStore.cs` | Bounded history/Library, backed-up schema migration and atomic storage |
| `native/AllowlistGuard.cs`, `LectureShortcutFilter.cs`, `EmergencyBudget.cs` | Foreground restrictions, independent safety and voluntary-exit quota |
| `native/DesktopResources.cs`, `LectureTarget.cs`, `LectureBridge.cs` | Window identity and short-lived browser requests/inventory |
| `extension/worker.js` | Serialized session coordination and native/browser state reconciliation |
| `extension/native-bridge.js` | Framed request correlation, connection lifecycle and retry; no session decisions |
| `extension/allowlist*.js`, `navigation-guard.js` | URL policy, browser preparation, active-page health and navigation controls |
| `tests/`, `tests/fixtures/` | Unit/fault tests and disposable native targets |
| `scripts/` | Build, packaging, checks, integration tests and measurements |
| `docs/history/` | Historical evidence, not current requirements or verification claims |

The old native dashboard and lecture-start screen were removed. Browser/host compatibility modules remain because existing protocols and regression tests use them; `index.html`, `ui.js`, `lecture*`, `youtube.js` and `discovery.js` are not the default interface. Do not delete them based on age alone. Legacy shortcut-target recognition remains for migration.

## Build and verify

Windows uses the existing .NET Framework compiler; no SDK download is required when Framework 4.8 is available. Node is for developer tests only. There are no npm dependencies to install.

```powershell
npm.cmd test
npm.cmd run check
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/build.ps1 -OutputRoot .test-output/dev-build
node scripts/lecture-native-test.mjs .test-output/dev-build/dist/FocusHost.exe
node scripts/native-test.mjs .test-output/dev-build/dist/FocusHost.exe
node scripts/study-data-test.mjs .test-output/dev-build/dist/FocusHost.exe
node scripts/data-integrity-test.mjs .test-output/dev-build/dist/FocusHost.exe
node scripts/bridge-native-test.mjs .test-output/dev-build/dist/FocusHost.exe
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/guard-desktop-test.ps1 -HelperPath .test-output/dev-build/dist/FocusHost.exe -Allowlist
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/guard-desktop-test.ps1 -HelperPath .test-output/dev-build/dist/FocusHost.exe -Shortcuts
```

Run browser checks with an existing Playwright installation and Chromium executable supplied through `FOCUS_PLAYWRIGHT` and `FOCUS_CHROMIUM`:

```powershell
node scripts/allowlist-browser-test.mjs .test-output/dev-build/dist/FocusHost.exe
node scripts/browser-native-test.mjs .test-output/dev-build/dist/FocusHost.exe
node scripts/browser-update-test.mjs
node scripts/lecture-browser-test.mjs
```

The tests use isolated browser identities/profiles and disposable native targets. `browser-native-test.mjs` temporarily registers its own unique Chrome native-host name under HKCU, uses a proxy that forces isolated helper state, and removes that key on completion. It verifies actual Chrome/native preparation and rollback, never committing a restriction session. Other browser tests simulate native session transport; they do not establish real Windows enforcement. `bridge-native-test.mjs` also exercises the persistent native port, without registry changes. See [validation](docs/validation.md) for limits. The asset checker validates manifest assets, literal local imports and HTML references; computed resource paths still need integration checks.

## Release and local updates

The home illustration lives at `assets/sanctuary-study.png`, with its generation prompt in the adjacent Markdown file. `build.ps1` embeds it only into `Focus Desktop.exe`; keep the asset in a source checkout. The helper/guard does not need the image. For isolated home-only resource comparisons, close the ordinary Focus home and run `scripts/home-desktop-test.ps1 -AppPath <launcher> -Label <simple-label>` sequentially for each build. The fixture never switches to its private desktop or starts a focus session; results are under `.test-output/home-fixture/<label>/home-resources.json`.

The allowlist study screen is enabled by default after the bounded 0.7 acceptance checks. `FOCUS_STUDY_WORKSPACE=0` selects the older recovery path for developer comparisons; it is not a user-facing option. The browser/native integration harness explicitly selects room mode with `--workspace`. Real desktop tests require prior user authorization and `--interactive-approved`; `--manual-controls` waits for hands-on Pause/Resume. `--cursor-only --whole-site` exercises window coverage, allowed-browser visibility, permitted same-site navigation and unrelated-site blocking, without claiming to test timer clicks in that run. All restrictive runs use isolated data and independent 20-second recovery, including while paused. Bounded reports persist under `.test-output/interactive-*.json`. Do not infer physical input compatibility from private-desktop button messages. `scripts/study-data-test.mjs` and launcher `--study-pages-ui-test` cover the record/library/settings paths without starting a guard.

`extension/manifest.json` is the release-version source. `package.json` is a private developer command file and intentionally has no duplicate version. Build first; packaging derives its ZIP name from the built extension and removes its own temporary staging folder.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/package.ps1 -AppRoot .test-output/dev-build
```

Do not compile over live binaries. Use a fresh output directory, complete checks, and confirm no session is active before replacing installed files. A connected browser bridge can restart immediately after termination: copy a new helper to a sibling filename, rename the old executable to a workspace backup, then rename the new one into place. Restore the old file if the handoff fails. Verify binary/asset hashes before reconnecting the helper. Do not close personal browser tabs or overwrite installation configuration/recovery data.

## Change discipline

- Keep session authority in the native host; replicas must respect revisions and closed-session identifiers.
- Keep transport, policy, UI and recovery responsibilities separate. Add a class or dependency only for a demonstrated need.
- Test failed preparation, cancellation, expiry and recovery when changing session flow. Never bypass safety to strengthen a mode.
- Use named steps and ordinary control flow instead of compressed multi-action statements.
- Update current summaries when evidence changes. Preserve old observations in history rather than presenting them as current proof.
- Generated output belongs in ignored `dist/` and `.test-output/`. Never package browser profiles, personal configuration or development runtimes.
