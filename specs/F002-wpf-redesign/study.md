# F002 — WPF redesign (programme): Study

| | |
|---|---|
| Status | Awaiting approval |
| Date | 2026-11-27 |
| Type | Programme (epic): produces an approved architecture and a roadmap of features, each of which goes through its own study → plan → approval cycle |

## 1. Summary

The current app works, but its structure limits what can be done next:
- One WinForms window plus a dozen modal dialogs.
- A 1,250-line `PLCManager` that mixes server control, editing, validation, persistence and UI messaging.
- No tests and no logging.

**Recommendation:**
- Build a **new WPF application beside the existing one, on a shared core library** extracted from today's code.
- Move features over one at a time until the new app reaches parity, then retire the WinForms app.
- Keep the proven logic (bit addressing, memory layout, simulation, the S7 encoding) and the existing configuration database.
- Replace the UI and the plumbing around it: MVVM, dependency injection, structured logging, non-blocking threading and a virtualized, inline-editing UI.

## 2. Goals (from the request)
1. **Efficiency:**
   - UI cost does not grow with the number of variables or the simulation rate.
   - No work on the UI thread that belongs elsewhere.
2. **Robustness:**
   - No crash paths at the native boundary.
   - Every failure is logged.
   - Clean start, stop and shutdown.
3. **Better UI/UX:**
   - Edit in place instead of dialog chains.
   - Search, live values and clear status.
   - A modern look with light and dark themes.
4. **Scalability:**
   - Hundreds of DBs and tens of thousands of variables.
   - Room for more memory areas, data types, import/export and automation.

## 3. Current state

### 3.1 Inventory
| Area | Today |
|------|-------|
| Projects | `SnapServerSoftPLC` (WinForms, net10.0-windows), `Shrp7Client` (WinForms test client) |
| Size | ~10,400 lines in the server project; 2,670 of them are the Snap7 wrapper (`Snap7.cs`) |
| Main window | `Form1`: 652 lines of code-behind + 476 lines of designer |
| Dialogs | 12: Add/Edit/Copy data block; BitAware Add/Edit variable; Group add; Update value; Network config; Simulation config. **`AddVariableDialog` and `EditVariableDialog` are no longer used** (replaced by the BitAware versions). |
| Core logic | `PLCManager` (server control, DB/variable CRUD, validation, persistence calls, simulation wiring, status strings); `PLCDataBlock`/`PLCVariable` (model and S7 encoding); `BitAddressingHelper` and `MemoryManager` (address rules, layout); `SimulationEngine`/`VariableSimulation`; `PLCDatabase` (SQLite) |
| Memory areas | Data blocks only. Snap7 also supports inputs (PE), outputs (PA), markers (MK), timers (TM) and counters (CT). |
| Tests / CI | None |
| Logging | On-screen textbox only (see F001) |

### 3.2 How the UI talks to the core
- **Status:** a single `StatusChanged(string)` event, displayed by blocking `Invoke` (the source of F001 S2).
- **Lists:** `ListView`s are rebuilt from scratch after each change. Live values are refreshed by walking every row every 500 ms.
- **Editing:** every edit goes through a modal dialog, and dialogs re-implement validation that the core also does.
- **Errors:** the user sees status strings, not actionable messages.

### 3.3 Engineering limits
- **No seams for testing.** Logic, persistence and the UI events are interleaved, so the core can't be unit-tested.
- **Untyped values.** Values are stored as `object` and converted with switch statements spread across several classes.
- **One coarse lock.** `syncRoot` is the only synchronization rule, which was added for the simulation. It works, but it is easy to break.
- **Paths depend on the working directory** (F001 S6).

## 4. UX pain points
1. **Dialog-heavy.** Adding a variable, changing it, simulating it and writing a value are four different modal dialogs.
2. **Weak overview.** No search or filter, no sorting, and no view of how a DB's bytes are used, although `MemoryManager` already computes it.
3. **Weak editing.** Values can't be edited in the list. No multi-select editing beyond simulation. No undo for deletes.
4. **Weak feedback.**
   - The log is a plain textbox.
   - The status bar shows the last message only.
   - Client activity (who is connected, from where) isn't visible.
5. **Dated look.** No theme or dark mode, and limited keyboard flow.

## 5. Options

