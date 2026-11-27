# F016 — S7 Analyzer: troubleshooting and trend-analysis client (programme): Plan

| | |
|---|---|
| Status | **Awaiting approval** (Gate A) |
| Study | [study.md](study.md) |
| Date | 2026-11-27 |

## 1. Goal
A WPF troubleshooting and trend-analysis tool for Siemens S7 PLCs, with an original design. It:
- acquires signals from several PLCs on one common timebase,
- records them safely to disk,
- lets the user analyse them live or offline in stacked multi-axis charts, with markers, statistics and a values table.

## 2. Scope

This is a **programme**, like F002. Approving it approves:
1. the product and where it lives (D1, D2),
2. the technical direction: driver, timebase, charting, file formats and architecture rules (study §6; D3–D8),
3. the product boundaries: read-only, no S7CommPlus, independent of the server work (D9–D11),
4. the draft non-functional targets (study §8; D12), to be confirmed in each feature's PRD,
5. the roadmap and its order (study §10; D13). This registers **F017–F030** as *Proposed*.

**Not approved by this plan:** the detailed design of any feature. Each roadmap feature goes through its own study → plan → **approval** → spec → PRD → tasks.

**Out of scope for the programme:**
- **Writing to PLCs.** No forcing, no value writes, no PLC start/stop (D9).
- **S7CommPlus and symbolic access to optimized DBs** (D10).
- Other protocols (OPC UA, Modbus, Profinet capture), non-Windows platforms and web or remote viewing. Any of these would need a new programme decision.
- Changes to the soft PLC server. It is used as a test target only. A wish for faster simulation ticks would be registered as a server feature.

## 3. Approach
1. **Prove the risky parts first, without UI** (M1–M2).
   - Read planning, timing and the timebase are measured against the soft PLC.
   - The soft PLC runs from an isolated folder on its own port, never 102.
   - Each feature ends with a written test report, so the "unified timebase" promise is backed by numbers before any chart exists.
2. **Shell in parallel** (F020). It starts after F017, so UI work does not wait for acquisition.
3. **Vertical slices to the first usable analyzer** (M3). Tree, charts, markers and table each arrive usable on their own.
4. **Evidence and scale** (M4–M5). Recording, offline analysis, export and imports.
5. **Release** (M6). Packaging, a 24 h soak and a real-PLC checklist with the owner.
6. **Optional features** (F027–F029) only when the owner asks for them.

**Design rules, approved with this plan (study §6.9):**
- The UI never waits on I/O.
- One owner per state.
- Snapshots at a fixed render rate.
- Cancellation within 2 s.
- Errors are data.
- The chart library and the S7 library are each behind our own interface.

## 4. Milestones
| Milestone | Features | Visible result |
|-----------|----------|----------------|
| M1 Reads right | F017, F018 | Test report: correct values, requests per cycle, PDU use, against the soft PLC |
| M2 Times right | F019, F020 | Timing report (period, jitter, overruns, alignment across two PLC instances); shell app opens and saves projects |
| M3 First analyzer | F021, F022, F023 | Connect several PLCs, pick signals in the tree, live stacked charts with several Y axes, markers, statistics and the values table |
| M4 Evidence | F024, F026 | Record, reopen and analyse recordings offline; export CSV and images |
| M5 Scale | F025 | Import signals from the soft PLC config, CSV, TIA tag tables and DB sources |
| M6 Release | F030 | Published build, user guide, 24 h soak passed, real-PLC checklist done |

## 5. Risks
Full list in study §9. The top four:
1. **Scope creep.** Mitigated by milestones with a usable build at M3, optional features marked as such, and approval per feature.
2. **Timing on Windows.** Mitigated by a spike and a measured report in F019; time quality is recorded and shown, never hidden; PLC-buffered mode (F029) is the route to sub-scan accuracy.
3. **Charting performance or limits.** Mitigated by our own chart abstraction and decimation, a go/no-go spike at the start of F022, and fallbacks (SciChart, or our own Skia renderer).
4. **Real PLCs differ from the soft PLC.** Mitigated by an owner check on at least one real S7-1200/1500 before Gate C of F018 and F019.

## 6. Effort (rough, per feature)
| F017 | F018 | F019 | F020 | F021 | F022 | F023 | F024 | F025 | F026 | F030 | Optional: F027 | F028 | F029 |
|------|------|------|------|------|------|------|------|------|------|------|------|------|------|
| M | L | L | M | M | L | M | L | L | S | S–M | M | S | M |

S ≈ one development session; M ≈ two to three; L ≈ four or more. The core path (M1–M6) is roughly 24–34 sessions, plus owner review and verification.

