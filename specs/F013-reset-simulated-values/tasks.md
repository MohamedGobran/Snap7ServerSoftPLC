# F013 — Reset simulated values: Tasks

| | |
|---|---|
| Status | Verifying (development done; owner check open) |
| PRD | [prd.md](prd.md) |
| Branch | `feature/F001-stability-logging` |
| Date | 2026-11-27 |

## Tasks
| ID | Task | Requirements | Done when | Status |
|----|------|--------------|-----------|--------|
| T-01 | `VariableSimulation`: `StartValue`, `PhaseFor`, `ValueAtPhase` (now also used by the tick), `RestartFrom`, `IsWaveform` | FR-2, FR-4–FR-6 | Builds; maths desk check | ☑ Done |
| T-02 | `VariableValueResolver`: start value and typed value per type, waveform adjustment note | FR-2, FR-3, FR-6 | Builds | ☑ Done |
| T-03 | `PLCManager.SetVariableValues`: all-or-nothing, applied under `syncRoot` + `LockArea`, persisted, reported | FR-1, FR-8–FR-10 | Builds | ☑ Done |
| T-04 | `SetValueDialog`; *Set Value...* button; right-click menu (Reset to start value, Set value…, Select all); Ctrl+A; refresh in place | FR-1, FR-3, FR-7, NFR-2 | Builds | ☑ Done |
| T-05 | User guide: "Setting and Resetting Variable Values" | Release | Section added | ☑ Done |
| T-06 | Verification | All | Table filled in | ◐ Build and maths done; UI check is the owner's |

## Verification
| Requirement | How verified | Result | Date |
|-------------|--------------|--------|------|
| Build | Solution build | ✅ 0 errors; no new warnings | 2026-11-27 |
| FR-2, FR-4, FR-6 (maths) | Numeric desk check mirroring `PhaseFor`/`ValueAtPhase`/`StartValue` (`scratchpad/tools/phase_check.py`) | ✅ Value → phase → value round trip within 1e-7 for sine/triangle/sawtooth; 150 and −20 clamp to 100 and 0; square 30 → 0, 50/80 → 100; every start value maps to phase 0; sine set to 75 keeps rising (next sample 80.2) | 2026-11-27 |
| FR-1, FR-3, FR-5, FR-7–FR-10, NFR-1, NFR-2 | — | ⊘ Smart App Control blocks running my builds on this PC; owner checklist below | — |

### Owner checklist (Visual Studio, about 5 minutes)
Use a DB with a counter (0–100), a sine (0–100, 10 s), a BOOL toggle and a non-simulated INT. Start the PLC.
1. **Select all four → Set Value… → Start value.** The preview shows counter 0, sine 50, BOOL FALSE, INT 0. Apply: the values change, then the simulation carries on (counter 1, 2, …).
2. **Same selection → This value `25`.** Apply stays disabled and the message names the BOOL. Deselect the BOOL, then Apply: counter continues 26, 27…; sine continues from 25.
3. **Sine alone → This value `150`.** The preview says it becomes 100. Apply.
4. **Right-click → Reset to start value** with two variables selected: no dialog, values reset, selection kept.
5. **Ctrl+A** selects every variable in the list.
6. **Restart the app:** the reset values are still there.
7. **Optional:** read the DB with a client (Shrp7Client) right after Apply. The values match.

## Notes
- **`ValueAtPhase` now serves both the simulation tick and resets**, so the two can never disagree about a waveform's value.
- **`UpdateValueDialog` is no longer used** (replaced by `SetValueDialog`). It stays in the project with the other unused dialogs; their removal fits F003.
