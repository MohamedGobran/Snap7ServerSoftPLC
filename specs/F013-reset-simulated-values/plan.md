# F013 — Reset simulated values: Plan

| | |
|---|---|
| Status | **Approved** (2026-11-27) |
| Study | [study.md](study.md) |
| Date | 2026-11-27 |

## 1. Goal
Put one or many variables back to a known value: their simulation **start value**, or a **value you type**. Simulation then continues from there, and S7 clients see the new value immediately.

## 2. Scope
**In scope:**
1. **Set Value… dialog** (replaces *Update Value*). It works on every selected variable (one or many, mixed types allowed) and offers two choices:
   - ◉ **Start value** (default): each variable gets the start value for its mode (study §4).
   - ○ **This value: [____]**: one typed value for all selected variables, checked against each variable's data type before anything is applied.
2. **Right-click menu on the Variables list:**
   - *Reset to start value*: immediate, no dialog,
   - *Set value…*: opens the dialog,
   - *Select all* (also Ctrl+A).
3. **Simulation continues from the new value:**
   - counter and random walk continue from it,
   - waveforms jump to the point in their cycle that produces it (D2),
   - random draws its next value as usual.
4. **The new value is held for one interval** before the simulation moves on, so you can see it and clients can read it.
5. **Saved immediately:** values and waveform positions go to `plc_config.db` and survive a restart. Clients see the value at once, whether the PLC is running or stopped.
6. A log line per action (how many variables, which choice), and a user guide section.

**Out of scope:**
- A per-variable stored "reset value" (D1 option b; can follow later).
- Resetting a whole DB in one click without selecting first. *Select all* covers it.
- The WPF app (F007 reuses this logic through the core).

## 3. Proposed dialog
```
┌ Set Value ─────────────────────────────────────────┐
│ 3 variables selected in DB10:                     │
│   Level_T1 (REAL, Sine), Count (INT, Counter),    │
│   Pump_On (BOOL, Toggle)                          │
│                                                   │
│ ◉ Start value (default)                           │
│     Level_T1 → 50   Count → 0   Pump_On → FALSE   │  preview per variable
│ ○ This value: [ 25        ]                       │
│     ✗ "25" is not valid for BOOL (Pump_On)         │  live check per type
│                                                   │
│                              [ Apply ] [ Cancel ] │
└───────────────────────────────────────────────────┘
```

## 4. Approach
- **`PLCManager.ResetVariables(dbNumber, names, value?)`** applies everything in one step under the simulation lock:
  - writes the memory,
  - sets the waveform phase or the counter state,
  - holds the value one interval,
  - saves.

  It returns a per-variable result.
- **`VariableSimulation` gains two methods:**
  - `StartValue(dataType)`: the start value for its mode.
  - `PhaseFor(value)`: the cycle position that produces a given value (sawtooth/triangle: linear; sine: rising half; square: first or second half).
- **The dialog is built in code**, like *Simulation…*. It reuses the existing value parsing for each data type.
- **No changes** to the simulation engine timing or to the database schema.

## 5. Risks
| Risk | Mitigation |
|------|-----------|
| A typed value outside a waveform's range | Clamp to Min…Max for waveforms (shown in the preview); counters and random walks take the value as typed and wrap or clamp as they do today |
| A typed value invalid for some selected types | Apply is disabled until it's valid for all of them; the error names the variable |
| Running on this PC (Smart App Control) | Unit-level checks of the start-value and phase maths through the build; owner checklist for the UI |

## 6. Effort
Small to medium: one development session.

## 7. Decisions needed
| ID | Question | Options | Recommendation |
|----|----------|---------|----------------|
| D1 | Where does the "defined value" come from? | (a) Typed in the dialog each time · (b) Stored per variable in its simulation settings · (c) Both | **(a)** now; (b) can be added later if you reset to the same values often |
| D2 | A typed value on a waveform | (a) The waveform continues from that value (cycle position matched) · (b) Set once; the waveform takes over at the next tick (today's behaviour) | **(a)** |
| D3 | Where in the UI | (a) *Update Value* becomes *Set Value…* for all selected variables, plus right-click actions · (b) A separate *Reset…* button and dialog | **(a)**: no seventh button, one place to set values |
| D4 | Start value for random walk | (a) Middle of the range · (b) *Min* | **(a)** |

## 8. Approval
| | |
|---|---|
| Decision | **Approved** as recommended |
| Approved by | Mohamed Gobran (owner) |
| Date | 2026-11-27 |
| Decisions taken | D1 (a): value typed in the dialog · D2 (a): waveforms continue from a typed value · D3 (a): *Update Value* becomes *Set Value…* plus right-click actions · D4 (a): random walk starts mid-range |
| Notes | Next: [spec.md](spec.md) → [prd.md](prd.md) → [tasks.md](tasks.md), then development. |

## 9. Change log
| Date | Change | Re-approved |
|------|--------|-------------|
| 2026-11-27 | Initial plan | — |
