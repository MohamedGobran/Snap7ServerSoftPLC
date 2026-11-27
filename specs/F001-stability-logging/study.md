# F001 — Stability, crash fixes and logging: Study

| | |
|---|---|
| Status | Awaiting approval |
| Date | 2026-11-27 |
| Applies to | `SnapServerSoftPLC` (WinForms app), current working tree including the uncommitted simulation work |

## 1. Summary

The app occasionally disappears while running and leaves no error. The most likely cause is a **native callback that the .NET garbage collector is allowed to free**:
- The snap7 server keeps calling the app's event handler through a function pointer.
- The .NET delegate behind that pointer is referenced by nothing in managed code, so the next garbage collection frees it.
- The next server event then terminates the process instantly. Server events are client connect/disconnect and PLC start/stop.
- A process that ends this way cannot be caught and leaves no exception message.

Two more defects can make the app hang or crash on stop, on close and at startup:
- Status messages are pushed to the UI with a **blocking `Invoke`** from snap7's native threads.
- The event handler **re-raises errors back into native code**.

The app has **no global exception handling and no log file**. Its only log is a textbox, which disappears with the process. That is why every crash so far has left "no known errors".

Separately, the **published build in `bin\publish` crashes at startup**. The folder still holds a stale 32-bit SQLite DLL from an earlier publish.

**Recommendation:**
- Fix the defects in the current WinForms app now; they are small and contained.
- Add persistent, structured logging and crash diagnostics.
- Carry both into the WPF version through the shared core (F002).

## 2. Problem statement

The app is used as a stand-in PLC for clients such as HMIs, SCADA and test tools, so it has to stay up for long periods while clients connect, poll and reconnect. Right now it:
- terminates at random with no message,
- cannot tell anyone why it went down,
- can lose context, because the on-screen log is gone with the process.

## 3. Evidence

### 3.1 Windows Event Log and crash dumps
I searched the Application log from 2026-09-10 to 2026-11-27 (22,753 events). 9 entries mention the app, all on 2026-11-26, and every one is a **startup** failure:

| Time | Source | What happened |
|------|--------|---------------|
| 22:31:53 | .NET Runtime 1023 | Old `bin\Debug\net9.0-windows` build started after the project moved to .NET 10 (framework 9.0 missing). |
| 22:35:07, 22:37:34 | .NET Runtime 1026 + Application Error 1000 | `bin\publish\Snap7ServerSoftPLC.exe`: `BadImageFormatException` loading SQLite in `PLCDatabase.InitializeDatabase()` (`PLCDatabase.cs:21`). |
| 22:36:04 | .NET Runtime 1023 | `bin\publish`: `hostfxr.dll` architecture mismatch (the process was x86, the DLL was x64). |
| 23:41:59 | .NET Runtime 1026 | `SimTest.dll` blocked by Smart App Control (my test harness, not the app). |

The two dumps in `%LOCALAPPDATA%\CrashDumps` (PIDs 4744 and 34960) belong to the two SQLite startup crashes.

**No entry records a crash while running.** That fits a crash under the Visual Studio debugger: a debugger-attached process reports its crash to the debugger, not to Windows Error Reporting. So the runtime crash below comes from code analysis. It has not been reproduced here, because Smart App Control blocks locally built binaries for me (§3.3).

### 3.2 Publish folder contents (win-x64 self-contained profile)
| File | Architecture | Date |
|------|--------------|------|
| `coreclr.dll`, `hostfxr.dll`, `snap7.dll` | x64 | 2026 |
| `e_sqlite3.dll` (native SQLite) | **x86** | 2024-09-12 |

`Properties/PublishProfiles/FolderProfile.pubxml` targets `win-x64` and publishes the **Debug** configuration. Publishing does not delete old files, so an x86 `e_sqlite3.dll` from an earlier publish was never replaced.

### 3.3 Verification constraint
Smart App Control is On (`VerifiedAndReputablePolicyState = 1`) and blocked the binaries I built (event at 23:41:59). Runtime verification has to be done by the owner, in Visual Studio or a soak run, or later in CI. The plan accounts for this.

## 4. Current state (relevant parts)

- **Native server:**
  - `PLCManager` owns one `Snap7.S7Server` (snap7.dll, x64).
  - Snap7 runs its own native threads: one listener plus one worker per client.
  - It calls back into .NET for server events (`PLCManager.OnServerEvent`).
