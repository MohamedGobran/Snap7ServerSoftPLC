# F001 — Stability, crash fixes and logging: Technical Specification

| | |
|---|---|
| Status | Spec complete |
| Plan | [plan.md](plan.md) (approved 2026-11-27) |
| Date | 2026-11-27 |

## 1. Overview
Fixes the crash and hang paths found in the [study](study.md) (S1–S8) in the WinForms app, and adds:
- persistent logging,
- global exception handling,
- an unclean-shutdown trail,
- a periodic health line.

There are no UI redesigns and no new features. The new diagnostics code lives in `SnapServerSoftPLC/Diagnostics/` (namespace `SnapServerSoftPLC.Diagnostics`), so F003 can move it into the shared core unchanged.

## 2. Architecture

```
Program.Main
 ├─ AppLog.Initialize()            S-1  Serilog file sink behind Microsoft.Extensions.Logging
 ├─ global exception handlers      S-3
 ├─ SessionMarker.Begin()          S-4  detects the previous unclean shutdown
 └─ Application.Run(Form1)
      ├─ PLCManager                S-6 native boundary · S-7 Report() · S-8 shutdown · S-9 registration
      │    └─ AppPaths             S-2  absolute DB path, log folder
      ├─ HealthMonitor             S-5  60 s health line, optional GC stress
      └─ status queue → txtLog     S-7 / S-10  non-blocking, bounded
```

## 3. Detailed design

### S-1 Logging (`Diagnostics/AppLog.cs`, `Diagnostics/ThreadIdEnricher.cs`)
- **API:**
  - `AppLog.Initialize()` — called once, first thing in `Main`. It never throws.
  - `AppLog.CreateLogger(string category)` and `AppLog.CreateLogger<T>()`. The category is the short type name, so log lines stay readable.
  - `AppLog.LogDirectory`, `AppLog.MinimumLevel`, `AppLog.Shutdown()` (flushes).
- **Provider:**
  - Serilog, through `Serilog.Extensions.Logging`. App code depends only on `Microsoft.Extensions.Logging.ILogger`.
  - The Serilog setup sits in a separate non-inlined method. If the Serilog assemblies can't load, the failure is caught there: logging falls back to `NullLoggerFactory`, the reason goes to `logging-error.txt` in the log folder, and the app still starts.
- **File:**
  - `<log folder>\softplc-YYYYMMDD.log`.
  - Rolls daily, and also at 10 MB (`_001`, `_002` …).
  - Keeps 14 days, at most 60 files.
  - `shared: true`, so two instances can write safely.
  - Unbuffered: each event reaches the OS before the call returns, so a process crash loses nothing that was already logged.
- **Line format:**
  ```
  2026-11-27 14:02:11.123 [INF] (12) Server: Client 192.168.1.20 connected
  ```
  The format is `{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] ({ThreadId}) {SourceContext}: {Message:lj}{NewLine}{Exception}`. Exceptions are written with their full stack traces.
- **Level:** Information by default. The environment variable `SNAP7SOFTPLC_LOG_LEVEL` overrides it and takes `Trace`, `Debug`, `Information`, `Warning`, `Error`, or the Serilog names `Verbose`/`Fatal`.
- **Serilog self-log:** sent to the debugger output, so sink problems are visible while debugging.

### S-2 Paths (`Diagnostics/AppPaths.cs`)
- `AppDirectory` = `AppContext.BaseDirectory`.
- **Log folder:**
  - `<AppDirectory>\logs`, created if missing and checked to be writable.
  - If that fails (for example, an install under Program Files), the fallback is `%LOCALAPPDATA%\Snap7SoftPLC\logs`, and a warning is logged.
  - The fallback exists only so a log is never lost entirely. The approved default is next to the exe (F001 D1, F002 D4).
- **`ResolveDatabasePath(ILogger)` for `plc_config.db`:**
  1. If the file exists in the app folder, use it. If another copy also exists in the working folder, log an Information line that it is ignored.
  2. Else, if it exists only in the working folder, use that copy and log a warning that names both paths. This means no existing configuration is ever orphaned.
  3. Else, create it in the app folder.
- `OpenLogFolder()` opens the folder in Explorer and never throws.

### S-3 Global exception handling (`Program.cs`)
- `Application.SetUnhandledExceptionMode(CatchException)`.
- **`Application.ThreadException` (UI thread):**
  - Logs an Error, then shows *"An unexpected error occurred … the PLC keeps running … Open the log folder?"* (Yes/No). The app continues (D3).
  - Only one dialog at a time, and at most one every 30 s. Further occurrences are still logged.
- **`AppDomain.UnhandledException` (any other thread; the process is ending):**
  1. Log Critical.
  2. Record the failure in the session marker (S-4).
  3. `AppLog.Shutdown()` to flush.
