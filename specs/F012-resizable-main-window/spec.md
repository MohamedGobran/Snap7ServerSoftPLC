# F012 — Resizable main window (WinForms): Technical Specification

| | |
|---|---|
| Status | Spec complete |
| Plan | [plan.md](plan.md) (approved 2026-11-27) |
| Date | 2026-11-27 |

## 1. Overview
Replace the absolute layout of `Form1` with a docked layout:
- two splitters,
- wrapping button rows,
- a growing *Comment* column,
- a window layout that is saved and restored.

Control names, event handlers and behaviour are unchanged. `PLCManager` and the dialogs are untouched.

## 2. Control tree
```
Form1                      Sizable, MinimumSize 800×520, ClientSize 933×542 (default)
├─ splitMain               SplitContainer, Dock Fill, Orientation Horizontal, FixedPanel Panel2, SplitterWidth 6
│  ├─ Panel1 (pad 10,0,10,0)
│  │  └─ splitData         SplitContainer, Dock Fill, Orientation Vertical, FixedPanel None, SplitterWidth 6
│  │     ├─ Panel1 → grpDataBlocks (Dock Fill)
│  │     │     ├─ lstDataBlocks           Dock Fill, IntegralHeight false
│  │     │     └─ flowDataBlockButtons    Dock Bottom, AutoSize, WrapContents
│  │     │          Add DB · Remove DB · Edit DB · Copy DB · Start DB Sim
│  │     └─ Panel2 → grpVariables (Dock Fill)
│  │           ├─ lstVariables            Dock Fill
│  │           └─ flowVariableButtons     Dock Bottom, AutoSize, WrapContents
│  │                Add Variable · Add Group · Update Value · Edit Variable · Delete Variable · Simulation…
│  └─ Panel2 (pad 10,0,10,4) → grpLog (Dock Fill) → txtLog (Dock Fill)
├─ panelHeader             Panel, Dock Top, Height 112
│     btnStartPLC, btnStopPLC, grpStatus: positions as today, anchored Top|Left
│     btnNetworkConfig: anchored Top|Right (stays at the right edge)
└─ statusStrip             Dock Bottom (unchanged)
```
- **Docking order:** controls are added in this order: the fill control first, then header, then status bar. WinForms docks in reverse order, so the fill control takes what is left.
- **Buttons:** they keep their sizes, and margins become 3 px. At the default size, Data Blocks shows two rows (3 + 2 buttons) and Variables shows one row of six. Narrower panes wrap further.
- **Default splitter positions:**
  - Data Blocks pane 306 px wide, which fits three buttons per row.
  - Log pane about 130 px tall.
  - The first start looks like today.

## 3. Resizing behaviour
- **Height:** `splitMain.FixedPanel = Panel2`, so extra height goes to the lists and the log keeps its height until you drag.
- **Width:** `splitData.FixedPanel = None`, so extra width is shared in the current proportion.
- **Minimum pane sizes**, set in code after `InitializeComponent` because setting them in the designer before the control has its final size can throw:

  | Splitter | Panel1MinSize | Panel2MinSize |
  |---|---|---|
  | splitData | 200 | 300 |
  | splitMain | 150 | 50 |

- **Comment column (D4):**
  - On `lstVariables` resize, and after the list is refreshed, *Comment* gets `ClientSize.Width − (sum of the other columns)`, with a floor of 120 px.
  - `ClientSize` excludes the vertical scrollbar, so the columns never cause a horizontal scrollbar on their own.

## 4. Window layout memory (D1)
- **File:** `window-layout.json` next to the exe (`AppPaths.AppDirectory`). It holds:
  ```json
  { "Left": 100, "Top": 80, "Width": 1200, "Height": 800, "Maximized": false,
    "DataSplitRatio": 0.33, "LogHeight": 130 }
  ```
- **Restore (`Form1` constructor):**
  - If the saved rectangle overlaps a current screen's working area by at least 100 × 50 px, set `StartPosition = Manual` and `Bounds = saved`, and apply `Maximized`.
  - Otherwise ignore the saved position (for example, a monitor was removed) and keep the default size and centring.
- **Splitters (`Form1.Shown`, after the final size is known):**
  - `splitData.SplitterDistance = ratio × width`.
  - `splitMain.SplitterDistance = height − splitter − LogHeight`.
  - Both are clamped to the minimum sizes.
- **Save (`FormClosing`):**
  - Bounds: `Bounds` when the window is normal, else `RestoreBounds`.
  - `Maximized` = whether the window is maximized; a minimized window saves as not maximized.
  - The splitter ratio and the log height.
- **Errors:** a missing, unreadable or invalid file means defaults. A failed save is logged as a Warning and never blocks closing.

## 5. Files
| File | Change |
|---|---|
| `Form1.Designer.cs` | New containers, docking, removed absolute positions inside groups, sizable border, minimum size |
| `Form1.cs` | Minimum pane sizes, Comment column sizing, layout restore and save |
| `WindowLayout.cs` (new) | Small record + JSON load/save (System.Text.Json), off-screen check |
| `docs/USER_GUIDE.md` | "Resizing the window" note |

## 6. Test strategy
- **Build:** no new warnings; the designer file uses only standard serializable properties.
- **Runtime:** run it if Smart App Control allows. Otherwise the owner checklist in `tasks.md`:
  - default look,
  - maximize,
  - minimum size,
  - drag both splitters,
  - restart restores the layout,
  - a saved off-screen position is ignored,
  - 125 % / 150 % Windows scaling.