- **Status reporting:**
  - Every component reports through `PLCManager.StatusChanged` (a string).
  - `Form1.PLCManager_StatusChanged` handles it with `this.Invoke(...)`, which is synchronous, from whatever thread raised it: the UI, snap7 native threads, the simulation timer, the autosave timer.
- **Logging:** `Form1.LogMessage` appends to `txtLog`. There is no file log.
- **Exceptions:** `Program.Main` only calls `Application.Run`. There is no `Application.ThreadException`, `AppDomain.UnhandledException` or `TaskScheduler.UnobservedTaskException` handler.
- **Persistence:** SQLite file `plc_config.db`, path relative to the current working directory (`PLCDatabase.cs:13`).
- **Simulation (uncommitted work):**
  - Runs on a `System.Threading.Timer`.
  - Every timer callback catches all exceptions and reports outside its locks.
  - I reviewed it again for this study and found no crash path in it.

## 5. Findings

| ID | Severity | Finding | Location | Confidence |
|----|----------|---------|----------|------------|
| S1 | **Critical** | Native event callback can be garbage-collected → instant process termination on the next server event | `PLCManager.cs:45`, `Snap7.cs:2145` | High (mechanism certain; not reproduced) |
| S2 | **High** | Synchronous `Invoke` from snap7 native threads → hang on Stop/close; exceptions escape into native code → process termination | `Form1.cs:26-39`, `PLCManager.cs:1180-1217`, `PLCManager.cs:110` | High (b), Medium (a) |
| S3 | **High** | No global exception handling and no persistent log → crashes leave no trace | `Program.cs`, `Form1.cs:41-47` | Certain |
| S4 | Medium | On-screen log grows forever and copies itself on every message → memory and CPU grow with uptime | `Form1.cs:41-47` | High |
| S5 | Medium | Area registration lifecycle is inconsistent → "already exists" errors on restart; resizing a stopped DB leaves clients on a stale buffer and leaks the old one | `PLCManager.cs:220`, `733-789`, `1016-1047` | High |
| S6 | Medium | Config database path depends on the working directory → a different launch folder opens an empty config ("lost configuration") | `PLCDatabase.cs:13` | High |
| S7 | Low | The native server is never destroyed explicitly; teardown relies on a finalizer | `PLCManager.cs:1219-1231`, `Snap7.cs:1958` | Medium |
| S8 | Separate | Published build crashes at startup: stale x86 `e_sqlite3.dll`; profile publishes Debug | `bin\publish\`, `FolderProfile.pubxml` | Certain (logged) |

### S1 — Native callback can be garbage-collected (primary suspect)
```csharp
// PLCManager.cs:45
server.SetEventsCallBack(OnServerEvent, IntPtr.Zero);

