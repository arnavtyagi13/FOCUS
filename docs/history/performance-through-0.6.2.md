## 0.6.2 observations — 28 November 2026

One visible native home, no session, 15.07-second sample: 47.35 MiB average working set, 30.18 MiB private bytes, 0.415% of one CPU core. This excludes Chrome, the native bridge and active guard. The prior app was not open, so a fresh before/after baseline was unavailable; earlier samples below are historical, not a controlled comparison. Short Windows CPU samples have coarse resolution and startup/cache effects. No claim of lower overall resource use or zero impact.

The private-desktop guard startup snapshot was about 39.3 MiB working set and 27.5 MiB private bytes; it is not a sustained average. A full same-lecture baseline/on/off, battery and multi-profile comparison is still outstanding. The release remains under 0.5 MiB of files, excluding existing .NET Framework/browser; no new runtime or dependency was added.
## 0.6.1 native home sample — 26 November 2026

Same laptop, two short sequential idle-home samples, no study session. Old 0.6 home: 15.08s, 35.88 MiB average working set, 31.37 MiB private bytes, 0.104% of one CPU core. Updated home: 15.07s, 47.57 MiB working set, 30.98 MiB private bytes, 0.207% of one CPU core. Scope is only the visible native home; browser, bridge and session guard are excluded. Browser helper reconnection occurred between phases, so these are limited observations, not a controlled complete-system benchmark. Windows CPU counter resolution and cache residency matter over such a short interval.

The faster one-second status updates have a measured cost in this sample; no claim that the redesign lowers total CPU/RAM or has zero impact. No new runtime/dependency or animation timer is bundled. Distributed files remain well under 1 MiB; source/build/test artifacts are excluded from the release. Full same-lecture baseline/off/on and battery measurements remain outstanding. Reproduce the home observation with scripts/home-resources.ps1; raw results are in .test-output/home-before-smooth.json and home-after-smooth.json.
## 0.6 measurements — limited scope

One idle v6 native bridge, isolated empty state, observed for 16.76 seconds: 24.88 MiB average working set, 22.22 MiB private bytes, 0.00% of one CPU core observed at the process timer's resolution. This excludes the browser, launcher and active guard; zero measured change in a brief sample is not zero cost.

The new allowlist guard's private-desktop startup snapshot was about 36.4 MiB working set and 26.5 MiB private bytes. This is not a sustained average or a baseline comparison. The new allowlist browser/guard combination has not had a sustained same-lecture baseline/off/on measurement. Historical 0.5 figures below describe the earlier single-lecture mode and must not be reused as new-mode performance claims.
# Resource observations — 20 November 2026

Environment: Intel Core i7-8665U, 8 logical processors, Windows build 22631 (23H2), test Chromium 149.0.7827.55, existing .NET Framework. The framework's OSVersion reports a compatibility version; it is not the Windows build identification above.

| Scope | Baseline | Active / connected | CPU, percent of one core |
| --- | --- | --- | --- |
| Isolated Chromium, synthetic fullscreen video, extension already installed | 721.0 MiB summed working set | 737.6 MiB | 8.07% → 4.78% |
| Private-desktop window fixture, then same fixture plus real Windows guard | 27.6 MiB summed working set | 68.2 MiB | 0.93% → 3.17% |
| One native bridge with an idle framed watch connection | No bridge | 24.9 MiB working set; 22.3 MiB private bytes | 0.00% observed |

The browser phases lasted 17.8 and 17.7 seconds, after five-second warm-ups. Native phases lasted about 15 seconds each; the bridge sample lasted 17.7 seconds. The synthetic browser fixture uses a canvas video stream rather than normal lecture codec decoding. Native calls in that browser test are simulated. Native guard measurements use a real hook on a non-input desktop and a disposable window fixture. The bridge sample is idle, not an active full-session measurement.

Browser working-set difference: about 16.7 MiB. Native guard component difference: about 40.6 MiB. Do not add these figures to claim a total: they cover separate experiments, and summed working sets can double-count shared pages.

The lower active browser CPU sample does **not** prove a CPU improvement. Short fixed-order samples are affected by warm-up, compositor state and system load. Zero bridge CPU at the counter's resolution does **not** mean zero ongoing cost. GPU and battery were not measured. There is no long signed-in-lecture or full-app baseline yet.

The control path now reuses the existing native watch process for RPC, rather than starting another .NET host for every message. Native protocol tests check that concurrent replies and a state-changing request use the same host PID. This proves process reuse, not a quantified CPU/battery saving. The resident bridge still costs memory per connected profile. Single-message fallback remains available when the persistent connection is absent.

Reproduction scripts: scripts/browser-resources.mjs via FOCUS_BENCHMARK=1 node scripts/lecture-browser-test.mjs; FOCUS_BENCHMARK=1 scripts/guard-desktop-test.ps1; node scripts/bridge-resources.mjs. They require the existing developer test dependencies described in README. Raw results are retained in .test-output and are excluded from Git and the distribution.
