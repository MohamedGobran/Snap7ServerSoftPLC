# F001 — Stability, crash fixes and logging: Tasks

| | |
|---|---|
| Status | Verifying (development done; owner checks open) |
| PRD | [prd.md](prd.md) |
| Branch | `feature/F001-stability-logging` (baseline F000 = `9cc6a3a`) |
| Date | 2026-11-27 |

## Tasks
| ID | Task | Requirements | Done when | Status |
|----|------|--------------|-----------|--------|
| T-01 | Add logging packages; `AppLog`, `ThreadIdEnricher` | FR-5, FR-14, FR-16 | Builds; log file written at startup | ☑ Done |
| T-02 | `AppPaths`: log folder with fallback, absolute DB path, open folder | FR-5, FR-13 | DB and log paths resolved as in spec S-2 | ☑ Done |
| T-03 | `Program.Main`: banner, global handlers, fatal startup path | FR-6, FR-7 | Handlers registered before the first window | ☑ Done |
| T-04 | `SessionMarker` and the previous-session notice | FR-7, FR-8 | Marker written, removed on clean exit, reported after an unclean end | ☑ Done |
| T-05 | `HealthMonitor` and GC stress switch | FR-9, FR-16 | Health line every 60 s; GC stress on via env var | ☑ Done |
| T-06 | Root the snap7 callback; event mask; safe `OnServerEvent` | FR-1, FR-2, FR-3 | Delegate in a field; callback can't throw; IP in event text | ☑ Done |
| T-07 | `Report()` / `RaiseStatusChanged` replace all `StatusChanged?.Invoke` | FR-2, FR-5 | No direct invokes left; exceptions passed to the log | ☑ Done |
| T-08 | Form1: status queue, `BeginInvoke` for refresh, guarded timer, close order | FR-2, FR-4 | No `Invoke` in Form1 | ☑ Done |
| T-09 | Bounded stop, shutdown order, `S7Server.Dispose` | FR-4 | Stop waits ≤ 5 s; native server destroyed after stop | ☑ Done |
| T-10 | Registration lifecycle; values written at load | FR-11, FR-12 | Register on start, unregister on stop, resize and remove correct | ☑ Done |
| T-11 | Bounded on-screen log; Open log folder link and context menu | FR-10 | ≤ ~1,200 lines kept; folder opens | ☑ Done |
| T-12 | Publish profile: Release + empty the folder first | FR-15 | Profile updated; old files removed by VS and CLI publish | ☑ Done |
| T-13 | User guide: logs, troubleshooting, diagnostics switches, publishing | Release criteria | Section added | ☑ Done |
| T-14 | Verification run and results | All | Verification table filled in | ◐ Mine done; owner items open (see below) |
| T-15 | Fix: VS publish still shipped an x86 `e_sqlite3.dll` (found by the owner on another PC) — always copy native assets, cwd-independent folder cleanup in `Directory.Build.targets`, startup native-DLL check | FR-15, FR-7 | Publish over a stale x86 DLL yields x64; startup names a wrong DLL | ☑ Done (runtime check not run here, see FR-15) |

Status values: ☐ Todo · ◐ In progress · ☑ Done · ⊘ Blocked (say why)

## Verification

**Setup.** On 2026-11-27 an isolated copy of the build was run from the scratch folder: own `plc_config.db`, auto-start on `127.0.0.1:10102`, `SNAP7SOFTPLC_GC_STRESS=1`.
- The app was driven by raw TCP clients, a real S7 client (snap7 via Python ctypes), computer-use clicks, and UI Automation.
- Totals from the log: 111 client connections, 11 PLC starts, 9 stops, about 2,300 forced full GCs over 20 min, 19 health lines.
- Working set went from 66.7 to about 73 MB (flat for the last 15 min). Handles went from 374 to 406–411 (flat).
- No unexpected errors. The one FTL entry was the intentional missing-DLL test.