- **`TaskScheduler.UnobservedTaskException`:** log an Error and mark it observed.
- **`Application.Run` wrapped in try/catch:** a startup failure is handled the same way:
  1. Log Critical.
  2. Record the marker failure.
  3. Show a message naming the log folder.

  This covers a missing `snap7.dll` and SQLite load failures (study S8).
- **Startup banner (Information):**
  - version, PID, OS, .NET version, process architecture, executable path,
  - app folder, working folder, log folder, log level,
  - diagnostics switches in effect.

### S-4 Session marker (`Diagnostics/SessionMarker.cs`)
- **At start (`Begin`):**
  - Look in the log folder for `session-*.marker` files.
  - A marker whose PID is still a live process with the same name, started no later than the marker time, belongs to another running instance and is left alone.
  - Every other marker means a session that ended without a normal shutdown. It is reported:
    - logged as a Warning,
    - exposed as `SessionMarker.PreviousSession` (start time, PID, version, failure text if any),
    - then deleted.
  - Then write this process's own `session-<pid>.marker` (`started=`, `pid=`, `version=`).
- **`RecordFailure(Exception)`:** appends `failure=<type>: <message>` to the marker.
- **`End()`:** deletes the marker after `Application.Run` returns normally.
- **What the user sees** (`Form1.Shown`):
  - Every unclean end (crash, kill, debugger stop) gets a warning line in the on-screen log, and the status-bar link turns into *"⚠ Previous session ended unexpectedly — open log folder"*.
  - A modal message appears only when the previous session recorded an actual failure, because stopping the debugger is routine during development.
- Marker problems are logged as warnings and never block startup.

### S-5 Health monitor (`Diagnostics/HealthMonitor.cs`)
- **Health line:** every 60 s, on a thread-pool timer, log one Information line:
  ```
  Health: uptime 0.02:15:00; server running, clients 2, DBs 5, simulated 12; managed 18.2 MB; working set 74.0 MB; handles 412; threads 23; GC 210/14/3
  ```
  The server part comes from `PLCManager.GetHealthSummary()`.
- **GC stress:** `SNAP7SOFTPLC_GC_STRESS=1` forces a full collection every second (`GC.Collect` → `WaitForPendingFinalizers` → `GC.Collect`) and logs a warning at startup. It is for verifying S-6 only.
- Both timers catch everything. `Dispose` stops both.

### S-6 Native boundary (`PLCManager.cs`, `Snap7.cs`)
- **Rooted callback:** `private readonly S7Server.TSrvCallback serverEventCallback = OnServerEvent;`, assigned in the constructor and passed to `SetEventsCallBack`. The field keeps the delegate alive as long as the manager lives (fixes S1).
- **Event mask:**
  - Normally `0x0000FFFF`: server and client lifecycle events only. Per-request events (`evcPDUincoming`, `evcDataRead`, `evcDataWrite`, …) are not delivered, so .NET isn't called on every client request.
  - When the log level is Debug or lower, the mask is `0xFFFFFFFF` and those events are logged at Debug.
- **`OnServerEvent`:**
  - Runs on snap7 threads. It neither throws nor blocks.
  - It copies the event and builds a line `(level, text, show in UI)`, with the client IP from `EvtSender`:

    | Event | Level | Text |
    |---|---|---|
    | ServerStarted / ServerStopped | Information | Server started / stopped |
    | ClientAdded / ClientDisconnected | Information | Client *ip* connected / disconnected |
    | ListenerCannotStart | Error | Server could not start listening (code *n*) |
    | ClientRejected, ClientNoRoom, ClientException, ClientTerminated, ClientsDropped | Warning | Client *ip* rejected / no free connection slot / connection error / terminated by server; clients dropped |
    | anything else | Debug | Server event 0x*code* from *ip* (ret, params) |

  - It logs the line and, for the non-Debug ones, raises `StatusChanged` through `RaiseStatusChanged` (S-7).
  - Everything sits in a catch-all that logs and returns. Nothing is re-raised (fixes S2b).
- **Teardown (S7):**
  - `S7Server` implements `IDisposable`.
  - `Dispose` and the finalizer share `DestroyNative()`:
    1. If the native handle is non-zero, call `Srv_Destroy` first; this stops snap7's threads.
    2. Only then free the pinned area handles.
  - Both steps tolerate a constructor that failed (null map, zero handle). The old finalizer did the reverse order and would throw on a null map.

