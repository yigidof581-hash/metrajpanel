// ocERP portu: modules/bim_hub/rule_operators.py (saf kısım)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Birim-farkında ölçü ayrıştırma + karşılaştırma: "3 m" > "2500 mm", "12 m2" == "12 m²".
// Farklı tür (uzunluk vs kütle) karşılaştırılmaz → null. Değerler decimal.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Bir sayı + yazıldığı birim (birim yoksa "").</summary>
    public readonly struct Measure
    {
        public readonly decimal Value;
        public readonly string Unit;
        public Measure(decimal value, string unit) { Value = value; Unit = unit ?? ""; }
    }

    /// <summary>Birim-farkında ölçü karşılaştırma (rule_operators.py portu).</summary>
    public static class OcOlcuKarsilastir
    {
        // Birim -> (tür, baz birime çarpan). Baz: metre, m², m³, kg.
        private static readonly Dictionary<string, (string kind, decimal factor)> Units = new Dictionary<string, (string, decimal)>(StringComparer.Ordinal)
        {
            ["mm"]=("length",0.001m), ["cm"]=("length",0.01m), ["dm"]=("length",0.1m),
            ["m"]=("length",1.0m), ["km"]=("length",1000.0m),
            ["in"]=("length",0.0254m), ["ft"]=("length",0.3048m), ["yd"]=("length",0.9144m),
            ["mm2"]=("area",1e-6m), ["cm2"]=("area",1e-4m), ["dm2"]=("area",0.01m),
            ["m2"]=("area",1.0m), ["ha"]=("area",10000.0m),
            ["in2"]=("area",0.00064516m), ["ft2"]=("area",0.09290304m), ["sf"]=("area",0.09290304m),
            ["yd2"]=("area",0.83612736m),
            ["mm3"]=("volume",1e-9m), ["cm3"]=("volume",1e-6m), ["dm3"]=("volume",0.001m),
            ["l"]=("volume",0.001m), ["m3"]=("volume",1.0m),
            ["ft3"]=("volume",0.028316846592m), ["cf"]=("volume",0.028316846592m),
            ["yd3"]=("volume",0.764554857984m),
            ["g"]=("mass",0.001m), ["kg"]=("mass",1.0m), ["t"]=("mass",1000.0m), ["lb"]=("mass",0.45359237m),
        };

        private static readonly Regex NumberRe = new Regex(
            @"^\s*([+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:[eE][+-]?[0-9]+)?)\s*(.*?)\s*$",
            RegexOptions.Singleline | RegexOptions.Compiled);

        /// <summary>Birimin kanonik yazımı: küçük harf, üst simge rakama, boşluk at.</summary>
        public static string FoldUnit(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            return raw.Replace("²", "2").Replace("³", "3").Replace(" ", "").ToLowerInvariant();
        }

        /// <summary>Sayı + isteğe bağlı birim oku; başka bir şeyse null. Virgüllü ondalık (1,500) okunmaz.</summary>
        public static Measure? ParseMeasure(object raw)
        {
            if (raw == null || raw is bool) return null;
            if (raw is decimal d) return IsFinite(d) ? new Measure(d, "") : (Measure?)null;
            if (raw is int i) return new Measure(i, "");
            if (raw is long l) return new Measure(l, "");
            if (raw is double db) return IsFinite(db) ? new Measure((decimal)db, "") : (Measure?)null;
            if (raw is string s)
            {
                var m = NumberRe.Match(s);
                if (!m.Success) return null;
                if (!decimal.TryParse(m.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var val))
                    return null;
                var unit = FoldUnit(m.Groups[2].Value);
                if (unit.Length > 0 && !Units.ContainsKey(unit)) return null;
                return new Measure(val, unit);
            }
            return null;
        }

        /// <summary>-1/0/1 (actual vs expected); karşılaştırılamazsa null.</summary>
        public static int? CompareMeasures(Measure actual, Measure expected)
        {
            decimal a = actual.Value, e = expected.Value;
            if (actual.Unit.Length > 0 && expected.Unit.Length > 0 && actual.Unit != expected.Unit)
            {
                if (!Units.TryGetValue(actual.Unit, out var ua) || !Units.TryGetValue(expected.Unit, out var ue))
                    return null;
                if (ua.kind != ue.kind) return null;
                a *= ua.factor; e *= ue.factor;
            }
            if (IsClose(a, e)) return 0;
            return a < e ? -1 : 1;
        }

        private static bool IsClose(decimal a, decimal e)
        {
            // source: rel_tol=1e-9, abs_tol=1e-12
            decimal diff = Math.Abs(a - e);
            decimal scale = Math.Max(Math.Abs(a), Math.Abs(e));
            return diff <= 1e-12m || (scale > 0 && diff / scale <= 1e-9m);
        }

        private static bool IsFinite(decimal v) => true; // decimal her zaman sonlu
        private static bool IsFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        // ── Koşul operatörleri ───────────────────────────────────────────
        public const string OpEquals = "equals";
        public const string OpNotEquals = "not_equals";
        public const string OpContains = "contains";
        public const string OpNotContains = "not_contains";
        public const string OpGt = "gt";
        public const string OpGte = "gte";
        public const string OpLt = "lt";
        public const string OpLte = "lte";
        public const string OpIsEmpty = "is_empty";
        public const string OpIsNotEmpty = "is_not_empty";

        private static readonly HashSet<string> EmptyText = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "", "none", "null", "n/a" };

        /// <summary>actual, "op value" koşulunu sağlıyor mu? equals = çıplak eşitlik (wildcard) prediketi.</summary>
        public static bool ConditionMatches(object actual, string op, object value, Func<object, object, bool> equals)
        {
            switch (op)
            {
                case OpIsEmpty: return IsEmptyValue(actual);
                case OpIsNotEmpty: return !IsEmptyValue(actual);
                case OpEquals: return actual != null && equals != null && equals(actual, value);
                case OpNotEquals: return actual == null || equals == null || !equals(actual, value);
                case OpContains: return Contains(actual, Convert.ToString(value, CultureInfo.InvariantCulture));
                case OpNotContains: return !Contains(actual, Convert.ToString(value, CultureInfo.InvariantCulture));
                case OpGt:
                case OpGte:
                case OpLt:
                case OpLte:
                    return Numeric(actual, op, value);
                default: return false;
            }
        }

        private static bool IsEmptyValue(object actual)
        {
            if (actual == null) return true;
            if (actual is string s) return EmptyText.Contains(s.Trim());
            if (actual is System.Collections.IDictionary dict)
            {
                foreach (System.Collections.DictionaryEntry kv in dict)
                    if (!IsEmptyValue(kv.Value)) return false;
                return true;
            }
            if (actual is System.Collections.IEnumerable en && !(actual is string))
            {
                foreach (var item in en) if (!IsEmptyValue(item)) return false;
                return true;
            }
            return false;
        }

        private static bool Contains(object actual, string needle)
        {
            if (IsEmptyValue(actual)) return false;
            if (actual is System.Collections.IDictionary dict)
            {
                foreach (System.Collections.DictionaryEntry kv in dict)
                    if (Contains(kv.Value, needle)) return true;
                return false;
            }
            if (actual is System.Collections.IEnumerable en && !(actual is string))
            {
                foreach (var item in en) if (Contains(item, needle)) return true;
                return false;
            }
            return AsText(actual).IndexOf(needle.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string AsText(object value)
        {
            if (value is bool b) return b ? "true" : "false";
            if (value is double db && db == Math.Truncate(db) && Math.Abs(db) < 1e21) return ((long)db).ToString(CultureInfo.InvariantCulture);
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        }

        private static bool Numeric(object actual, string op, object expected)
        {
            var want = ParseMeasure(expected);
            if (want == null) return false;
            var values = actual as System.Collections.IEnumerable;
            if (actual is string || actual == null || values == null) values = new object[] { actual };
            foreach (var item in values)
            {
                var have = ParseMeasure(item);
                if (have == null) continue;
                var order = CompareMeasures(have.Value, want.Value);
                if (order == null) continue;
                int o = order.Value;
                if ((op == OpGt && o > 0) || (op == OpGte && o >= 0) ||
                    (op == OpLt && o < 0) || (op == OpLte && o <= 0)) return true;
            }
            return false;
        }
    }
}