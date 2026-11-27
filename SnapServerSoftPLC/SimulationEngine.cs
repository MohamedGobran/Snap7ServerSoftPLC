using Snap7;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Timer = System.Threading.Timer;

namespace SnapServerSoftPLC
{
    /// <summary>
    /// Background loop that writes simulated values (counters, random values, waveforms)
    /// straight into the data block memory registered with the S7 server, so connected
    /// clients read live-looking process values.
    /// </summary>
    /// <remarks>
    /// Every tick runs under the PLCManager's sync lock, so data blocks and variables are
    /// never added, removed or resized mid-update. The tick never raises events while it
    /// holds the lock, because event handlers marshal synchronously to the UI thread.
    /// </remarks>
    internal sealed class SimulationEngine : IDisposable
    {
        private const int TickMs = 50;

        private readonly object syncRoot;
        private readonly Func<IEnumerable<PLCDataBlock>> getDataBlocks;
        private readonly S7Server server;
        private Timer? timer;
        private volatile bool running;
        private string? lastError;

        public event EventHandler<string>? Error;

        public bool IsRunning => running;

        public SimulationEngine(object syncRoot, Func<IEnumerable<PLCDataBlock>> getDataBlocks, S7Server server)
        {
            this.syncRoot = syncRoot;
            this.getDataBlocks = getDataBlocks;
            this.server = server;
        }

        /// <summary>Number of variables that will be simulated (configured, in a block whose simulation is on).</summary>
        public int CountSimulatedVariables()
        {
            lock (syncRoot)
            {
                return getDataBlocks()
                    .Where(b => b.SimulationEnabled)
                    .SelectMany(b => b.Variables)
                    .Count(v => v.Simulation.IsActive);
            }
        }

        public void Start()
        {
            if (running) return;

            lock (syncRoot)
            {
                // Continue from the saved values and waveform positions instead of starting over
                var now = DateTime.UtcNow;
                foreach (var variable in getDataBlocks().SelectMany(b => b.Variables))
                    variable.Simulation.Resume(now);
            }

            lastError = null;
            running = true;

            // Store the timer before its first tick can run: each tick re-arms the stored timer.
            var t = new Timer(Tick, null, Timeout.Infinite, Timeout.Infinite);
            timer = t;
            t.Change(0, Timeout.Infinite);
        }

        public void Stop()
        {
            running = false;
            Interlocked.Exchange(ref timer, null)?.Dispose();

            // Wait for a tick that is already writing to release the data block memory.
            lock (syncRoot) { }
        }

        private void Tick(object? state)
        {
            if (!running) return;

            string? error = null;
            try
            {
                lock (syncRoot)
                {
                    if (running)
                        error = UpdateDueVariables(DateTime.UtcNow);
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
            finally
            {
                var t = timer;
                if (running && t != null)
                {
                    try { t.Change(TickMs, Timeout.Infinite); }
                    catch (ObjectDisposedException) { /* stopped meanwhile */ }
                }
            }

            ReportError(error);
        }

        private string? UpdateDueVariables(DateTime nowUtc)
        {
            string? firstError = null;

            foreach (var block in getDataBlocks())
            {
                if (!block.SimulationEnabled)
                    continue;

                bool areaLocked = false;
                try
                {
                    foreach (var variable in block.Variables)
                    {
                        var sim = variable.Simulation;
                        if (!sim.IsActive || nowUtc < sim.NextUpdateUtc || !SimulationTypes.IsSupported(variable.DataType))
                            continue;

                        // Lock the area so a client never reads a half-written multi-byte value.
                        if (!areaLocked && block.IsRegistered)
                        {
                            server.LockArea(S7Server.srvAreaDB, block.Number);
                            areaLocked = true;
                        }

                        try
                        {
                            double current = SimulationTypes.ToDouble(block.ReadVariableValue(variable));
                            double next = sim.ComputeNext(current, nowUtc, SimulationTypes.IsInteger(variable.DataType), Random.Shared);
                            block.SetVariableValue(variable, SimulationTypes.FromDouble(variable.DataType, next));
                        }
                        catch (Exception ex)
                        {
                            firstError ??= $"DB{block.Number}.{variable.Name}: {ex.Message}";
                        }

                        sim.ScheduleNext(nowUtc);
                    }
                }
                finally
                {
                    if (areaLocked)
                        server.UnlockArea(S7Server.srvAreaDB, block.Number);
                }
            }

            return firstError;
        }

        /// <summary>Reports an error once, not on every tick while it persists.</summary>
        private void ReportError(string? error)
        {
            if (error == lastError) return;
            lastError = error;
            if (error == null) return;

            try
            {
                Error?.Invoke(this, $"Simulation error: {error}");
            }
            catch
            {
                // The UI may be closing; never let a handler crash the timer thread.
            }
        }

        public void Dispose() => Stop();
    }
}
