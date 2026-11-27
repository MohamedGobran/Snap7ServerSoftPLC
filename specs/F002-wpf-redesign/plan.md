# F002 — WPF redesign (programme): Plan

| | |
|---|---|
| Status | **Approved with changes** (2026-11-27) |
| Study | [study.md](study.md) |
| Date | 2026-11-27 |

## 1. Goal
A new WPF version of the soft PLC that is faster, more robust, easier to use and ready to grow. It is built on a shared, tested core and reaches feature parity before the WinForms app is retired.

## 2. Scope

This is a **programme**. Approving it approves:
1. the approach (new app beside the current one, on a shared core),
2. the target architecture and design rules (study §6),
3. the UX direction (study §7),
4. the draft non-functional targets (study §8), to be confirmed in each feature's PRD,
5. the roadmap and its order (study §11), which registers features F003–F011 as *Proposed*.

**Not approved by this plan:** the detailed design of any feature. Each roadmap feature goes through its own study → plan → **approval** → spec → PRD → tasks.

**Out of scope for the programme:**
- Changes to the S7 protocol behaviour.
- Replacing snap7.
- Non-Windows platforms.
- Features beyond parity, except F009, which is optional.

## 3. Approach
1. **Stabilise first (F001).** Fix the crash and add logging in today's app, so the core we extract is already sound.
2. **Extract, don't rewrite (F003).**
   - Move model, encoding, addressing, layout, simulation, persistence and the snap7 host into `Snap7SoftPLC.Core`, with behaviour unchanged.
   - Pin that behaviour with tests, and switch the WinForms app onto it.
   - From then on, both apps build on the same core, and both stay in active development (D6). New capabilities go into Core first, and each feature plan states which app(s) get it.
3. **Build the WPF app in vertical slices (F004–F008).** Each slice is usable on its own and works against the same configuration database.
4. **Package and compare (F010–F011).**
   - Release build, then a side-by-side parity checklist and a soak run.
   - Both apps are kept (D6).

## 4. Milestones
| Milestone | Features | Visible result |
|-----------|----------|----------------|
| M1 Stable today | F001 | Current app no longer crashes; log files exist |
| M2 Solid core | F003 | Shared core with tests, run locally (no CI, D5) |
| M3 First WPF build | F004, F005 | New app starts/stops the server and shows status and clients |
| M4 Editing parity | F006, F008 | Manage DBs and variables in the new app; log viewer |
| M5 Full parity | F007 | Live values and simulation in the new app |
| M6 Release | F010, F011 | Installable release; parity confirmed; both apps maintained |

## 5. Risks
See study §10. The top three:
1. **Scope creep:** mitigated by per-feature approval.
2. **Behaviour drift:** mitigated by F003's tests.
3. **Unsigned binaries blocked by Smart App Control:** mitigated by owner-run tests (no CI, D5) and a signing decision in F010.

Accepted with the approval: two UIs to maintain long-term (D6), and no automated test gate (D5).

## 6. Effort (rough, per feature)
| F003 | F004 | F005 | F006 | F007 | F008 | F009 | F010 | F011 |
|------|------|------|------|------|------|------|------|------|
| M | M | S | L | M | S | S | S–M | S |

S ≈ one development session; M ≈ two to three; L ≈ four or more. Owner review and verification time comes on top.

## 7. Decisions needed
| ID | Question | Options | Recommendation |
|----|----------|---------|----------------|
| D1 | Convert or new version? | (a) Convert in place · (b) New WPF app beside the current one, shared core · (c) Full rewrite | **(b)**: lowest risk, current app stays usable |
| D2 | UI library | (a) WPF-UI (Fluent design, navigation view, dialogs, snackbars; MIT) · (b) Built-in WPF Fluent theme (`ThemeMode`; first-party, fewer controls) · (c) MahApps.Metro · (d) MaterialDesignInXaml | **(a)**, provided the F004 study confirms .NET 10 support; fall back to (b) |
| D3 | Naming and layout | Product "Snap7 Soft PLC"; projects `Snap7SoftPLC.Core`, `Snap7SoftPLC.Wpf`, `Snap7SoftPLC.Core.Tests`; folders `src/`, `tests/`, `tools/` (existing projects move in F003) | **Accept**, or give preferred names |
| D4 | Where the new app keeps data | (a) `%LOCALAPPDATA%\Snap7SoftPLC\` for config and logs, with a one-time import of the existing `plc_config.db` and an optional portable mode (data next to the exe) · (b) Always next to the exe | **(a)**: works when installed under Program Files; portable mode keeps today's behaviour |
| D5 | Continuous integration | (a) GitHub Actions on push and PR: build + tests on Windows · (b) None | **(a)**: the only automated test runner available while Smart App Control blocks local builds |
| D6 | WinForms during the transition | (a) Frozen to bug fixes after F003, retired at F011 · (b) Keep developing both | **(a)** |
| D7 | Non-functional targets | Accept study §8 as draft targets · Change them | **Accept as drafts**; each PRD confirms the exact numbers |

## 8. Approval
| | |
|---|---|
| Decision | **Approved with changes** |
| Approved by | Mohamed Gobran (owner) |
| Date | 2026-11-27 |
| Decisions taken | D1 (b): new WPF app beside the current one, shared core · D2 (b): **built-in WPF Fluent theme** (`ThemeMode`), no third-party UI library · D3: accepted · D4 (b): **data always next to the exe** · D5 (b): **no CI** · D6 (b): **keep developing both apps** · D7: accepted |
| Consequences | F003 = core extraction + tests (no CI; tests run locally by the owner). F004 uses `ThemeMode` and standard WPF controls, and keeps config and logs next to the exe. F011 becomes a parity review; WinForms is not retired. |
| Notes | F003–F011 registered as *Proposed* in TRACKING.md; F003's study starts once F001 is done. |

## 9. Change log
| Date | Change | Re-approved |
|------|--------|-------------|
| 2026-11-27 | Initial plan | — |
| 2026-11-27 | Approved with D2, D4, D5, D6 differing from the recommendations; approach, milestones and risks updated to match; F003 drops CI, F011 becomes a parity review | Yes (at approval) |
