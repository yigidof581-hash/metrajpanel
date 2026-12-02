// ocERP portu: modules/labor_rates/rate_math.py (saf kısım)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// All-in işçilik + ekip (crew) ücreti build-up. Yüzde bileşenler taban ücret üzerinden
// (bileşik değil), sonra sabit eklemeler. Tüm aritmetik decimal, 2dp ROUND_HALF_UP.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Bir on-cost bileşeni (yüzde veya sabit).</summary>
    public sealed class OnCost
    {
        public string Label { get; set; } = "";
        public string Kind { get; set; } = "fixed"; // "percentage" | "fixed"
        public decimal Value { get; set; }
    }

    /// <summary>Değerlendirilmiş on-cost satırı.</summary>
    public sealed class OnCostLine
    {
        public string Label { get; set; } = "";
        public string Kind { get; set; } = "";
        public decimal Value { get; set; }
        public decimal Amount { get; set; }
        public decimal Subtotal { get; set; }
    }

    /// <summary>All-in ücret build-up sonucu.</summary>
    public sealed class RateBuildUp
    {
        public decimal BaseWage { get; set; }
        public List<OnCostLine> Lines { get; set; } = new List<OnCostLine>();
        public decimal PercentageTotal { get; set; }
        public decimal FixedTotal { get; set; }
        public decimal AllInRate { get; set; }
    }

    /// <summary>Ekip üyesi girdisi.</summary>
    public sealed class CrewMemberInput
    {
        public string Trade { get; set; } = "";
        public int Count { get; set; }
        public decimal AllInRate { get; set; }
    }

    /// <summary>Değerlendirilmiş ekip üyesi satırı.</summary>
    public sealed class CrewMemberLine
    {
        public string Trade { get; set; } = "";
        public int Count { get; set; }
        public decimal AllInRate { get; set; }
        public decimal LineCost { get; set; }
    }

    /// <summary>Ekip harmanı sonucu.</summary>
    public sealed class CrewBuildUp
    {
        public List<CrewMemberLine> Members { get; set; } = new List<CrewMemberLine>();
        public int Headcount { get; set; }
        public decimal TotalCostPerHour { get; set; }
        public decimal BlendedHourlyRate { get; set; }
    }

    /// <summary>İşçilik/ekip ücreti (rate_math.py portu).</summary>
    public static class OcIsciUcret
    {
        public const string Percentage = "percentage";
        public const string Fixed = "fixed";
        private const decimal Cents = 0.01m;
        private const decimal Hundred = 100m;

        /// <summary>Decimal'e çevir; None/boş/okunamayan/NaN → 0 (asla firlatmaz).</summary>
        public static decimal ToDecimal(object value)
        {
            if (value == null) return 0m;
            if (value is decimal d) return d;
            var s = Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim();
            if (string.IsNullOrEmpty(s)) return 0m;
            return decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var r) ? r : 0m;
        }

        private static decimal Q(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

        private static string NormalizeKind(string kind)
            => string.Equals((kind ?? "").Trim(), Percentage, StringComparison.OrdinalIgnoreCase) ? Percentage : Fixed;

        /// <summary>Taban ücret + on-cost'lardan all-in saat ücreti kurar.</summary>
        public static RateBuildUp BuildUp(object baseWage, IEnumerable<OnCost> components)
        {
            var baseW = Q(ToDecimal(baseWage));
            var percentageLines = new List<OnCostLine>();
            var fixedLines = new List<OnCostLine>();
            decimal percentageTotal = 0m, fixedTotal = 0m;

            var comps = components?.ToList() ?? new List<OnCost>();
            // Pass 1: yüzde (taban üzerinden, bileşik değil)
            foreach (var c in comps)
            {
                if (NormalizeKind(c.Kind) != Percentage) continue;
                var value = ToDecimal(c.Value);
                var amount = Q(baseW * value / Hundred);
                percentageTotal += amount;
                percentageLines.Add(new OnCostLine { Label = c.Label, Kind = Percentage, Value = value, Amount = amount, Subtotal = Q(baseW + percentageTotal) });
            }
            // Pass 2: sabit (yüklenmiş ücret üzerine)
            var burdened = baseW + percentageTotal;
            foreach (var c in comps)
            {
                if (NormalizeKind(c.Kind) != Fixed) continue;
                var value = ToDecimal(c.Value);
                var amount = Q(value);
                fixedTotal += amount;
                fixedLines.Add(new OnCostLine { Label = c.Label, Kind = Fixed, Value = value, Amount = amount, Subtotal = Q(burdened + fixedTotal) });
            }
            var allIn = Q(baseW + percentageTotal + fixedTotal);
            return new RateBuildUp
            {
                BaseWage = baseW,
                Lines = percentageLines.Concat(fixedLines).ToList(),
                PercentageTotal = Q(percentageTotal),
                FixedTotal = Q(fixedTotal),
                AllInRate = allIn,
            };
        }

        public static decimal AllInRate(object baseWage, IEnumerable<OnCost> components)
            => BuildUp(baseWage, components).AllInRate;

        /// <summary>Ekibi harmanla: toplam saat maliyeti + harmanlanmış saat ücreti.</summary>
        public static CrewBuildUp CrewRate(IEnumerable<CrewMemberInput> members)
        {
            var lines = new List<CrewMemberLine>();
            int headcount = 0;
            decimal total = 0m;
            foreach (var m in members ?? Enumerable.Empty<CrewMemberInput>())
            {
                var count = Math.Max(0, m.Count);
                var rate = Q(ToDecimal(m.AllInRate));
                var lineCost = Q(rate * count);
                total += lineCost;
                headcount += count;
                lines.Add(new CrewMemberLine { Trade = m.Trade, Count = count, AllInRate = rate, LineCost = lineCost });
            }
            total = Q(total);
            var blended = headcount > 0 ? Q(total / headcount) : 0m;
            return new CrewBuildUp { Members = lines, Headcount = headcount, TotalCostPerHour = total, BlendedHourlyRate = blended };
        }
    }
}