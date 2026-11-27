using System.Globalization;

namespace SnapServerSoftPLC.UI
{
    /// <summary>How variables appear in the Variables list (F014 D4).</summary>
    internal static class ValueFormatter
    {
        /// <summary>REAL with 2 to 4 decimals, BOOL as TRUE/FALSE, everything else as is.</summary>
        public static string Value(PLCVariable variable) => variable.Value switch
        {
            null => "",
            bool b => b ? "TRUE" : "FALSE",
            float f => f.ToString("0.00##", CultureInfo.InvariantCulture),
            double d => d.ToString("0.00##", CultureInfo.InvariantCulture),
            var other => other.ToString() ?? ""
        };

        /// <summary>S7 address: DBX8.0 (bit), DBB (byte/string), DBW (word/int), DBD (dword/dint/real).</summary>
        public static string Address(PLCVariable variable) => variable.DataType switch
        {
            "BOOL" => $"DBX{variable.Offset}.{variable.BitOffset}",
            "BYTE" or "STRING" => $"DBB{variable.Offset}",
            "WORD" or "INT" => $"DBW{variable.Offset}",
            "DWORD" or "DINT" or "REAL" => $"DBD{variable.Offset}",
            _ => variable.Offset.ToString(CultureInfo.InvariantCulture)
        };
    }
}