## 7. Decisions needed
| ID | Question | Options | Recommendation |
|----|----------|---------|----------------|
| D1 | Product name and project prefix | (a) **S7 Analyzer**, projects `S7Analyzer.*`, project files `*.s7ap`, recordings `*.s7rec` · (b) another name of the owner's choice | **(a)**: descriptive and original; avoids any third-party product name |
| D2 | Where it lives | (a) New folder `S7Analyzer/` in this repository with **its own** `S7Analyzer.sln` (Core, Drivers, Acquisition, Storage, Analysis, App, Tests) · (b) Same folder, but projects added to `SnapServerSoftPLC.sln` · (c) Separate repository | **(a)**: one repository (the soft PLC stays at hand as the test target), but a separate build, so neither product slows or breaks the other. Merging projects later is easy if some stay small |
| D3 | S7 driver | (a) **Sharp7** (managed) behind `IS7Driver`; Snap7 native driver as an optional later feature (F028) · (b) Snap7 native as primary · (c) Both from the start | **(a)**: no native crash path, no DLL bitness issues, easy to debug; the planner and decoding are ours, so a second driver stays small |
| D4 | Timebase model | (a) **Common grid**: global 1 ms grid, acquisition classes at integer multiples, all PLCs on the same instants, measured timing kept per read cycle, sample-and-hold alignment · (b) Free timestamps per sample, aligned when read · (c) Resample to a fixed grid on write | **(a)**: exact cross-PLC alignment, compact storage, honest timing kept alongside (study §6.4) |
| D5 | Chart library | (a) **ScottPlot 5** (MIT) behind our own chart abstraction and decimation; go/no-go spike at the start of F022 · (b) SciChart (commercial, about US$1,499 per developer per year) · (c) LiveCharts2 · (d) OxyPlot · (e) Own renderer on SkiaSharp | **(a)**, with (b) or (e) as the fallback if the spike fails its targets; the fallback would come back to the owner as a decision |
| D6 | File formats | Recordings: (a) **SQLite container of compressed chunks** · (b) custom binary · (c) Parquet. Projects: **JSON** with a versioned schema | **(a) + JSON**: crash-safe, readable while being written, already a dependency of the repo; Parquet becomes an export (F026) |
| D7 | Session recording | (a) **Always on** while connected, with a size/age retention limit; *Save recording* keeps a range or the whole session · (b) Record only when the user presses Record | **(a)**: scroll-back is never limited by RAM, and nothing is lost by forgetting to press Record. The retention default (for example 10 GB or 7 days) is set in F024 |
| D8 | Reuse the server's approved conventions | Built-in WPF Fluent theme (`ThemeMode`), CommunityToolkit.Mvvm, `Microsoft.Extensions.Hosting`, Serilog, app settings and logs **next to the exe**, single instance per folder, **no CI** · or change some | **Accept all**: consistent with F002 D2/D4/D5 and F015 |
| D9 | PLC access | (a) **Read-only**: the app never writes to a PLC · (b) Allow writes behind a confirmation | **(a)**: a troubleshooting tool on running machines must not be able to change them. Writes would need their own study and safety review |
| D10 | Optimized DBs (S7CommPlus) | (a) **Out of scope**: require PUT/GET and non-optimized DBs, and explain this in the UI and docs · (b) Study S7CommPlus now | **(a)**; register it later as a separate study if real projects need it |
| D11 | Relationship to the server programme (F003) | (a) **Independent**: the analyzer has its own Core and does not wait for F003; sharing code can be proposed later · (b) Wait for `Snap7SoftPLC.Core` and share it | **(a)**: the analyzer needs a wider type list and different models; waiting would block it on unrelated work |
| D12 | Non-functional targets | Accept study §8 as draft targets · change them | **Accept as drafts**; each PRD confirms the exact numbers |
| D13 | Roadmap and order | Accept study §10 (F017–F030, F027–F029 optional) · change it | **Accept**; F017 study starts right after approval |

## 8. Approval
| | |
|---|---|
| Decision | Pending (Approved / Approved with changes / Rejected) |
| Approved by | |
| Date | |
| Decisions taken | D1: …, D2: …, D3: …, D4: …, D5: …, D6: …, D7: …, D8: …, D9: …, D10: …, D11: …, D12: …, D13: … |
| Notes | On approval: F017–F030 are registered as *Proposed* in TRACKING.md, and F017's study starts. |

## 9. Change log
| Date | Change | Re-approved |
|------|--------|-------------|
| 2026-11-27 | Initial plan | — |
