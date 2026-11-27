using Snap7;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using SnapServerSoftPLC.Diagnostics;

namespace SnapServerSoftPLC
{
    public class PLCManager : IDisposable
    {
        private S7Server server;
        private Dictionary<int, PLCDataBlock> dataBlocks;
        private PLCDatabase database;
        private volatile bool isRunning = false;
        private bool disposed;

        private readonly ILogger log;
        private readonly ILogger serverLog;
        private string? lastServerStatusError;

        // snap7 keeps a raw function pointer to this delegate and calls it from its own threads.
        // The field keeps the delegate alive for the server's lifetime: passing the method group
        // directly lets the garbage collector free it, and the next server event then kills the
        // process with no exception (F001 S1).
        private readonly S7Server.TSrvCallback serverEventCallback;

        // Server and client lifecycle events only. Per-request events (PDU incoming, data read and
        // write, ...) would call into .NET on every client request; they are enabled with Debug logging.
        private const uint LifecycleEventMask = 0x0000FFFF;

        // server.Stop() waits for snap7's client threads; never let that freeze the window for longer.
        private static readonly TimeSpan ServerStopTimeout = TimeSpan.FromSeconds(5);

        // Guards data blocks, variables and their memory against the simulation thread.
        // Take it around any change to dataBlocks, a block's Variables/Data, or a variable's address.
        private readonly object syncRoot = new object();
        private readonly SimulationEngine simulation;

        // Simulated values are saved every few seconds while running, so they survive a crash
        // or a killed process (e.g. stopping the debugger), not only a clean shutdown.
        private const int SimulationAutosaveMs = 5000;
        private readonly object persistLock = new object();
        private System.Threading.Timer? autosaveTimer;
        private volatile string? lastPersistError;

        public bool IsRunning => isRunning;
        public bool IsSimulationRunning => simulation.IsRunning;

        /// <summary>Variables currently simulated (in blocks whose simulation is on).</summary>
        public int SimulatedVariableCount => simulation.CountSimulatedVariables();
        public IReadOnlyDictionary<int, PLCDataBlock> DataBlocks => dataBlocks.AsReadOnly();

        public event EventHandler<string>? StatusChanged;

        /// <summary>Same messages as <see cref="StatusChanged"/>, with their level (F014: log icons).</summary>
        public event EventHandler<StatusReport>? StatusReported;

        private const int MaxEarlyReports = 200;
        private readonly List<StatusReport> earlyReports = new();

        /// <summary>
        /// Status reports raised before anyone subscribed to <see cref="StatusReported"/> (configuration
        /// load, auto-start). Returns them once, oldest first, with their original times.
        /// </summary>
        public IReadOnlyList<StatusReport> TakeEarlyReports()
        {
            lock (earlyReports)
            {
                var reports = earlyReports.ToList();
                earlyReports.Clear();
                return reports;
            }
        }
        public event EventHandler<PLCEventArgs>? PLCEvent;
        public event EventHandler? DataBlocksChanged;

        public PLCManager()
        {
            log = AppLog.CreateLogger<PLCManager>();
            serverLog = AppLog.CreateLogger("Server");

            server = new S7Server();
            dataBlocks = new Dictionary<int, PLCDataBlock>();
            database = new PLCDatabase(AppPaths.ResolveDatabasePath(log));

            simulation = new SimulationEngine(syncRoot, () => dataBlocks.Values, server);
            simulation.Error += (s, message) => Report(message, LogLevel.Warning);

            // Set up server event callback (rooted in a field, see serverEventCallback)
            serverEventCallback = OnServerEvent;
            server.SetEventsCallBack(serverEventCallback, IntPtr.Zero);
            server.EventMask = serverLog.IsEnabled(LogLevel.Debug) ? 0xFFFFFFFF : LifecycleEventMask;

            // Load configuration from database
            LoadConfiguration();
        }

        /// <summary>One-line server summary for the periodic health log.</summary>
        public string GetHealthSummary()
        {
            var status = GetServerStatus();
            return $"server {(status.IsRunning ? "running" : "stopped")}, clients {status.ClientsCount}, " +
                   $"DBs {status.DataBlockCount}, simulated {simulation.CountSimulatedVariables()}";
        }

        /// <summary>
        /// Logs a status message and passes it to the UI. Safe on any thread; never throws.
        /// The level is derived from the wording ("Error...", "Warning...", "Failed...").
        /// </summary>
        private void Report(string message, Exception? exception = null)
        {
            Report(message, ClassifyStatus(message, exception), exception);
        }

        private void Report(string message, LogLevel level, Exception? exception = null)
        {
            try
            {
                log.Log(level, exception, "{Status}", message);
            }
            catch
            {
                // logging must never break the caller
            }
            RaiseStatusChanged(message, level);
        }

        /// <summary>Level of a status message from its wording ("Error...", "Warning...", "Failed..."). Also used by the UI.</summary>
        internal static LogLevel ClassifyStatus(string message, Exception? exception)
        {
            bool isWarning = message.StartsWith("Warning", StringComparison.OrdinalIgnoreCase)
                          || message.StartsWith("Cannot", StringComparison.OrdinalIgnoreCase)
                          || message.Contains("validation failed", StringComparison.OrdinalIgnoreCase);
            if (exception != null)
                return isWarning ? LogLevel.Warning : LogLevel.Error;
            if (message.StartsWith("Error", StringComparison.OrdinalIgnoreCase)
                || message.StartsWith("Failed", StringComparison.OrdinalIgnoreCase))
                return LogLevel.Error;
            return isWarning ? LogLevel.Warning : LogLevel.Information;
        }

        /// <summary>
        /// Raises StatusChanged and StatusReported; a failing handler is logged and never reaches
        /// the caller (which may be a snap7 native thread).
        /// </summary>
        private void RaiseStatusChanged(string message, LogLevel level)
        {
            try
            {
                var report = new StatusReport(message, level);
                StatusChanged?.Invoke(this, message);
                var handler = StatusReported;
                if (handler != null)
                {
                    handler(this, report);
                }
                else
                {
                    // Nobody listens yet (e.g. configuration load and auto-start run inside the
                    // constructor, before the window subscribes): keep it for TakeEarlyReports (F015).
                    lock (earlyReports)
                    {
                        earlyReports.Add(report);
                        if (earlyReports.Count > MaxEarlyReports)
                            earlyReports.RemoveAt(0);
                    }
                }
            }
            catch (Exception ex)
            {
                try { log.LogWarning(ex, "A status handler failed for: {Status}", message); } catch { }
            }
        }

