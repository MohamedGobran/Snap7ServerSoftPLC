# F014 — Professional icons and status visuals: Plan

| | |
|---|---|
| Status | **Approved** (2026-11-27) |
| Study | [study.md](study.md) · [mockup](mockup.png) |
| Date | 2026-11-27 |

## 1. Goal
A clean, professional main window:
- every button carries a clear icon,
- status is visible at a glance,
- colour is used only where it carries meaning.

![Mockup](mockup.png)

## 2. Scope
**In scope** (see D3 for the size of the status part):
1. **Buttons:**
   - every button gets an icon before its text,
   - a light flat style with a thin border,
   - sized to fit their text, so nothing is cut off.
2. **Start / Stop:**
   - the action you can take now is filled and coloured: green *Start PLC* when stopped, red *Stop PLC* when running,
   - the other one is clearly greyed out.
3. **Status strip** in the header, replacing the three-line group box: a coloured dot with *Running*/*Stopped*, the endpoint (IP : port), the client count with a people icon, and the simulation state.
4. **Data Blocks list:** database icon, name, size, a simulation badge, and an *online*/*offline* badge (registered or not), drawn by the list itself.
5. **Variables list:**
   - an icon for simulated vs. static variables,
   - values formatted per type (REAL with 2 decimals, BOOL as TRUE/FALSE),
   - addresses in S7 notation (`DBX8.0`, `DBW10`, `DBD0`) (D4).
6. **Log:** an icon and colour per level (info / warning / error), still capped at 1,000 lines with the same right-click menu.
7. **Status bar:** level icon in front of the last message, and a folder icon on *Open log folder*.
8. **Light mode only**, matching today's window. Dark mode belongs to the WPF app (F004).

**Out of scope:**
- New functions.
- The dialogs (they keep their current look; a later feature can restyle them).
- The WPF app.

## 3. Approach
- **`IconFactory`:** renders a glyph from the icon font to a bitmap at a given size and colour.
  - Results are cached.
  - It follows the window's DPI.
  - It falls back to *Segoe MDL2 Assets* on Windows 10. If no icon font is present at all, it uses text only (never a crash).
- **Glyphs** (all verified on this PC, see the mockup):

  | Glyph | Meaning |
  |---|---|
  | ▶ E768 | start |
  | ■ E71A | stop |
  | E839 | network |
  | ＋ E710 | add |
  | E74D | delete |
  | E70F | edit |
  | E8C8 | copy |
  | E8F1 | group |
  | E777 | set/reset value |
  | E9D9 | simulation settings |
  | E9D2 | simulated |
  | E8EC | static |
  | EE94 | data block |
  | E716 | clients |
  | E930 | online |
  | EA39 | offline |
  | E946 | info |
  | E7BA | warning |
  | E783 | error |
  | E838 | log folder |

- **Colours** (Windows 11 palette):

  | Colour | Hex | Used for |
  |---|---|---|
  | Text | #323130 | normal text |
  | Green | #107C10 | running, start |
  | Red | #C42B1C | stop, delete, error |
  | Blue | #005FB8 | info, simulation |
  | Amber | #9D5D00 | warning |
  | Border | #D1D1D1 | button and panel borders |

- **Controls:**
  - Buttons stay standard WinForms buttons with `Image` and `TextImageRelation`.
  - The Data Blocks list and the log are drawn by the lists themselves (owner-draw).
  - The Variables list uses a small image list.
  - The log keeps its 1,000-line limit.
- **Status levels:** to colour log lines by level, `PLCManager` passes the level along with each status message. A new event sits next to `StatusChanged`, which stays for compatibility.
- **No behaviour changes:** control names, click handlers and behaviour stay the same; the form stays editable in the Visual Studio designer.

## 4. Risks
| Risk | Mitigation |
|------|-----------|
| Windows 10 PC (deployment target) has the older icon font | Same code points in *Segoe MDL2 Assets*; checked at startup, text-only fallback |
| Owner-drawn lists at 125 % / 150 % scaling | Row heights computed from the font and DPI; screenshot check at 100 % here, owner check at higher scaling |
| Designer compatibility | Images and owner-draw are applied in code after `InitializeComponent`; the designer file only changes styles |

## 5. Effort
Medium: one to two development sessions. Now that Smart App Control is off, I can verify with screenshots of an isolated test copy.

## 6. Decisions needed
| ID | Question | Options | Recommendation |
|----|----------|---------|----------------|
| D1 | Icon source | (a) Windows icon font, rendered at runtime · (b) Embedded icon set (Fluent UI System Icons, MIT) as images | **(a)** |
| D2 | Start/Stop emphasis | (a) The available action filled green/red, the other greyed (as in the mockup) · (b) All buttons light; colour only in the icons | **(a)** |
| D3 | Size of the status part | (a) Everything in the mockup: header strip, list badges, variable icons, log levels, status bar · (b) Buttons and header strip only | **(a)** |
| D4 | Variables list formatting | (a) Values per type (2 decimals, TRUE/FALSE) and S7 addresses (DBX/DBW/DBD) · (b) Keep today's raw text | **(a)** |

## 7. Approval
| | |
|---|---|
| Decision | **Approved** as recommended |
| Approved by | Mohamed Gobran (owner) |
| Date | 2026-11-27 |
| Decisions taken | D1 (a): Windows icon font · D2 (a): available action filled green/red · D3 (a): all status visuals in the mockup · D4 (a): formatted values and S7 addresses |
| Notes | Next: [spec.md](spec.md) → [prd.md](prd.md) → [tasks.md](tasks.md), then development. |

## 8. Change log
| Date | Change | Re-approved |
|------|--------|-------------|
| 2026-11-27 | Initial plan | — |
