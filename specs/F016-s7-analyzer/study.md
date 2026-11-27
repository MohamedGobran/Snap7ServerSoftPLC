# F016 — S7 Analyzer: troubleshooting and trend-analysis client (programme): Study

| | |
|---|---|
| Status | Awaiting approval |
| Date | 2026-11-27 |
| Type | Programme (epic), like F002. It produces an approved architecture, design rules and a roadmap. Each roadmap feature then goes through its own study → plan → approval → spec → PRD → tasks. |
| Working name | **S7 Analyzer** (naming is decision D1) |

## 1. Summary

The owner wants a new WPF client for troubleshooting Siemens S7 PLCs and analysing trends. It should work in the spirit of an iba-style analyzer, but with an original design. It must:
- connect to several PLCs at once over S7 (Sharp7 or Snap7),
- let the user browse and pick signals in a tree,
- show stacked charts with a shared time axis, several Y axes and several markers,
- show statistics between markers and a table of values at the markers,
- sample every signal against **one common timebase**, so values from different PLCs line up.

**What the study found:**
1. **The hard parts are not the charts.** They are:
   - acquisition timing on Windows over a request/response protocol with no source timestamps,
   - packing reads into the small S7 PDU,
   - storing hours of multi-rate data so that it can be zoomed from a day down to a single sample instantly.
   The chart library only has to draw what is on screen.
2. **S7comm (PUT/GET) is a polled protocol.** Every value the client sees is timestamped by the client, so accuracy is bounded by round-trip time plus the PLC scan. Honest time quality must be part of the design: record it, show it and never hide it.
3. **A common grid timebase works well here.** One base clock, acquisition classes at integer multiples of it, all PLCs scheduled on the same grid instants, the real measured time kept per read cycle, and sample-and-hold alignment. It gives clean cross-PLC alignment at a small storage cost.
4. **A min/max/sum pyramid (level of detail) makes both rendering and statistics fast.** Each storage chunk keeps min, max, count, sum and sum of squares. Drawing any zoom level and computing marker statistics over any range then takes milliseconds, independent of recording length.

**Recommendation:**
- A new solution folder `S7Analyzer/` in this repository, with layered projects (Core, Drivers, Acquisition, Storage, Analysis, WPF app, tests).
- **Sharp7** as the primary driver, behind our own driver interface. Snap7 stays an optional second driver.
- **ScottPlot 5** (MIT) for rendering, behind our own chart abstraction and fed by our own decimation.
- **Recordings in a SQLite container of compressed chunks** (crash-safe, readable while it is being written).
- A **JSON project file**.
- The server's approved conventions: built-in WPF Fluent theme, MVVM, DI, Serilog, data next to the exe, no CI.
- Delivered as 14 features (F017–F030), in five milestones. The first usable build (live multi-PLC charts with markers) comes at milestone M3.

## 2. Problem statement and goals

Today the repository has a soft PLC server and a minimal Sharp7 test client (`Shrp7Client`: one connection, `DBRead` per variable, no trending). There is no tool to watch, record and analyse live PLC signals. Commissioning and troubleshooting need to answer questions like these:
- What exactly happened between these two moments?
- How long did this take?
- Did PLC A's output change before PLC B's input?

Doing that with screenshots of HMI trends or the TIA watch table is slow and imprecise.

**Owner requirements (R) and what they mean for design:**

| ID | Requirement | Design consequence |
|----|-------------|--------------------|
| R1 | Connect over S7 with Sharp7 or Snap7; several PLCs at once | Driver interface; one independent acquisition worker per connection; per-connection health and reconnect |
| R2 | Signals tree per PLC for browsing and selecting | Signal model with hierarchy (PLC → area/DB → structure → signal); import from symbol sources; search |
| R3 | Proper charts: several Y axes, stacked charts sharing X (time), several markers with statistics between them | Chart stack with one time axis; per-pane axis groups; marker model independent of the chart library; statistics engine |
| R4 | Values table for signals at the markers | Table bound to the marker model: values at each marker, deltas, range statistics |
| R5 | One unified timebase so values from different PLCs and areas line up | Global acquisition clock and grid (§6.4); alignment rules; time-quality metadata |
| R6 | The most robust UI and UX possible | Non-blocking architecture, auto-reconnect, crash-safe recording, autosave, clear status, keyboard-driven, undo for layout changes (§6.11) |
| R7 | Big project: thorough study and planning; spec-driven and autonomous development | Programme with a roadmap of small, separately approved features (§10) |

**Implied requirements I add (owner to confirm through the decisions):**
- **Recording to disk and opening recordings offline.** Analysis after the event is the main use of an analyzer.
- **Read-only towards PLCs** (D9). A troubleshooting tool that can write to a running machine is a safety risk.
- **Export:** CSV, image, clipboard.

## 3. Evidence and context

