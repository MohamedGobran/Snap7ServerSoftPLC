# F012 — Resizable main window (WinForms): Product Requirements

| | |
|---|---|
| Status | PRD complete |
| Spec | [spec.md](spec.md) |
| Date | 2026-11-27 |

## 1. Background
The main window has a fixed size; the owner needs it resizable with a good look at every size ([study](study.md)).

## 2. User stories
- **US-1** As an engineer, I want to maximize the window, so that I see more variables and more log.
- **US-2** As an engineer, I want to choose how much space the data block list, the variables and the log get.
- **US-3** As an engineer, I want the window to open the way I left it.

## 3. Functional requirements
| ID | Requirement | Spec | Acceptance criteria | Priority |
|----|-------------|------|---------------------|----------|
| FR-1 | The window can be resized and maximized | §2 | Border drag and maximize work; the lists grow with the window | Must |
| FR-2 | Nothing overlaps or is cut off down to the minimum size | §2, §3 | At 800 × 520 every button is fully visible (rows wrap) and every group shows its list | Must |
| FR-3 | First start looks like today | §2 | With no saved layout the window opens at 933 × 542 with today's arrangement | Must |
| FR-4 | Splitter between Data Blocks and Variables | §2, §3 | Dragging changes the share; neither pane goes below its minimum | Must |
| FR-5 | Splitter between the data area and the log | §2, §3 | Dragging changes the log height; on window resize the log keeps its height | Must |
| FR-6 | The *Comment* column uses the spare width | §3 | Widening the window widens *Comment*; no horizontal scrollbar from the columns alone | Should |
| FR-7 | The window layout is remembered | §4 | Close → reopen restores size, position, maximized state and both splitters | Must |
| FR-8 | An off-screen saved position is ignored | §4 | A saved position on a disconnected monitor opens centred at the default size | Must |
| FR-9 | A bad layout file never blocks the app | §4 | A corrupt `window-layout.json` gives defaults; a failed save is only logged | Must |

## 4. Non-functional requirements
| ID | Requirement | Target |
|----|-------------|--------|
| NFR-1 | Resizing is smooth | No visible flicker or lag when dragging the border or the splitters with ~1,000 variables listed |
| NFR-2 | Scaling | Readable, unclipped at 100 %, 125 % and 150 % Windows scaling |
| NFR-3 | Designer | `Form1` still opens in the Visual Studio designer |

## 5. Out of scope
Dialogs, visual restyling, new features, and the WPF app.

## 6. Release criteria
All Must requirements verified (by me or the owner checklist); user guide updated; no new warnings.
