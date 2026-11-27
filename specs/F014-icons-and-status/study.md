# F014 — Professional icons and status visuals: Study

| | |
|---|---|
| Status | Awaiting approval |
| Date | 2026-11-27 |
| Applies to | WinForms main window (the WPF app gets its own styling in F004) |

## 1. Summary
The owner wants "elegant professional icons for buttons and statuses". Today the window is text-only:
- the green and red Start/Stop blocks are the only colour,
- status is plain text, registration is a ✓ or ✗ character,
- some labels are cut off.

**Recommendation:**
- Use the icon font built into Windows: *Segoe Fluent Icons*, with *Segoe MDL2 Assets* on Windows 10.
- Light buttons with icon and text, and colour only where it means something (green running, red stop/delete, blue info and simulation, amber warning).
- A compact live status strip.
- Icons and badges in the lists and the log.

See the [mockup](mockup.png), rendered with the real Windows glyphs.

## 2. Current state (screenshot taken 2026-11-27, after the Network Config move)
| Area | Today |
|------|-------|
| Start / Stop | Large buttons with light-green and light-coral backgrounds. The disabled state is hard to see, so both look clickable |
| Other buttons | Text only. *Delete Variable* is too narrow and shows only "Delete" |
| Server status | A group box with three text lines ("Running", "Server: Running", "Clients: 0") |
| Data Blocks list | Text: `DB1 - Tanks [256 bytes] ✓  Sim: ON` |
| Variables list | Text only. REAL values show every digit (`99.999115`). The address shows the offset only (`0`, `8.0`) |
| Log | Plain text box; warnings and errors look the same as information |
| Status bar | Last message plus an *Open log folder* link |

## 3. Options for the icons
| Option | Description | Pros | Cons |
|--------|-------------|------|------|
| **A. Windows icon font** (Segoe Fluent Icons; Segoe MDL2 Assets on Windows 10, same code points) | Glyphs rendered to bitmaps at runtime in the right size and colour | Matches Windows 11 exactly; sharp at any scaling; no image files, no licence question; one place to recolour | Slightly different drawing on Windows 10 (older font) |
| B. Embedded icon set (Fluent UI System Icons, MIT licence) | About 40 PNGs in the project resources | Identical on every PC | Image files to manage and scale; more work for the same result |
| C. Colourful icon pack | Multi-coloured icons | Eye-catching | Busy and less "professional"; licensing to check |

## 4. Recommendation
Option A, with the style shown in the mockup.
