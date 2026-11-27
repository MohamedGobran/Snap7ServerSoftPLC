# Snap7 Soft PLC Server - Developer Guide

## Table of Contents
1. [Architecture Overview](#architecture-overview)
2. [Project Structure](#project-structure)
3. [Threading Model](#threading-model)
4. [Core Components](#core-components)
5. [Diagnostics](#diagnostics)
6. [User Interface](#user-interface)
7. [Database Schema](#database-schema)
8. [API Reference](#api-reference)
9. [Development Setup](#development-setup)
10. [Testing](#testing)
11. [Deployment](#deployment)
12. [Contributing and the Spec Process](#contributing-and-the-spec-process)
13. [Known Limitations](#known-limitations)
14. [Architecture Decisions](#architecture-decisions)

---

## Architecture Overview

```
┌──────────────────────────────────────────────────────────────────────────┐
│ Program.Main  logging · global error handlers · single instance · marker │
├──────────────────────────────────────────────────────────────────────────┤
│ Form1 (WinForms UI)                                                      │
│  ├─ status queue → owner-drawn log, status strip, status bar            │
│  ├─ Data Blocks list (owner-drawn) · Variables list · dialogs           │
│  └─ UI/ (IconFactory, ButtonStyler, Palette, ValueFormatter)            │
├──────────────────────────────────────────────────────────────────────────┤
│ PLCManager (core logic)                                                  │
│  ├─ server lifecycle (start/stop, port check, area registration)        │
│  ├─ data blocks & variables (validation, persistence)                   │
│  ├─ SimulationEngine (timer, 50 ms tick) + autosave (5 s)               │
│  └─ Report() → log file + StatusChanged / StatusReported events         │
├──────────────────────────────────────────────────────────────────────────┤
│ PLCDatabase (SQLite: plc_config.db next to the exe)                      │
├──────────────────────────────────────────────────────────────────────────┤
│ Model: PLCDataBlock, PLCVariable (S7 big-endian encoding), Simulation    │
├──────────────────────────────────────────────────────────────────────────┤
│ Snap7.cs (S7Server P/Invoke wrapper) → snap7.dll (native, x64)          │
└──────────────────────────────────────────────────────────────────────────┘
```

### Technology stack
| Area | Choice |
|---|---|
| Runtime | .NET 10 (`net10.0-windows7.0`), x64 |
| UI | Windows Forms (a WPF version is planned on a shared core: [F002](../../specs/F002-wpf-redesign/plan.md)) |
| S7 protocol | Snap7 native library via P/Invoke (`Snap7.cs`) |
| Persistence | SQLite via `Microsoft.Data.Sqlite` 11.0.0 (SQLite 3.53) |
| Logging | `Microsoft.Extensions.Logging` + Serilog (`Serilog.Extensions.Logging`, `Serilog.Sinks.File`) |
| Icons | Windows icon font (Segoe Fluent Icons; Segoe MDL2 Assets on Windows 10) rendered at runtime |

---

## Project Structure

```
SnapServerSoftPLC/
├── Program.cs                     entry point: logging, handlers, single instance, session marker
├── Form1.cs / Form1.Designer.cs   main window
├── PLCManager.cs                  core logic (see below)
├── PLCDataBlock.cs                PLCDataBlock, PLCVariable, S7 encoding
├── PLCDatabase.cs                 SQLite persistence and schema migration
├── SimulationEngine.cs            simulation timer (50 ms) writing into DB memory
├── VariableSimulation.cs          simulation modes, start value, waveform phase maths
├── VariableValueResolver.cs       start value / typed value per variable (Set Value)
├── BitAddressingHelper.cs         BOOL bit addressing rules
├── MemoryManager.cs               memory layout and free-region analysis
├── WindowLayout.cs                window-layout.json (size, position, splitters)
├── Snap7.cs                       Snap7 .NET wrapper (client, server, partner)
├── Diagnostics/
│   ├── AppLog.cs                  Serilog file logging behind ILogger; never throws
│   ├── AppPaths.cs                exe folder, log folder (fallback %LOCALAPPDATA%), DB path
│   ├── SessionMarker.cs           unclean-shutdown detection
│   ├── HealthMonitor.cs           60 s health line; GC stress switch
│   ├── NativeLibraryCheck.cs      x86/x64 mismatch check of snap7.dll / e_sqlite3.dll
│   └── SingleInstance.cs          one copy per app folder; activate the running window
├── UI/
│   ├── Palette.cs                 colours and icon glyph code points
│   ├── IconFactory.cs             renders icon-font glyphs to cached bitmaps (DPI-aware)
│   ├── ButtonStyler.cs            flat icon buttons, primary (filled) state
│   └── ValueFormatter.cs          value text per type, S7 addresses (DBX/DBB/DBW/DBD)
├── *Dialog.cs                     AddDataBlock, EditDataBlock, CopyDataBlock, BitAwareAdd/EditVariable,
│                                  GroupAddVariable, NetworkConfig, SimulationConfig, SetValue
│                                  (AddVariableDialog, EditVariableDialog, UpdateValueDialog are unused)
├── Directory.Build.targets        publish safeguards (always copy native DLLs, empty publish folder)
├── Properties/PublishProfiles/FolderProfile.pubxml   Release, win-x64, self-contained
├── snap7.dll, Native/snap7.dll    Snap7 native library (x64)
└── docs/                          USER_GUIDE.md, DEVELOPER_GUIDE.md
```

Runtime files, all next to the exe:
- `plc_config.db`,
- `logs/softplc-YYYYMMDD.log` and `logs/session-<pid>.marker`,
- `window-layout.json`.

---

## Threading Model

The rules exist because breaking them caused real crashes and hangs ([F001 study](../../specs/F001-stability-logging/study.md)).

| Thread | Runs | Rules |
|---|---|---|
| UI thread | Form1, dialogs, PLCManager calls from the UI | May take `syncRoot`. Never waits on snap7 longer than 5 s: `server.Stop()` runs on a worker task with a timeout |
| snap7 native threads (listener, one per client) | `PLCManager.OnServerEvent` | **Never throw, never block.** They only log and raise events; the UI handler just enqueues. An exception here kills the process; waiting for the UI deadlocks `Stop()` |
| Simulation timer (thread pool, one-shot re-armed every 50 ms) | `SimulationEngine.Tick` | Writes block memory under `syncRoot` and `LockArea`. Never raises events while holding the lock |
| Autosave timer (5 s) | `PersistSimulatedValues` | `persistLock` → `syncRoot`, then SQLite on its own connection. Errors are reported outside the locks |
| Health / GC-stress timers | `HealthMonitor` | Read-only; catch everything |

**Key rules:**
- **Root native callbacks.** The snap7 event delegate is held in a field (`serverEventCallback`). Passing a method group directly lets the GC free it, and the next server event then kills the process.
- **Lock ordering.** `syncRoot` guards `dataBlocks`, each block's `Variables` and `Data`, and variable addresses. The order is always `persistLock` → `syncRoot`; never the reverse.
- **No blocking UI calls from other threads.** Status messages go through `Report()` → events → `Form1` queue (`ConcurrentQueue`) → drained by the 500 ms UI timer, or immediately when raised on the UI thread. `Control.Invoke` is never used from other threads.
- **Area lifetime.** Areas are registered with snap7 only while the PLC runs: `StartPLC` registers, `StopPLC` unregisters. The pinned `Data` arrays must not be replaced while registered; `UpdateDataBlock` re-registers on resize.

---

## Core Components

### PLCManager
The central coordinator:
- server lifecycle and the port check at start,
- data block and variable CRUD with validation,
- simulation wiring and autosave,
- status reporting.

Every user-visible status message goes through `Report(message[, level][, exception])`. It logs the message (with the exception's stack trace) and raises `StatusChanged` (string) and `StatusReported` (`StatusReport` with level and time). Messages raised before anyone subscribes (configuration load, auto-start) are kept and can be read with `TakeEarlyReports()`.

### PLCDataBlock / PLCVariable
A data block holds `byte[] Data`, which is pinned and registered with snap7 while running, plus its variables. Values are encoded big-endian (S7):

| Type | .NET type | Bytes |
|---|---|---|
| BOOL | `bool` | bit (`Offset.BitOffset`) |
| BYTE | `byte` | 1 |
| WORD | `ushort` | 2 |
| INT | `short` | 2 |
| DWORD | `uint` | 4 |
| DINT | `int` | 4 |
| REAL | `float` | 4 |
| STRING | `string` | S7 string |

`SimulationEnabled`, `HasSimulatedVariables` and `IsSimulating` describe the block's simulation state.

### Simulation
- **`VariableSimulation`** holds the mode (Counter, Random, RandomWalk, Sine, Triangle, Sawtooth, Square), Min/Max/Step, interval and period, and the persisted `Phase`.
  - `ComputeNext` reads the current value from block memory, so values written by clients are respected.
  - `StartValue`, `PhaseFor` and `ValueAtPhase` support resets; a typed value makes a waveform continue from the matching point in its cycle.
- **`SimulationEngine`** runs every 50 ms. It updates due variables per block under `syncRoot` with `LockArea`/`UnlockArea`.
- **`VariableValueResolver`** resolves start values and typed values (with per-type validation) for `SetVariableValues`.

### PLCDatabase
- SQLite file `plc_config.db`. The path is resolved by `AppPaths.ResolveDatabasePath`: next to the exe, but a database found only in the working folder is still used.
- Schema created with `CREATE TABLE IF NOT EXISTS` and extended by migrations (`EnsureColumn`).
- `SaveSimulatedValues` uses its own connection in one transaction, because it's called from the autosave thread.

### Snap7 integration (`Snap7.cs`)
- `S7Server` wraps `Srv_*` calls. Area codes: `srvAreaDB = 5`, `srvAreaMK = 2`, `srvAreaPE = 0`, `srvAreaPA = 1`, `srvAreaTM = 4`, `srvAreaCT = 3`.
- `S7Server` implements `IDisposable`. `Dispose` destroys the native server first, then unpins the area buffers; the finalizer does the same and tolerates a failed constructor.
- `EventMask` is set to lifecycle events only (`0x0000FFFF`). Debug logging enables all events, including per-request ones.

---

## Diagnostics

| What | Where | Notes |
|---|---|---|
| Log files | `logs/softplc-YYYYMMDD.log` | Daily, 10 MB roll, 14 days. Format: `time [LVL] (thread) Category: message` + exception |
| Health line | log, every 60 s | Uptime, server state, clients, DBs, simulated variables, memory, handles, threads, GC counts |
| Crash trail | `logs/session-<pid>.marker` | Written at start, deleted on a normal exit. A leftover marker is reported at the next start (status bar; a dialog if a failure was recorded) |
| Global handlers | `Program.cs` | UI-thread exceptions: logged, dialog, the app keeps running. Background-thread exceptions: logged Critical, marker updated, log flushed |
| DLL check | `NativeLibraryCheck` | Logs and shows an x86/x64 mismatch of `snap7.dll` / `e_sqlite3.dll` |

**Environment switches:**
- `SNAP7SOFTPLC_LOG_LEVEL=Debug` (or Trace/Information/Warning/Error),
- `SNAP7SOFTPLC_GC_STRESS=1` forces a full GC every second, to prove native callbacks stay alive.

Use `AppLog.CreateLogger<T>()` or `AppLog.CreateLogger("Category")`; app code depends only on `Microsoft.Extensions.Logging.ILogger`.

---

## User Interface

- **Layout ([F012](../../specs/F012-resizable-main-window/spec.md)):**
  - the header (`panelHeader`) holds the buttons and the status strip, which sits beside them or below them on narrow windows (`LayoutHeader`),
  - `splitMain` divides the data area and the log; the log pane is fixed when the window resizes,
  - `splitData` divides Data Blocks and Variables proportionally,
  - button rows are `FlowLayoutPanel`s that wrap,
  - minimum pane sizes are set in code (not in the designer),
  - the default arrangement is the designer size: client 1440 × 610, shrunk to fit small screens,
  - the window layout is restored from `window-layout.json`.
- **Visual style ([F014](../../specs/F014-icons-and-status/spec.md)):** `ApplyVisualStyle()` styles every button (`ButtonStyler`), sets tooltips, status-strip icons, owner-draw handlers and image lists. `ApplyPlcState(running)` is the single place that switches Start/Stop and the status strip.
- **Owner-drawn lists:**
  - The Data Blocks list keeps plain string items, so selection and parsing are unchanged, and draws from the live `PLCDataBlock`.
  - The log list holds `LogEntry` records, at most 1,000.
  - Both repaint fully on resize.
- **Dialogs:**
  - Code-built dialogs must size the **client** area (`ClientSize`), not `Size`, or their bottom controls get clipped.
  - `SetValueDialog` and `SimulationConfigDialog` apply to multi-selection.

---

## Database Schema

```sql
CREATE TABLE ServerConfig (
    Id INTEGER PRIMARY KEY,
    Port INTEGER NOT NULL DEFAULT 102,
    AutoStart BOOLEAN NOT NULL DEFAULT 0,
    ServerName TEXT NOT NULL DEFAULT 'Snap7 Soft PLC',
    BindAddress TEXT NOT NULL DEFAULT '0.0.0.0',
    Rack INTEGER NOT NULL DEFAULT 0,
    Slot INTEGER NOT NULL DEFAULT 1,
    LastModified DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE DataBlocks (
    Number INTEGER PRIMARY KEY,
    Name TEXT NOT NULL,
    Size INTEGER NOT NULL,
    Comment TEXT,
    IsRegistered BOOLEAN NOT NULL DEFAULT 0,      -- runtime state; ignored when loading
    CreatedDate DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    LastModified DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    SimEnabled BOOLEAN NOT NULL DEFAULT 1         -- DB-level simulation on/off
);

CREATE TABLE Variables (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    DBNumber INTEGER NOT NULL,
    Name TEXT NOT NULL,
    DataType TEXT NOT NULL,
    Offset INTEGER NOT NULL,
    BitOffset INTEGER NOT NULL DEFAULT 0,
    Value TEXT,                                   -- last value (also autosaved while simulating)
    Comment TEXT,
    CreatedDate DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    LastModified DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    SimMode TEXT NOT NULL DEFAULT 'None',         -- None, Counter, Random, RandomWalk, Sine, Triangle, Sawtooth, Square
    SimMin REAL NOT NULL DEFAULT 0,
    SimMax REAL NOT NULL DEFAULT 100,
    SimStep REAL NOT NULL DEFAULT 1,
    SimIntervalMs INTEGER NOT NULL DEFAULT 1000,
    SimPeriodSec REAL NOT NULL DEFAULT 10,
    SimPhase REAL NOT NULL DEFAULT 0,             -- waveform position 0..1, so waveforms resume
    FOREIGN KEY (DBNumber) REFERENCES DataBlocks (Number) ON DELETE CASCADE,
    UNIQUE(DBNumber, Name)
);
CREATE INDEX idx_variables_db ON Variables(DBNumber);
CREATE INDEX idx_variables_name ON Variables(DBNumber, Name);
```

Older databases are upgraded on open: missing columns are added (`EnsureColumn`), and the queries use explicit column lists.

---

## API Reference

`PLCManager` (all methods report through `Report()`, which logs and raises events, and return `false`/`0` on failure):

| Area | Members |
|---|---|
| State | `IsRunning`, `IsSimulationRunning`, `SimulatedVariableCount`, `DataBlocks`, `GetServerStatus()`, `GetHealthSummary()` |
| Server | `StartPLC()` (port check, register areas, start, simulation, autosave), `StopPLC()` (bounded stop, unregister areas), `GetConfiguration()` → `(port, autoStart, serverName, bindAddress, rack, slot)`, `SetNetworkConfiguration(...)`, `SetAutoStart(bool)` |
| Data blocks | `AddDataBlock(number, size, name, comment)`, `UpdateDataBlock(db, name, size, comment)`, `CopyDataBlock(src, dst, name)`, `RemoveDataBlock(number)`, `GetDataBlock(number)` |
| Variables | `AddVariableToDataBlock(db, name, type, offset, comment, bitOffset)`, `UpdateVariable(...)`, `DeleteVariable(db, name)`, `ValidateVariableAddition(...)`, `GetNextAvailableOffset(db, type)`, `SetVariableValue(db, name, value)`, `GetVariableValue(db, name)` |
| Simulation | `SetVariableSimulation(db, names, settings)`, `StartDataBlockSimulation(db)`, `StopDataBlockSimulation(db)`, `GetUnsimulatedVariables(db)`, `SetVariableValues(db, names, typedText /* null = start value */)`, `PersistSimulatedValues()` |
| Persistence | `SaveConfiguration()` |
| Events | `StatusChanged` (string), `StatusReported` (`StatusReport`: Message, Level, Time), `DataBlocksChanged`; `TakeEarlyReports()` |

Event handlers may be called on **any thread**: the UI, snap7 native threads or timers. Handlers must not block or throw; enqueue and return.

---

## Development Setup

### Prerequisites
- Visual Studio 2022/2026 or VS Code with the **.NET 10 SDK**.
- Git.
- Optional: DB Browser for SQLite.
- **Windows 11 Smart App Control** blocks newly built unsigned binaries, including your own debug builds. On a development PC, turn it off (Windows Security → App & browser control), develop in a VM, or sign the builds. There is no per-app exception.

### Build and run
```powershell
git clone https://github.com/MohamedGobran/Snap7ServerSoftPLC.git
cd Snap7ServerSoftPLC
dotnet build SnapServerSoftPLC.sln
dotnet run --project SnapServerSoftPLC/Snap7ServerSoftPLC.csproj
```
`snap7.dll` (x64) is in the repository and copied to the output.

### Code style
- PascalCase for types and members; camelCase for fields (no underscore prefix in existing code); nullable enabled.
- Report errors through `Report(...)` with the exception, never `StatusChanged?.Invoke` directly:
  ```csharp
  catch (Exception ex)
  {
      Report($"Error adding data block DB{number}: {ex.Message}", ex);  // logged with stack trace, shown in the UI
      return false;
  }
  ```
- Never let an exception escape a native callback or timer callback. Never call `Control.Invoke` from a non-UI thread.

---

## Testing

There is **no automated test project yet**. F003 (core library extraction) adds unit and loopback tests. The project has no CI (F002 decision D5), so tests run locally.

Verification used so far (recorded per feature in `specs/F0xx/tasks.md`):
- **Isolated test copies:** copy the build output to a scratch folder with its own `plc_config.db` (auto-start on a spare port), so the developer's config and port 102 are untouched.
- **Driving the app:** UI Automation (button invoke, list selection, reading log rows) and window screenshots, without taking over the desktop.
- **Clients:** raw TCP connect/disconnect loops for server events, and a real S7 client (snap7 client API) to read and write DB memory.
- **Native callbacks:** `SNAP7SOFTPLC_GC_STRESS=1` plus repeated connect/disconnect and Stop/Start.
- **Long runs:** compare the first and last *Health* lines (working set, handles) to spot leaks.

---

## Deployment

- **Publish:** `dotnet publish SnapServerSoftPLC/Snap7ServerSoftPLC.csproj -p:PublishProfile=FolderProfile`, or Visual Studio *Publish* with *FolderProfile*. The output is Release, `win-x64`, self-contained, in `bin/publish/`.
- **Safeguards (`Directory.Build.targets`):**
  - the publish folder (inside `bin/`) is emptied first,
  - native DLLs are always copied, because the SDK's "copy if newer" rule once left a stale x86 `e_sqlite3.dll` in place.
- **Install:** replace the whole folder on the target PC (keep its `plc_config.db` if it has a configuration). One copy per folder runs at a time; copies in different folders need different ports.
- **Target PCs with Smart App Control:** unsigned builds may be blocked. Code signing is the F010 decision.

---

## Contributing and the Spec Process

Every feature follows the [spec-driven process](../../specs/README.md): study → plan → **approval** → spec → PRD → tasks → development → verification. The status of everything is in [TRACKING.md](../../specs/TRACKING.md). Commits reference feature and task IDs (for example `F001 T-03: ...`).

Review checklist:
- threading rules above,
- errors reported through `Report` with the exception,
- dialogs size their client area,
- user guide updated,
- verification recorded in the feature's `tasks.md`.

---

## Known Limitations

- Windows only (snap7.dll x64, WinForms).
- Data block areas only (snap7 also supports M/I/Q/T/C; planned for the WPF core).
- No authentication or encryption (the S7 protocol has none).
- Group creation: up to 1,000 variables per operation. Bit addressing applies to BOOL only.
- No import/export yet (F009, optional).
- Light mode only; dark mode belongs to the WPF app.
- No automated tests or CI yet (F003; no CI by decision).

---

## Architecture Decisions

| Decision | Why |
|---|---|
| SQLite | Self-contained, transactional, easy to inspect and back up; files stay next to the exe |
| Windows Forms (today) + WPF (planned) | WinForms is the working, proven app; a WPF version is built beside it on a shared core and both are kept (F002 D1, D6) |
| P/Invoke to native Snap7 | Mature, complete S7 server; full control. Requires strict native-callback rules (see Threading Model) |
| Serilog behind `ILogger` | Crash-safe file logging now; the same abstractions work under the WPF generic host later |
| Windows icon font for icons | No image files or licences; sharp at any scaling; matches Windows 11 |

---

*For usage, see the [User Guide](USER_GUIDE.md).*
