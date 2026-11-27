using System;
using System.Globalization;
using System.Linq;

namespace SnapServerSoftPLC
{
    /// <summary>
    /// How a simulated variable gets its value while the PLC is running.
    /// </summary>
    public enum SimulationMode
    {
        /// <summary>Static value, only changed manually or by a client.</summary>
        None,
        /// <summary>Adds Step every interval and wraps around inside [Min, Max]. For BOOL: toggles.</summary>
        Counter,
        /// <summary>New uniformly distributed random value in [Min, Max] every interval.</summary>
        Random,
        /// <summary>Drifts by a random amount of at most ±Step every interval, kept inside [Min, Max].</summary>
        RandomWalk,
        /// <summary>Sine wave between Min and Max with the given period.</summary>
        Sine,
        /// <summary>Linear ramp Min→Max→Min over one period.</summary>
        Triangle,
        /// <summary>Linear ramp Min→Max, then jumps back to Min, once per period.</summary>
        Sawtooth,
        /// <summary>Max for the first half of the period, Min for the second half.</summary>
        Square
    }

    /// <summary>
    /// Simulation settings for one variable. The values are persisted with the variable;
    /// the runtime fields (start time, next update) are not.
    /// </summary>
    public class VariableSimulation
    {
        public const int MinIntervalMs = 50;

        public SimulationMode Mode { get; set; } = SimulationMode.None;
        public double Min { get; set; } = 0;
        public double Max { get; set; } = 100;

        /// <summary>Counter: increment per update (negative counts down). Random walk: largest change per update.</summary>
        public double Step { get; set; } = 1;

        /// <summary>How often a new value is written to the data block, in milliseconds.</summary>
        public int IntervalMs { get; set; } = 1000;

        /// <summary>Waveform period in seconds (Sine, Triangle, Sawtooth, Square).</summary>
        public double PeriodSec { get; set; } = 10;

        /// <summary>
        /// Position in the waveform cycle (0..1). Updated on every waveform sample and saved,
        /// so waveforms resume where they left off after a PLC stop or an application restart.
        /// </summary>
        public double Phase { get; set; }

        public bool IsActive => Mode != SimulationMode.None;

        internal DateTime StartUtc { get; private set; }
        internal DateTime NextUpdateUtc { get; private set; }

        /// <summary>
        /// Settings given to variables that have none when a whole data block is simulated.
        /// </summary>
        public static VariableSimulation DefaultFor(string dataType)
        {
            var sim = dataType switch
            {
                "BOOL" => new VariableSimulation { Mode = SimulationMode.Counter, IntervalMs = 1000 },
                "REAL" => new VariableSimulation { Mode = SimulationMode.RandomWalk, Min = 0, Max = 100, Step = 1, IntervalMs = 500 },
                _ when SimulationTypes.IsSupported(dataType) =>
                    new VariableSimulation { Mode = SimulationMode.Counter, Min = 0, Max = 100, Step = 1, IntervalMs = 1000 },
                _ => new VariableSimulation()
            };
            sim.NormalizeFor(dataType);
            return sim;
        }

        public static bool UsesStep(SimulationMode mode) =>
            mode is SimulationMode.Counter or SimulationMode.RandomWalk;

        public static bool UsesPeriod(SimulationMode mode) =>
            mode is SimulationMode.Sine or SimulationMode.Triangle or SimulationMode.Sawtooth or SimulationMode.Square;

        public VariableSimulation Clone() => new VariableSimulation
        {
            Mode = Mode,
            Min = Min,
            Max = Max,
            Step = Step,
            IntervalMs = IntervalMs,
            PeriodSec = PeriodSec,
            Phase = Phase
        };

        /// <summary>
        /// Makes the settings valid for the given data type: drops modes the type cannot use
        /// and pins BOOL to the 0/1 range.
        /// </summary>
        public void NormalizeFor(string dataType)
        {
            if (!SimulationTypes.ModesFor(dataType).Contains(Mode))
                Mode = SimulationMode.None;

            if (dataType == "BOOL")
            {
                Min = 0;
                Max = 1;
                Step = 1;
            }

            if (IntervalMs < MinIntervalMs)
                IntervalMs = MinIntervalMs;
            if (PeriodSec <= 0)
                PeriodSec = 10;
            if (!double.IsFinite(Phase) || Phase < 0 || Phase >= 1)
                Phase = 0;
        }

        /// <summary>Starts the waveform from the beginning of its cycle (new settings).</summary>
        internal void Reset(DateTime nowUtc)
        {
            Phase = 0;
            Resume(nowUtc);
        }

        /// <summary>
        /// Continues from the saved <see cref="Phase"/> and makes the next update due immediately.
        /// </summary>
        internal void Resume(DateTime nowUtc)
        {
            double period = Math.Max(PeriodSec, 0.001);
            StartUtc = nowUtc.AddSeconds(-Phase * period);
            NextUpdateUtc = nowUtc;
        }

