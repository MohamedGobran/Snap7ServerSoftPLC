using System;
using System.Globalization;

namespace SnapServerSoftPLC
{
    /// <summary>What one variable gets from Set Value (F013).</summary>
    /// <param name="Value">The value in the variable's .NET type (bool, byte, ushort, uint, short, int, float, string).</param>
    /// <param name="Raw">The same value as a number, used to reposition the simulation.</param>
    /// <param name="Note">Set when the value had to be adjusted, e.g. to the waveform's range.</param>
    public readonly record struct ResolvedValue(object Value, double Raw, string? Note);

    /// <summary>
    /// Works out the value a variable gets when it is reset to its start value or set to a typed value.
    /// Shared by the Set Value dialog (preview and validation) and PLCManager (apply), so both agree.
    /// </summary>
    public static class VariableValueResolver
    {
        /// <param name="typedText">null for "start value"; otherwise the text the user typed.</param>
        public static bool TryResolve(PLCVariable variable, string? typedText, out ResolvedValue result, out string? error)
        {
            result = default;
            error = null;
            var simulation = variable.Simulation;
            bool simulated = simulation.IsActive && SimulationTypes.IsSupported(variable.DataType);

            if (typedText == null)
            {
                object start = simulated
                    ? SimulationTypes.FromDouble(variable.DataType, simulation.StartValue())
                    : DefaultFor(variable.DataType);
                result = new ResolvedValue(start, SimulationTypes.ToDouble(start), null);
                return true;
            }

            if (!TryParse(variable.DataType, typedText, out object parsed, out error))
                return false;

            if (simulated && VariableSimulation.IsWaveform(simulation.Mode))
            {
                // A waveform can only show values on its curve: use the nearest one it takes.
                double requested = SimulationTypes.ToDouble(parsed);
                double raw = simulation.ValueAtPhase(simulation.PhaseFor(requested));
                object value = SimulationTypes.FromDouble(variable.DataType, raw);

                string? note = null;
                if (Math.Abs(SimulationTypes.ToDouble(value) - requested) > 1e-6)
                {
                    string lo = Format(Math.Min(simulation.Min, simulation.Max));
                    string hi = Format(Math.Max(simulation.Min, simulation.Max));
                    string takes = simulation.Mode == SimulationMode.Square ? $"{lo} or {hi}" : $"values between {lo} and {hi}";
                    note = $"becomes {Format(value)} (the {simulation.Mode.ToString().ToLowerInvariant()} wave only takes {takes})";
                }
                result = new ResolvedValue(value, raw, note);
                return true;
            }

            result = new ResolvedValue(parsed, SimulationTypes.ToDouble(parsed), null);
            return true;
        }

        /// <summary>Parses text for a data type, with the same rules as the old Update Value dialog.</summary>
        public static bool TryParse(string dataType, string text, out object value, out string? error)
        {
            value = false;
            error = null;
            string s = text.Trim();

            switch (dataType)
            {
                case "BOOL":
                    switch (s.ToUpperInvariant())
                    {
                        case "TRUE": case "1": case "ON": value = true; return true;
                        case "FALSE": case "0": case "OFF": value = false; return true;
                    }
                    break;
                case "BYTE":
                    if (byte.TryParse(s, out byte b)) { value = b; return true; }
                    break;
                case "WORD":
                    if (ushort.TryParse(s, out ushort w)) { value = w; return true; }
                    break;
                case "DWORD":
                    if (uint.TryParse(s, out uint dw)) { value = dw; return true; }
                    break;
                case "INT":
                    if (short.TryParse(s, out short i)) { value = i; return true; }
                    break;
                case "DINT":
                    if (int.TryParse(s, out int di)) { value = di; return true; }
                    break;
                case "REAL":
                    if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float r)
                        && !float.IsNaN(r) && !float.IsInfinity(r))
                    {
                        value = r;
                        return true;
                    }
                    break;
                default: // STRING and anything text-like
                    value = text;
                    return true;
            }

            error = $"'{s}' is not a valid {dataType} ({Hint(dataType)})";
            return false;
        }

        public static object DefaultFor(string dataType) => dataType switch
        {
            "BOOL" => false,
            "BYTE" => (byte)0,
            "WORD" => (ushort)0,
            "DWORD" => (uint)0,
            "INT" => (short)0,
            "DINT" => 0,
            "REAL" => 0f,
            _ => ""
        };

        /// <summary>Display form used in previews and messages.</summary>
        public static string Format(object? value) => value switch
        {
            bool b => b ? "TRUE" : "FALSE",
            float f => f.ToString("G7", CultureInfo.InvariantCulture),
            double d => d.ToString("G7", CultureInfo.InvariantCulture),
            null => "",
            _ => value.ToString() ?? ""
        };

        private static string Hint(string dataType) => dataType switch
        {
            "BOOL" => "TRUE/FALSE or 1/0",
            "BYTE" => "0 to 255",
            "WORD" => "0 to 65535",
            "DWORD" => "0 to 4294967295",
            "INT" => "-32768 to 32767",
            "DINT" => "-2147483648 to 2147483647",
            "REAL" => "a number, with '.' as decimal separator",
            _ => "text"
        };
    }
}
