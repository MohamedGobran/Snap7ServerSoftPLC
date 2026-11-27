# F014 — Professional icons and status visuals: Tasks

| | |
|---|---|
| Status | Verifying (development done; owner check at higher scaling and on Windows 10 open) |
| PRD | [prd.md](prd.md) |
| Branch | `feature/F001-stability-logging` |
| Date | 2026-11-27 |

## Tasks
| ID | Task | Requirements | Status |
|----|------|--------------|--------|
| T-01 | `IconFactory`, `Palette`, `Glyphs` with font fallback | FR-1, FR-8 | ☑ Done |
| T-02 | `ButtonStyler`; all buttons with tooltips; `ApplyPlcState` for Start/Stop | FR-1, FR-2 | ☑ Done |
| T-03 | Status strip: dot, endpoint, clients, simulation; beside the buttons, or below them on narrow windows | FR-3 | ☑ Done |
| T-04 | Owner-drawn Data Blocks list | FR-4 | ☑ Done |
| T-05 | Variables icons, `ValueFormatter`, S7 addresses, Edit Variable via `Tag` | FR-5 | ☑ Done |
| T-06 | `StatusReported` event; owner-drawn log with levels (Ctrl+C / Ctrl+A); status bar icons | FR-6, FR-7 | ☑ Done |
| T-07 | Screenshots in a test copy; polish | All | ☑ Done |
| T-08 | User guide: "Icons and Status at a Glance", status indicators | Release | ☑ Done |
| T-09 | Fix (owner screenshot): Data Blocks rows kept old right-aligned badges after the list got wider; owner-drawn lists now repaint fully on resize | FR-4 | ☑ Done: narrowed to 820 px then widened to 1300 px, rows clean |

## Verification
Isolated copy with sample data (3 DBs, simulated variables), driven through UI Automation, window captured on screen.

| Requirement | Evidence | Result | Date |
|-------------|----------|--------|------|
| FR-1 | [running](screenshot-running.png) | ✅ Every button has an icon; "Delete Variable" fully visible; tooltips set | 2026-11-27 |
| FR-2 | [running](screenshot-running.png) / [stopped](screenshot-stopped.png) | ✅ Running: red filled Stop, grey Start. Stopped: green filled Start, grey Stop | 2026-11-27 |
| FR-3 | [running](screenshot-running.png) / [stopped](screenshot-stopped.png) / [narrow](screenshot-narrow.png) | ✅ ● Running/Stopped, `127.0.0.1 : 10107`, "2 clients" (live), Simulation on/off. At 800 × 520 the strip moves below the buttons | 2026-11-27 |
| FR-4 | screenshots | ✅ Icon, name, size, simulation badge, online/offline; selection highlight. UI Automation still exposes item names | 2026-11-27 |
| FR-5 | screenshots | ✅ Chart vs. tag icons; `DBD0`/`DBW10`/`DBX8.0`; `55.00`, `TRUE`. Edit Variable reads the variable object | 2026-11-27 |
| FR-6 | [stopped](screenshot-stopped.png) | ✅ Info and warning rows with icons and time. ◐ Error rows use the same drawing path in red but weren't produced in this run | 2026-11-27 |
| FR-7 | screenshots | ✅ Level icon before the status text; folder icon on *Open log folder* | 2026-11-27 |
| FR-8 | Code: `IconFactory.Get` returns null without an icon font; every caller handles null | ✅ (review) | 2026-11-27 |
| NFR-2 | — | ☐ Owner: 125 % / 150 % Windows scaling, and the Windows 10 PC (Segoe MDL2 Assets) | |
| NFR-3 | Stop/Start, selection, Set Value, resizing exercised during the run; build clean | ✅ | 2026-11-27 |

## Notes
- **Status strip placement:** it sits beside the buttons when it fits (as in the mockup) and moves below them on narrow windows, so it's never cut off. The header height follows.
- **Stop glyph:** E73B (filled square) instead of E71A, which looked like an unchecked box on light buttons.
- **REAL values:** shown with 2–4 decimals (`0.00##`), so small values like 0.125 aren't rounded away; the mockup showed 2.
- **Labels:** the button labels stay as before ("Add DB", "Edit Variable", …), so the user guide stays valid.
- **Label icons:** WinForms Labels place their image ignoring padding, so icon labels are sized explicitly (`FitIconLabel`).
- **Text measuring:** must not use `EndEllipsis` with an empty size; that truncated names to "D…" in the first pass.