### S-7 Status reporting (`PLCManager.Report`, `Form1`)
- **`Report(message, exception?)`** replaces all 91 `StatusChanged?.Invoke` calls:
  - It logs the message, with the exception and its stack trace when one is passed, then calls `RaiseStatusChanged`.
  - Level: an exception gives Error, or Warning when the message starts with "Warning". Otherwise:
    - "Error…" / "Failed…" → Error,
    - "Warning…" / "Cannot…" / "Validation failed…" → Warning,
    - anything else → Information.
  - An explicit-level overload exists.
- **`RaiseStatusChanged`** invokes the handlers inside a try/catch that logs a failing handler. A handler can never throw back into the caller, which may be a native thread.
- **Form1 status handler:** it only enqueues `(time, message)` on a `ConcurrentQueue` and never calls `Invoke`.
  - On the UI thread, the queue is drained at once. This is detected by comparing with the managed thread ID captured in the constructor.
  - From other threads, the queue is drained by `timerStatus` (500 ms), with at most 500 messages per tick in one `AppendText`.
  - The status label shows the last message.
- **`DataBlocksChanged`:** called directly on the UI thread. From other threads it is posted with `BeginInvoke`, and only when the window exists and isn't closing.
- **`timerStatus_Tick`:** the body is wrapped. A failure is logged once per distinct message, and never reaches the global handler 2× a second.

### S-8 Start, stop and shutdown (`PLCManager`)
- **`StartPLC`:**
  1. If already running, report it and return true.
  2. Register all areas (S-9).
  3. Start snap7.
  4. On failure, unregister again and report the error with its text.
- **`StopPLC`:**
  1. stop the simulation,
  2. stop the autosave timer,
  3. persist simulated values,
  4. call `server.Stop()` **on a worker task, waiting at most 5 s**. If it doesn't return in time, the error is logged and the PLC is left marked running with its areas registered, because snap7 may still use them.
  5. On success: mark the PLC stopped, unregister all areas, then raise `DataBlocksChanged`.
- **`Dispose`:**
  1. idempotent,
  2. `StopPLC` if running,
  3. simulation and autosave disposed,
  4. `SaveConfiguration`,
  5. database disposed,
  6. the native server destroyed, **only if it stopped**. `GC.KeepAlive(serverEventCallback)` comes after the destroy.
- **`Form1_FormClosing`:**
  1. mark the form closing,
  2. stop `timerStatus`,
  3. unsubscribe both events,
  4. dispose `HealthMonitor`,
  5. dispose `PLCManager`.
- `Program.Main` flushes the log last.

### S-9 Area registration lifecycle (`PLCManager`)
- **The rule:** an area is registered with snap7 **only while the PLC is running**. `IsRegistered` means exactly that.
  - `StartPLC` registers all blocks; blocks already registered are skipped.
  - `StopPLC` unregisters all blocks.
- **Add / copy while stopped:** no registration; the block simply exists. While running, these register immediately, as today.
- **Resize:** re-registers whenever the block is registered. When stopped, it only swaps and copies the buffer, so no stale or pinned buffer remains.
- **Remove:** unregisters only if the block is registered. The result reflects the removal, not a "not registered" error.
- **Loaded values:**
  - They are written into each block's memory **when the configuration is loaded**. Today that happens at the first registration.
  - So a later Stop → Start never overwrites values that S7 clients wrote. Today that is avoided only because the second registration fails.

### S-10 On-screen log (`Form1`, `Form1.Designer.cs`)
- `txtLog` holds at most about 1,000 lines:
  - The form keeps the last 1,000 lines in memory.
  - It appends in batches.
  - It rebuilds the textbox from that list once the textbox has 200 lines too many.
  - `MaxLength = 0` lifts the edit control's 32 K default.
  - It uses `TextLength`, never `Text.Length`.
- The status bar gets an **Open log folder** link on the right, with `statusLabel.Spring = true`.
- `txtLog` gets a context menu: *Open log folder*, *Copy*, *Clear view*.

### S-11 Publishing (`Properties/PublishProfiles/FolderProfile.pubxml`)
- `Configuration=Release`, `DeleteExistingFiles=true`. The profile stays win-x64 self-contained.
- *Revised after a failed deployment (2026-11-27):*
  - **Cause.** A Visual Studio publish still shipped a 32-bit `e_sqlite3.dll`. The SDK copies a file to the publish folder only when the source is newer than the file already there. The SQLite package's x86 and x64 builds have identical timestamps, so a stale x86 copy is never replaced. Neither `DeleteExistingFiles` nor the earlier profile-only cleanup target emptied the folder under Visual Studio.
  - **Fix, in `SnapServerSoftPLC/Directory.Build.targets`** (applies to every publish, from VS and the CLI):
    1. `AlwaysCopyNativeAssetsOnPublish` marks native assets `CopyToPublishDirectory=Always`, so they are copied regardless of timestamps.
    2. `EmptyPublishFolder` runs before `PrepareForPublish`. It resolves paths with `MSBuild::NormalizeDirectory` against the project folder, not the current directory, and only empties a folder inside the project's `bin\`. It can be turned off with `EmptyPublishFolderOnPublish=false`.
  - **Startup self-check (`Diagnostics/NativeLibraryCheck.cs`).** At startup the app reads the PE machine type of `snap7.dll` and `e_sqlite3.dll` next to the exe. A mismatch with the process architecture is logged as an Error naming the file, and is added to the fatal-error dialog with the instruction to republish.

