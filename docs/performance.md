# Performance evidence

No zero-impact claim or fixed resource target has been adopted. Small binaries do not prove low total CPU, RAM, GPU or battery cost.

## Sidebar candidate, 2 December 2026

Two sequential isolated home-only samples compared installed 0.6.20 with the 0.7 sidebar candidate, with empty choices, no browser/session/guard, on a private non-input desktop after redraw. The same native fixture and eight logical processors were used. The 15.19/15.24-second samples averaged 51.18/53.73 MiB working set and 34.14/37.15 MiB private bytes. CPU was 0/0.308% of one core at the process counter's resolution. This single short comparison shows about 2.55 MiB additional working set and 3.01 MiB private memory for the sidebar candidate, not an established CPU trend. It preceded final record-metadata/doc refinements. Raw files: `.test-output/home-fixture/sidebar-{baseline,current}/home-resources.json`.

The same embedded still illustration is retained. Sidebar data loads on page selection; there is no new animation/audio loop or production dependency. Session events are bounded in the existing authoritative state and completed summaries persist once terminal; record-storage errors are surfaced without blocking recovery. The new study-screen window/compositor costs, real browser, long lectures, GPU and battery are outside these home-only samples. A matched active-study benchmark remains necessary for those claims.

## Scholar's Sanctuary home, 2 December 2026

Two sequential isolated home measurements compared installed 0.6.19 with the 0.6.20 illustrated build, on a private non-input Windows desktop, after explicitly redrawing the window. Both used isolated storage, empty choices and no browser, focus session, active guard, audio or animation. The process reported eight logical processors and the .NET compatibility OS string `Microsoft Windows NT 6.2.9200.0`; that string is not proof of the actual Windows edition. Each sample ran for approximately 15.22 seconds.

| Home process only | 0.6.19 baseline | Illustrated 0.6.20 |
| --- | ---: | ---: |
| Average working set | 40.61 MiB | 51.14 MiB |
| Average private bytes | 27.22 MiB | 33.78 MiB |
| CPU seconds during sample | 0.03125 | 0 at counter resolution |
| CPU as a percentage of one core | 0.205% | 0% at counter resolution |

The illustrated home used approximately 10.53 MiB more working set and 6.56 MiB more private memory in this single comparison. No CPU improvement is claimed: the samples are short, sequential and sensitive to timer resolution and background load. Private-desktop redraws do not measure ordinary on-screen compositing, GPU, battery or active-lecture behavior. Raw outputs are `.test-output/home-fixture/{baseline,sanctuary}/home-resources.json`; rerun using `scripts/home-desktop-test.ps1` with the ordinary Focus home closed.

The generated PNG is 2,821,092 bytes. It is embedded only in the launcher: its size grew from 168,960 to 2,996,224 bytes; the guard/helper is 100,864 bytes. No separate image file is required in the distributed app. The home disposes its bitmap and exits after successful session startup, so the illustration is not retained by the active guard. This does not establish zero performance impact for an entire study session.

## Existing observations

Repository audit, 2 December 2026. Two sequential isolated idle-bridge samples compared the installed 0.6.12 helper with the audit build. The 16.09/16.16-second samples averaged 27,952,128/27,943,936 working-set bytes and 23,375,872/23,371,776 private bytes. Both measured zero CPU at the process counter's resolution. These samples exclude Chrome, an active guard and the UI. The differences are too small to claim a performance improvement. No dependency or background service was added.

The installed 0.6.4 home, visible and idle with Chrome connected but no session, averaged 46.61 MiB working set and 29.54 MiB private bytes over 15.10 seconds, using 0.103% of one CPU core. This includes only the home process; Chrome, the bridge and an active guard are excluded. Different timing and state prevent a controlled comparison with the prior observation below.

29 November 2026, 0.6.4 staged build, isolated idle native messaging bridge only: 17.45 seconds, 24.88 MiB average working set, 22.26 MiB private bytes, 0% sampled CPU of one core at the process counter's resolution. No browser or session was included; zero measured CPU does not mean zero cost. A separate private-desktop active guard startup snapshot was 40.17 MiB working set and 25.95 MiB private bytes. No matched prior-build runtime baseline was measured for this repair, so no runtime improvement is claimed. The final launcher/helper sizes are 147,456 and 81,920 bytes; no production dependency was added.

28 November 2026, visible native home only, no session: a 15.07-second sample reported 47.35 MiB average working set, 30.18 MiB private bytes and 0.415% of one CPU core. Browser, bridge and active guard were excluded. The prior app was not open, so this was not a controlled before/after comparison.

A private-desktop guard startup snapshot was about 39.3 MiB working set and 27.5 MiB private bytes. It was not a sustained average. More historical measurements and their limits are preserved in `docs/history/performance-through-0.6.2.md` in the source checkout.

## Cleanup scope

The Windows app binary fell from 185,856 to 144,384 bytes (22.3% smaller); the helper fell from 80,896 to 80,384 bytes. The first cleanup ZIP was 158,976 bytes versus 191,531 for 0.6.2; final documentation can change archive size slightly. These are file-size observations, not measured runtime savings. Native connection code was moved into a transport module without a new dependency or polling/animation loop. Browser-only startup no longer enumerates desktop apps unnecessarily.

Fifteen obsolete release-staging folders (5,807,222 bytes) were removed after path/reparse-point/running-process checks. Historical evidence and rollback backups were retained; new packaging cleans its own stage on success and failure.

A full same-lecture baseline/off/on comparison, including browser, native bridge, guard, profiles, disk writes, startup peaks and battery, remains outstanding. Repeat measurements after material runtime changes and retain the environment, duration and process scope.