| Option | Description | Pros | Cons | Risk |
|--------|-------------|------|------|------|
| A. Convert in place | Replace the WinForms UI inside the same project | One codebase | App is unusable or half-converted until parity; big-bang release; fixes during conversion are hard | High |
| **B. New WPF app + shared core** | Extract `Core` from today's code (WinForms keeps working on top of it), build the WPF app on the same core, feature by feature | Current app stays usable and gets F001 fixes; core becomes testable; each feature is small and approvable; same config DB | Two UIs during the transition (WinForms frozen to bug fixes) | Low–Medium |
| C. Rewrite everything | New core and new UI from scratch | Clean slate | Throws away proven logic (bit addressing, memory layout, encoding, simulation); longest path to value | High |

## 6. Recommended target architecture (option B)

```
Snap7SoftPLC.sln
├── src/
│   ├── Snap7SoftPLC.Core/          net10.0 — no UI references
│   │   ├── Native/                 Snap7 wrapper + PlcServerHost (only code touching snap7.dll)
│   │   ├── Model/                  DataBlock, Variable, typed S7 values, address rules
│   │   ├── Services/               DataBlockService, SimulationService, ValueService
│   │   ├── Persistence/            SQLite repository, schema versioning, background write queue
│   │   └── Diagnostics/            health metrics, event stream
│   ├── Snap7SoftPLC.Wpf/           net10.0-windows — MVVM UI on the generic host
│   └── Snap7ServerSoftPLC/         existing WinForms app, switched to Core (frozen except fixes)
├── tests/
│   └── Snap7SoftPLC.Core.Tests/    xUnit: encoding, addressing, layout, simulation, repository, loopback server
└── tools/Shrp7Client/              existing test client
```

**Key design rules:**
- **Native boundary in one place.**
  - `PlcServerHost` owns snap7 and holds the callback delegates for its whole lifetime.
  - It converts native events into immutable records on a `Channel<T>`.
  - It never blocks and never throws into native code.
- **UI reads snapshots, it doesn't react to every change.**
  - The UI refreshes visible rows at a fixed rate, for example 5–10 Hz.
  - UI cost depends on what is on screen, not on how many variables exist or how fast they change.
- **One writer per state.**
  - Mutations go through services, which own the locking.
  - View models never touch `Data` buffers.
- **Typed values.**
  - One codec per S7 type (BOOL, BYTE, WORD, DWORD, INT, DINT, REAL, STRING, and later LREAL, LINT, TIME, DATE_AND_TIME, CHAR).
  - This replaces scattered `object` switches and makes new types a one-file change.
- **Areas as a concept.** DBs first, but the model allows M / I / Q / T / C areas, which snap7 already supports.
- **Persistence off the UI thread.** SQLite in WAL mode with a background write queue; the schema is versioned with `PRAGMA user_version`.
- **Cross-cutting:**
  - `Microsoft.Extensions.Hosting` for DI, configuration and logging (Serilog, as in F001).
  - CommunityToolkit.Mvvm for view models and commands.
  - Single-instance guard, because port 102 and the database can't be shared.

## 7. UX concept (to be detailed per feature)

```
┌───────────────────────────────────────────────────────────────────────────────────┐
│ ● Running  0.0.0.0:102   Rack 0 / Slot 1   Clients 2   Sim ON      [■ Stop] [⚙]  │  command bar
├──────────────┬────────────────────────────────────────────────────┬───────────────┤
│ 🔍 Filter…    │ DB10 · Tank Farm · 256 B              [+ Var] [⧉] [⇩] │ Details       │
│ ▾ Data blocks │ ┌─byte map─────────────────────────────────────────┐ │ Level_T1      │
│   DB1  Motors │ │███▓▓░░░██████░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░░│ │ REAL · DBD12  │
│ ▸ DB10 Tanks ●│ └──────────────────────────────────────────────────┘ │ Value 42.7    │
│   DB20 Alarms │ Name        Type  Address  Value    Simulation  Cmt  │ ─ Simulation ─│
│ ▾ Areas       │ Level_T1    REAL  DBD12    42.7 ↻   Sine 0–100  …    │ Mode  Sine    │
│   Markers     │ Pump_On     BOOL  DBX0.0   TRUE     Toggle 1 s  …    │ Range 0 – 100 │
│ ▾ Diagnostics │ Alarm_Cnt   INT   DBW2     17       —           …    │ Period 10 s   │
│   Clients     │ …  (virtualized grid, inline edit, multi-select)      │ [Apply]       │
│   Log         │                                                       │               │
├──────────────┴────────────────────────────────────────────────────┴───────────────┤
│ 14:02:11  Client 192.168.1.20 connected                         ⚠ 0   ⓘ 3   Log ▴ │  status / log strip
└───────────────────────────────────────────────────────────────────────────────────┘
```

