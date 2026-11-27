# F013 — Reset simulated values: Study

| | |
|---|---|
| Status | Awaiting approval |
| Date | 2026-11-27 |
| Applies to | WinForms app (simulation from F000); the logic carries into the shared core (F003) |

## 1. Summary
You want to put simulated variables back to a known value, either their default or a value you type, for one variable or several at once. Today only **Update Value** sets a value. It works on one variable at a time, and waveforms overwrite the value on their next tick. **Recommendation:**
- Turn *Update Value* into **Set Value…** that works on every selected variable.
- Offer two choices: **start value** (the default for each variable's simulation) or **this value** (typed).
- Add quick right-click actions.
- Waveforms continue smoothly from the value you set.

## 2. Problem statement
During a test you often need to restart from a known state: counters back to their start, a tank level back to 50, all alarms back to FALSE. Today:
- you have to edit each variable separately,
- waveforms ignore a value you set (it's overwritten within one interval),
- there is no "back to the start" action at all.

## 3. Current state
| Mode | Where the next value comes from | Effect of setting a value today |
|------|------------------|-------------------|
| Counter | Current value in the DB memory + step | Continues counting from the new value ✓ |
| Random walk | Current value ± random change | Drifts on from the new value ✓ |
| Random | Fresh random value each interval | Overwritten at the next interval |
| Sine, triangle, sawtooth, square | Time since the cycle started (`Phase`) | Overwritten at the next interval ✗ |
| Not simulated | — | Value stays ✓ |

- **Update Value** (`Form1.btnUpdateValue_Click`) acts on the *first* selected variable only, with a single-type dialog.
- `PLCManager.SetVariableValue` writes the memory and the database, and leaves simulation timing alone.
- `VariableSimulation.Reset()` already restarts a waveform cycle (`Phase = 0`). It's used when simulation settings change.
- The Variables list supports multi-select (Ctrl/Shift-click). *Simulation…* already applies to several variables, but only when they share a data type.

## 4. What "start value" should mean per mode
| Mode | Start value (proposed) |
|------|------------------------|
| Counter | *Min* when counting up; *Max* when counting down |
| Random walk | Middle of the range (D4) |
| Random | *Min*; the next interval draws a new random value as usual |
| Sine | Restart the cycle; value at the cycle start = middle of the range |
| Triangle, sawtooth | Restart the cycle → *Min* |
| Square | Restart the cycle → *Max* (first half of the cycle) |
| Not simulated | Data type default: 0, 0.0, FALSE, empty string |

## 5. Options
| Option | Description | Pros | Cons |
|--------|-------------|------|------|
| A. Separate *Reset…* button | New button next to *Update Value* | Explicit | Seventh button (an extra row at the default size); two dialogs that set values |
| **B. Update Value becomes Set Value…** for all selected variables, with "start value" or "this value"; plus right-click actions | One place to set values; works for one or many; no new button | Button renamed |
| C. Reset only (no typed value) | Simplest | Doesn't cover "to a defined value" |

## 6. Recommendation
Option B, with waveforms continuing from a typed value (D2).
