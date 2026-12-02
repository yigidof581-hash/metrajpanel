// ocERP portu: modules/preliminaries/prelim_math.py (saf kısım)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Genel giderler (preliminaries): süre-bağlı (rate×periods) + sabit (fixed_amount);
// kategori bazlı rollup. Decimal, 2dp half-up.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Genel gider kategori toplamı.</summary>
    public sealed class GenelGiderKategori
    {
        public string Category { get; set; } = "";
        public decimal TimeRelatedTotal { get; set; }
        public decimal FixedTotal { get; set; }
        public decimal Total { get; set; }
        public int ItemCount { get; set; }
    }

    /// <summary>Genel gider rollup sonucu.</summary>
    public sealed class GenelGiderRollup
    {
        public List<GenelGiderKategori> Categories { get; set; } = new List<GenelGiderKategori>();
        public decimal TimeRelatedTotal { get; set; }
        public decimal FixedTotal { get; set; }
        public decimal GrandTotal { get; set; }
        public int ItemCount { get; set; }
    }

    /// <summary>Genel gider (prelim_math.py portu).</summary>
    public static class OcGenelGider
    {
        public const string TimeRelated = "time_related";
        public const string Fixed = "fixed";
        public const string DefaultCategory = "general";
        private const decimal MoneyQ = 0.01m;

        public static decimal ToDecimal(object value, decimal defaultVal = 0m)
        {
            if (value == null) return defaultVal;
            if (value is decimal d) return d;
            var s = Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim();
            if (string.IsNullOrEmpty(s)) return defaultVal;
            return decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var r) ? r : defaultVal;
        }

        public static decimal QuantizeMoney(object value) => Math.Round(ToDecimal(value), 2, MidpointRounding.AwayFromZero);

        public static string NormalizeItemType(object value)
            => string.Equals(Convert.ToString(value ?? "")?.Trim(), Fixed, StringComparison.OrdinalIgnoreCase) ? Fixed : TimeRelated;

        public static string NormalizeCategory(object value)
        {
            var text = Convert.ToString(value ?? "")?.Trim();
            return string.IsNullOrEmpty(text) ? DefaultCategory : text;
        }

        private static object Get(IDictionary<string, object> item, string key)
            => item != null && item.TryGetValue(key, out var v) ? v : null;

        /// <summary>Bir genel gider satırının fiyatlı toplamı.</summary>
        public static decimal LineTotal(IDictionary<string, object> item)
        {
            if (NormalizeItemType(Get(item, "item_type")) == Fixed)
                return QuantizeMoney(Get(item, "fixed_amount"));
            var rate = ToDecimal(Get(item, "rate_per_period"));
            var periods = ToDecimal(Get(item, "periods"));
            return Math.Round(rate * periods, 2, MidpointRounding.AwayFromZero);
        }

        /// <summary>Genel gider satırlarını kategori + toplamda rollup eder.</summary>
        public static GenelGiderRollup RollupByCategory(IEnumerable<IDictionary<string, object>> items)
        {
            var timeByCat = new Dictionary<string, decimal>();
            var fixedByCat = new Dictionary<string, decimal>();
            var counts = new Dictionary<string, int>();
            decimal grandTime = 0m, grandFixed = 0m;

            foreach (var item in items ?? Enumerable.Empty<IDictionary<string, object>>())
            {
                var category = NormalizeCategory(Get(item, "category"));
                var amount = LineTotal(item);
                counts[category] = counts.TryGetValue(category, out var c) ? c + 1 : 1;
                if (NormalizeItemType(Get(item, "item_type")) == Fixed)
                {
                    fixedByCat[category] = fixedByCat.TryGetValue(category, out var f) ? f + amount : amount;
                    grandFixed += amount;
                }
                else
                {
                    timeByCat[category] = timeByCat.TryGetValue(category, out var t) ? t + amount : amount;
                    grandTime += amount;
                }
            }

            var categories = new List<GenelGiderKategori>();
            foreach (var category in counts.Keys.OrderBy(k => k, StringComparer.Ordinal))
            {
                var timeAmount = Math.Round(timeByCat.TryGetValue(category, out var t) ? t : 0m, 2, MidpointRounding.AwayFromZero);
                var fixedAmount = Math.Round(fixedByCat.TryGetValue(category, out var f) ? f : 0m, 2, MidpointRounding.AwayFromZero);
                categories.Add(new GenelGiderKategori
                {
                    Category = category,
                    TimeRelatedTotal = timeAmount,
                    FixedTotal = fixedAmount,
                    Total = Math.Round(timeAmount + fixedAmount, 2, MidpointRounding.AwayFromZero),
                    ItemCount = counts[category],
                });
            }

            var timeTotal = Math.Round(grandTime, 2, MidpointRounding.AwayFromZero);
            var fixedTotal = Math.Round(grandFixed, 2, MidpointRounding.AwayFromZero);
            return new GenelGiderRollup
            {
                Categories = categories,
                TimeRelatedTotal = timeTotal,
                FixedTotal = fixedTotal,
                GrandTotal = Math.Round(timeTotal + fixedTotal, 2, MidpointRounding.AwayFromZero),
                ItemCount = counts.Values.Sum(),
            };
        }
    }
}