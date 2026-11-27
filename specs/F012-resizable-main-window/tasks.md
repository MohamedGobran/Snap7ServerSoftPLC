# F012 — Resizable main window (WinForms): Tasks

| | |
|---|---|
| Status | Verifying (development done; owner check open) |
| PRD | [prd.md](prd.md) |
| Branch | `feature/F001-stability-logging` (continues on the same branch) |
| Date | 2026-11-27 |

## Tasks
| ID | Task | Requirements | Done when | Status |
|----|------|--------------|-----------|--------|
| T-01 | Designer: sizable form, minimum size, header panel, two splitters, docked groups and lists, wrapping button rows | FR-1–FR-5 | Builds; control tree as in spec §2 | ☑ Done |
| T-02 | `Form1.cs`: minimum pane sizes, Comment column sizing | FR-2, FR-4–FR-6 | Columns fill the width; panes respect their minimums | ☑ Done |
| T-03 | `WindowLayout.cs` + restore/save in `Form1` | FR-7–FR-9 | Layout file written on close, applied on start, bad file ignored | ☑ Done |
| T-04 | User guide: resizing note | Release | Section added | ☑ Done |
| T-05 | Verification | All | Table below filled in | ◐ Default-size layout verified on screen; remaining checklist items open |
| T-06 | Owner change: *Network Config* next to Start/Stop, *Server Status* after it | Change log | Verified on screen | ☑ Done |
| T-07 | Owner change: the owner's window is the default size and arrangement; shrink to fit smaller screens; layout file without the derived `Bounds` block | Change log | Default window measures 1456 × 649 with the same panes | ☑ Done ([screenshot](../F014-icons-and-status/screenshot-default.png)) |

## Verification
| Requirement | How verified | Result | Date |
|-------------|--------------|--------|------|
| Build | Full rebuild of the solution | ✅ 0 errors; no warnings in the changed files | 2026-11-27 |
| Layout at default size | Arithmetic from spec §2: Data Blocks inner width 298 px ≥ 3 × 94 px buttons; Variables inner width 593 px ≥ 586 px for six buttons; header right edge 802 px > Server Status right edge 611 px | ✅ (desk check) | 2026-11-27 |
| FR-1 … FR-9, NFR-1 … NFR-3 at runtime | — | ⊘ Smart App Control blocked the new build on this PC; owner checklist below | — |
| FR-3, FR-2 at default size; T-06 | Smart App Control turned off by the owner; isolated copy with sample data, window captured (`specs/F014-icons-and-status/study.md` §2) | ✅ Default arrangement correct: Network Config next to Start/Stop; Data Blocks buttons wrap to 2 rows, Variables buttons fit on 1; splitters and lists fill the window | 2026-11-27 |

### Owner checklist (Visual Studio, about 5 minutes)
1. **First start** (no `window-layout.json` in `bin\Debug\net10.0-windows7.0\`): the window looks like before, at the same size, centred.
2. **Maximize:** the lists get taller and wider, the log keeps its height, and *Network Config* moves to the right edge.
3. **Shrink to the minimum** (it stops at 800 × 520): Data Blocks buttons wrap onto more rows; nothing overlaps or is cut off.
4. **Drag both splitters:**
   - Data Blocks ↔ Variables, and the bar above the log.
   - Neither pane goes below its minimum.
   - *Comment* widens and narrows with the Variables list.
5. **Restart:** size, position, maximized state and both splitters come back.
6. **Optional:**
   - Windows scaling at 125 % / 150 %: nothing clipped.
   - Open `Form1` in the designer once, to confirm it loads.

## Notes
- **Minimum pane sizes** are set in `Form1.cs`, not the designer, because `SplitContainer` can throw when minimums are applied before it has its final size.
- **Layout file:** `window-layout.json` is written next to the exe, like `plc_config.db` (F002 D4). A bad file is ignored and logged.