        private void RaiseDataBlocksChanged()
        {
            try
            {
                DataBlocksChanged?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                try { log.LogWarning(ex, "A data block change handler failed"); } catch { }
            }
        }

        public bool StartPLC()
        {
            if (isRunning)
            {
                Report("PLC is already running");
                return true;
            }

            try
            {
                // Get bind address from configuration
                var (port, autoStart, serverName, bindAddress, rack, slot) = database.GetServerConfig();

                // snap7 can share a port with another listener without complaint; refuse instead (F015).
                string? portProblem = CheckPortAvailable(bindAddress, port);
                if (portProblem != null)
                {
                    Report($"Failed to start PLC: {portProblem}", LogLevel.Error);
                    return false;
                }

                // Areas are registered only while the PLC runs, and before the first client can connect.
                RegisterLoadedDataBlocks();

                int result;
                if (bindAddress == "0.0.0.0")
                {
                    // Bind to all interfaces (default behavior)
                    result = server.Start();
                    Report($"Starting PLC server on all interfaces, port {port}");
                }
                else
                {
                    // Bind to specific IP address
                    result = server.StartTo(bindAddress);
                    Report($"Starting PLC server on {bindAddress}:{port}");
                }

                if (result == 0)
                {
                    isRunning = true;
                    Report($"PLC Started Successfully - Clients can connect to {bindAddress}:{port} (Rack: {rack}, Slot: {slot})");

                    // Start generating simulated values (counters, random values, waveforms)
                    simulation.Start();
                    autosaveTimer ??= new System.Threading.Timer(AutosaveSimulatedValues, null,
                        SimulationAutosaveMs, SimulationAutosaveMs);
                    int simulated = simulation.CountSimulatedVariables();
                    if (simulated > 0)
                        Report($"Simulation running for {simulated} variable(s)");

                    return true;
                }
                else
                {
                    UnregisterAllDataBlocks();
                    Report($"Failed to start PLC: {server.ErrorText(result)}");
                    return false;
                }
            }
            catch (Exception ex)
            {
                if (!isRunning)
                    UnregisterAllDataBlocks();
                Report($"Error starting PLC: {ex.Message}", ex);
                return false;
            }
        }

        public bool StopPLC()
        {
            try
            {
                simulation.Stop();
                StopAutosave();
                PersistSimulatedValues(); // keep the exact values the simulation stopped at

                if (!TryStopServer(out int result))
                {
                    // snap7 may still be serving clients from the areas, so they stay registered.
                    Report($"Error: the S7 server did not stop within {ServerStopTimeout.TotalSeconds:0} s; it is still marked as running", LogLevel.Error);
                    return false;
                }

                isRunning = false;
                UnregisterAllDataBlocks();
                Report("PLC Stopped");
                RaiseDataBlocksChanged();
                return result == 0;
            }
            catch (Exception ex)
            {
                Report($"Error stopping PLC: {ex.Message}", ex);
                return false;
            }
        }

        /// <summary>
        /// Checks that nothing else listens on the configured endpoint. Returns a user message when the
        /// port is taken, null when it is free (or when the check itself can't decide).
        /// </summary>
        private string? CheckPortAvailable(string bindAddress, int port)
        {
            var address = bindAddress == "0.0.0.0" || !IPAddress.TryParse(bindAddress, out var parsed)
                ? IPAddress.Any
                : parsed;
            try
            {
                var probe = new System.Net.Sockets.TcpListener(address, port) { ExclusiveAddressUse = false };
                probe.Start();
                probe.Stop();
                return null;
            }
            catch (System.Net.Sockets.SocketException ex) when (ex.SocketErrorCode is System.Net.Sockets.SocketError.AddressAlreadyInUse
                                                                 or System.Net.Sockets.SocketError.AccessDenied)
            {
                log.LogWarning(ex, "Port check: {Address}:{Port} is in use", bindAddress, port);
                return $"port {port} on {bindAddress} is already in use by another program (another soft PLC?). " +
                       "Choose a different port in Network Config.";
            }
            catch (Exception ex)
            {
                // e.g. the address is not on this PC: let snap7 report its own error
                log.LogDebug(ex, "Port check skipped for {Address}:{Port}", bindAddress, port);
                return null;
            }
        }

        /// <summary>
        /// Stops snap7 on a worker thread with a time limit. snap7 waits for its client threads to
        /// finish; the calling (UI) thread must never wait on that indefinitely.
        /// </summary>
        private bool TryStopServer(out int result)
        {
            var stopTask = Task.Run(() => server.Stop());
            if (stopTask.Wait(ServerStopTimeout))
            {
                result = stopTask.Result;
                if (result != 0)
                    log.LogWarning("server.Stop() returned {Code}: {Error}", result, server.ErrorText(result));
                return true;
            }

            result = -1;
            return false;
        }

        /// <summary>Unregisters every registered area. Only call when the server is stopped.</summary>
        private void UnregisterAllDataBlocks()
        {
            lock (syncRoot)
            {
                foreach (var dataBlock in dataBlocks.Values)
                {
                    if (!dataBlock.IsRegistered) continue;
                    int result = server.UnregisterArea(S7Server.srvAreaDB, dataBlock.Number);
                    if (result != 0)
                        log.LogWarning("Could not unregister DB{Number}: {Error}", dataBlock.Number, server.ErrorText(result));
                    dataBlock.IsRegistered = false;
                }
            }
        }

        private void StopAutosave()
        {
            System.Threading.Interlocked.Exchange(ref autosaveTimer, null)?.Dispose();
        }

        /// <summary>Autosave timer callback (thread pool). Skips a round if a save is still in progress.</summary>
        private void AutosaveSimulatedValues(object? state)
        {
            if (!System.Threading.Monitor.TryEnter(persistLock))
                return;

            string? error;
            try
            {
                error = PersistSimulatedValuesCore();
            }
            finally
            {
                System.Threading.Monitor.Exit(persistLock);
            }

            // Report outside persistLock: the handler marshals synchronously to the UI thread,
            // which may itself be waiting for persistLock in StopPLC.
            ReportPersistError(error);
        }

        /// <summary>Saves the current simulated values now, waiting for any autosave in progress.</summary>
        public void PersistSimulatedValues()
        {
            string? error;
            lock (persistLock)
            {
                error = PersistSimulatedValuesCore();
            }
            ReportPersistError(error);
        }