// Snap7.cs:2145 — the wrapper passes the delegate to native code and keeps no reference
public int SetEventsCallBack(TSrvCallback Callback, IntPtr usrPtr)
{
    return Srv_SetEventsCallback(Server, Callback, usrPtr);
}
```
How the crash happens:
1. `OnServerEvent` is turned into a temporary `TSrvCallback` delegate, and snap7.dll stores a function pointer to it.
2. Nothing in .NET keeps that delegate alive, so the first garbage collection after startup frees it. The stored pointer now points at a dead thunk.
3. The next time snap7 raises an event, the runtime terminates the process. Either it fails fast with *"A callback was made on a garbage collected delegate"*, or it hits an access violation. The trigger events are:
   - a client connects, disconnects or is rejected,
   - a client error,
   - the server starts or stops.

No `try/catch` can intercept this. The app logs nothing.

**Why it looks random:**
- The crash needs a garbage collection *and then* a server event.
- A client that stays connected produces no events, so the app can run for hours.
- Then a reconnect, a network blip or a PLC Stop/Start kills it.
- The live simulation allocates on every 50 ms tick and the UI refreshes every 500 ms, so collections now happen within seconds. That makes the window much shorter than before.

**How the owner can confirm today:**
- Run under Visual Studio and leave it a minute or two with simulation on.
- Then connect and disconnect a client, or press Stop PLC.
- The process ends. The Output window shows an exit code of `0x80131623` (fail-fast) or `0xC0000005` (access violation), possibly with the "garbage collected delegate" message.
- Outside Visual Studio, the same crash writes a dump to `%LOCALAPPDATA%\CrashDumps` and an Application Error entry.

### S2 — Blocking `Invoke` from native threads
```csharp
// Form1.cs:26
private void PLCManager_StatusChanged(object? sender, string message)
{
    this.Invoke((MethodInvoker)delegate { LogMessage(message); statusLabel.Text = message; });
}
```
**(a) Hang on Stop / close.**
- `StopPLC` (from the Stop button, or from `FormClosing` → `Dispose`) calls `server.Stop()` **on the UI thread**.
- Snap7 waits for its worker threads to finish.
- A worker that is reporting "client disconnected" is blocked inside `Invoke`, waiting for that same UI thread. The two wait on each other.
- Snap7 then gives up on the worker after a timeout and terminates it forcibly.
- Killing a thread while it is inside the .NET runtime can leave runtime or snap7 locks held. That can turn into a later hang or crash.

**(b) Exceptions thrown back into native code.**
- `Invoke` throws when the form has no window handle yet. That happens with *Auto-start* on: the PLC starts inside the `Form1` constructor, before the window exists, and a polling client connects immediately.
- `Invoke` also throws when the form is closing or already disposed.
- `OnServerEvent` catches the exception, then calls `StatusChanged` again in its `catch` (`PLCManager.cs:1215`). That call throws again.
- That second exception escapes into snap7's native thread, and the process is terminated.

### S3 — No crash trail
- With no global handlers, an exception on any non-UI thread ends the process silently: no dialog, no log.
- The only log is `txtLog`, which is lost with the process.
- So after a crash there is nothing to look at.

### S4 — Unbounded on-screen log
`LogMessage` appends to `txtLog` and then reads `txtLog.Text.Length`, which copies the whole log into a new string on every message. The cost grows with uptime: chatty clients, or a client that reconnects every poll, make the UI steadily slower and the memory larger. It isn't a crash on its own, but it hurts long runs.

### S5 — Area registration lifecycle
- `AddDataBlock` registers the area with snap7 even when the PLC is stopped.
- `StopPLC` never unregisters areas, and every `StartPLC` registers them again. Snap7 rejects that with "area already exists", so the log reports failed registrations on each restart.
- `UpdateDataBlock` only re-registers a resized block when the PLC is running. When stopped:
  - it swaps in a new `Data` array, but snap7 keeps serving the **old** pinned array,
  - clients therefore read and write a buffer the app no longer shows,
  - the old array stays pinned forever.

### S6 — Relative database path
`new PLCDatabase()` opens `plc_config.db` relative to the **current working directory**, not the app folder. Starting the app any other way opens or creates a different database, and the configuration appears to be gone:
- from a shortcut with another "Start in" folder,
- from a script,
- from the publish folder.

### S7 — Server teardown
`PLCManager.Dispose` stops the server but never destroys it; the comment relies on the `S7Server` finalizer. .NET does not run finalizers at process exit, and finalizer order is not guaranteed. Native threads can therefore outlive the managed objects they call into during shutdown.

### S8 — Published build startup crash
Both `BadImageFormatException` crashes are this. Fix the publish profile:
- publish the Release configuration,
- set `DeleteExistingFiles=true`,

and republish into a clean folder.

## 6. Options

| Option | Description | Pros | Cons |
|--------|-------------|------|------|
| **A. Targeted fixes + logging in the current app** | Fix S1–S8 in place; add file logging, global handlers and crash markers | Small, low risk, fixes the crash now, the diagnostics carry into WPF | WinForms still has its other limits (addressed by F002) |
| B. Wait for the WPF version | Fix only in the new app | No double work | Crash stays for weeks; the WPF app would be built on unverified foundations |
| C. Fix S1 only | One-line delegate fix | Fastest | Hangs, re-thrown exceptions and the missing logs remain; the next crash is again untraceable |

## 7. Recommendation

**Option A.**
- Most fixes live in `PLCManager` and the Snap7 wrapper, which F003 moves into the shared core, so the work isn't lost when the WPF app arrives.
- Logging uses `Microsoft.Extensions.Logging` with Serilog writing to files, the same stack the WPF app will use under its generic host.

## 8. Open questions (→ plan decisions)
1. Where do log files go: next to the app (beside `plc_config.db`) or under `%LOCALAPPDATA%`?
2. Which logging library: Serilog (recommended), NLog, or a small built-in writer?
3. On an unexpected UI-thread exception: log, show a dialog and keep running, or log and close?
