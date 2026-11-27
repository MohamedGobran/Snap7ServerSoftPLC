# F013 — Reset simulated values: Technical Specification

| | |
|---|---|
| Status | Spec complete |
| Plan | [plan.md](plan.md) (approved 2026-11-27) |
| Date | 2026-11-27 |

## 1. Overview
A single operation sets one or more variables of a data block either to their **start value** or to a **typed value**, and repositions their simulation so it continues from there. The UI calls it from the *Set Value…* dialog (which replaces *Update Value*) and from a right-click menu.

## 2. Design

### S-1 Start value and cycle position (`VariableSimulation`)
- **`double StartValue()`**, in raw units. Here *min* and *max* are the range bounds:

  | Mode | Start value |
  |---|---|
  | Counter | *min* if *Step* ≥ 0, else *max* |
  | RandomWalk | *min* + (*max* − *min*) / 2 |
  | Random | *min* |
  | Sine | *min* + (*max* − *min*) / 2 (cycle start) |
  | Triangle, Sawtooth | *min* |
  | Square | *max* |
  | None | 0 |

- **`double PhaseFor(double value)`**, for waveforms. The value is clamped to *min*…*max*, and *r* = (value − *min*) / (*max* − *min*). When *min* = *max*, the phase is 0.

  | Mode | Phase |
  |---|---|
  | Sawtooth | *r*, capped just below 1 |
  | Triangle | *r* / 2 (rising half) |
  | Sine | asin(2*r* − 1) / 2π, plus 1 if negative (rising half) |
  | Square | 0 if *r* ≥ 0.5 (high half), else 0.5 |

  Every start value maps back to phase 0.
- **`internal void RestartFrom(double value, DateTime nowUtc)`**:
  1. For waveforms, `Phase = PhaseFor(value)`.
  2. `StartUtc = now − Phase × period`.
  3. `NextUpdateUtc = now + interval`, so the value is held for one interval and the cycle then continues from that point.
- **`static bool IsWaveform(SimulationMode)`**.

### S-2 Resolving the value per variable (`VariableValueResolver`, new)
`static bool TryResolve(PLCVariable variable, string? typedText, out ResolvedValue result, out string? error)`. The result holds the `Value` object (the variable's .NET type), the `Raw` double, and a `Note` (for example "clamped to 0–100").

- **Start value (`typedText == null`):**
  - An active simulation gives `FromDouble(type, StartValue())`.
  - Otherwise the type default: 0, 0.0, FALSE, or "".
- **Typed value:** parsed per type, with the same rules as *Update Value*:
  - integers: `TryParse` with range check,
  - REAL: invariant culture (`.` decimal separator),
  - BOOL: TRUE/FALSE/1/0, case-insensitive,
  - STRING: as typed.

  For an active waveform, `Raw` is clamped to *min*…*max*, `Value = FromDouble(type, Raw)`, and the note says so.
- An invalid value returns false with an error naming the type, for example "'25' is not a valid BOOL (TRUE/FALSE/1/0)".

### S-3 Applying (`PLCManager.SetVariableValues`)
`int SetVariableValues(int dbNumber, IReadOnlyCollection<string> names, string? typedText)`. A null `typedText` means start value. It returns the number of variables applied.

1. **Resolve every name first.** If any is invalid or missing, report it and apply nothing.
2. **Apply under `syncRoot`**, inside `LockArea`/`UnlockArea` when the block is registered, so clients never see a half-applied reset. For each variable:
   - `block.SetVariableValue(variable, value)` (memory and `Value`),
   - if its simulation is active: `RestartFrom(raw, now)`.
3. **Persist outside the lock** with `database.SaveSimulatedValues` (value and phase, one transaction).
4. **Report** one status line, for example "Reset 3 variable(s) in DB10 to their start values" or "Set 3 variable(s) in DB10 to 25 (1 clamped to the simulation range)".

### S-4 UI (`Form1`, `SetValueDialog`)
- **Button:** *Update Value* is relabelled **Set Value...**. Its handler collects **all** selected variables and opens `SetValueDialog`.
- **`SetValueDialog`** (built in code, like `SimulationConfigDialog`):
  - Header: "N variable(s) selected in DBx" and a list of up to 8 names with their type and simulation (then "… and N more").
  - ◉ **Start value**, with a preview of up to 8 lines in the form `Name → value`.
  - ○ **This value: [text box]**, with a live check per variable (S-2). For BOOL-only selections a hint shows TRUE/FALSE.
  - **Apply** is enabled when the choice is valid for every variable.
  - Outputs: `UseStartValue`, `TypedValue`.
- **Right-click menu on `lstVariables`:**
  - *Reset to start value*: no dialog,
  - *Set value…*,
  - separator,
  - *Select all*.

  Items are enabled according to the selection.
- **Ctrl+A** in the list selects all variables.
- **After applying,** `RefreshVariableValues()` updates the Value column in place, so the selection is kept for repeated resets.
- `UpdateValueDialog` is no longer used. The file stays (dead-code cleanup belongs with the dialog duplicates noted in F002).

## 3. Threading
Same as the simulation (F000): mutation under `syncRoot`, database write outside, no events raised inside the lock (`Report` is called after it).

## 4. Data
- No schema change.
- Values and `SimPhase` are written through the existing `UPDATE Variables …` path.

## 5. Test strategy
- **Build:** no new warnings.
- **Desk check:** the S-1 table.
- **Runtime** (owner, because Smart App Control blocks my runs): the checklist in `tasks.md`, which covers:
  - counters,
  - waveforms with a typed value,
  - mixed types,
  - an invalid BOOL,
  - PLC stopped vs running,
  - restart persistence,
  - a client reading during the reset.