        /// <summary>Schedules the next update one interval later, without bursting to catch up after a stall.</summary>
        internal void ScheduleNext(DateTime nowUtc)
        {
            int interval = Math.Max(IntervalMs, MinIntervalMs);
            NextUpdateUtc = NextUpdateUtc.AddMilliseconds(interval);
            if (NextUpdateUtc <= nowUtc)
                NextUpdateUtc = nowUtc.AddMilliseconds(interval);
        }

        public static bool IsWaveform(SimulationMode mode) =>
            mode is SimulationMode.Sine or SimulationMode.Triangle or SimulationMode.Sawtooth or SimulationMode.Square;

        /// <summary>
        /// The value a reset to "start" gives (F013): where this simulation begins.
        /// Counters start at the end they count from; waveforms at the start of their cycle.
        /// </summary>
        public double StartValue()
        {
            double min = Math.Min(Min, Max);
            double max = Math.Max(Min, Max);
            return Mode switch
            {
                SimulationMode.Counter => Step >= 0 ? min : max,
                SimulationMode.RandomWalk => min + (max - min) / 2,
                SimulationMode.Random => min,
                SimulationMode.Sine => min + (max - min) / 2,
                SimulationMode.Triangle => min,
                SimulationMode.Sawtooth => min,
                SimulationMode.Square => max,
                _ => 0
            };
        }

        /// <summary>
        /// The cycle position (0..1) at which this waveform produces <paramref name="value"/>, taking the
        /// rising part of the cycle. Values outside the range are clamped. Start values map to 0.
        /// </summary>
        public double PhaseFor(double value)
        {
            double min = Math.Min(Min, Max);
            double max = Math.Max(Min, Max);
            double range = max - min;
            if (range <= 0 || double.IsNaN(value))
                return 0;

            double r = Math.Clamp((value - min) / range, 0, 1);
            return Mode switch
            {
                SimulationMode.Sawtooth => Math.Min(r, 1 - 1e-9),
                SimulationMode.Triangle => r / 2,
                SimulationMode.Sine => NormalizePhase(Math.Asin(2 * r - 1) / (2 * Math.PI)),
                SimulationMode.Square => r >= 0.5 ? 0 : 0.5,
                _ => 0
            };
        }

        /// <summary>
        /// Continues the simulation from <paramref name="value"/> (F013): waveforms move to the matching
        /// point of their cycle; every mode holds the value for one interval before the next update.
        /// </summary>
        internal void RestartFrom(double value, DateTime nowUtc)
        {
            if (IsWaveform(Mode))
                Phase = PhaseFor(value);

            double period = Math.Max(PeriodSec, 0.001);
            StartUtc = nowUtc.AddSeconds(-Phase * period);
            NextUpdateUtc = nowUtc.AddMilliseconds(Math.Max(IntervalMs, MinIntervalMs));
        }

        /// <summary>The waveform's value at a cycle position (0..1). Used by the simulation tick and by resets.</summary>
        public double ValueAtPhase(double phase)
        {
            double min = Math.Min(Min, Max);
            double max = Math.Max(Min, Max);
            double range = max - min;
            return Mode switch
            {
                SimulationMode.Sine => min + range * (0.5 + 0.5 * Math.Sin(2 * Math.PI * phase)),
                SimulationMode.Triangle => phase < 0.5
                    ? min + range * phase * 2
                    : max - range * (phase - 0.5) * 2,
                SimulationMode.Sawtooth => min + range * phase,
                _ => phase < 0.5 ? max : min
            };
        }

        private static double NormalizePhase(double phase)
        {
            phase %= 1;
            return phase < 0 ? phase + 1 : phase;
        }

        /// <summary>
        /// Computes the next raw value. <paramref name="current"/> is the value currently in the
        /// data block, so a client that writes the variable (e.g. resets a counter) is respected.
        /// Waveform modes also update <see cref="Phase"/>.
        /// </summary>
        public double ComputeNext(double current, DateTime nowUtc, bool integerType, Random random)
        {
            double min = Math.Min(Min, Max);
            double max = Math.Max(Min, Max);
            double range = max - min;

            if (double.IsNaN(current) || double.IsInfinity(current))
                current = min;

            switch (Mode)
            {
                case SimulationMode.Counter:
                {
                    double next = current + Step;
                    if (Step >= 0 && (next > max || next < min))
                        next = min;
                    else if (Step < 0 && (next < min || next > max))
                        next = max;
                    return next;
                }

                case SimulationMode.Random:
                    if (integerType)
                    {
                        double lo = Math.Ceiling(min);
                        double hi = Math.Floor(max);
                        if (hi < lo) return lo;
                        return Math.Min(hi, lo + Math.Floor(random.NextDouble() * (hi - lo + 1)));
                    }
                    return min + random.NextDouble() * range;

                case SimulationMode.RandomWalk:
                {
                    double next = current + (random.NextDouble() * 2 - 1) * Math.Abs(Step);
                    if (integerType) next = Math.Round(next);
                    return Math.Clamp(next, min, max);
                }

                case SimulationMode.Sine:
                case SimulationMode.Triangle:
                case SimulationMode.Sawtooth:
                case SimulationMode.Square:
                {
                    double period = Math.Max(PeriodSec, 0.001);
                    double t = (nowUtc - StartUtc).TotalSeconds;
                    double phase = (t % period) / period; // 0..1
                    if (phase < 0) phase += 1;
                    Phase = phase;

                    return ValueAtPhase(phase);
                }

                default:
                    return current;
            }
        }