**Principles:**
- **Edit in place:** a virtualized grid with inline editing, and a details pane instead of modal dialogs.
- **Dialogs only for destructive or rare actions:** delete confirmation, first-run setup.
- **Everything findable:**
  - a filter box over DBs and variables,
  - sortable columns,
  - keyboard shortcuts: F5 start, Shift+F5 stop, Ctrl+N new, F2 rename, Del delete, Ctrl+F find.
- **Status always visible:**
  - server state and endpoint,
  - client count with a client list (IP, connected since),
  - simulation state,
  - warning and error counters that open the log viewer.
- **Byte map per DB:** used, free and overlapping bytes at a glance, built on today's `MemoryManager`.
- **Look:** light, dark and system themes; high-DPI; non-blocking notifications instead of message boxes.

## 8. Draft non-functional targets (to be confirmed per feature PRD)
| Area | Target |
|------|--------|
| Scale | 200 DBs and 20,000 variables load in under 3 s; grid scrolls smoothly (virtualized) |
| Responsiveness | No UI-thread operation over 100 ms; server stop never freezes the window |
| Simulation | 10,000 simulated variables at 10 Hz without slowing the UI |
| Stability | 7-day soak with polling and reconnecting clients: no crash, no unbounded memory growth |
| Diagnosability | Every error logged with context; unclean shutdown detected on next start |
| Compatibility | Opens the existing `plc_config.db` unchanged; S7 clients see identical data |

## 9. Testing and verification
- **Unit tests (Core):**
  - type codecs (big-endian round trips),
  - bit addressing and overlap rules,
  - memory layout,
  - simulation math,
  - repository and migrations, against a temporary SQLite file.
- **Integration test:** start a real snap7 server on a loopback port and read/write it with the S7 client from `Snap7.cs`. The earlier harness showed the approach works.
- **CI:** a GitHub Actions workflow (Windows runner) that builds and runs the tests on every push. This matters here: Smart App Control blocks locally built binaries on the development PC, so CI is the only place automated tests can run without changing that setting.
- **Manual:** per-feature UI checklist; soak run before WinForms retirement.

## 10. Risks
| Risk | Impact | Mitigation |
|------|--------|------------|
| Scope creep in a rewrite | Delays parity | Fixed roadmap; each feature approved separately; parity before extras |
| Two UIs during transition | Double maintenance | WinForms frozen to bug fixes once F003 lands; both share Core |
| Third-party UI library (if chosen) lags .NET releases | Upgrade friction | Verify .NET 10 support in the F004 study; keep styling behind our own resource dictionaries |
| Unsigned binaries and Smart App Control | Local runs blocked; end users on Smart App Control machines may also be blocked | CI for tests; code signing considered in F010 |
| Behaviour drift from the current app | Clients see different data | Core is extracted with behaviour unchanged first (F003), with tests pinning the encoding |

## 11. Proposed roadmap

Each line becomes its own feature folder with study → plan → approval → spec → PRD → tasks.

| ID | Feature | Depends on | Outcome |
|----|---------|------------|---------|
| F001 | Stability, crash fixes and logging *(WinForms, already planned)* | — | Crash fixed, log files, crash trail |
| F003 | Core library extraction + tests + CI | F001 | `Snap7SoftPLC.Core` used by WinForms, unit and loopback tests, GitHub Actions |
| F004 | WPF shell | F003 | Generic host, DI, MVVM, theme, navigation, settings, user-data folder, single instance |
| F005 | Server control and status | F004 | Start/stop, endpoint config, client list, health indicators |
| F006 | Data block and variable editor | F004 | Tree, virtualized grid, inline edit, details pane, bit addressing, group add, copy, byte map |
| F007 | Live values and simulation | F006 | Live refresh, value writes, inline simulation editing, DB-level simulation |
| F008 | Diagnostics and log viewer | F004 | Filterable log viewer, warning/error counters, open log folder, crash notice |
| F009 | Import / export *(optional)* | F006 | JSON/CSV export and import of DBs and variables |
| F010 | Packaging and release | F005–F008 | Release publish, versioning, installer or MSIX, code-signing decision |
| F011 | Parity review and WinForms retirement | F010 | Side-by-side checklist passed; WinForms removed from the solution |

Order: F001 → F003 → F004 → (F005, F006, F008 in any order) → F007 → F010 → F011. F009 can run any time after F006.

## 12. Open questions (→ plan decisions)
1. Convert in place, or a new version alongside? (Recommended: new version alongside.)
2. Which UI library?
3. Project and product naming.
4. Where user data lives in the new app.
5. Add CI?
6. What happens to the WinForms app during the transition?