| Requirement | How verified | Result | Date |
|-------------|--------------|--------|------|
| FR-1 | GC stress (full GC every 1 s), 100 TCP connect/disconnect cycles, 8 Stop/Start cycles through the UI | ✅ Process stayed up; every connect and disconnect logged from snap7 threads | 2026-11-27 |
| FR-2 | Code: no `this.Invoke` left in Form1 or PLCManager; callback and handler wrapped | ✅ (review); a failing-handler test was not injected | 2026-11-27 |
| FR-3 | Auto-start used on all 6 launches | ◐ No crash; a client polling *during* startup was not simulated | 2026-11-27 |
| FR-4 | Stop with 2 clients connected; Close (WM_CLOSE) with 2 clients connected | ✅ Stop completed in the same second; Close took 0.42 s, "Application closed normally" | 2026-11-27 |
| FR-5 | Read the log after runs | ✅ Banner, start/stop, client IPs, DB add/update, errors with stack trace | 2026-11-27 |
| FR-6 | — | ◐ Not exercised (no fault-injection hook); handler code reviewed | — |
| FR-7 | `snap7.dll` renamed, then launch | ✅ Fatal dialog naming `DllNotFoundException` and the log folder; FTL entry with stack; marker recorded the failure | 2026-11-27 |
| FR-8 | Kill, then relaunch; DLL failure, then relaunch; second instance running | ✅ Warning line and status-bar notice with no modal after a kill; modal crash report after the recorded failure; "Another instance is running" instead of a crash report | 2026-11-27 |
| FR-9 | 20-minute run | ✅ 19 health lines, one per minute | 2026-11-27 |
| FR-10 | — | ◐ Bounding not stress-tested (≈250 messages); *Open log folder* not clicked (to avoid taking over the screen) | — |
| FR-11 | Stop/Start ×3 with DB1; Stop → resize 1024→2048 → Start, read with an S7 client | ✅ No "already exists"; client read offset 2040 (out of range before) and the original bytes | 2026-11-27 |
| FR-12 | Client wrote `DE AD BE EF`, then Stop → resize → Start, then read | ✅ Bytes kept. The DB had no variables at that offset; the "values written only at load" rule was code-reviewed | 2026-11-27 |
| FR-13 | Launched with working folder ≠ exe folder | ✅ DB next to the exe used. The legacy "DB only in working folder" case was not tested | 2026-11-27 |
| FR-14 | — | ◐ Not tested (fallback code reviewed) | — |
| FR-15 | **First round:** CLI publish into `bin\publish-test\` seeded with a stale file, and into a folder outside `bin\` | ✅ at the time: Release, all x64; stale file removed. ❌ Later, the owner's Visual Studio publish still shipped the x86 `e_sqlite3.dll` (FTL `BadImageFormatException` on another PC) → T-15 | 2026-11-27 |
| FR-15 (after T-15) | (A) Publish over a folder seeded with the stale x86 `e_sqlite3.dll` (same timestamp), emptying turned **off**. (B) Publish into the real `bin\publish` from a different current directory (`C:\`), as Visual Studio does | ✅ (A) e_sqlite3.dll replaced by x64 through always-copy alone. ✅ (B) 290 stale files removed; output all x64 (exe, e_sqlite3, snap7, hostfxr, coreclr); no config or log files in the folder. ⊘ Running the published exe and the startup self-check: blocked by Smart App Control on this PC | 2026-11-27 |
| FR-16 | `SNAP7SOFTPLC_GC_STRESS=1` | ✅ Warning logged, GCs forced. `LOG_LEVEL=Debug` not tried | 2026-11-27 |
| NFR-3 | 8 h soak | ☐ **Owner** — see checklist below | |

### Owner checklist (needs your PC and real clients)
1. **Your own setup:**
   - Run from Visual Studio with your normal `plc_config.db`, simulation on and your HMI/SCADA connected for a few hours.
   - Reconnect the client and Stop/Start a few times.
   - Expected: no crash; `bin\Debug\net10.0-windows7.0\logs\` shows the events.
2. **Optional proof of the root cause on the old code:** check out `9cc6a3a` (the GC stress switch doesn't exist there), run with simulation on for a few minutes, then connect/disconnect a client or press Stop.
   - Expected before the fix: the process ends; the Visual Studio Output window shows exit code `0x80131623` or `0xC0000005`.
   - My attempt to run the old build was blocked by Smart App Control.
3. **Overnight soak (NFR-3):** leave it running with a polling client. Next morning, compare the first and last *Health* lines: working set and handles should be flat.
4. **Deployment (T-15):**
   - Copy the new `bin\publish` to the other PC, replacing the old folder. Keep its `plc_config.db` if it holds a configuration you want.
   - Start it. The log should show no FTL entry, and no "Native library mismatch" error.

## Notes
- **Smart App Control.**
  - The new build ran from a copied folder, but a separately built copy of the pre-fix code was blocked.
  - I did not work around the policy, so the before/after crash comparison is still open (owner checklist item 2).
- **Two instances can listen on the same port.** snap7 let a second instance start on the port already in use. The new marker check logs a warning; a real single-instance guard is planned for the WPF shell (F004).
- **Stale native DLL in publishes (T-15).** CLI publish ignores `DeleteExistingFiles`, and the first cleanup target (in the profile) did not run under Visual Studio. The real trap is the SDK's "copy only if newer" rule combined with the SQLite package's identical x86/x64 timestamps. The safeguards now live in `Directory.Build.targets`, with a startup check in the app. Spec S-11 is revised accordingly.
- **The publish profile is gitignored** (`.gitignore` line 187: `*.pubxml`). The S-11 fix only reaches other machines if `FolderProfile.pubxml` is force-added (`git add -f`).
- **Messages before the window exists.** Messages raised before the window subscribes (configuration loaded, auto-start) appear only in the log file, not in the log panel. This was already the case before; left as is.
- **Known advisory (pre-existing).** NuGet reports a high-severity advisory for `SQLitePCLRaw.lib.e_sqlite3` 2.1.10, which comes in through `Microsoft.Data.Sqlite` 9.0.0. Upgrading is a separate change.
