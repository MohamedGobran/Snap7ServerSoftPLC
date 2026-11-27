# F012 — Resizable main window (WinForms): Plan

| | |
|---|---|
| Status | **Approved** (2026-11-27) |
| Study | [study.md](study.md) |
| Date | 2026-11-27 |

## 1. Goal
The main window can be resized and maximized. At every size it looks deliberate: lists use the space, buttons stay readable, nothing overlaps or is cut off.

## 2. Scope
**In scope:**
1. Sizable border and a working maximize button, with a minimum size (D2).
2. Docked layout (the proposal below):
   - the header (Start/Stop, Server Status, Network Config) stays at the top with a fixed height,
   - the status bar stays at the bottom,
   - everything in between fills the window.
3. **Two draggable splitters:**
   - data area ↕ log,
   - Data Blocks ↔ Variables.
   Sensible minimum sizes keep each pane usable.
4. Lists fill their groups. Button rows wrap onto a second line when a group gets narrow, so they never overlap.
5. Variables columns: the *Comment* column takes up extra width and gives it back when the window shrinks (D4).
6. Remember window size, position, maximized state and splitter positions (D1).
7. A user guide note on resizing.

**Out of scope:**
- New controls or features.
- Visual restyling beyond the layout.
- The dialogs (they stay fixed-size).
- The WPF app (F004–F008 has its own responsive layout).

## 3. Proposed layout
```
┌ Snap7 Soft PLC Server ─────────────────────────────────────────── [_][□][X] ┐
│ [Start PLC] [Stop PLC]  ┌Server Status──────┐                [Network Config]│  header: fixed height,
│                         │Running · Clients 2│                                 │  Network Config pinned right
│                         └───────────────────┘                                 │
├──────────────────────────────┬┬─────────────────────────────────────────────┤
│ Data Blocks                  ││ Variables                                    │
│ ┌──────────────────────────┐ ││ ┌──────────────────────────────────────────┐ │
│ │ DB1 - Tanks [2048 B] ✓   │ ││ │Name │Type│Offset│Value│Comment… ←grows→ │Sim│ │
│ │ …  (fills)               │ ◄►│ │ …  (fills)                               │ │  ◄► splitter: drag to
│ └──────────────────────────┘ ││ └──────────────────────────────────────────┘ │      share width
│ [Add DB][Remove DB][Edit DB] ││ [Add Variable][Add Group][Update Value]      │  buttons wrap when
│ [Copy DB][Start DB Sim]      ││ [Edit Variable][Delete Variable][Simulation…]│  the pane narrows
╞══════════════════════════════╧╧═════════════════════════════════════════════╡  ▲▼ splitter: drag to
│ Log                                                                         │      resize the log
│ [10:04:43] …  (fills)                                                       │
├─────────────────────────────────────────────────────────────────────────────┤
│ PLC Started Successfully …                                  Open log folder │  status bar (unchanged)
└─────────────────────────────────────────────────────────────────────────────┘
```

Default size: the current 933 × 542, so the app looks the same on first start. On a maximized or larger window:
- the extra height goes to the lists (the log keeps its height until you drag the splitter),
- the extra width is shared between Data Blocks and Variables in today's proportion (about 1 : 2),
- the Variables list gives the extra width to *Comment*.

## 4. Approach
- **All layout in `Form1.Designer.cs`, using standard controls only:**
  - `SplitContainer` ×2,
  - `FlowLayoutPanel` for button rows,
  - `Dock`/`Anchor` everywhere else.
  The form stays editable in the Visual Studio designer.
- **`Form1.cs` handles only:**
  - the Comment-column width on resize,
  - restoring and saving the window and splitter state (D1).
- **Control names, events and behaviour don't change.** No changes to `PLCManager` or the dialogs.

## 5. Risks
| Risk | Impact | Mitigation |
|------|--------|------------|
| I may not be able to run the app here (Smart App Control blocks most of my builds) | Layout not seen at runtime by me | Run it if Smart App Control allows; otherwise the owner checks against a short list: resize, maximize, drag both splitters, restart |
| Hand-edited designer file | Designer might fail to open it | Use only standard designer patterns; the build checks syntax; owner opens it in the designer once |
| Saved size off-screen (monitor removed) | Window opens out of view | Ignore a saved position that isn't on any current screen |
| Higher Windows scaling (125 %, 150 %) | Clipped text | Docking and auto-sizing rows scale with the font; included in the owner checklist |

## 6. Effort
Small: one development session, plus about 5 minutes of owner checks.

## 7. Decisions needed
| ID | Question | Options | Recommendation |
|----|----------|---------|----------------|
| D1 | Remember the window layout between runs? | (a) Yes: size, position, maximized state and both splitters, in a small `window-layout.json` next to the exe (F002 D4) · (b) No: always start at the default size | **(a)** |
| D2 | Minimum window size | (a) 800 × 520: buttons wrap, nothing clipped · (b) the current 933 × 542 | **(a)** |
| D3 | High-DPI mode | (a) Keep today's (system-aware) · (b) Per-monitor-aware: sharper when moving between monitors with different scaling, more to test | **(a)** for this feature; revisit in the WPF app |
| D4 | Which Variables columns grow | (a) *Comment* takes the extra width · (b) all columns grow proportionally | **(a)**: names, types and offsets stay compact |

## 8. Approval
| | |
|---|---|
| Decision | **Approved** as recommended |
| Approved by | Mohamed Gobran (owner) |
| Date | 2026-11-27 |
| Decisions taken | D1 (a): remember layout in `window-layout.json` next to the exe · D2 (a): minimum 800 × 520 · D3 (a): keep the current DPI mode · D4 (a): *Comment* column grows |
| Notes | Next: [spec.md](spec.md) → [prd.md](prd.md) → [tasks.md](tasks.md), then development. |

## 9. Change log
| Date | Change | Re-approved |
|------|--------|-------------|
| 2026-11-27 | Initial plan | — |
| 2026-11-27 | Owner request: *Network Config* moves next to Start/Stop (no longer pinned to the right edge); *Server Status* follows it | Yes (owner request) |
| 2026-11-27 | Owner request: the default size and arrangement are the owner's window — client 1440 × 610 (window 1456 × 649), Data Blocks 571 px wide (≈ 40 %), data area 354 px, log pane 160 px. Replaces "933 × 542, looks like before" (PRD FR-3). On screens too small for it, the first start shrinks to 95 % of the working area | Yes (owner request) |
