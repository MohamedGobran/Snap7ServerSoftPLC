# Feature Tracking

Single source of truth for every feature's status. Process: [README.md](README.md). Update this file at every status change.

_Last updated: 2026-11-27_

## Active features

| ID | Feature | Status | Study | Plan | Spec | PRD | Tasks | Next step |
|----|---------|--------|:-----:|:----:|:----:|:---:|:-----:|-----------|
| F000 | Value simulation and value retention *(built before this process)* | Committed (`9cc6a3a`), owner check open | — | — | — | — | — | Covered by F001 owner checklist item 1 |
| [F001](F001-stability-logging/) | Stability, crash fixes and logging | **Verifying** (committed) | [✓](F001-stability-logging/study.md) | [✓](F001-stability-logging/plan.md) | [✓](F001-stability-logging/spec.md) | [✓](F001-stability-logging/prd.md) | [✓](F001-stability-logging/tasks.md) | Owner checklist in tasks.md; then Gate C |
| [F002](F002-wpf-redesign/) | WPF redesign (programme) | **Approved** — roadmap active | [✓](F002-wpf-redesign/study.md) | [✓](F002-wpf-redesign/plan.md) | n/a | n/a | n/a | F003 study after F001 is done |
| [F014](F014-icons-and-status/) | Professional icons and status visuals | **Verifying** | [✓](F014-icons-and-status/study.md) | [✓](F014-icons-and-status/plan.md) | [✓](F014-icons-and-status/spec.md) | [✓](F014-icons-and-status/prd.md) | [✓](F014-icons-and-status/tasks.md) | Owner: 125 %/150 % scaling and the Windows 10 PC; then Gate C |
| [F013](F013-reset-simulated-values/) | Reset simulated values (one or many variables) | **Verifying** | [✓](F013-reset-simulated-values/study.md) | [✓](F013-reset-simulated-values/plan.md) | [✓](F013-reset-simulated-values/spec.md) | [✓](F013-reset-simulated-values/prd.md) | [✓](F013-reset-simulated-values/tasks.md) | Owner checklist in tasks.md; then Gate C |
| [F012](F012-resizable-main-window/) | Resizable main window (WinForms) | **Verifying** | [✓](F012-resizable-main-window/study.md) | [✓](F012-resizable-main-window/plan.md) | [✓](F012-resizable-main-window/spec.md) | [✓](F012-resizable-main-window/prd.md) | [✓](F012-resizable-main-window/tasks.md) | Owner checklist in tasks.md; then Gate C |
| [F015](F015-hardening/) | Hardening: SQLite security update, startup messages in the log panel, one copy per folder, port check | **Done** (verified) | [✓](F015-hardening/study.md) | [✓](F015-hardening/plan.md) | [✓](F015-hardening/spec.md) | [✓](F015-hardening/prd.md) | [✓](F015-hardening/tasks.md) | — |
| [F016](F016-s7-analyzer/) | S7 Analyzer: WPF troubleshooting and trend-analysis client (programme) | **Awaiting approval** (Gate A) | [✓](F016-s7-analyzer/study.md) | [✓](F016-s7-analyzer/plan.md) | n/a | n/a | n/a | Owner: decide D1–D13 in plan.md; on approval register F017–F030 |

## Roadmap (approved with F002 on 2026-11-27)

| ID | Feature | Depends on | Size | Status |
|----|---------|------------|------|--------|
| F003 | Core library extraction + tests (no CI, F002 D5) | F001 | M | Proposed |
| F004 | WPF shell (host, DI, MVVM, built-in Fluent theme, navigation, settings, data next to the exe, single instance) | F003 | M | Proposed |
| F005 | Server control and status | F004 | S | Proposed |
| F006 | Data block and variable editor | F004 | L | Proposed |
| F007 | Live values and simulation | F006 | M | Proposed |
| F008 | Diagnostics and log viewer | F004 | S | Proposed |
| F009 | Import / export *(optional)* | F006 | S | Proposed |
| F010 | Packaging and release | F005–F008 | S–M | Proposed |
| F011 | Parity review (both apps kept, F002 D6) | F010 | S | Proposed |

## Roadmap proposed with F016 (pending Gate A)

