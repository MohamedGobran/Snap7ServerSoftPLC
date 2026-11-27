# F015 — Hardening: SQLite advisory, startup log, single instance: Plan

| | |
|---|---|
| Status | **Approved** (owner request, 2026-11-27) |
| Study | [study.md](study.md) |

## 1. Goal
- No known-vulnerable packages.
- The log panel shows everything from the moment the app starts.
- One copy of the app per configuration, with no silent port sharing.

## 2. Scope
1. **H1:** `Microsoft.Data.Sqlite` 9.0.0 → 11.0.0. The NuGet audit must report no vulnerable packages (direct or transitive). Existing `plc_config.db` files must still open, load and save.
2. **H2:** an early-message backlog in `PLCManager`:
   - bounded to 200 messages,
   - each `StatusReport` carries its time,
   - `Form1` takes the backlog right after subscribing.
3. **H3:**
   - **Single instance per app folder:** a named lock is taken in `Program.Main` before anything else starts. A second start from the same folder brings the existing window to the front (restoring it if minimized), logs one line and exits.
   - **Port check:** `StartPLC` first checks that nothing else listens on the configured address and port. If something does, the start is refused with a clear message that names the port and points to *Network Config*.
4. Docs: user guide (single instance, port message).

**Out of scope:** other package upgrades, and the WPF app (F004 reuses the same core logic).

## 3. Decisions (taken at approval, owner request)
| ID | Decision |
|----|----------|
| D1 | H3 option B: one instance per app folder, plus a port check (not one per machine) |
| D2 | A second start from the same folder activates the running window and exits quietly; no dialog |
| D3 | H1: upgrade the direct package; no pinning of transitive versions unless the audit still flags something |

## 4. Approval
| | |
|---|---|
| Decision | **Approved**: the owner asked for these three fixes ("fix these") |
| Approved by | Mohamed Gobran (owner) |
| Date | 2026-11-27 |
| Decisions taken | D1–D3 as above (defaults chosen by me, recorded for review) |

## 5. Change log
| Date | Change | Re-approved |
|------|--------|-------------|
| 2026-11-27 | Initial plan | — |
