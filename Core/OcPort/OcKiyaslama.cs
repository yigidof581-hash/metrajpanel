// ocERP portu: modules/cost_benchmarks/bench_math.py (saf kısım)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Kıyaslama: projeyi tek bazlı normalize et (endeks×bölge×fx) + P10/P50/P90 bandı + outlier.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Her tutarın getirildiği tek baz.</summary>
    public sealed class KiyaslamaBaz
    {
        public DateTime BaseDate { get; set; }
        public string BaseRegion { get; set; } = "";
        public string ReportingCurrency { get; set; } = "EUR";
        public Dictionary<string, decimal> IndexPoints { get; set; } = new Dictionary<string, decimal>();
        public Dictionary<string, decimal> RegionFactors { get; set; } = new Dictionary<string, decimal>();
        public Dictionary<string, decimal> FxQuotes { get; set; } = new Dictionary<string, decimal>();
        public string FxBase { get; set; } = "EUR";
        public int StaleMonths { get; set; } = 12;
    }

    /// <summary>Bir tutar için çözülmüş çarpanlar.</summary>
    public sealed class KiyaslamaFaktorler
    {
        public decimal Temporal { get; set; }
        public decimal Location { get; set; }
        public decimal Fx { get; set; }
        public string IndexPeriodUsed { get; set; } = "";
        public bool Stale { get; set; }
        public bool MissingFx { get; set; }
        public decimal Combined => Temporal * Location * Fx;
    }

    /// <summary>P10/P50/P90 bandı.</summary>
    public sealed class KiyaslamaBand
    {
        public int Count { get; set; }
        public decimal? P10 { get; set; }
        public decimal? P50 { get; set; }
        public decimal? P90 { get; set; }
    }

    /// <summary>Kıyaslama (benchmark) saf mantık.</summary>
    public static class OcKiyaslama
    {
        public const decimal MoneyQ = 0.01m;
        public static readonly string[] FunctionalUnits = { "bed", "seat", "parking_space", "km", "dwelling", "pupil", "room" };
        public static readonly string[] Standards = { "din276", "nrm1", "masterformat", "uniformat" };

        public static decimal Money(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

        /// <summary>Sınıflandırma kodunun kıyaslama element grubu (DIN276/NRM1/MasterFormat/Uniformat).</summary>
        public static string ElementGroup(string standard, string code)
        {
            var raw = (code ?? "").Trim();
            if (raw.Length == 0) return "";
            var std = (standard ?? "").ToLowerInvariant();
            if (std.StartsWith("din"))
            {
                var digits = new string(raw.Where(char.IsDigit).ToArray());
                return digits.Length >= 2 ? digits.Substring(0, 2) + "0" : digits;
            }
            if (std.StartsWith("nrm"))
            {
                var parts = raw.Replace(" ", "").Split('.').Where(p => p.Length > 0).ToArray();
                return string.Join(".", parts.Take(2));
            }
            if (std == "masterformat")
            {
                var digits = new string(raw.Where(char.IsDigit).ToArray());
                return digits.Length >= 2 ? digits.Substring(0, 2) : digits;
            }
            if (std == "uniformat")
            {
                var s = raw.Replace(" ", "");
                return (s.Length >= 3 ? s.Substring(0, 3) : s).ToUpperInvariant();
            }
            return raw;
        }

        /// <summary>target'ta veya öncesindeki en son nokta; yoksa en erken.</summary>
        public static KeyValuePair<string, decimal>? PeriodValue(IDictionary<string, decimal> points, string target)
        {
            if (points == null || points.Count == 0) return null;
            var keys = points.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
            var earlier = keys.Where(k => k.CompareTo(target) <= 0).ToList();
            var key = earlier.Count > 0 ? earlier.Last() : keys[0];
            return new KeyValuePair<string, decimal>(key, points[key]);
        }

        /// <summary>a'dan b'ye tam ay sayısı (YYYY-MM).</summary>
        public static int MonthsBetween(string a, string b)
        {
            int ay = int.Parse(a.Substring(0, 4)), am = int.Parse(a.Substring(5, 2));
            int by = int.Parse(b.Substring(0, 4)), bm = int.Parse(b.Substring(5, 2));
            return (by - ay) * 12 + (bm - am);
        }

        /// <summary>source→target para çarpanı; kur eksikse null.</summary>
        public static decimal? FxFactor(IDictionary<string, decimal> quotes, string fxBase, string source, string target)
        {
            var src = (source ?? "").ToUpperInvariant();
            var tgt = (target ?? "").ToUpperInvariant();
            if (src.Length == 0 || tgt.Length == 0 || src == tgt) return 1m;
            var table = new Dictionary<string, decimal>(StringComparer.Ordinal);
            if (quotes != null) foreach (var kv in quotes) table[kv.Key.ToUpperInvariant()] = kv.Value;
            var fb = (fxBase ?? "EUR").ToUpperInvariant();
        if (!table.ContainsKey(fb)) table[fb] = 1m;
            if (!table.ContainsKey(src) || !table.ContainsKey(tgt) || table[src] <= 0) return null;
            return table[tgt] / table[src];
        }

        private static Dictionary<string, object> Obj(Dictionary<string, decimal> d)
            => d == null ? new Dictionary<string, object>() : d.ToDictionary(kv => kv.Key, kv => (object)kv.Value);

        /// <summary>Bir tutar için zamansal+bölgesel+fx çarpanları.</summary>
        public static KiyaslamaFaktorler FactorsFor(KiyaslamaBaz basis, DateTime costDate, string region, string currency)
        {
            var baseP = OcEndeks.PeriodForDate(costDate);
            var targetP = OcEndeks.PeriodForDate(basis.BaseDate);
            decimal temporal = 1m;
            string used = "";
            bool stale = false;
            if (basis.IndexPoints != null && basis.IndexPoints.Count > 0)
            {
                var src = PeriodValue(basis.IndexPoints, baseP);
                var tgt = PeriodValue(basis.IndexPoints, targetP);
                if (src != null && tgt != null && src.Value.Value > 0)
                {
                    temporal = OcEndeks.QuantizeFactor(tgt.Value.Value / src.Value.Value);
                    used = tgt.Value.Key;
                    var latest = basis.IndexPoints.Keys.OrderBy(k => k, StringComparer.Ordinal).Last();
                    stale = MonthsBetween(tgt.Value.Key, targetP) > basis.StaleMonths
                        || MonthsBetween(src.Value.Key, baseP) > basis.StaleMonths
                        || MonthsBetween(latest, targetP) > basis.StaleMonths;
                }
            }
            else stale = true;

            var location = OcEndeks.LocationMultiplier(Obj(basis.RegionFactors), region, basis.BaseRegion);
            var fx = FxFactor(basis.FxQuotes, basis.FxBase, currency, basis.ReportingCurrency);
            return new KiyaslamaFaktorler
            {
                Temporal = temporal,
                Location = location,
                Fx = fx ?? 1m,
                IndexPeriodUsed = used,
                Stale = stale,
                MissingFx = fx == null,
            };
        }

        public static decimal Normalise(decimal amount, KiyaslamaFaktorler f) => Money(amount * f.Combined);

        /// <summary>Lineer interpolasyonlu yüzdelik (numpy default).</summary>
        public static decimal? Percentile(IList<decimal> sorted, double p)
        {
            if (sorted == null || sorted.Count == 0) return null;
            if (sorted.Count == 1) return sorted[0];
            double rank = (p / 100.0) * (sorted.Count - 1);
            int lo = (int)Math.Floor(rank);
            int hi = (int)Math.Ceiling(rank);
            if (lo == hi) return sorted[lo];
            decimal frac = (decimal)(rank - lo);
            return sorted[lo] + (sorted[hi] - sorted[lo]) * frac;
        }

        public static KiyaslamaBand Band(IEnumerable<decimal> values)
        {
            var ordered = values.OrderBy(v => v).ToList();
            return new KiyaslamaBand
            {
                Count = ordered.Count,
                P10 = Percentile(ordered, 10),
                P50 = Percentile(ordered, 50),
                P90 = Percentile(ordered, 90),
            };
        }

        /// <summary>below/within/above/unknown.</summary>
        public static string Position(decimal? value, KiyaslamaBand b)
        {
            if (value == null || b.P10 == null || b.P90 == null) return "unknown";
            if (value < b.P10) return "below";
            if (value > b.P90) return "above";
            return "within";
        }

        public static decimal? PerUnit(decimal amount, decimal? quantity)
        {
            if (quantity == null || quantity <= 0) return null;
            return Money(amount / quantity.Value);
        }

        public static string GfaBucket(decimal? gfa)
        {
            if (gfa == null || gfa <= 0) return "unknown";
            foreach (var upper in new[] { 1000, 2500, 5000, 10000, 25000, 50000 })
                if (gfa < upper) return "<" + upper;
            return ">=50000";
        }
    }
}