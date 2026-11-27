# F014 — Professional icons and status visuals: Technical Specification

| | |
|---|---|
| Status | Spec complete |
| Plan | [plan.md](plan.md) (approved 2026-11-27) · [mockup](mockup.png) |
| Date | 2026-11-27 |

## S-1 Icons and palette (`UI/IconFactory.cs`, `UI/Palette.cs`)
- **`Glyphs`:** code-point constants (plan §3).
- **`Palette`:**

  | Name | Hex |
  |---|---|
  | Text | #323130 |
  | SubtleText | #605E5C |
  | Green | #107C10 |
  | Red | #C42B1C |
  | Blue | #005FB8 |
  | Amber | #9D5D00 |
  | Border | #D1D1D1 |
  | Disabled | #A19F9D |
  | Selection | #CCE4F7 |

- **`IconFactory.Get(glyph, color, sizePx)`:**
  - Returns a cached `Bitmap` with the glyph drawn centred, anti-aliased, on a transparent background.
  - Font: *Segoe Fluent Icons*, else *Segoe MDL2 Assets*, else no icon (`null`). Callers must treat `null` as "text only".
  - Size: 16 px at 96 DPI, scaled with the form's `DeviceDpi`.

## S-2 Buttons (`UI/ButtonStyler.cs`)
- **`Apply(Button, glyph, iconColor)`** sets:
  - `FlatStyle.Flat`, a 1 px border in `Palette.Border`, white background,
  - `Image` = the icon, image before the text,
  - `AutoSize` (grow only), padding left 6 / right 8, minimum height 30.
- **`SetPrimary(Button, color)` / `SetNormal(Button)`:**
  - A primary button has a filled background in `color`, white text, a white icon and a semibold font.
  - A disabled button shows grey text and a grey icon (WinForms greys the image itself).
- **Start/Stop:** one method, `ApplyPlcState(bool running)`, replaces the three places that set it today:
  - stopped → Start is primary green and enabled; Stop is normal and disabled,
  - running → Stop is primary red and enabled; Start is normal and disabled.

  It also updates the status strip (S-3).

## S-3 Status strip (header)
- `grpStatus` (group box) becomes **`panelStatus`**: a white panel with a 1 px border, drawn in code. It holds four labels: `lblStatus`, `lblServerStatus`, `lblClients` and the new `lblSimulation`.
- **`lblStatus`:** a coloured dot image (green when running, grey when stopped) and *Running* or *Stopped*, semibold, in the same colour.
- **`lblServerStatus`:** the endpoint, `bindAddress : port`, from `PLCManager.GetConfiguration()`. "all interfaces" stands for 0.0.0.0.
- **`lblClients`:** a people icon and "N client(s)", in Text colour when N > 0, subtle otherwise.
- **`lblSimulation`:** a chart icon with "Simulation on" (blue) or "Simulation off" (subtle).
- The timer updates clients and simulation twice a second, as today.

## S-4 Data Blocks list (owner-drawn)
- `lstDataBlocks.DrawMode = OwnerDrawFixed`, item height 26 px (DPI-scaled).
- **Items stay the same strings** (selection and parsing code is unchanged). `DrawItem` parses the DB number and draws from the live `PLCDataBlock`:
  - database icon,
  - **DBn  Name** in semibold,
  - size (`256 B`) in subtle text,
  - a chart badge when the block is simulating,
  - a check-circle *online* (green) or x-circle *offline* (grey) badge.
- **Selection** is drawn with `Palette.Selection`. A focus rectangle is drawn only when focused by keyboard.

## S-5 Variables list
- **Small image list:** *simulated* (blue chart) or *static* (subtle tag). Each item gets `ImageKey`.
- **Column 3 is renamed "Address"** and shows S7 notation:

  | Type | Address |
  |---|---|
  | BOOL | `DBX{offset}.{bit}` |
  | BYTE, STRING | `DBB{offset}` |
  | WORD, INT | `DBW{offset}` |
  | DWORD, DINT, REAL | `DBD{offset}` |

- **Values (`ValueFormatter`):**
  - REAL: `0.00##` (at least 2 and at most 4 decimals, invariant culture),
  - BOOL: TRUE/FALSE,
  - other types: as today.

  `RefreshVariableValues` uses the same formatter.
- **`btnEditVariable_Click`** reads type, offset and comment from the item's `PLCVariable` (`Tag`) instead of parsing the column text.

## S-6 Log and status levels
- **`PLCManager`** gains `event EventHandler<StatusReport>? StatusReported` with `StatusReport(string Message, LogLevel Level)`. It is raised wherever `StatusChanged` is raised (both stay). Server events carry their level, and `Report()` carries its level.
- **`Form1`:**
  - subscribes to `StatusReported`,
  - queues `(time, level, message)`,
  - gets UI-originated messages' level from the same wording rules (`PLCManager.ClassifyStatus`, made internal).
- **`txtLog` (TextBox) becomes `lstLog`** (ListBox, owner-drawn, item height 22):
  - each entry shows an icon (info E946 blue, warning E7BA amber, error E783 red), the time in subtle text, and the message (red for errors),
  - capped at 1,000 entries,
  - it scrolls to the end only if the last line was visible, so reading older lines isn't interrupted,
  - the context menu keeps *Open log folder*, *Copy* (selected lines, or all), *Clear view*, and allows multi-select.
- **Status bar:** `statusLabel.Image` is the icon of the last message's level; `statusLogFolder.Image` is the folder icon.

## S-7 Files
| File | Change |
|---|---|
| `UI/IconFactory.cs`, `UI/Palette.cs`, `UI/ButtonStyler.cs`, `UI/ValueFormatter.cs` | New |
| `Form1.Designer.cs` | Status panel replaces the group box; log ListBox replaces the TextBox; Start/Stop lose their fixed colours |
| `Form1.cs` | Styling setup, `ApplyPlcState`, status strip, owner-draw handlers, log entries with levels, Edit Variable via `Tag` |
| `PLCManager.cs` | `StatusReported` event; `ClassifyStatus` internal |

## S-8 Test strategy
- Build with no new warnings.
- Screenshots of an isolated copy with sample data:
  - stopped and running,
  - selection,
  - log with all three levels,
  - narrow and maximized window.
- Owner: 125 % / 150 % scaling, and the Windows 10 PC.
