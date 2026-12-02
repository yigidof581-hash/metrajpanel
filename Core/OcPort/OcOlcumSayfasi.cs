// ocERP portu: modules/measurement/model.py — build_line / build_sheet yardimcilari
// Model siniflari OcOlum.cs icinde; burada sozlukten satir/sayfa olusturma eksigini tamamlar.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace MetrajPanel.Core.OcPort
{
    public static class OcOlcumSayfasi
    {
        /// <summary>Sozlukten olcum satiri olusturur; strict false ise hata satira yazilir.</summary>
        public static MeasurementLine BuildLine(Dictionary<string, object> raw, bool strict = true)
        {
            if (raw == null) throw new ArgumentNullException(nameof(raw));
            var line = new MeasurementLine
            {
                Description = GetString(raw, "description"),
                Formula = GetString(raw, "formula"),
                Variables = GetVariables(raw),
                Factor = ToDec(GetValue(raw, "factor"), 1m),
                Sign = GetString(raw, "sign") == "-" ? "-" : "+",
                Ref = GetString(raw, "ref"),
                Unit = GetString(raw, "unit"),
                Nos = ToNullableDec(GetValue(raw, "nos")),
                Length = ToNullableDec(GetValue(raw, "length")),
                Breadth = ToNullableDec(GetValue(raw, "breadth")),
                Depth = ToNullableDec(GetValue(raw, "depth"))
            };

            try
            {
                if (!line.HasDimensions)
                    OcFormul.SafeEval(line.Formula, line.Variables);
            }
            catch (MeasurementError ex)
            {
                if (strict) throw;
                line.Error = ex.Message;
            }
            return line;
        }

        public static MeasurementSheet BuildSheet(
            string itemRef,
            string description,
            string unit,
            IEnumerable<MeasurementLine> lines,
            bool strict = true,
            object rowDecimals = null)
        {
            return MeasurementSheet.Build(
                itemRef,
                description,
                unit,
                lines,
                strict,
                MeasurementSheet.RowDecimalsOrNone(rowDecimals));
        }

        private static object GetValue(Dictionary<string, object> raw, string key)
            => raw.TryGetValue(key, out var value) ? value : null;

        private static string GetString(Dictionary<string, object> raw, string key)
            => Convert.ToString(GetValue(raw, key), CultureInfo.InvariantCulture)?.Trim() ?? "";

        private static Dictionary<string, object> GetVariables(Dictionary<string, object> raw)
        {
            var value = GetValue(raw, "variables");
            return value as Dictionary<string, object>
                ?? new Dictionary<string, object>();
        }

        private static decimal ToDec(object value, decimal fallback)
        {
            if (value == null) return fallback;
            if (value is string s && string.IsNullOrWhiteSpace(s)) return fallback;
            try { return Convert.ToDecimal(value, CultureInfo.InvariantCulture); }
            catch { return fallback; }
        }

        private static decimal? ToNullableDec(object value)
        {
            if (value == null) return null;
            if (value is string s && string.IsNullOrWhiteSpace(s)) return null;
            try { return Convert.ToDecimal(value, CultureInfo.InvariantCulture); }
            catch { return null; }
        }
    }
}
