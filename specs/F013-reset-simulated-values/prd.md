# F013 — Reset simulated values: Product Requirements

| | |
|---|---|
| Status | PRD complete |
| Spec | [spec.md](spec.md) |
| Date | 2026-11-27 |

## 1. User stories
- **US-1** As an engineer, I want to put a counter or a waveform back to its start, so that a test begins from a known state.
- **US-2** As an engineer, I want to set several variables to the same value at once, for example all alarms to FALSE.
- **US-3** As an engineer, I want the simulation to carry on from the value I set.

## 2. Functional requirements
| ID | Requirement | Spec | Acceptance criteria | Priority |
|----|-------------|------|---------------------|----------|
| FR-1 | Set Value… works on all selected variables | S-4 | With 1, 3 and 20 variables selected, the dialog lists them and Apply changes all of them | Must |
| FR-2 | Start value per mode | S-1, S-2 | Counter up → Min; counter down → Max; random walk → middle; sine → middle; triangle/sawtooth → Min; square → Max; BOOL toggle → FALSE; not simulated → 0/FALSE/"" | Must |
| FR-3 | Typed value for many variables, validated per type | S-2 | "25" applies to INT/REAL/BYTE; with a BOOL selected, Apply stays disabled and the message names the BOOL variable | Must |
| FR-4 | Simulation continues from the new value | S-1, S-3 | Counter set to 40 counts 41, 42…; sawtooth 0–100 set to 25 rises from 25; sine set to 75 continues upward from 75 | Must |
| FR-5 | Value held for one interval | S-1 | The new value is visible for one simulation interval before it changes | Should |
| FR-6 | Waveform values outside the range are clamped | S-2 | Sine 0–100 set to 150 → 100, noted in the dialog and the log | Must |
| FR-7 | Quick actions | S-4 | Right-click → *Reset to start value* applies without a dialog; *Select all* and Ctrl+A select every variable | Must |
| FR-8 | Clients see the new value at once | S-3 | An S7 client reads the new value right after Apply, with no mixed old/new bytes | Must |
| FR-9 | Saved | S-3 | After an app restart, the reset values (and waveform positions) are back | Must |
| FR-10 | Works with the PLC stopped | S-3 | Values change while stopped; the simulation continues from them after Start | Should |

## 3. Non-functional requirements
| ID | Requirement | Target |
|----|-------------|--------|
| NFR-1 | Speed | Resetting 1,000 variables completes in under 1 s |
| NFR-2 | Selection kept | After Apply, the same variables stay selected |

## 4. Out of scope
Stored per-variable reset values (D1 b), one-click whole-DB reset without selecting, and the WPF app.

## 5. Release criteria
Must requirements verified (desk check and owner checklist); user guide updated; no new warnings.
