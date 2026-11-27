# F014 — Professional icons and status visuals: Product Requirements

| | |
|---|---|
| Status | PRD complete |
| Spec | [spec.md](spec.md) |
| Date | 2026-11-27 |

## Functional requirements
| ID | Requirement | Spec | Acceptance criteria | Priority |
|----|-------------|------|---------------------|----------|
| FR-1 | Every main-window button has an icon and readable text | S-1, S-2 | No button text cut off ("Delete Variable" fully visible); icons crisp | Must |
| FR-2 | Start/Stop show the available action | S-2 | Stopped: green filled *Start*, grey *Stop*; running: red filled *Stop*, grey *Start* | Must |
| FR-3 | Status strip | S-3 | Shows Running/Stopped with a coloured dot, the endpoint, the client count and the simulation state; updates live | Must |
| FR-4 | Data Blocks list badges | S-4 | Each row: icon, DB number and name, size, simulation badge when simulating, online/offline badge; selection and keyboard work as before | Must |
| FR-5 | Variables list icons and formatting | S-5 | Simulated vs. static icon; REAL `42.50`, BOOL `TRUE`; S7 addresses (`DBX8.0`, `DBW10`, `DBD0`); Edit Variable still works | Must |
| FR-6 | Log levels | S-6 | Info, warning and error lines show their icon and colour; capped at 1,000; Copy, Clear view and Open log folder work | Must |
| FR-7 | Status bar icons | S-6 | Level icon before the last message; folder icon on *Open log folder* | Should |
| FR-8 | Graceful without the icon font | S-1 | With no icon font, the app shows text-only buttons and lists; no crash | Must |

## Non-functional requirements
| ID | Requirement | Target |
|----|-------------|--------|
| NFR-1 | Consistent look | Colours only for meaning (running/stop/error, info/simulation, warning) |
| NFR-2 | Scaling | Crisp and unclipped at 100 %, 125 %, 150 % |
| NFR-3 | No regressions | All buttons, selections, dialogs and the F012 resizing behave as before |

## Release criteria
Must requirements verified on screen (my screenshots and the owner check at higher scaling); user guide updated; no new warnings.
