# F015 — Hardening: Technical Specification

| | |
|---|---|
| Status | Spec complete |
| Plan | [plan.md](plan.md) |

## S-1 SQLite package (H1)
- **`Snap7ServerSoftPLC.csproj`:** `Microsoft.Data.Sqlite` goes to 11.0.0. The native `e_sqlite3` comes in transitively through `SQLitePCLRaw.bundle_e_sqlite3`.
- **Checks:**
  - `dotnet list package --vulnerable --include-transitive` reports nothing,
  - the build shows no NU1903,
  - the publish output still has an x64 `e_sqlite3.dll` (F001 T-15 safeguards).

## S-2 Early status messages (H2)
- **`StatusReport`:** `record StatusReport(string Message, LogLevel Level)` gains `DateTime Time` (init, defaults to now).
- **`PLCManager.RaiseStatusChanged`:** while `StatusReported` has no subscriber, reports are kept in `earlyReports`, a list capped at 200 entries (the oldest are dropped).
- **`PLCManager.TakeEarlyReports()`:** returns those reports and clears the list. It's thread-safe (lock).
- **`Form1` constructor**, right after subscribing to `StatusReported`: enqueues `TakeEarlyReports()` with their original times. They appear in the panel when it first drains.

## S-3 Single instance per folder (H3)
- **`Diagnostics/SingleInstance.cs`:**
  - **`TryAcquire()`** creates `Mutex(initiallyOwned: true, name: "Local\\Snap7SoftPLC-" + SHA-256(lowercase app folder)[..16], out createdNew)`.
    - If it got the mutex, it keeps it for the process lifetime.
    - If not, it returns false.
    - Abandoned mutexes (the first instance crashed) count as acquired.
  - **`ActivateExisting()`:**
    - Finds another process with the same executable path that has a main window.
    - Restores the window if it's minimized (`ShowWindow SW_RESTORE`), then `SetForegroundWindow`.
    - Never throws.
- **`Program.Main`:** right after `AppLog.Initialize()`, if `TryAcquire()` fails:
  1. log "Another instance is already running from this folder; switching to it",
  2. `ActivateExisting()`,
  3. `AppLog.Shutdown()`,
  4. return.

  This comes before the session marker, so a second start is never reported as an unclean shutdown.

## S-4 Port check at Start (H3)
- **`PLCManager.StartPLC`**, before registering areas:
  1. Probe the configured endpoint: `new TcpListener(address, port)` → `Start()` → `Stop()`, with no address reuse.
  2. If it fails with `SocketError.AddressAlreadyInUse` or `AccessDenied`, report an Error: "Failed to start PLC: port {port} on {address} is already in use by another program (another soft PLC?). Choose a different port in Network Config." Then return false.
- **Address:** "0.0.0.0" maps to `IPAddress.Any`; otherwise the configured IP.
- **Restart:** a Stop → Start of the same instance (old connections in TIME_WAIT) must still start (verified).

## S-5 Test strategy
Test copy, verified on screen and in the logs:
- the panel shows the startup lines,
- a second launch from the same folder brings the first window forward and exits,
- a second copy in another folder on the same port gets the port message,
- Stop → Start with clients connected still works,
- an existing DB opens and saves after the SQLite upgrade,
- the audit is clean.
