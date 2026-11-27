# F001 — Stability, crash fixes and logging: Product Requirements

| | |
|---|---|
| Status | PRD complete |
| Spec | [spec.md](spec.md) |
| Date | 2026-11-27 |

## 1. Background
The soft PLC sometimes disappears while running and leaves no error. The [study](study.md) traced this to:
- a native callback the garbage collector can free,
- blocking UI calls from native threads,
- no logging at all.

This feature makes the current app stable and diagnosable.

## 2. Users and scenarios
- **Automation engineer:** runs the soft PLC for hours or days as a stand-in for a real PLC. HMIs, SCADA and test tools poll it, and they reconnect after network blips or restarts.
- **Developer:** runs it under Visual Studio, stops the debugger often, and needs to tell a real crash from a stop.
- **Support (the same people, later):** needs to find out after the fact what happened.

## 3. User stories
- **US-1** As an engineer, I want the soft PLC to keep running while clients connect, disconnect and reconnect, so that my tests aren't interrupted.
- **US-2** As an engineer, I want Stop, Start and Close to work even while clients are connected, so that I never have to kill the app.
- **US-3** As an engineer, I want a log file that survives a crash, so that I can see what happened.
- **US-4** As an engineer, I want to be told when the previous session ended abnormally, so that I know to look at the log.
- **US-5** As an engineer, I want a resized or re-created DB to be exactly what clients see, so that I can trust the data.

## 4. Functional requirements
| ID | Requirement | Spec | Acceptance criteria | Priority |
|----|-------------|------|---------------------|----------|
| FR-1 | Server events never crash the process, however long the app has run | S-6 | With GC stress on and the PLC running, 100 client connect/disconnect cycles and 10 Stop/Start cycles leave the process running, and each connect and disconnect appears in the log | Must |
| FR-2 | Native snap7 threads never block on or throw into the UI | S-6, S-7 | No `Invoke` from non-UI threads in the code; a failing status handler is logged and the app continues | Must |
| FR-3 | Auto-start with a client connecting during startup does not crash | S-6, S-7 | Auto-start on, client polling the port, app started 5 times: no crash; the connect is logged | Must |
| FR-4 | Stop and Close complete while clients are connected | S-8 | With 2 clients connected, Stop finishes and the UI responds within 5 s; Close finishes within 5 s; the log ends with "Application closed normally" | Must |
| FR-5 | A log file is written next to the exe | S-1, S-2 | `logs\softplc-YYYYMMDD.log` exists after a run. It contains the startup banner, every PLC start and stop, every client connect and disconnect with its IP, data block and variable changes, and every error with a stack trace | Must |
| FR-6 | Unexpected UI errors are logged, shown, and the app continues | S-3 | An exception in a button handler produces one Error log entry with a stack trace and one dialog offering to open the log folder; the PLC keeps serving clients | Must |
| FR-7 | Fatal errors on other threads and startup failures are logged before the process ends | S-3, S-4 | A background exception, or a missing `snap7.dll`, produces a Critical entry with a stack trace; the next start reports the failure | Must |
| FR-8 | The previous unclean shutdown is detected and shown | S-4 | After a kill or debugger stop, the next start logs a Warning, shows a warning line, and shows the status-bar notice; a modal dialog appears only if a failure was recorded; a second running instance is not reported as a crash | Must |
| FR-9 | A health line is logged every 60 s | S-5 | Running for 3 minutes gives at least 3 health lines with uptime, server state, clients, memory, handles, threads and GC counts | Should |
| FR-10 | The on-screen log stays bounded and the log folder is one click away | S-10 | After 5,000 status messages the textbox holds ≤ 1,200 lines; *Open log folder* (status bar and context menu) opens Explorer at the log folder | Must |
| FR-11 | Areas are registered only while running and are always current | S-9 | Stop → Start 3 times logs no "already exists"; Stop → resize DB → Start lets a client read the new size with the original data; a removed DB reports success when stopped | Must |
| FR-12 | Client-written values survive Stop → Start | S-9 | A value written by an S7 client is still there after Stop → Start | Should |
| FR-13 | The configuration database is found reliably | S-2 | Starting from another working folder opens the DB next to the exe; a DB only in the working folder is used and a warning names both paths | Must |
| FR-14 | Failures in logging never stop the app | S-1 | With file logging made impossible (for example, the log folder locked), the app still starts and runs | Must |
| FR-15 | Published builds are clean Release builds | S-11 | Publishing deletes old files first and uses Release; the published exe starts on this PC | Must |
| FR-16 | Diagnostics switches | S-1, S-5 | `SNAP7SOFTPLC_LOG_LEVEL=Debug` adds Debug lines, including per-request server events; `SNAP7SOFTPLC_GC_STRESS=1` logs its warning and forces collections | Should |

## 5. Non-functional requirements
| ID | Requirement | Measure | Target |
|----|-------------|---------|--------|
| NFR-1 | Logging stays light at the default level | Lines per client request | 0 (lifecycle events only) |
| NFR-2 | Disk use is bounded | File size and retention | ≤ 10 MB per file, 14 days, ≤ 60 files |
| NFR-3 | Long-run stability | 8 h soak with simulation, a polling client and periodic reconnects | No crash; working set and handle count flat (±10 %) after the first hour |
| NFR-4 | Responsiveness | Longest UI freeze on Stop or Close | ≤ 5 s worst case, normally < 1 s |
| NFR-5 | Compatibility | Existing `plc_config.db`; S7 client view | Opens unchanged; clients see the same data and addresses |
| NFR-6 | Crash trail | Events logged before a crash | Every line logged before a process crash is in the file |

## 6. Out of scope
- WPF UI, core extraction and automated test projects (F002 roadmap).
- Changing which values the UI shows when a client writes to the PLC.
- New features.

## 7. Release criteria
- Every **Must** requirement verified, with results recorded in [tasks.md](tasks.md).
- **Should** requirements verified or listed as open.
- User guide updated: logs, troubleshooting, publishing.
- No new compiler warnings in changed files.