        /// <summary>Short human-readable summary for the variables list.</summary>
        public string Describe(string dataType)
        {
            if (!IsActive) return "";

            string rate = $"every {IntervalMs} ms";
            string period = $"period {Fmt(PeriodSec)} s";

            if (dataType == "BOOL")
            {
                return Mode switch
                {
                    SimulationMode.Counter => $"Toggle {rate}",
                    SimulationMode.Random => $"Random on/off {rate}",
                    SimulationMode.Square => $"Square wave, {period}",
                    _ => DisplayName(Mode, dataType)
                };
            }

            string span = $"{Fmt(Min)}..{Fmt(Max)}";
            return Mode switch
            {
                SimulationMode.Counter => $"Counter {span} step {Fmt(Step)} {rate}",
                SimulationMode.Random => $"Random {span} {rate}",
                SimulationMode.RandomWalk => $"Random walk {span} ±{Fmt(Math.Abs(Step))} {rate}",
                SimulationMode.Sine => $"Sine {span}, {period}",
                SimulationMode.Triangle => $"Triangle {span}, {period}",
                SimulationMode.Sawtooth => $"Sawtooth {span}, {period}",
                SimulationMode.Square => $"Square {span}, {period}",
                _ => ""
            };
        }

        public static string DisplayName(SimulationMode mode, string dataType)
        {
            if (dataType == "BOOL" && mode == SimulationMode.Counter)
                return "Toggle (flip every interval)";

            return mode switch
            {
                SimulationMode.None => "None (static value)",
                SimulationMode.Counter => "Counter",
                SimulationMode.Random => "Random",
                SimulationMode.RandomWalk => "Random walk (drifting sensor)",
                SimulationMode.Sine => "Sine wave",
                SimulationMode.Triangle => "Triangle wave",
                SimulationMode.Sawtooth => "Sawtooth (ramp)",
                SimulationMode.Square => "Square wave",
                _ => mode.ToString()
            };
        }

        private static string Fmt(double value) => value.ToString("G6", CultureInfo.CurrentCulture);
    }

    /// <summary>
    /// Data type rules for simulation: which modes a type supports, its value range,
    /// and conversion between typed PLC values and doubles.
    /// </summary>
    public static class SimulationTypes
    {
        private static readonly SimulationMode[] AllModes = Enum.GetValues<SimulationMode>();

        private static readonly SimulationMode[] BoolModes =
        {
            SimulationMode.None, SimulationMode.Counter, SimulationMode.Random, SimulationMode.Square
        };

        private static readonly SimulationMode[] NoModes = { SimulationMode.None };

        public static bool IsSupported(string dataType) =>
            dataType is "BOOL" or "BYTE" or "WORD" or "DWORD" or "INT" or "DINT" or "REAL";

        public static bool IsInteger(string dataType) => dataType != "REAL";

        public static SimulationMode[] ModesFor(string dataType) =>
            dataType == "BOOL" ? BoolModes : IsSupported(dataType) ? AllModes : NoModes;

        public static (double Min, double Max) Range(string dataType) => dataType switch
        {
            "BOOL" => (0, 1),
            "BYTE" => (byte.MinValue, byte.MaxValue),
            "WORD" => (ushort.MinValue, ushort.MaxValue),
            "DWORD" => (uint.MinValue, uint.MaxValue),
            "INT" => (short.MinValue, short.MaxValue),
            "DINT" => (int.MinValue, int.MaxValue),
            "REAL" => (-float.MaxValue, float.MaxValue),
            _ => (0, 0)
        };

        public static double ToDouble(object? value)
        {
            try
            {
                return value switch
                {
                    null => 0,
                    bool b => b ? 1 : 0,
                    string => 0,
                    IConvertible c => c.ToDouble(CultureInfo.InvariantCulture),
                    _ => 0
                };
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>Converts a raw double to the variable's .NET type, clamped to the type's range.</summary>
        public static object FromDouble(string dataType, double value)
        {
            var (lo, hi) = Range(dataType);
            if (double.IsNaN(value)) value = lo;
            value = Math.Clamp(value, lo, hi);
            if (IsInteger(dataType))
                value = Math.Round(value, MidpointRounding.AwayFromZero);

            return dataType switch
            {
                "BOOL" => value >= 0.5,
                "BYTE" => (byte)value,
                "WORD" => (ushort)value,
                "DWORD" => (uint)value,
                "INT" => (short)value,
                "DINT" => (int)value,
                "REAL" => (float)value,
                _ => value
            };
        }
    }
}