## 4. Data
- **No schema change.** `DataBlocks.IsRegistered` keeps being written. It now always saves as false after a stop, which matches what it means; load already ignores it.
- `plc_config.db` stays next to the exe (S-2).

## 5. Threading and concurrency
| Thread | Touches | Rules |
|---|---|---|
| UI | Form, `PLCManager` mutations | May take `syncRoot`; never waits on snap7 longer than 5 s (S-8) |
| snap7 listener and workers | `OnServerEvent` | Never throws, never blocks, no `Invoke`; logs and enqueues only |
| Simulation timer | DB memory under `syncRoot` | Unchanged (F000) |
| Autosave timer | `persistLock` → `syncRoot` | Unchanged; errors go through `Report` |
| Health and GC-stress timers | Read-only status | Catch everything |

Logging is thread-safe. A Serilog sink failure is reported through the self-log and never thrown.

## 6. Error handling and logging
| Failure | Detected by | Result |
|---|---|---|
| Exception in a UI handler | `ThreadException` | Logged; dialog; app continues |
| Exception on a background thread | `UnhandledException` | Logged Critical; marker records it; process ends; next start reports it |
| Startup failure (DLL missing or wrong architecture) | try/catch around `Run` | Logged; message box with the log folder |
| Server event handler error | catch-all in the callback | Logged; never re-thrown |
| `server.Stop()` hangs | 5 s timeout | Logged Error; PLC stays "running"; window responsive |
| Logging can't start | catch in `Initialize` | `logging-error.txt`; app runs without file logging |
| Crash, kill or debugger stop | leftover session marker | Warning on next start; dialog only if a failure was recorded |

## 7. Configuration
| Setting | Where | Default |
|---|---|---|
| `SNAP7SOFTPLC_LOG_LEVEL` | environment variable | `Information` |
| `SNAP7SOFTPLC_GC_STRESS` | environment variable, `1` = on | off |
| Log folder | `<exe folder>\logs` (fallback `%LOCALAPPDATA%\Snap7SoftPLC\logs`) | — |
| Retention | code | daily files, 10 MB roll, 14 days, ≤ 60 files |

## 8. Compatibility and migration
- **Data:** existing `plc_config.db` files open unchanged. The DB in the working folder is still found when the app folder has none (S-2).
- **Behaviour changes users may notice:**
  - DBs show ✗ (not registered) while the PLC is stopped, which is accurate.
  - Stop/Start no longer logs "already exists" errors.
  - Status lines now carry the client IP.
- **Packages added:** `Microsoft.Extensions.Logging`, `Serilog.Extensions.Logging`, `Serilog.Sinks.File`.

## 9. Test strategy
- **Build:** the solution builds with no new warnings in changed files.
- **Runtime (owner, or my attempt in an isolated copy if Smart App Control allows):**
  - **GC stress:** `SNAP7SOFTPLC_GC_STRESS=1`, PLC running, then 100 TCP connect/disconnect cycles and 10 Stop/Start cycles. The process stays alive and the log shows every connect and disconnect.
  - **Close with clients connected:** the window closes in under 5 s, and the log ends with "Application closed normally".
  - **Unclean end:** kill the process, start again, and expect the warning plus the status-bar notice.
  - **Startup failure:** rename `snap7.dll` and expect a message box plus a Critical log entry (then restore it).
  - **Registration:**
    - Stop → resize a DB → Start: the client reads the new size and the old data.
    - Stop/Start shows no "already exists".
  - **Soak:** 8 h with simulation and a polling client. Health lines show working set and handles flat after the first hour.
- Every result is recorded in `tasks.md` → Verification.

## 10. Alternatives considered
- **`BeginInvoke` per message instead of a queue.** Rejected: it still floods the UI message loop with chatty clients and needs per-call handle checks; the queue batches naturally.
- **`GCHandle.Alloc` on the delegate instead of a field.** Rejected: the field is simpler and has the same lifetime as the manager; a handle would need an explicit free.
- **Serilog async sink.** Not needed: at Information level the volume is low, and unbuffered synchronous writes are what make the log survive a crash.