IDs **F017–F030 are reserved** for this roadmap; they become *Proposed* when F016 is approved. Details: [F016 study §10](F016-s7-analyzer/study.md#10-proposed-roadmap).

| ID | Feature | Depends on | Size |
|----|---------|------------|------|
| F017 | Analyzer foundations: solution, Core model, tests | — | M |
| F018 | S7 driver layer (Sharp7) and PDU-aware read planner | F017 | L |
| F019 | Acquisition engine and unified timebase | F018 | L |
| F020 | Analyzer WPF shell | F017 | M |
| F021 | Connections and signals tree | F019, F020 | M |
| F022 | Charting core (stacked panes, shared time axis, multiple Y axes) | F019, F020 | L |
| F023 | Markers, statistics and values table | F022 | M |
| F024 | Recording to disk and offline analysis | F019 | L |
| F025 | Signal import (soft PLC config, CSV, TIA tag tables, DB sources, STEP 7 symbols) | F021 | L |
| F026 | Export and reporting | F023, F024 | S |
| F027 | Triggers and event recording *(optional)* | F024 | M |
| F028 | Snap7 native driver *(optional)* | F018 | S |
| F029 | PLC-buffered fast acquisition *(optional)* | F019 | M |
| F030 | Analyzer packaging, soak and release | F021–F026 | S–M |

## Approval log

| Date | Feature | Gate | Decision | By | Notes |
|------|---------|------|----------|----|-------|
| 2026-11-27 | F001 | A | Approved as recommended | Mohamed Gobran | D1 logs next to the exe · D2 Serilog · D3 dialog and keep running · D4 commit F000 first |
| 2026-11-27 | F001 | B | Ready | (completeness check) | Spec, PRD and tasks traced; within the approved plan |
| 2026-11-27 | F002 | A | Approved with changes | Mohamed Gobran | D1 new WPF app · D2 built-in WPF themes · D3 accepted · D4 data next to the exe · D5 no CI · D6 keep both apps · D7 accepted |
| 2026-11-27 | F012 | A | Approved as recommended | Mohamed Gobran | D1 remember layout · D2 min 800 × 520 · D3 keep DPI mode · D4 Comment column grows |
| 2026-11-27 | F012 | B | Ready | (completeness check) | Spec, PRD and tasks traced; within the approved plan |
| 2026-11-27 | F013 | A | Approved as recommended | Mohamed Gobran | D1 typed value · D2 waveforms continue from it · D3 Set Value… + right-click · D4 random walk mid-range |
| 2026-11-27 | F013 | B | Ready | (completeness check) | Spec, PRD and tasks traced; within the approved plan |
| 2026-11-27 | F014 | A | Approved as recommended | Mohamed Gobran | D1 Windows icon font · D2 available action filled · D3 all status visuals · D4 formatted values and S7 addresses |
| 2026-11-27 | F014 | B | Ready | (completeness check) | Spec, PRD and tasks traced; within the approved plan |
| 2026-11-27 | F015 | A | Approved by owner request ("fix these") | Mohamed Gobran | D1 one copy per folder + port check · D2 activate the running window quietly · D3 upgrade the direct SQLite package |
| 2026-11-27 | F015 | C | Verified | (verification) | FR-1–FR-6 passed in isolated test copies |

## History

| Date | Feature | Change |
|------|---------|--------|
| 2026-11-27 | — | Spec-driven process, templates and tracking set up |
| 2026-11-27 | F000 | Registered: simulation and retention work done before the process; builds clean, not yet run (Smart App Control), uncommitted |
| 2026-11-27 | F001 | Study and plan written; awaiting approval |
| 2026-11-27 | F002 | Study and plan written; awaiting approval |
| 2026-11-27 | F000 | Committed as `9cc6a3a` on `feature/F001-stability-logging` (F001 D4) |
| 2026-11-27 | F001 | Approved; spec, PRD and tasks written; T-01–T-13 done; my verification done (GC stress, clients, Stop/Start, resize, close, crash trail, publish); owner checklist open |
| 2026-11-27 | F002 | Approved with changes; plan updated; F003–F011 registered |
| 2026-11-27 | F001 | Committed on `feature/F001-stability-logging` together with `specs/` (publish profile force-added) |
| 2026-11-27 | F001 | Owner found the published app still crashing on another PC (stale x86 `e_sqlite3.dll`); T-15 fixes the publish (always copy native DLLs, folder cleanup that also works in VS) and adds a startup native-DLL check |
| 2026-11-27 | F012 | Registered (owner request: resizable main window); study and plan written; awaiting approval |
| 2026-11-27 | F012 | Approved as recommended; spec, PRD and tasks written; docked layout, splitters, wrapping buttons, Comment column and layout memory built; builds clean; runtime check open (owner) |
| 2026-11-27 | F013 | Registered (owner request: reset simulated values to default or a typed value, for one or many variables); study and plan written; awaiting approval |
| 2026-11-27 | F013 | Approved as recommended; spec, PRD and tasks written; Set Value… dialog, right-click reset, Ctrl+A and waveform continuation built; builds clean; maths desk-checked; UI check open (owner) |
| 2026-11-27 | — | Owner turned Smart App Control off (it blocked every new unsigned build on this PC, other projects included); runtime checks possible again |
| 2026-11-27 | F012 | Owner change: Network Config moved next to Start/Stop; verified on screen |
| 2026-11-27 | F014 | Registered (owner request: elegant professional icons for buttons and statuses); study, plan and mockup written; awaiting approval |
| 2026-11-27 | F014 | Approved as recommended; spec, PRD and tasks written; icons, Start/Stop states, status strip, list badges, log levels built; verified with screenshots (running, stopped, minimum size) |
| 2026-11-27 | F012 | Owner change: the owner's window (1456 × 649, Data Blocks ≈ 40 %, log 160 px) is the default arrangement; shrinks to fit smaller screens |
| 2026-11-27 | F014 | Fix T-09: leftover badges in the Data Blocks list after widening |
| 2026-11-27 | — | Fix (owner report): *Add Group of Variables* buttons were cut off (outer size used as client size) → client area 652 × 576; BitAware Add/Edit Variable hint label ran 6 px past the edge. All dialogs checked: every control now fits |
| 2026-11-27 | — | Target .NET 10 in both projects (committed) |
| 2026-11-27 | F015 | Registered and built (owner request): Microsoft.Data.Sqlite 9.0.0 → 11.0.0 (advisory fixed, audit clean), early startup messages shown in the log panel, single instance per folder, port-in-use check; all requirements verified |
| 2026-11-27 | — | Docs sweep: README rewritten (.NET 10, real layout, features); Developer Guide rewritten (architecture, threading rules, schema, API, testing, deployment); User Guide installation, window layout and troubleshooting updated |
| 2026-11-27 | F016 | Registered (owner request: WPF troubleshooting and trend-analysis client for S7 PLCs, iba-style but original). Programme study and plan written: acquisition and unified timebase, read planner, Sharp7 vs Snap7, charting options, recording and project formats, architecture, UX, risks; roadmap F017–F030 reserved; D1–D13 awaiting approval (Gate A). No code |
