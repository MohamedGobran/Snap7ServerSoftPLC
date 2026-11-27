# F012 — Resizable main window (WinForms): Study

| | |
|---|---|
| Status | Awaiting approval |
| Date | 2026-11-27 |
| Applies to | `SnapServerSoftPLC` WinForms app (kept alongside the WPF app, F002 D6) |

## 1. Summary
The main window can't be resized or maximized, so:
- larger screens show no more variables or log,
- long names and simulation descriptions are cut off.

The cause is the layout: every control sits at a fixed pixel position. **Recommendation:** rebuild the main window with docking, two draggable splitters and wrapping button rows. Every resize then keeps the same look, with a minimum size below which nothing is clipped. Optionally the window remembers its size and splitter positions.

## 2. Problem statement
The owner needs the window to be resizable "to keep the good look and good UI and UX always". Today:
- the window has a fixed size,
- there is no maximize,
- the lists stay small even on a large monitor.

## 3. Current state (`Form1.Designer.cs`)
| Item | Today |
|------|-------|
| Window | `FormBorderStyle = FixedSingle`, `MaximizeBox = false`, client area 933 × 542 |
| Layout | Every group, list and button has an absolute `Location`/`Size`; no `Dock` or `Anchor` anywhere |
| Header | Start/Stop buttons, *Server Status* group and *Network Config* button at fixed x positions |
| Data Blocks group | 292 × 254 at (14, 113): list 277 × 154, buttons in two hard-coded rows |
| Variables group | 607 × 254 at (313, 113): list 592 × 154 with 6 fixed-width columns, buttons in two rows |
| Log group | 905 × 127 at (14, 374): textbox 891 × 97 |
| Status bar | Docked at the bottom (already resizes) |
| Scaling | `AutoScaleMode = Font`; process DPI mode is the default (SystemAware) |
| Code-side layout | None; `Form1.cs` never sets positions or sizes |

## 4. Findings
| ID | Finding | Impact |
|----|---------|--------|
| R1 | Fixed border and no maximize | Window can't grow |
| R2 | Absolute positions, no docking or anchors | Turning on resizing alone would leave the controls in the top-left corner with empty space around them |
| R3 | Variables columns have fixed widths | Long comments and simulation descriptions are cut off even when there is room |
| R4 | Log panel height fixed at 97 px | The log can't be made bigger when you need it |
| R5 | Data Blocks vs Variables split fixed | You can't trade list width between the two |
| R6 | Button rows are hard-coded | On a narrower window they would overlap or be clipped |

## 5. Options
| Option | Description | Pros | Cons |
|--------|-------------|------|------|
| A. Anchors only | Set `Anchor` on the existing controls | Smallest change | Fixed proportions; no splitters; buttons still clip when narrow; fragile |
| **B. Docked layout with splitters** | Header docked at the top, status bar at the bottom. Between them, a vertical splitter (data above, log below) holds a horizontal splitter (Data Blocks left, Variables right). Lists fill their groups; buttons sit in wrapping rows | Every size looks deliberate; you choose the split; standard WinForms controls; designer-compatible | Re-lays out the whole form (one file) |
| C. Wait for the WPF app | Fix it only in the new UI | No WinForms work | WinForms stays fixed-size, but both apps are kept long-term (F002 D6) |

## 6. Recommendation
Option B.