| Item | Evidence | Strength |
|------|----------|----------|
| Existing client | `Shrp7Client/Form1.cs` (461 lines): Sharp7 1.1.84 from NuGet, `ConnectTo` + one `DBRead` per variable (`Form1.cs:94`, `:226–:307`), no batching, no timing | Read in code |
| Native wrapper in repo | `SnapServerSoftPLC/Snap7.cs` (2,694 lines) contains the full snap7 client: `S7Client` with `ReadMultiVars` (`:1125`), `S7MultiVar` helper (`:561–:645`, `MaxVars = 20` at `:737`), `ExecTime` (`:1719`), PDU length (`:1740–:1760`), `p_u16_RemotePort` (`:49`) | Read in code |
| Test target | The soft PLC serves data blocks with counters and waveforms (sine, triangle, sawtooth, square, random walk) computed from wall-clock phase (`VariableSimulation.cs:215`). Simulation tick is 50 ms (`SimulationEngine.cs:22`). The port is configurable (Network Config), and F015 allows one copy per folder | Read in code and docs |
| Sharp7 package | NuGet Sharp7 1.1.84 (May 2023), .NET Standard 2.0, no dependencies, includes `S7MultiVar` / `ReadMultiVars` ([nuget](https://www.nuget.org/packages/Sharp7/), [wiki](https://github.com/fbarresi/Sharp7/wiki/IO-functions)) | Public sources |
| ScottPlot | ScottPlot.WPF 5.1.57 on NuGet, targets .NET 8 (runs on .NET 10), MIT; has shared-axis support and continuous autoscale for live data ([nuget](https://www.nuget.org/packages/ScottPlot.WPF/), [releases](https://git.tdem.in/ScottPlot/ScottPlot/releases)) | Public sources; performance to be measured (spike in F022) |
| LiveCharts2 | LiveChartsCore 2.0.5 stable (June 2026); users report that millions of points were not viable ([nuget](https://www.nuget.org/packages/LiveChartsCore), [discussion](https://www.github.com/beto-rodriguez/LiveCharts2/discussions/1184)) | Public sources, partly undated |
| SciChart | WPF 2D listed at about US$1,499 per developer per year; GPU-accelerated; licence per developer ([store](https://store.scichart.com), [licensing](https://www.scichart.com/scichart-pricing-licensing-guide/)) | Vendor sources; confirm price before buying |
| Process constraints | F002 decisions: built-in Fluent theme (D2), data next to the exe (D4), no CI (D5); Smart App Control now off; port 102 belongs to the owner's own soft PLC instance | `specs/F002-wpf-redesign/plan.md`, TRACKING history |

No spike code was written for this study. Every performance figure below is either a protocol fact or marked *estimate, to be measured*.

## 4. Current state
- **Solution:** `SnapServerSoftPLC.sln` with two WinForms projects at the repository root (`SnapServerSoftPLC/`, `Shrp7Client/`), both `net10.0-windows`.
- **No shared library.** F003 (server core extraction) is *Proposed* and not started. The `src/`/`tests/` layout recommended in F002 D3 does not exist yet.
- **`Shrp7Client`** is a hand test tool. It is not a base for the analyzer: no MVVM, no batching, no timing. It stays as it is.
- **No client-side timing, buffering, recording or charting code exists.** This is a new build.

## 5. Findings

| ID | Impact | Finding | Confidence |
|----|--------|---------|------------|
| K1 | High | S7comm has no source timestamps and no subscriptions in the basic PUT/GET service that Sharp7/Snap7 implement. All time stamps are client-side, so the accuracy limit is about ½ RTT + up to one PLC scan cycle | High (protocol) |
| K2 | High | Both libraries cap `ReadMultiVars` at **20 items**, and the request and the reply must each fit in the negotiated PDU (240 bytes on S7-300/1200, 480 on S7-400, 960 on S7-1500). Reading many scattered signals needs a **read planner** that merges neighbouring addresses into ranges and packs ranges into requests | High (library code, protocol) |
| K3 | High | S7-1200/1500 serve PUT/GET only when *Permit access with PUT/GET* is enabled, and only **non-optimized** DBs can be read by absolute address. Optimized DBs need S7CommPlus, which neither library speaks | High |
| K4 | High | Default Windows timers have a resolution of about 15.6 ms. Fixed-rate acquisition at 10 ms needs a dedicated thread with a high-resolution waitable timer and absolute-deadline scheduling, or it drifts and jitters | High |
| K5 | High | Long multi-rate recordings are large: 1,000 signals × 10 Hz × 24 h = 864 M samples. Drawing and statistics over them need level-of-detail aggregates; raw scans are too slow | High (arithmetic) |
| K6 | Medium | Charting libraries differ more in licence and API stability than in what we need. With our own decimation (at most about 2 points per pixel column per signal), a software renderer such as ScottPlot is enough for 30 fps | Medium: to confirm in the F022 spike |
| K7 | Medium | Symbols are not available online over S7comm: DB lists and lengths can be read, names cannot. Names must come from imports (TIA tag tables, DB sources, STEP 7 symbol tables, our soft PLC config) or manual entry | High |
| K8 | Medium | The soft PLC is a good test target: known waveforms with known periods let tests check timestamp accuracy against the analytic signal. Its 50 ms simulation tick limits ground truth for faster rates | High |
| K9 | Medium | PLCs allow only a few connections (S7-1200 especially), and our connections compete with HMIs and engineering tools. The connection type (PG/OP/S7-basic) and the connection count must be configurable and visible | High |
| K10 | Low | The built-in WPF Fluent theme (`ThemeMode`) was marked experimental (WPF0001) in .NET 9. Charts drawn by Skia do not follow WPF themes by themselves, so the chart palette has to be mapped from theme resources | Medium: verify for .NET 10 in F020 |

## 6. Study topics

### 6.1 S7 communication essentials

**Request size and batching (per request):**

| | Request | Reply |
|---|---|---|
| Fixed overhead | 12 bytes header and parameters | 14 bytes |
| Per item | 12 bytes | 4 bytes header + data, padded to an even length (except the last item) |
| Limit | ≤ PDU | ≤ PDU |

- With a PDU of 240: at most 19 items per request (library cap 20), and about 226 − 4·n bytes of data in the reply.
- With a PDU of 960: still 20 items (library cap), with up to about 860 bytes of data.
- `ReadArea` / `DBRead` split large ranges into PDU-sized round trips automatically. `ReadMultiVars` does not split, so the caller must stay inside the PDU.

**Read planner (core algorithm, F018):**
1. Group signals by connection and acquisition class.
2. Sort them by area, DB and byte offset.
3. Merge neighbours into ranges when the gap is below a threshold. Reading a few unused bytes is cheaper than a separate item: 12 + 4 bytes of overhead.
4. Pack the ranges into multi-var requests with a bin-packing pass that respects the 20-item and PDU limits (request and reply). Ranges larger than one PDU become chunked `ReadArea` calls.
5. Decode every signal from the reply buffer by offset and bit.

The plan is computed once per signal-set change and shown to the user: number of requests per cycle, bytes per cycle, and estimated cycle time. Its unit tests need no PLC.

**Typical round-trip times** *(estimates, to be measured in F018)*:
- S7-1500: 2–5 ms per request.
- S7-1200: 5–15 ms.
- S7-300/400: 5–30 ms. These CPUs handle communication at the cycle control point, so a reply can wait up to one scan.

Examples:
- 200 analog signals in 3 DBs at 100 ms is easy.
- 2,000 scattered signals at 10 ms is not possible on one connection. The planner must say so before acquisition starts, not fail silently.

**Connections:**
- Connection type is configurable: PG = 1, OP = 2, S7-basic = 3. The default is **OP**, so that we don't take the engineering (PG) slot.
- Rack/slot or TSAP, and the port (102 on real PLCs; configurable for the soft PLC).
- Optionally 1–3 parallel connections per PLC to spread load.
- Each connection runs on its own worker, so a slow or broken PLC never stalls the others.

**Areas and types:**
- Areas: I, Q, M, DB, and T/C (read-only, special encoding).
- Types: BOOL, BYTE, WORD, DWORD, SINT, USINT, INT, UINT, DINT, UDINT, LINT, ULINT, REAL, LREAL, CHAR, S5TIME, TIME, DATE, TIME_OF_DAY, DATE_AND_TIME, DTL.
- STRING and WSTRING are shown in the table, not on charts.
- Every signal has an optional linear scaling (gain/offset, or raw range → engineering range), a unit, a colour and a description.

**Preconditions:** PUT/GET enabled and non-optimized DBs (K3). The connect dialog explains this when the PLC refuses access (error code → plain-language hint).

### 6.2 Driver: Sharp7 vs Snap7

| | Sharp7 (managed) | Snap7 (native, via `Snap7.cs`) | S7.Net / S7netplus *(for reference)* |
|---|---|---|---|
| Delivery | NuGet, .NET Standard 2.0, AnyCPU, no native files | `snap7.dll` (x64 must match), P/Invoke wrapper already in this repo | NuGet, managed, async API |
| Feature set | Connect, read/write areas, `ReadMultiVars`, CPU info, clock, SZL; fewer block functions *(exact list to verify)* | Full: async calls, block list/info/upload, SZL, PLC control | Read/write, multi-read with automatic PDU packing |
| Robustness | Exceptions stay managed; easy to debug; no native crash path | A native fault kills the process (the server's F001 history); callbacks need careful pinning | Managed |
| Performance | Network-bound; same order as Snap7 for polling *(to measure)* | Network-bound; async calls allow overlapping I/O | Network-bound |
| Maintenance | Last release May 2023; small, stable code | Last upstream release 1.4.2 (2016); stable | Active |
| Fit with the owner's request | Named | Named | Not named |

**Recommendation:**
- **Sharp7 as the primary driver** behind an `IS7Driver` interface (connect, disconnect, read plan execution, CPU info, clock, block list, error text).
- A **Snap7 driver as an optional later feature** (F028). It adds block listing and upload (useful for reading DB lengths) and serves as a cross-check.

Because the read planner and the decoding are ours, each driver only executes "read these items" calls, which keeps a second driver small.

### 6.3 Acquisition modes, scheduling and time-stamping

**Modes (per connection, per acquisition class):**

| Mode | How | Use | Time quality |
|------|-----|-----|--------------|
| **A. Fixed-rate polling** *(default)* | Timer-driven reads at the class period, on the common grid | Normal trending and recording | ± (½ RTT + scan), recorded per cycle |
| **B. Free-running** | Back-to-back reads as fast as the link allows; each sample snaps to the nearest base tick | Finding the fastest achievable rate; catching short pulses | Same; rate varies |
| **C. PLC-buffered** *(optional, F029)* | A small PLC-side block samples values into a ring buffer DB with the PLC's own cycle counter or timestamp; the client reads the buffer in blocks | Sub-scan accuracy, signals faster than polling allows | PLC-cycle accurate; needs PLC code (documented FB template) |

**Scheduling rules (F019):**
- One **dedicated thread per connection**, not the thread pool. Sharp7 calls are blocking, and pool starvation would hit every PLC at once.
- A **high-resolution waitable timer** (`CREATE_WAITABLE_TIMER_HIGH_RESOLUTION`, Windows 10 1803+), with `timeBeginPeriod(1)` as a fallback.
- **Absolute deadlines.** Cycle k starts at t₀ + k·P, never "previous end + P", so there is no drift.
- **Overruns:** a cycle that is late by more than one period is skipped and counted, not queued, and the gap is recorded. The UI shows "class 10 ms: 3 % overruns" so the user knows when the rate is too ambitious.
- Thread priority *AboveNormal* for acquisition. UI and storage stay at normal priority.

**Time-stamping:**
- One **monotonic clock** for the whole session: `Stopwatch` (QPC), anchored once to UTC at session start. NTP or manual clock changes during a session do not bend the time axis. The anchor and the measured drift against UTC are logged every minute.
- Per request: t_send, t_recv and RTT. The **sample time is the midpoint**, and the uncertainty is ½ RTT. These values are kept **per read cycle**, not per signal (§6.4).
- Optionally, the PLC clock is read at connect time and every hour. The offset is stored as metadata. It is never used to stamp samples, because PLC clocks are coarse and drift.

### 6.4 Unified timebase (R5)

**Options:**

| Option | Description | Pros | Cons |
|--------|-------------|------|------|
| **G. Common grid** *(recommended)* | A global base tick (1 ms grid resolution). Acquisition classes are integer multiples of it (for example 10, 20, 50, 100, 200, 500, 1000 ms). All PLCs schedule class instants on the same grid, so a 100 ms sample of PLC A and of PLC B have the same nominal time. Each stored sample carries its grid index; each read cycle keeps its actual measured offset and RTT | Values from all PLCs line up exactly on screen and in the table; compact storage (no timestamp per sample); slower classes align with faster ones by sample-and-hold; jitter is measured, not hidden | Nominal time ≠ exact acquisition time (the difference is recorded and can be shown); free-running mode quantised to 1 ms |
| T. Free timestamps | Every sample keeps its own measured timestamp; alignment happens when reading | Most "honest" | Cursors across PLCs hit different sample times; larger storage (8 bytes per sample); every view and statistic must resample |
| H. Resample-on-write | Acquire freely, resample to a fixed grid before storing | Uniform output | Loses the real sample times; interpolation invents values; hides overruns |

**Alignment rule for values and statistics: sample-and-hold (zero-order hold).**
- The value at time t is the last valid sample at or before t. This matches PLC semantics: a value holds until it changes.
- Linear interpolation is an optional display setting for analog signals only.
- A sample is **invalid** after a read error, a disconnect or an overrun gap. Hold never bridges invalid stretches; charts show a gap and the table shows "—".

**Two time views:**
- *Nominal* (grid, the default, aligned).
- *Measured* (actual midpoints, diagnostic). It uses the same data plus the per-cycle offsets.

### 6.5 Buffering, level of detail and memory

**Data path:**
```
acquisition thread ─► per-class sample frames (grid index, values[], cycle timing, status)
     │  (bounded lock-free queue per connection, drop-oldest + counter when full)
     ▼
ingest thread ─► live ring buffers (RAM, last N minutes, per signal)
     │        └► LOD builder (chunk aggregates: min, max, count, sum, sumsq, first, last)
     ▼
recorder thread ─► session recording file (§6.6), 1 transaction per second
UI (30 fps) ─► reads snapshots: visible range × LOD level chosen for the pixel width
```

**Level of detail:**
- Chunks of 1,024 samples per signal. Each level aggregates 16 chunks of the level below.
- Any view needs at most about 2 aggregates per pixel column per signal. On a 2,000 px chart, that is ≤ 4,000 points per signal whatever the zoom.
- Range statistics (min, max, mean, RMS, standard deviation, integral) come from the aggregates fully inside the range, plus raw samples at the two ends. Cost is O(log n) instead of O(n).

**Memory budget (default live window 15 min, configurable):**
- 1,000 signals × 10 Hz × 15 min = 9 M samples, about 72 MB as doubles; less with typed storage (REAL as float32, BOOL bit-packed).
- Older data is read back from the recording file.

**Always-on session recording (proposed):**
- While connected, everything is recorded to a session file, with a retention limit by size or age.
- Scroll-back is therefore never limited by RAM, and the "I wish I had recorded that" moment cannot happen.
- *Save recording* keeps a range or the whole session permanently. D7 decides whether this is the default.

### 6.6 Recording and project file formats

**Recording format options:**

| Option | Pros | Cons |
|--------|------|------|
| **S. SQLite container of compressed chunks** *(recommended)* | Crash-safe with WAL (lose ≤ ~1–2 s on power loss); one file; readable **while being written** (scroll-back into history during live acquisition); metadata, events and markers queryable; package already used in the repo (`Microsoft.Data.Sqlite` 11); easy schema versioning (`user_version`) | Some overhead per chunk (small at 1,024-sample chunks); one writer per file |
| B. Custom chunked binary (header + chunks + CRC + footer index) | Fastest writes; full control | We write recovery, indexing and concurrency ourselves; more code to test |
| P. Parquet | Excellent for Python/pandas/Power BI | Append and concurrent reading are poor for live streams; better as an **export** |
| H5. HDF5 / TDMS | Industry formats | Native dependencies (HDF5) or vendor ecosystems (TDMS); weak .NET support |

**Container sketch (detailed in F024):**
- `meta` (format version, session anchor UTC, base tick, application version),
- `connections`, `signals` (full definition copy, so a recording is self-describing),
- `cycles` (class, grid index, offset, RTT, status: compact, per cycle),
- `chunks` (signal, level, grid start/end, count, encoding, aggregates, compressed payload),
- `events` (connect/disconnect, errors, user markers, annotations).

**Encoding:**
- Typed values with delta / XOR encoding, then Deflate or Brotli (built into .NET) or LZ4.
- Slowly changing PLC signals compress very well. Run-length encoding of held values is natural on the grid.
- **File rollover** by hour or size for very long sessions. Rolled files open as one continuous recording.

**Project file:**
- **JSON**: human-readable, diffable, versioned schema with a migration step.
- Content: connections, signals and groups, acquisition classes, chart layouts (panes, axes, signal assignments, colours), marker sets, table columns, recording settings.
- Saved next to wherever the user keeps it. App settings and logs stay next to the exe (F002 D4).
- Autosave to a sidecar `.autosave` copy every 30 s while there are unsaved changes, offered for recovery after a crash.

### 6.7 Charting library

**What we need:**
- 1–8 stacked panes with one shared, synchronised time axis.
- Several Y axes per pane: left and right, grouped by unit.
- Digital (BOOL) lanes.
- Live follow mode at 30 fps.
- Zoom and pan with mouse and keyboard.
- Draggable markers drawn across all panes.
- Theme colours, and export to PNG.

| Library | Licence | Performance (large data) | Multi-axis / stacked | Cursors | Notes |
|---------|---------|--------------------------|----------------------|---------|-------|
| **ScottPlot 5** | MIT | Skia software rendering; `Signal` / `SignalXY` plots built for millions of points; fast with pre-decimated data | Extra left/right axes; multiplot with shared axes | Draggable lines, crosshair | API changed between 5.0 and 5.1 (pin the version, wrap it); colours set in code |
| LiveCharts2 | MIT | Animations and MVVM-first; reported weak beyond about 1 M points | Multiple axes; separate charts | Tooltips, sections | Good for dashboards, not for an analyzer |
| OxyPlot | MIT | Software rendering, slow with large series; slow development | Multiple axes | Tracker | Mature but dated |
| SciChart | Commercial, about US$1,499 per developer per year | GPU; best-in-class for billions of points | Excellent (vertically stacked axes, sync) | Rich cursor and annotation API | Cost; licence key handling; vendor lock-in |
| LightningChart .NET, Syncfusion, DevExpress, Telerik | Commercial (Syncfusion has a community licence with conditions) | GPU (LightningChart) or optimised fast-line series | Yes | Yes | Licence cost or eligibility rules |
| Own renderer (SkiaSharp / WPF `DrawingVisual`) | Ours | As good as we make it | Ours | Ours | Largest effort; only if libraries block us |

**Recommendation: ScottPlot 5, wrapped in our own `IChartSurface` abstraction.**
- **We own:** decimation (§6.5), the marker model, statistics, axis grouping, and time-axis synchronisation.
- **ScottPlot draws** axes, grid, ticks, lines and overlays.

This makes the library a replaceable renderer: if the F022 spike misses its targets, we switch to SciChart or our own Skia renderer without touching the rest. **Spike in F022:** 8 panes × 25 signals × 2,000 px, live at 30 fps, at ≤ 25 % of one core on the owner's PC.

### 6.8 Signal definition and import

**Manual entry:**
- Address syntax with live validation: `DB10.DBD12`, `DB10.DBX4.3`, `DB10.DBW2`, `MW20`, `M5.0`, `I0.1` / `E0.1`, `QB4` / `AB4`, `T5`, `C3`.
- Type is picked or inferred from the access width.
- Grid-based "add many": generate N signals with a stride.

**Import sources, in proposed order of value:**

| Source | Content | Effort |
|--------|---------|--------|
| Soft PLC configuration (`plc_config.db`) | DBs, names, types, offsets, bits, comments: our own test target | S, and the best for testing |
| CSV (own documented format; also the export format) | Anything | S |
| TIA Portal PLC tag table export (`.xlsx`) | I/Q/M tags with names, types, addresses, comments | S–M (needs an xlsx reader) |
| TIA / STEP 7 DB and UDT **source files** (`.db`, `.udt`, `.awl`; "Generate source from blocks") | Full DB structure: nested STRUCTs, UDTs, ARRAYs, STRINGs. We compute absolute offsets for **non-optimized** layout (BOOL bit packing, even-byte alignment of WORD and wider types, STRUCT and ARRAY alignment, STRING = 2 + n bytes) | M–L (parser + layout rules + tests against known layouts) |
| STEP 7 Classic symbol table (`.sdf`, `.asc`) | I/Q/M/DB symbols | S |
| TIA Openness XML (SimaticML) | Everything, including optimized offsets | L. Out of scope for now |

**Online help:**
- List the DBs and their lengths on a connected PLC (Snap7 block functions, or SZL where Sharp7 supports it).
- "Raw browse": watch a DB as bytes or words to find a signal.
- A connected PLC never gives names (K7).

**Tree organisation:** PLC → area or DB → structures as imported → signal. The user can add folders and favourites. Search covers name, address and comment.

### 6.9 Architecture

```
S7Analyzer/
├── S7Analyzer.Core/          net10.0  model: addresses, types, codecs, signals, scaling, timebase, project schema
├── S7Analyzer.Drivers/       net10.0  IS7Driver; Sharp7Driver (F018); Snap7Driver (F028); read planner
├── S7Analyzer.Acquisition/   net10.0  connection workers, scheduler, hi-res timer, health, reconnect
├── S7Analyzer.Storage/       net10.0  live ring buffers, LOD, recording container, import/export
├── S7Analyzer.Analysis/      net10.0  range statistics, alignment, resampling, (later) computed signals
├── S7Analyzer.App/           net10.0-windows  WPF, MVVM, views, chart surface over ScottPlot
└── S7Analyzer.Tests/         xUnit: unit + loopback integration against an isolated soft PLC
```
Projects may be merged where they stay small; the boundaries matter more than the count.

**Rules:**
- **The UI never waits on I/O.** All PLC, disk and analysis work runs off the UI thread. The UI reads immutable snapshots at a fixed render rate (30 fps for charts, 5–10 Hz for tables), so UI cost depends on what is visible, not on data rates.
- **One owner per state.** Acquisition owns connections. The ingest thread owns live buffers. The recorder owns the file. View models only see snapshots and send commands.
- **Cancellation everywhere.** Disconnect, close and shutdown finish within 2 s, even with a hung PLC: socket timeouts plus an abandon-and-recreate client.
- **Errors are data.** Read errors become signal quality and events in the recording, and appear on the status bar, so they are never only message boxes.
- **Cross-cutting**, as in the F002 decisions:
  - `Microsoft.Extensions.Hosting` (DI, configuration, logging),
  - Serilog to files next to the exe,
  - CommunityToolkit.Mvvm,
  - built-in WPF Fluent theme (`ThemeMode`: light, dark, system),
  - single instance per folder (as in F015),
  - no CI; tests run locally.
- **Independence from the server.** The analyzer does not depend on the server projects or on F003. Type codecs are small and written for the analyzer's wider type list; they can be shared later if F003 makes that useful (D11).

### 6.10 Statistics at and between markers

**Markers:**
- Any number of markers (default M1 and M2; add M3… as needed), each with a colour and a label.
- A marker sits on a grid time. Markers can snap to samples or to edges of a selected signal.

**Values table** (rows = signals; columns chosen by the user):

| Group | Columns |
|-------|---------|
| At each marker | Value at Mi (sample-and-hold), quality |
| Between two markers (the active pair, for example M1–M2) | Δt, Δvalue, slope (Δv/Δt), min, max, time of min/max, peak-to-peak, mean (time-weighted), RMS, standard deviation, integral ∫v·dt, sample count, invalid time % |
| BOOL signals | State at each marker, time high/low, duty %, rising/falling edge counts, period and frequency estimate |

Statistics are always computed on **raw samples** (exact), never on what is drawn. The aggregates make this fast (§6.5).

### 6.11 UX concept

```
┌ S7 Analyzer — Line3_commissioning ─────────────────────────────────────────────────────────────────────┐
│ [▶ Connect all] [■ Disconnect] [● Rec 00:12:41 · 1.2 GB] [⏸ Live]  Window [30 s ▾] [⤢ Fit] [M+] [⚙]  │ command bar
├───────────────────────┬────────────────────────────────────────────────────────────────┬──────────────┤
│ 🔍 Filter signals…     │ ▌Speed rpm ▌Torque %                         M1│        M2│     │ Properties   │
│ ▾ ● PLC1  S7-1500 10ms │ 1500┤      ╱‾‾‾‾‾‾‾╲___                        │          │  100┤ │ Speed_Act    │
│   ▾ DB10 Drives        │     │ ___╱              ╲____╱‾‾‾‾‾              │          │     │ │ DB10.DBD12   │
│     ☑ Speed_Act   rpm  │    0┤                                          │          │    0┤ │ REAL · rpm   │
│     ☑ Torque      %    │ ─────────────────────────────────────────── ┼──────────┼──── │ Class 10 ms  │
│     ☐ Current     A    │ Motor_On   ▁▁▁▁▔▔▔▔▔▔▔▔▔▔▔▔▔▔▔▔▁▁▁▁▁▁▁▁▁▁▁│▁▁▁▁▁▁▁▁▁▁│▁▁   │ Colour ■     │
│   ▸ Inputs (I)         │ Brake_Rel  ▁▁▁▁▁▁▔▔▔▔▔▔▔▔▔▔▔▔▔▁▁▁▁▁▁▁▁▁▁▁▁▁│▁▁▁▁▁▁▁▁▁▁│▁▁   │ Axis Left 1  │
│ ▾ ◌ PLC2  retry in 3 s │ ─────────────────────────────────────────── ┼──────────┼──── │ Scale 0–1500 │
│   ▸ DB20 Conveyor      │ ▌Level mm (PLC2)                             │          │     │              │
│ ★ Favourites           │ 14:02:10      14:02:15      14:02:20      14:02:25    14:02:30 │              │ shared time axis
│                        ├────────────────────────────────────────────────────────────────┤              │
│                        │ Signal     │ M1       │ M2       │ Δ      │ Min   │ Max   │ Mean   │ Δt 4.210 s │ values table
│                        │ Speed_Act  │ 1482.1   │ 1501.7   │ +19.6  │ 1478.0│ 1503.2│ 1495.4 │             │
│                        │ Motor_On   │ 1        │ 0        │ ↓ 1    │ duty 62 %  edges ↑1 ↓1  │             │
├───────────────────────┴────────────────────────────────────────────────────────────────┴──────────────┤
│ PLC1 ● 10 ms (10.1 ± 0.4 ms, 0 overruns)   PLC2 ◌ timeout, retry 3 s   Rec ● ok   ⚠ 2   ⓘ 14   Log ▴     │ status bar
└────────────────────────────────────────────────────────────────────────────────────────────────────────┘
```

**Interaction principles:**
- **Direct manipulation.**
  - Drag signals from the tree onto a pane, or onto empty space to create a new pane.
  - Drag a signal between panes or axes.
  - Drag markers; the arrow keys nudge the active marker by one sample, Shift+arrow by one division.
- **Zoom and pan:**
  - The wheel zooms time around the mouse; Ctrl+wheel zooms the Y axis.
  - Drag to pan; drag a rectangle to zoom.
  - Back/Forward zoom history, and Fit (F).
  - Any zoom or pan in live mode leaves follow mode, clearly marked: a "⏸ paused, recording continues" pill with a *Back to live* button (End).
- **Axes:**
  - Automatic per-unit axis groups (all "rpm" signals share an axis), which the user can override.
  - Autoscale per axis or fixed.
  - Axes are coloured by their first signal.
- **Digital lanes:** BOOLs stack in compact lanes, about 18 px each, with no Y axis needed.
- **Status always visible:**
  - per-PLC state, the real cycle time and its jitter, overruns and errors;
  - recording state and size;
  - warning and error counters that open the log.
- **Bad data is visible:** gaps for invalid stretches, a hatched band while a PLC is disconnected, and quality shown in the table.
- **Never lose work:**
  - autosave and crash recovery;
  - undo/redo for layout and signal edits;
  - recordings that survive crashes;
  - a confirmation only for destructive actions (delete a connection with recorded data).
- **Keyboard first.** Example shortcuts: F5 connect all, Shift+F5 disconnect, Ctrl+R record, Space pause/live, M add marker, Ctrl+F filter, Ctrl+E export, Ctrl+Z/Y undo/redo.
- **Accessibility:** high-DPI; colour-blind-safe default palette; line styles as well as colour where series overlap; full keyboard access to tree, table and dialogs.
- **Layouts:** saved chart layouts ("views") per project, switchable from the command bar.

Clickable mockups follow in F020–F023, as done for F014.

### 6.12 Testing strategy
- **Unit tests (no PLC):** address parser, type codecs (big-endian round trips), read planner (packing limits, merge rules, PDU sizes 240/480/960), scheduler arithmetic (deadlines, overrun skip), sample-and-hold alignment, LOD aggregates versus brute-force statistics, DB-source layout calculation versus known layouts, container write/read/recovery (truncated file), project JSON migration.
- **Loopback integration:** start the soft PLC from an **isolated folder on its own port** (for example 10102; never 102, which belongs to the owner's instance), with a test configuration of known sine/counter signals. Then assert:
  - read correctness,
  - planner efficiency (requests per cycle),
  - timing (measured period, jitter, overrun counts),
  - timestamp accuracy (phase of the sampled sine against the analytic sine, within ½ RTT + 50 ms tick),
  - reconnect after the server is stopped and restarted.
- **Soak:** 24 h with 3 connections and about 1,000 signals; memory flat, no growth in handles or threads, recording intact.
- **UI:** per-feature checklists and screenshots (as in F014), and WPF inspection of bindings and errors during development.
- **No CI** (F002 D5); tests run locally. Smart App Control is off, so test builds run.

## 7. Recommendation (feeds the plan)
1. Build **S7 Analyzer** as a new programme (F016) in a new `S7Analyzer/` folder in this repository, in its own solution file (D1, D2).
2. Use **Sharp7** behind `IS7Driver`; plan a Snap7 driver as optional (D3).
3. Use the **common-grid timebase with sample-and-hold alignment** and per-cycle measured timing (D4).
4. Use **ScottPlot 5** behind our own chart abstraction, with our own decimation; confirm in the F022 spike (D5).
5. Use a **SQLite chunk container** for recordings and **JSON** for projects (D6), with always-on session recording (D7).
6. Reuse the approved server conventions (D8). The app is **read-only towards PLCs** (D9). **S7CommPlus / optimized DBs are out of scope** (D10). The analyzer is **independent of F003** (D11).
7. Accept the draft non-functional targets in §8 (D12), and the roadmap in §10 (D13).

## 8. Draft non-functional targets (each PRD confirms its numbers)

| Area | Target |
|------|--------|
| Scale | 8 connections, 2,000 signals in total, classes from 10 ms to 10 s |
| Acquisition timing | On the soft PLC at 10 ms: mean period error < 0.1 ms, 99th-percentile start jitter < 2 ms, < 0.1 % overruns, with the UI busy |
| Isolation | A hung or disconnected PLC never delays the other connections by more than one cycle |
| UI | 30 fps live with 8 panes × 25 signals; no UI-thread operation > 50 ms; interactions (zoom, marker drag) respond < 100 ms |
| History | Zoom from 24 h to 1 s and back, each redraw < 200 ms; marker statistics over 24 h < 100 ms |
| Recording | 2,000 signals at 10 Hz sustained; ≤ 2 s lost on power loss; files open in < 3 s whatever their size |
| Storage | ≤ 2 bytes per sample on average for typical PLC data (compression); session retention configurable |
| Robustness | 24 h soak: flat memory, no crash, reconnects automatic; shutdown < 2 s even with a hung PLC |
| Diagnosability | Every connection event, error and overrun logged and stored in the recording |

## 9. Risks

| Risk | Impact | Mitigation |
|------|--------|------------|
| Scope creep: an analyzer can grow without end | Never shippable | Milestones with a usable build at M3; optional features clearly marked; each feature approved separately |
| Timing targets not reachable on Windows / Sharp7 | Unified timebase looks worse than promised | Spike first in F019; record and show the measured quality; PLC-buffered mode (F029) as the path to sub-scan accuracy |
| ScottPlot performance or API limits (cursors across panes, axis sync) | Rework of the chart layer | Own chart abstraction; spike with go/no-go criteria in F022; SciChart or own Skia renderer as fallbacks |
| Real PLCs behave differently from the soft PLC (scan-bound replies, connection limits, access errors) | Surprises at site | Test on at least one real S7-1200/1500 before Gate C of F018/F019 (owner); plain-language error hints; connection-type setting |
| Optimized DBs on modern projects | Many signals unreadable | Stated clearly in the UI and docs; S7CommPlus registered as a possible later study (D10) |
| DB source layout rules (alignment, nested UDTs, arrays) wrong in edge cases | Wrong values shown silently | Layout tests against TIA-generated sources with known offsets; a "verify" view that compares an imported DB's length with the online DB length |
| Recording file grows too large or gets corrupted | Lost evidence | WAL, rollover, retention, a recovery tool; tests with truncated files |
| Load on production PLCs from aggressive polling | Disturbs the machine | Planner shows the load estimate; minimum class limits per PLC type; read-only by design (D9) |
| Third-party package risk (Sharp7 stale since 2023, ScottPlot churn) | Upgrade friction | Pinned versions; drivers and charts behind our interfaces; Sharp7 source is small enough to vendor if needed |
| Fluent `ThemeMode` still experimental in .NET 10 | Visual glitches | Verify in F020; keep styling in our own resource dictionaries |

## 10. Proposed roadmap

IDs F003–F011 are reserved for the server's F002 roadmap. The analyzer uses **F017–F030**. Sizes as in F002: S ≈ one session, M ≈ two to three, L ≈ four or more. Owner review and verification come on top.

| ID | Feature | Depends on | Size | Outcome |
|----|---------|------------|------|---------|
| F017 | Foundations: solution, Core model (addresses, types, codecs, scaling, signal and project schema), tests | — | M | `S7Analyzer.sln` builds; address parser and codecs tested |
| F018 | S7 driver layer and read planner (Sharp7 driver, PDU-aware batching, connection settings, error mapping, loopback tests on the isolated soft PLC) | F017 | L | Efficient multi-signal reads proven against the soft PLC; plan statistics |
| F019 | Acquisition engine and unified timebase (per-connection workers, hi-res scheduler, time-stamping, grid, quality, reconnect, live ring buffers, LOD) | F018 | L | Measured timing report on the soft PLC; multi-PLC frames aligned |
| F020 | WPF shell (host, DI, MVVM, Fluent theme, main layout, project open/save/autosave, settings, logging, single instance, status bar) | F017 | M | App starts, opens and saves projects, shows status |
| F021 | Connections and signals tree (connection editor, signal editor with address validation, tree, search, favourites, drag source, live value column) | F019, F020 | M | Connect several PLCs, browse and pick signals, see live values |
| F022 | Charting core (chart abstraction, ScottPlot surface, stacked panes, shared time axis, multiple Y axes, digital lanes, live follow, zoom/pan; performance spike first) | F019, F020 | L | Live multi-pane trends at 30 fps |
| F023 | Markers, statistics and values table | F022 | M | **M3: first usable analyzer** |
| F024 | Recording to disk and offline analysis (container, writer, session recording, rollover, retention, recovery, open and replay recordings) | F019 | L | Record, close, reopen and analyse |
| F025 | Signal import (soft PLC config, CSV, TIA tag table, DB/UDT sources with layout calculation, STEP 7 symbols) | F021 | L | Large signal sets without typing |
| F026 | Export and reporting (CSV of range/markers, image of charts, clipboard, Parquet *(optional)*) | F023, F024 | S | Share findings |
| F027 | Triggers and event recording *(optional)*: conditions, pre/post trigger, event list | F024 | M | Catch rare faults unattended |
| F028 | Snap7 native driver *(optional)*: second driver, block list/info | F018 | S | Driver choice per connection |
| F029 | PLC-buffered fast acquisition *(optional)*: FB template and block reader | F019 | M | Sub-scan sampling |
| F030 | Packaging, soak and release (publish, versioning, user guide, 24 h soak, real-PLC checklist) | F021–F026 | S–M | Release build |

**Order:** F017 → F018 → F019, with F020 in parallel after F017 → (F021, F022, F024 in any order once F019 and F020 are done) → F023 → F025 → F026 → F030. The optional features follow when wanted.

**Milestones:**

| Milestone | Features | Visible result |
|-----------|----------|----------------|
| M1 Reads right | F017, F018 | Signals read efficiently and correctly from the soft PLC (test reports) |
| M2 Times right | F019, F020 | Shell app; acquisition with a measured timing report |
| M3 First analyzer | F021, F022, F023 | Live multi-PLC charts, markers, statistics, values table |
| M4 Evidence | F024, F026 | Recordings, offline analysis, export |
| M5 Scale | F025 | Imports for real projects |
| M6 Release | F030 | Packaged, soaked, documented |

Rough total: about 24–34 sessions for the core path (F017–F026, F030), plus the optional features.

## 11. Open questions (→ plan decisions)
1. Name, location and solution layout.
2. Driver choice.
3. Timebase model.
4. Chart library.
5. Recording and project formats.
6. Always-on session recording.
7. Server conventions reused?
8. Read-only?
9. Optimized DBs / S7CommPlus?
10. Dependence on F003?
11. Targets and roadmap.
