# F001 — Stability, crash fixes and logging: Plan

| | |
|---|---|
| Status | **Approved** (2026-11-27) |
| Study | [study.md](study.md) |
| Date | 2026-11-27 |

## 1. Goal
The soft PLC stays up for days while clients connect, poll and reconnect, and while the PLC is stopped, started and closed. Anything that does go wrong leaves a clear trace in a log file.

## 2. Scope

**In scope** (finding IDs from the study):
1. **S1 — Root the native callback.**
   - Keep the snap7 event delegate in a field for the server's lifetime.
   - Clear it and destroy the server explicitly on shutdown (also fixes S7).
2. **S2 — Never block or throw on native threads.**
   - All status and log messages go into a thread-safe queue that the UI drains on its timer, so producers never wait for the UI.
   - Every native callback and timer callback catches everything and never re-raises to the UI.
   - `server.Stop()` no longer competes with blocked workers.
3. **S3 — Global exception handling.**
   - UI-thread exceptions are logged, and the user sees a dialog (see D3).
   - Non-UI exceptions are logged as fatal and the log is flushed before the process ends.
   - Unobserved task exceptions are logged.
4. **S3 — Persistent logging.** Structured log files that roll daily and are size-capped, with retention. They record:
   - a startup banner: version, OS, .NET, process bitness, paths, config summary,
   - every snap7 server event, with the client IP,
   - PLC start/stop with results,
   - data block and variable changes,
   - simulation and persistence errors,
   - all exceptions with stack traces,
   - a 60-second health line: uptime, clients, memory, handles, threads, GC counts. This exposes leaks and slowdowns.
5. **S3 — Unclean-shutdown detection.**
   - A session marker is written at start and removed on a clean exit.
   - If it is still there at the next start, the log says so and the user is told, with an *Open log folder* action.
6. **S4 — Bounded on-screen log:**
   - keep the last 1,000 lines,
   - append in batches,
   - add an *Open log folder* button.
7. **S5 — Consistent area registration.**
   - Register on start, unregister on stop.
   - Re-register when a DB is resized whether running or not.
   - No stale or leaked buffers.
8. **S6 — Absolute config path.** Resolve `plc_config.db` against the app folder. If a database is found only in the working directory, keep using it and log a warning, so nobody loses a configuration.
9. **S8 — Publish fix.**
   - The publish profile uses Release with `DeleteExistingFiles=true`.
   - The user guide gets a short "publishing" note.
10. **Diagnostics switch for verification:** an opt-in setting (environment variable) that forces frequent garbage collections, so the S1 fix can be proven in minutes instead of hours.
11. **Docs:** a "Logs and troubleshooting" section in `docs/USER_GUIDE.md`.

**Out of scope:**
- WPF UI and core extraction (F002 → F003 and later).
- New features.
- Refactoring `PLCManager` beyond what these fixes need.
- Automated test projects (F003 adds the test project and CI).

## 3. Approach
- **Logging stack:**
  - `Microsoft.Extensions.Logging` abstractions in the PLC code (`ILogger<T>`), with Serilog and its file sink as the provider, configured once in `Program.Main`.
  - The WPF app will use the same abstractions under the generic host, so the logging calls carry over unchanged.
- **UI messaging:**
  - `PLCManager.StatusChanged` stays for compatibility but becomes fire-and-forget: it enqueues and never invokes the UI directly.
  - `Form1` drains the queue on `timerStatus`, at most N lines per tick, in one `AppendText` call.
- **Native boundary:**
  - One small wrapper method around every callback: it catches everything, logs, and returns.
  - The delegate field is passed to snap7. The server is stopped, its callback cleared and the server destroyed in `Dispose`, in that order.
- **Shutdown order:**
  1. stop simulation
  2. stop autosave
  3. persist values
  4. stop the server, off the UI thread with a timeout so the window never freezes
  5. unregister areas
  6. destroy the server
  7. flush the log

## 4. Phases
1. **Logging foundation:** packages, configuration, startup banner, global handlers, session marker.
2. **Crash fixes:** S1, S2, S7. The crash is fixed at the end of this phase.
3. **Robustness fixes:** S4, S5, S6, S8.
4. **Verification:**
   - GC-stress run: forced collections plus repeated connect/disconnect and Stop/Start.
   - Overnight soak with simulation running and a polling client.
   - Review the log for errors and the health lines for growth.
   - Update the user guide.

## 5. Risks
| Risk | Impact | Mitigation |
|------|--------|------------|
| I can't run the app here (Smart App Control) | Fixes are unverified until the owner runs them | Explicit verification steps with expected log lines; GC-stress switch makes the check fast; CI comes in F003 |
| A crash cause inside snap7.dll itself | Not fixable from .NET | Logging and dumps would identify it; we'd then decide on a snap7 rebuild or workaround |
| Log volume from chatty clients | Large files | Server events at Information level, reads and writes off by default; daily rolling with size cap and 14-day retention |
| Changing registration behaviour (S5) | Edge cases on stop/start | Covered by the verification checklist |

## 6. Effort
Small: about one development session for phases 1–3, plus an overnight soak run by the owner. The main cost is careful verification, not code volume.

## 7. Decisions needed
| ID | Question | Options | Recommendation |
|----|----------|---------|----------------|
| D1 | Log file location | (a) `logs\` next to the app, beside `plc_config.db` · (b) `%LOCALAPPDATA%\Snap7SoftPLC\logs` | **(a)** for now: it stays with the config and is easy to find. F002 moves both to a user data folder together. |
| D2 | Logging library | (a) Serilog + File sink via Microsoft.Extensions.Logging · (b) NLog · (c) Hand-written file writer | **(a)**: the standard choice, works the same in WinForms and the WPF generic host |
| D3 | Unexpected UI-thread exception | (a) Log, show a dialog, keep running · (b) Log and close | **(a)**: a soft PLC should keep serving clients; the dialog points to the log |
| D4 | Commit the uncommitted simulation work (F000) before F001 starts? | Yes / No | **Yes**: F001 then starts from a clean baseline and its diff only shows the fixes |

## 8. Approval
| | |
|---|---|
| Decision | **Approved** as recommended |
| Approved by | Mohamed Gobran (owner) |
| Date | 2026-11-27 |
| Decisions taken | D1 (a): `logs\` next to the app · D2 (a): Serilog + File sink via Microsoft.Extensions.Logging · D3 (a): log, show a dialog, keep running · D4: yes, F000 committed as `9cc6a3a` on branch `feature/F001-stability-logging` |
| Notes | Next: [spec.md](spec.md) → [prd.md](prd.md) → [tasks.md](tasks.md), then development. |

## 9. Change log
| Date | Change | Re-approved |
|------|--------|-------------|
| 2026-11-27 | Initial plan | — |
