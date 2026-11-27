# F015 — Hardening: Tasks

| | |
|---|---|
| Status | Done (all requirements verified 2026-11-27) |
| PRD | [prd.md](prd.md) |

| ID | Task | Requirements | Status |
|----|------|--------------|--------|
| T-01 | Upgrade `Microsoft.Data.Sqlite` to 11.0.0; audit | FR-1, FR-2 | ☑ Done |
| T-02 | Early-report backlog with times; `Form1` takes it | FR-3 | ☑ Done |
| T-03 | `SingleInstance` (folder-scoped mutex, activate existing window) in `Program.Main` | FR-4 | ☑ Done |
| T-04 | Port check in `StartPLC` | FR-5, FR-6 | ☑ Done |
| T-05 | Verify in test copies; user guide | All | ☑ Done |

## Verification
Two isolated copies (folders `ui` and `ui2`), the existing sample config (3 DBs, simulated variables, auto-start on 10107).

| Requirement | How verified | Result | Date |
|-------------|--------------|--------|------|
| FR-1 | `dotnet list package --vulnerable --include-transitive` | ✅ "no vulnerable packages". Now `Microsoft.Data.Sqlite 11.0.0` → `SQLitePCLRaw 3.0.5`, SQLite 3.53.4; no NU1903 | 2026-11-27 |
| FR-2 | Existing DB loaded with the new SQLite; app closed normally | ✅ "Configuration loaded: 3 data blocks, 5 variables"; "Configuration saved successfully" | 2026-11-27 |
| FR-3 | Log panel read through UI Automation right after start | ✅ First rows: Configuration loaded, Client connection parameters, Auto-starting, Registered 3 data blocks, Server started, PLC Started Successfully, Simulation running (all with their original times) | 2026-11-27 |
| FR-4 | Second launch from the same folder | ✅ It exited by itself within 8 s; the first copy kept running and was brought forward ("switched to it"); only the first copy's session marker exists | 2026-11-27 |
| FR-5 | Copy in another folder, same port 10107 | ✅ "Failed to start PLC: port 10107 on 127.0.0.1 is already in use by another program (another soft PLC?). Choose a different port in Network Config." | 2026-11-27 |
| FR-6 | Stop → Start with 2 clients connected | ✅ Clients terminated, PLC Stopped, then "PLC Started Successfully" (no false port alarm) | 2026-11-27 |

## Notes
- **Native library name:** the SQLite native library keeps its name (`e_sqlite3.dll`), so the F001 startup DLL check and the publish safeguards still apply.
- **Copies in different folders** with different ports can run side by side. That's deliberate (D1), for testing several PLCs.