        /// <summary>Snapshots simulated values under the sync lock and writes them to SQLite. Raises no events.</summary>
        private string? PersistSimulatedValuesCore()
        {
            try
            {
                var snapshot = new List<SimulatedValueSnapshot>();
                lock (syncRoot)
                {
                    foreach (var block in dataBlocks.Values)
                    {
                        foreach (var v in block.Variables)
                        {
                            if (v.Simulation.IsActive)
                                snapshot.Add(new SimulatedValueSnapshot(block.Number, v.Name, v.Value?.ToString() ?? "", v.Simulation.Phase));
                        }
                    }
                }

                database.SaveSimulatedValues(snapshot);
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        private void ReportPersistError(string? error)
        {
            if (error == lastPersistError) return;
            lastPersistError = error;
            if (error == null) return;

            // Report never throws, so the timer thread is safe even while the UI is closing.
            Report($"Warning: Failed to save simulated values: {error}", LogLevel.Warning);
        }

        public bool AddDataBlock(int number, int size = 1024, string name = "", string comment = "")
        {
            try
            {
                if (dataBlocks.ContainsKey(number))
                {
                    Report($"Data Block DB{number} already exists");
                    return false;
                }

                var dataBlock = new PLCDataBlock(number, size);
                if (!string.IsNullOrEmpty(name))
                    dataBlock.Name = name;
                dataBlock.Comment = comment;

                // Areas are registered only while the PLC runs; a stopped PLC registers it on Start.
                int result = 0;
                if (isRunning)
                {
                    byte[] dataArray = dataBlock.Data;
                    log.LogDebug("Registering DB{Number} with area code 0x{AreaCode:X2}", number, S7Server.srvAreaDB);
                    result = server.RegisterArea(S7Server.srvAreaDB, number, ref dataArray, dataBlock.Data.Length);
                    dataBlock.IsRegistered = result == 0;
                }

                if (result == 0)
                {
                    lock (syncRoot)
                    {
                        dataBlocks[number] = dataBlock;
                    }

                    // Auto-save to database
                    try
                    {
                        database.SaveDataBlock(dataBlock);
                    }
                    catch (Exception dbEx)
                    {
                        Report($"Warning: Failed to save DB{number} to database: {dbEx.Message}", dbEx);
                    }
                    
                    Report($"Data Block DB{number} added successfully");
                    return true;
                }
                else
                {
                    Report($"Failed to register DB{number}: {server.ErrorText(result)}");
                    return false;
                }
            }
            catch (Exception ex)
            {
                Report($"Error adding data block DB{number}: {ex.Message}", ex);
                return false;
            }
        }

        public bool RemoveDataBlock(int number)
        {
            try
            {
                if (!dataBlocks.ContainsKey(number))
                {
                    Report($"Data Block DB{number} does not exist");
                    return false;
                }

                // Unregister from server (only registered while the PLC runs)
                int result = 0;
                lock (syncRoot)
                {
                    if (dataBlocks[number].IsRegistered)
                    {
                        result = server.UnregisterArea(S7Server.srvAreaDB, number);
                        if (result != 0)
                            log.LogWarning("Could not unregister DB{Number}: {Error}", number, server.ErrorText(result));
                    }
                    dataBlocks.Remove(number);
                }
                
                // Auto-save to database (remove from database)
                try
                {
                    database.DeleteDataBlock(number);
                }
                catch (Exception dbEx)
                {
                    Report($"Warning: Failed to remove DB{number} from database: {dbEx.Message}", dbEx);
                }
                
                Report($"Data Block DB{number} removed");

                return result == 0;
            }
            catch (Exception ex)
            {
                Report($"Error removing data block DB{number}: {ex.Message}", ex);
                return false;
            }
        }

        public PLCDataBlock? GetDataBlock(int number)
        {
            return dataBlocks.TryGetValue(number, out var dataBlock) ? dataBlock : null;
        }

        public bool AddVariableToDataBlock(int dbNumber, string name, string dataType, int offset, string comment = "", int bitOffset = 0)
        {
            try
            {
                var dataBlock = GetDataBlock(dbNumber);
                if (dataBlock == null)
                {
                    Report($"Data Block DB{dbNumber} does not exist");
                    return false;
                }

                // Enhanced validation using MemoryManager with bit addressing support
                var validationResult = ValidateVariableAddition(dataBlock, name, dataType, offset, bitOffset);
                if (!validationResult.IsValid)
                {
                    Report($"Validation failed: {validationResult.ErrorMessage}");
                    return false;
                }

                lock (syncRoot)
                {
                    dataBlock.AddVariable(name, dataType, offset, comment, bitOffset);
                }

                // Auto-save to database
                try
                {
                    database.SaveDataBlock(dataBlock);
                }
                catch (Exception dbEx)
                {
                    Report($"Warning: Failed to save variable '{name}' to database: {dbEx.Message}", dbEx);
                }
                
                Report($"Variable '{name}' added to DB{dbNumber} at offset {offset}");
                return true;
            }
            catch (Exception ex)
            {
                Report($"Error adding variable '{name}': {ex.Message}", ex);
                return false;
            }
        }

        public (bool IsValid, string ErrorMessage) ValidateVariableAddition(PLCDataBlock dataBlock, string name, string dataType, int offset, int bitOffset = 0, string? excludeVariableName = null)
        {
            // Name validation
            if (string.IsNullOrWhiteSpace(name))
                return (false, "Variable name cannot be empty");

            // Name uniqueness
            if (dataBlock.Variables.Any(v => v.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase) && 
                                           (excludeVariableName == null || v.Name != excludeVariableName)))
                return (false, $"Variable '{name}' already exists in this data block");

            // Data type validation
            var validTypes = new[] { "BOOL", "BYTE", "WORD", "DWORD", "INT", "DINT", "REAL", "STRING" };
            if (!validTypes.Contains(dataType))
                return (false, $"Invalid data type: {dataType}");

            // Bit offset validation
            if (dataType == "BOOL")
            {
                if (bitOffset < 0 || bitOffset > 7)
                    return (false, $"Bit offset must be between 0 and 7 for BOOL variables");
            }
            else if (bitOffset != 0)
            {
                return (false, $"Bit offset must be 0 for non-BOOL data types");
            }

            // Bounds checking
            if (offset < 0 || offset >= dataBlock.Size)
                return (false, $"Offset {offset} is out of bounds (0-{dataBlock.Size-1})");

            // Get variable size for memory footprint calculation
            var tempVar = new PLCVariable { DataType = dataType, BitOffset = bitOffset };
            int memoryFootprint = tempVar.GetMemoryFootprint();
            
            if (offset + memoryFootprint > dataBlock.Size)
                return (false, $"Variable at offset {offset} with size {memoryFootprint} exceeds data block bounds");

            // Collision detection based on data type
            if (dataType == "BOOL")
            {
                // Check for bit-level collision with other BOOL variables
                var conflictingBool = dataBlock.Variables
                    .Where(v => v.Name != excludeVariableName && v.DataType == "BOOL" && 
                               v.Offset == offset && v.BitOffset == bitOffset)
                    .FirstOrDefault();
                    
                if (conflictingBool != null)
                    return (false, $"Bit address {offset}.{bitOffset} is already occupied by variable '{conflictingBool.Name}'");

                // Check if the byte is occupied by a non-BOOL variable
                var conflictingNonBool = dataBlock.Variables
                    .Where(v => v.Name != excludeVariableName && v.DataType != "BOOL" &&
                               v.Offset <= offset && v.Offset + v.GetSize() > offset)
                    .FirstOrDefault();
                    
                if (conflictingNonBool != null)
                    return (false, $"Byte {offset} is occupied by {conflictingNonBool.DataType} variable '{conflictingNonBool.Name}'");
            }
            else
            {
                // For non-BOOL variables, check for any collision (both BOOL and non-BOOL)
                for (int i = 0; i < tempVar.GetSize(); i++)
                {
                    int checkOffset = offset + i;
                    
                    // Check for BOOL variables in any of the bytes this variable occupies
                    var conflictingBool = dataBlock.Variables
                        .Where(v => v.Name != excludeVariableName && v.DataType == "BOOL" && 
                                   v.Offset == checkOffset)
                        .FirstOrDefault();
                        
                    if (conflictingBool != null)
                        return (false, $"Byte {checkOffset} contains BOOL variable '{conflictingBool.Name}' at bit {conflictingBool.BitOffset}");
                    
                    // Check for overlapping non-BOOL variables
                    var conflictingNonBool = dataBlock.Variables
                        .Where(v => v.Name != excludeVariableName && v.DataType != "BOOL" &&
                                   v.Offset <= checkOffset && v.Offset + v.GetSize() > checkOffset)
                        .FirstOrDefault();
                        
                    if (conflictingNonBool != null)
                        return (false, $"Overlaps with {conflictingNonBool.DataType} variable '{conflictingNonBool.Name}' at offset {conflictingNonBool.Offset}");
                }
            }

            return (true, string.Empty);
        }

        public int GetNextAvailableOffset(int dbNumber, string dataType)
        {
            var dataBlock = GetDataBlock(dbNumber);
            if (dataBlock == null) return -1;

            var tempVar = new PLCVariable { DataType = dataType };
            return BitAddressingHelper.GetNextAvailableOffset(dataBlock.Variables, dataBlock.Size, tempVar.GetSize());
        }

        public bool SetVariableValue(int dbNumber, string variableName, object value)
        {
            try
            {
                var dataBlock = GetDataBlock(dbNumber);
                if (dataBlock == null)
                {
                    Report($"Data Block DB{dbNumber} does not exist");
                    return false;
                }

                lock (syncRoot)
                {
                    dataBlock.SetVariableValue(variableName, value);
                }

                // Auto-save variable value to database
                try
                {
                    database.UpdateVariableValue(dbNumber, variableName, value);
                }
                catch (Exception dbEx)
                {
                    Report($"Warning: Failed to save variable value to database: {dbEx.Message}", dbEx);
                }
                
                return true;
            }
            catch (Exception ex)
            {
                Report($"Error setting variable value: {ex.Message}", ex);
                return false;
            }
        }

        public object? GetVariableValue(int dbNumber, string variableName)
        {
            var dataBlock = GetDataBlock(dbNumber);
            return dataBlock?.GetVariableValue(variableName);
        }

        /// <summary>
        /// Applies the same simulation settings to one or more variables of a data block
        /// (use SimulationMode.None to turn simulation off). Returns the number of variables updated.
        /// </summary>
        /// <summary>
        /// Sets several variables of a data block at once (F013): to their simulation start value
        /// (<paramref name="typedText"/> null) or to a typed value. Simulated variables continue from
        /// the new value. All or nothing: if any value is invalid, nothing changes.
        /// Returns the number of variables changed.
        /// </summary>
        public int SetVariableValues(int dbNumber, IReadOnlyCollection<string> variableNames, string? typedText)
        {
            try
            {
                var dataBlock = GetDataBlock(dbNumber);
                if (dataBlock == null)
                {
                    Report($"Data Block DB{dbNumber} does not exist");
                    return 0;
                }

                // Resolve every value before touching anything.
                var resolved = new List<(PLCVariable Variable, ResolvedValue Value)>();
                var problems = new List<string>();
                foreach (var name in variableNames)
                {
                    var variable = dataBlock.Variables.Find(v => v.Name == name);
                    if (variable == null)
                        problems.Add($"'{name}' not found");
                    else if (VariableValueResolver.TryResolve(variable, typedText, out var value, out var error))
                        resolved.Add((variable, value));
                    else
                        problems.Add($"{variable.Name}: {error}");
                }

                if (problems.Count > 0)
                {
                    Report($"Warning: Nothing changed in DB{dbNumber}: {string.Join("; ", problems)}", LogLevel.Warning);
                    return 0;
                }
                if (resolved.Count == 0)
                    return 0;

                // Apply in one step. LockArea keeps S7 clients from reading a half-applied reset.
                var snapshot = new List<SimulatedValueSnapshot>(resolved.Count);
                lock (syncRoot)
                {
                    bool areaLocked = dataBlock.IsRegistered && server.LockArea(S7Server.srvAreaDB, dbNumber) == 0;
                    try
                    {
                        var now = DateTime.UtcNow;
                        foreach (var (variable, value) in resolved)
                        {
                            dataBlock.SetVariableValue(variable, value.Value);
                            if (variable.Simulation.IsActive)
                                variable.Simulation.RestartFrom(value.Raw, now);
                            snapshot.Add(new SimulatedValueSnapshot(dbNumber, variable.Name,
                                variable.Value?.ToString() ?? "", variable.Simulation.Phase));
                        }
                    }
                    finally
                    {
                        if (areaLocked)
                            server.UnlockArea(S7Server.srvAreaDB, dbNumber);
                    }
                }

                try
                {
                    database.SaveSimulatedValues(snapshot);
                }
                catch (Exception dbEx)
                {
                    Report($"Warning: Failed to save the new values of DB{dbNumber}: {dbEx.Message}", dbEx);
                }

                int adjusted = resolved.Count(r => r.Value.Note != null);
                string target = typedText == null
                    ? "to their start values"
                    : $"to {typedText.Trim()}";
                string adjustedNote = adjusted > 0 ? $" ({adjusted} adjusted to the waveform range)" : "";
                Report($"{(typedText == null ? "Reset" : "Set")} {resolved.Count} variable(s) in DB{dbNumber} {target}{adjustedNote}");
                return resolved.Count;
            }
            catch (Exception ex)
            {
                Report($"Error setting values in DB{dbNumber}: {ex.Message}", ex);
                return 0;
            }
        }

        public int SetVariableSimulation(int dbNumber, IEnumerable<string> variableNames, VariableSimulation settings)
        {
            try
            {
                var dataBlock = GetDataBlock(dbNumber);
                if (dataBlock == null)
                {
                    Report($"Data Block DB{dbNumber} does not exist");
                    return 0;
                }

                var updated = new List<PLCVariable>();
                lock (syncRoot)
                {
                    var now = DateTime.UtcNow;
                    foreach (var name in variableNames)
                    {
                        var variable = dataBlock.Variables.Find(v => v.Name == name);
                        if (variable == null) continue;

                        var sim = settings.Clone();
                        sim.NormalizeFor(variable.DataType);
                        sim.Reset(now);
                        variable.Simulation = sim;
                        updated.Add(variable);
                    }
                }

                if (updated.Count == 0)
                {
                    Report($"No matching variables found in DB{dbNumber}");
                    return 0;
                }

                // Auto-save to database
                try
                {
                    database.SaveDataBlock(dataBlock);
                }
                catch (Exception dbEx)
                {
                    Report($"Warning: Failed to save simulation settings to database: {dbEx.Message}", dbEx);
                }

                string target = updated.Count == 1 ? $"'{updated[0].Name}'" : $"{updated.Count} variables";
                var first = updated[0];
                if (first.Simulation.IsActive)
                {
                    string when = !dataBlock.SimulationEnabled ? $" (DB{dbNumber} simulation is stopped - use Start DB Sim)"
                                : !isRunning ? " (starts when the PLC is running)"
                                : "";
                    Report($"Simulation set for {target} in DB{dbNumber}: {first.Simulation.Describe(first.DataType)}{when}");
                }
                else
                {
                    Report($"Simulation removed from {target} in DB{dbNumber}");
                }

                return updated.Count;
            }
            catch (Exception ex)
            {
                Report($"Error setting simulation: {ex.Message}", ex);
                return 0;
            }
        }

        /// <summary>
        /// Lists the variables of a data block that have no simulation yet but can be simulated,
        /// i.e. the ones <see cref="StartDataBlockSimulation"/> gives default settings.
        /// </summary>
        public IReadOnlyList<PLCVariable> GetUnsimulatedVariables(int dbNumber)
        {
            var dataBlock = GetDataBlock(dbNumber);
            if (dataBlock == null) return Array.Empty<PLCVariable>();

            return dataBlock.Variables
                .Where(v => !v.Simulation.IsActive && SimulationTypes.IsSupported(v.DataType))
                .ToList();
        }

        /// <summary>
        /// Simulates the whole data block: variables without a simulation get the default for their
        /// data type (<see cref="VariableSimulation.DefaultFor"/>), configured ones keep theirs, and
        /// the block's simulation is switched on. Values continue from where they were.
        /// </summary>
        public bool StartDataBlockSimulation(int dbNumber)
        {
            try
            {
                var dataBlock = GetDataBlock(dbNumber);
                if (dataBlock == null)
                {
                    Report($"Data Block DB{dbNumber} does not exist");
                    return false;
                }

                int defaulted = 0, total = 0;
                lock (syncRoot)
                {
                    var now = DateTime.UtcNow;
                    foreach (var variable in dataBlock.Variables)
                    {
                        if (!variable.Simulation.IsActive && SimulationTypes.IsSupported(variable.DataType))
                        {
                            variable.Simulation = VariableSimulation.DefaultFor(variable.DataType);
                            defaulted++;
                        }

                        if (variable.Simulation.IsActive)
                        {
                            variable.Simulation.Resume(now);
                            total++;
                        }
                    }

                    dataBlock.SimulationEnabled = true;
                }

                if (total == 0)
                {
                    Report($"DB{dbNumber} has no variables that can be simulated");
                    return false;
                }

                try
                {
                    database.SaveDataBlock(dataBlock);
                }
                catch (Exception dbEx)
                {
                    Report($"Warning: Failed to save DB{dbNumber} simulation state: {dbEx.Message}", dbEx);
                }

                string defaults = defaulted > 0 ? $", {defaulted} with default settings" : "";
                string when = isRunning ? "" : " - values change when the PLC is running";
                Report($"DB{dbNumber} simulation started: {total} variable(s){defaults}{when}");
                return true;
            }
            catch (Exception ex)
            {
                Report($"Error starting DB{dbNumber} simulation: {ex.Message}", ex);
                return false;
            }
        }

        /// <summary>
        /// Stops simulating a data block. Values freeze where they are and the variables keep
        /// their simulation settings, so Start resumes from the same point.
        /// </summary>
        public bool StopDataBlockSimulation(int dbNumber)
        {
            try
            {
                var dataBlock = GetDataBlock(dbNumber);
                if (dataBlock == null)
                {
                    Report($"Data Block DB{dbNumber} does not exist");
                    return false;
                }

                lock (syncRoot)
                {
                    dataBlock.SimulationEnabled = false;
                }

                // Saves the frozen values and waveform positions together with the flag
                try
                {
                    database.SaveDataBlock(dataBlock);
                }
                catch (Exception dbEx)
                {
                    Report($"Warning: Failed to save DB{dbNumber} simulation state: {dbEx.Message}", dbEx);
                }

                Report($"DB{dbNumber} simulation stopped - values kept, settings retained");
                return true;
            }
            catch (Exception ex)
            {
                Report($"Error stopping DB{dbNumber} simulation: {ex.Message}", ex);
                return false;
            }
        }

        public ServerStatusInfo GetServerStatus()
        {
            int serverStatus = 0, cpuStatus = 0, clientsCount = 0;

            try
            {
                serverStatus = server.ServerStatus;
                cpuStatus = server.CpuStatus;
                clientsCount = server.ClientsCount;
                return new ServerStatusInfo
                {
                    ServerStatus = serverStatus,
                    CpuStatus = cpuStatus,
                    ClientsCount = clientsCount,
                    IsRunning = isRunning,
                    DataBlockCount = dataBlocks.Count
                };
            }
            catch (Exception ex)
            {
                // Polled twice a second by the UI and by the health log: report each distinct error once.
                if (ex.Message != lastServerStatusError)
                {
                    lastServerStatusError = ex.Message;
                    Report($"Error getting server status: {ex.Message}", ex);
                }
                return new ServerStatusInfo
                {
                    IsRunning = isRunning,
                    DataBlockCount = dataBlocks.Count
                };
            }
        }

        private void LoadConfiguration()
        {
            try
            {
                // Load server configuration
                var (port, autoStart, serverName, bindAddress, rack, slot) = database.GetServerConfig();
                int serverPort = port;
                server.SetParam(S7Consts.p_u16_LocalPort, ref serverPort);
                
                // Load data blocks from database
                var savedDataBlocks = database.LoadAllDataBlocks();
                foreach (var dataBlock in savedDataBlocks)
                {
                    // Put the saved values into the block memory now, once. Writing them at every
                    // registration would overwrite values S7 clients wrote, on each Stop -> Start.
                    WriteStoredValuesToMemory(dataBlock);
                    dataBlocks[dataBlock.Number] = dataBlock;
                }

                int variableCount = savedDataBlocks.Sum(b => b.Variables.Count);
                Report($"Configuration loaded: {savedDataBlocks.Count} data blocks, {variableCount} variables, Port: {port}, Bind: {bindAddress}");
                Report($"Client connection parameters: Rack={rack}, Slot={slot} (informational)");
                
                // Auto-start if configured
                if (autoStart)
                {
                    Report("Auto-starting PLC...");
                    StartPLC();
                }
            }
            catch (Exception ex)
            {
                Report($"Error loading configuration: {ex.Message}", ex);
            }
        }

        private void WriteStoredValuesToMemory(PLCDataBlock dataBlock)
        {
            foreach (var variable in dataBlock.Variables)
            {
                try
                {
                    dataBlock.SetVariableValue(variable.Name, variable.Value);
                }
                catch (Exception ex)
                {
                    Report($"Warning: Could not restore the value of '{variable.Name}' in DB{dataBlock.Number}: {ex.Message}", ex);
                }
            }
        }

        /// <summary>Registers every block that is not registered yet. Called by StartPLC.</summary>
        private void RegisterLoadedDataBlocks()
        {
            int registeredCount = 0;
            int failedCount = 0;

            lock (syncRoot)
            {
                foreach (var dataBlock in dataBlocks.Values)
                {
                    if (dataBlock.IsRegistered) continue;
                    try
                    {
                        byte[] dataArray = dataBlock.Data;
                        int result = server.RegisterArea(S7Server.srvAreaDB, dataBlock.Number, ref dataArray, dataBlock.Data.Length);

                        if (result == 0)
                        {
                            dataBlock.IsRegistered = true;
                            registeredCount++;
                        }
                        else
                        {
                            failedCount++;
                            Report($"Failed to register DB{dataBlock.Number}: {server.ErrorText(result)}");
                        }
                    }
                    catch (Exception ex)
                    {
                        failedCount++;
                        Report($"Error registering DB{dataBlock.Number}: {ex.Message}", ex);
                    }
                }
            }

            if (registeredCount > 0)
            {
                Report($"Registered {registeredCount} data blocks with server");
                // Trigger UI refresh to show updated registration status
                RaiseDataBlocksChanged();
            }
            if (failedCount > 0)
            {
                Report($"Failed to register {failedCount} data blocks");
            }
        }

        public void SaveConfiguration()
        {
            try
            {
                // Save all data blocks and their variables
                foreach (var dataBlock in dataBlocks.Values)
                {
                    database.SaveDataBlock(dataBlock);
                }
                Report("Configuration saved successfully");
            }
            catch (Exception ex)
            {
                Report($"Error saving configuration: {ex.Message}", ex);
            }
        }

        public void SetAutoStart(bool autoStart)
        {
            try
            {
                var (port, _, serverName, bindAddress, rack, slot) = database.GetServerConfig();
                database.SaveServerConfig(port, autoStart, serverName, bindAddress, rack, slot);
                Report($"Auto-start set to: {autoStart}");
            }
            catch (Exception ex)
            {
                Report($"Error setting auto-start: {ex.Message}", ex);
            }
        }

        public (int port, bool autoStart, string serverName, string bindAddress, int rack, int slot) GetConfiguration()
        {
            return database.GetServerConfig();
        }

        public void SetNetworkConfiguration(int port, string bindAddress, int rack, int slot, bool autoStart, string serverName)
        {
            try
            {
                database.SaveServerConfig(port, autoStart, serverName, bindAddress, rack, slot);
                Report($"Network configuration updated: {bindAddress}:{port}, Rack: {rack}, Slot: {slot}");
            }
            catch (Exception ex)
            {
                Report($"Error setting network configuration: {ex.Message}", ex);
            }
        }

        // Advanced Variable Management
        public bool UpdateVariable(int dbNumber, string oldName, string newName, string newDataType, int newOffset, string newComment, int newBitOffset = 0)
        {
            try
            {
                var dataBlock = GetDataBlock(dbNumber);
                if (dataBlock == null)
                {
                    Report($"Data Block DB{dbNumber} does not exist");
                    return false;
                }

                var variable = dataBlock.Variables.Find(v => v.Name == oldName);
                if (variable == null)
                {
                    Report($"Variable '{oldName}' not found in DB{dbNumber}");
                    return false;
                }

                // Enhanced validation using MemoryManager with exclusion for current variable
                var validationResult = ValidateVariableAddition(dataBlock, newName, newDataType, newOffset, newBitOffset, oldName);
                if (!validationResult.IsValid)
                {
                    Report($"Update validation failed: {validationResult.ErrorMessage}");
                    return false;
                }

                // Store old values for rollback if needed
                string oldDataType = variable.DataType;
                int oldOffset = variable.Offset;
                int oldBitOffset = variable.BitOffset;
                object? oldValue = variable.Value;

                lock (syncRoot)
                {
                    // Update variable properties
                    variable.Name = newName;
                    variable.DataType = newDataType;
                    variable.Offset = newOffset;
                    variable.BitOffset = newDataType == "BOOL" ? newBitOffset : 0;
                    variable.Comment = newComment;

                    // Reset value if data type changed, otherwise preserve current value
                    if (oldDataType != newDataType)
                    {
                        variable.Value = GetDefaultValueForDataType(newDataType);

                        // Keep the simulation only if the new type supports it
                        var sim = variable.Simulation.Clone();
                        sim.NormalizeFor(newDataType);
                        sim.Reset(DateTime.UtcNow);
                        variable.Simulation = sim;
                    }
                    else if (oldOffset != newOffset)
                    {
                        // Update the value in memory at new offset
                        dataBlock.SetVariableValue(newName, variable.Value);
                    }
                }

                if (oldDataType != newDataType)
                {
                    Report($"Variable data type changed from {oldDataType} to {newDataType}, value reset to default");
                }

                // Auto-save to database
                try
                {
                    database.SaveDataBlock(dataBlock);
                }
                catch (Exception dbEx)
                {
                    Report($"Warning: Failed to save updated variable to database: {dbEx.Message}", dbEx);
                }

                string changes = BuildChangesSummary(oldName, newName, oldDataType, newDataType, oldOffset, newOffset);
                Report($"Variable '{newName}' updated successfully in DB{dbNumber}{changes}");
                return true;
            }
            catch (Exception ex)
            {
                Report($"Error updating variable: {ex.Message}", ex);
                return false;
            }
        }

        private string BuildChangesSummary(string oldName, string newName, string oldDataType, string newDataType, int oldOffset, int newOffset)
        {
            var changes = new List<string>();
            
            if (oldName != newName)
                changes.Add($"name: {oldName} → {newName}");
            if (oldDataType != newDataType)
                changes.Add($"type: {oldDataType} → {newDataType}");
            if (oldOffset != newOffset)
                changes.Add($"offset: {oldOffset} → {newOffset}");
                
            return changes.Count > 0 ? $" (Changes: {string.Join(", ", changes)})" : "";
        }

        public bool DeleteVariable(int dbNumber, string variableName)
        {
            try
            {
                var dataBlock = GetDataBlock(dbNumber);
                if (dataBlock == null)
                {
                    Report($"Data Block DB{dbNumber} does not exist");
                    return false;
                }

                var variable = dataBlock.Variables.Find(v => v.Name == variableName);
                if (variable == null)
                {
                    Report($"Variable '{variableName}' not found in DB{dbNumber}");
                    return false;
                }

                lock (syncRoot)
                {
                    dataBlock.Variables.Remove(variable);
                }

                // Auto-save to database
                try
                {
                    database.SaveDataBlock(dataBlock);
                }
                catch (Exception dbEx)
                {
                    Report($"Warning: Failed to save changes to database: {dbEx.Message}", dbEx);
                }

                Report($"Variable '{variableName}' deleted from DB{dbNumber}");
                return true;
            }
            catch (Exception ex)
            {
                Report($"Error deleting variable: {ex.Message}", ex);
                return false;
            }
        }

        // Advanced DataBlock Management
        public bool UpdateDataBlock(int dbNumber, string newName, int newSize, string newComment)
        {
            try
            {
                var dataBlock = GetDataBlock(dbNumber);
                if (dataBlock == null)
                {
                    Report($"Data Block DB{dbNumber} does not exist");
                    return false;
                }

                // Check if any variables would exceed new size
                int maxOffset = 0;
                foreach (var variable in dataBlock.Variables)
                {
                    int endOffset = variable.Offset + variable.GetSize();
                    if (endOffset > maxOffset)
                        maxOffset = endOffset;
                }

                if (maxOffset > newSize)
                {
                    Report($"Cannot resize DB{dbNumber}: Variables extend beyond new size {newSize}");
                    return false;
                }

                // Update properties
                string oldName = dataBlock.Name;
                dataBlock.Name = newName;
                dataBlock.Comment = newComment;

                // Handle size change
                if (dataBlock.Size != newSize)
                {
                    // Need to re-register with server if running
                    bool wasRegistered = dataBlock.IsRegistered;
                    int result = 0;

                    // The simulation must not write while the memory is being swapped
                    lock (syncRoot)
                    {
                        if (wasRegistered)
                        {
                            // Unregister old
                            server.UnregisterArea(S7Server.srvAreaDB, dbNumber);
                        }

                        // Update size and data array
                        dataBlock.Size = newSize;
                        byte[] oldData = dataBlock.Data;
                        dataBlock.Data = new byte[newSize];

                        // Copy existing data
                        int copyLength = Math.Min(oldData.Length, newSize);
                        Array.Copy(oldData, dataBlock.Data, copyLength);

                        // Re-register if it was registered
                        if (wasRegistered)
                        {
                            byte[] dataArray = dataBlock.Data;
                            result = server.RegisterArea(S7Server.srvAreaDB, dbNumber, ref dataArray, dataBlock.Data.Length);
                            dataBlock.IsRegistered = (result == 0);
                        }
                    }

                    if (result != 0)
                    {
                        Report($"Warning: Failed to re-register DB{dbNumber} after resize: {server.ErrorText(result)}");
                    }
                }

                // Auto-save to database
                try
                {
                    database.SaveDataBlock(dataBlock);
                }
                catch (Exception dbEx)
                {
                    Report($"Warning: Failed to save updated data block to database: {dbEx.Message}", dbEx);
                }

                Report($"Data Block DB{dbNumber} updated successfully");
                return true;
            }
            catch (Exception ex)
            {
                Report($"Error updating data block: {ex.Message}", ex);
                return false;
            }
        }

        public bool CopyDataBlock(int sourceDbNumber, int targetDbNumber, string newName = "")
        {
            try
            {
                var sourceBlock = GetDataBlock(sourceDbNumber);
                if (sourceBlock == null)
                {
                    Report($"Source Data Block DB{sourceDbNumber} does not exist");
                    return false;
                }

                if (dataBlocks.ContainsKey(targetDbNumber))
                {
                    Report($"Target Data Block DB{targetDbNumber} already exists");
                    return false;
                }

                // Create copy
                var targetBlock = new PLCDataBlock(targetDbNumber, sourceBlock.Size)
                {
                    Name = string.IsNullOrEmpty(newName) ? $"{sourceBlock.Name}_Copy" : newName,
                    Comment = $"Copy of DB{sourceDbNumber} - {sourceBlock.Comment}",
                    IsRegistered = false
                };

                // Copy data
                Array.Copy(sourceBlock.Data, targetBlock.Data, sourceBlock.Size);

                // Copy variables
                foreach (var sourceVar in sourceBlock.Variables)
                {
                    var targetVar = new PLCVariable
                    {
                        Name = sourceVar.Name,
                        DataType = sourceVar.DataType,
                        Offset = sourceVar.Offset,
                        BitOffset = sourceVar.BitOffset,
                        Value = sourceVar.Value,
                        Comment = sourceVar.Comment,
                        Simulation = sourceVar.Simulation.Clone()
                    };
                    targetVar.Simulation.Resume(DateTime.UtcNow);
                    targetBlock.Variables.Add(targetVar);
                }
                targetBlock.SimulationEnabled = sourceBlock.SimulationEnabled;

                // Add to collection
                lock (syncRoot)
                {
                    dataBlocks[targetDbNumber] = targetBlock;
                }

                // Register with server if running
                if (isRunning)
                {
                    byte[] dataArray = targetBlock.Data;
                    int result = server.RegisterArea(S7Server.srvAreaDB, targetDbNumber, ref dataArray, targetBlock.Data.Length);
                    
                    if (result == 0)
                    {
                        targetBlock.IsRegistered = true;
                        Report($"Data Block DB{targetDbNumber} registered with server");
                    }
                    else
                    {
                        Report($"Warning: Failed to register copied DB{targetDbNumber}: {server.ErrorText(result)}");
                    }
                }

                // Auto-save to database
                try
                {
                    database.SaveDataBlock(targetBlock);
                }
                catch (Exception dbEx)
                {
                    Report($"Warning: Failed to save copied data block to database: {dbEx.Message}", dbEx);
                }

                Report($"Data Block DB{sourceDbNumber} copied to DB{targetDbNumber} successfully");
                return true;
            }
            catch (Exception ex)
            {
                Report($"Error copying data block: {ex.Message}", ex);
                return false;
            }
        }

        private object GetDefaultValueForDataType(string dataType)
        {
            return dataType switch
            {
                "BOOL" => false,
                "BYTE" => (byte)0,
                "WORD" => (ushort)0,
                "DWORD" => (uint)0,
                "INT" => (short)0,
                "DINT" => 0,
                "REAL" => 0.0f,
                "STRING" => "",
                _ => false
            };
        }

        /// <summary>
        /// Called by snap7 on its own native threads (listener and client workers).
        /// It must never throw — an exception here terminates the process — and never block:
        /// waiting for the UI here deadlocks server.Stop(), which waits for these threads.
        /// </summary>
        private void OnServerEvent(IntPtr usrPtr, ref Snap7.S7Server.USrvEvent serverEvent, int size)
        {
            try
            {
                // Per-request (Debug) events only arrive when Debug logging enabled them (see EventMask).
                var (level, text) = DescribeServerEvent(serverEvent);
                serverLog.Log(level, "{ServerEvent}", text);
                if (level > LogLevel.Debug)
                    RaiseStatusChanged(text, level);
            }
            catch (Exception ex)
            {
                try { serverLog.LogError(ex, "Error while handling a server event"); } catch { }
            }
        }

        private static (LogLevel Level, string Text) DescribeServerEvent(Snap7.S7Server.USrvEvent e)
        {
            string address = FormatAddress(e.EvtSender);
            uint code = e.EvtCode;

            if (code == S7Server.evcServerStarted)
                return (LogLevel.Information, address == "0.0.0.0" ? "Server started" : $"Server started on {address}");
            if (code == S7Server.evcServerStopped)
                return (LogLevel.Information, "Server stopped");
            if (code == S7Server.evcListenerCannotStart)
                return (LogLevel.Error, $"Server could not start listening (code {e.EvtRetCode}) - is the port in use?");
            if (code == S7Server.evcClientAdded)
                return (LogLevel.Information, $"Client {address} connected");
            if (code == S7Server.evcClientDisconnected)
                return (LogLevel.Information, $"Client {address} disconnected");
            if (code == S7Server.evcClientRejected)
                return (LogLevel.Warning, $"Client {address} rejected by the server");
            if (code == S7Server.evcClientNoRoom)
                return (LogLevel.Warning, $"Client {address} rejected: no free connection slot");
            if (code == S7Server.evcClientException)
                return (LogLevel.Warning, $"Client {address}: connection error");
            if (code == S7Server.evcClientTerminated)
                return (LogLevel.Warning, $"Client {address}: connection terminated by the server");
            if (code == S7Server.evcClientsDropped)
                return (LogLevel.Warning, "Clients dropped by the server");

            return (LogLevel.Debug,
                $"Server event 0x{code:X8} from {address} (ret {e.EvtRetCode}, params {e.EvtParam1}, {e.EvtParam2}, {e.EvtParam3}, {e.EvtParam4})");
        }

        /// <summary>snap7 reports addresses as the raw IPv4 value (network byte order in memory).</summary>
        private static string FormatAddress(int sender)
        {
            try
            {
                return new IPAddress(unchecked((uint)sender)).ToString();
            }
            catch
            {
                return sender.ToString();
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;

            // Order matters: stop producers, save, stop the server, unregister areas (StopPLC),
            // and only then destroy the native server.
            if (isRunning)
                StopPLC();
            simulation.Dispose();
            StopAutosave();

            // Save configuration before disposing
            SaveConfiguration();
            database?.Dispose();

            if (!isRunning)
            {
                try
                {
                    server.Dispose(); // stops snap7's threads, then unpins the area buffers
                }
                catch (Exception ex)
                {
                    log.LogWarning(ex, "Could not destroy the native S7 server");
                }
            }
            else
            {
                // It did not stop in time; destroying it now could block too. The process is exiting anyway.
                log.LogWarning("Skipping native S7 server teardown because it did not stop");
            }

            // The callback must stay alive until the native server is gone.
            GC.KeepAlive(serverEventCallback);
        }
    }

    /// <summary>A status message with its level, for the UI log (F014).</summary>
    public sealed record StatusReport(string Message, LogLevel Level)
    {
        /// <summary>When the message was raised (kept for messages shown later, F015).</summary>
        public DateTime Time { get; init; } = DateTime.Now;
    }

    public class PLCEventArgs : EventArgs
    {
        public string EventType { get; set; } = "";
        public string Message { get; set; } = "";
        public DateTime Timestamp { get; set; } = DateTime.Now;
    }

    public class ServerStatusInfo
    {
        public int ServerStatus { get; set; }
        public int CpuStatus { get; set; }
        public int ClientsCount { get; set; }
        public bool IsRunning { get; set; }
        public int DataBlockCount { get; set; }
    }
}