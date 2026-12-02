// ocERP portu: modules/estimate_rollup/composition.py (saf kısım)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Keşif rollup: estimate_total = boq_base + preliminaries + allowances (kalan).
// Çift-sayım önleyici: allowance'lar REMAINING (held-drawn) kullanılır. Decimal, 2dp.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MetrajPanel.Core.OcPort
{
    // Allowance tür sabitleri (allowance_math'tan).
    public static class AllowanceTypes
    {
        public const string Contingency = "contingency";
        public const string PcSum = "pc_sum";
        public const string ProvisionalSum = "provisional_sum";
    }

    /// <summary>Bir allowance tür satırı (kalan miktar).</summary>
    public sealed class AllowanceTypeRow
    {
        public string AllowanceType { get; set; } = "";
        public decimal Remaining { get; set; }
        public int Count { get; set; }
    }

    /// <summary>Bir para birimi allowance satırı.</summary>
    public sealed class AllowanceCurrencyRow
    {
        public string Currency { get; set; } = "";
        public List<AllowanceTypeRow> ByType { get; set; } = new List<AllowanceTypeRow>();
    }

    /// <summary>Allowance register özeti (composition girdisi).</summary>
    public sealed class RegisterSummary
    {
        public List<AllowanceCurrencyRow> ByCurrency { get; set; } = new List<AllowanceCurrencyRow>();
        public int AllowanceCount { get; set; }
    }

    /// <summary>Genel gider katkısı (baz para biriminde).</summary>
    public sealed class GenelGiderBozunum
    {
        public decimal Total { get; set; }
        public decimal FixedTotal { get; set; }
        public decimal TimeRelatedTotal { get; set; }
        public int ItemCount { get; set; }
    }

    /// <summary>Allowance katkısı (baz para biriminde, kalan).</summary>
    public sealed class AllowanceBozunum
    {
        public decimal Total { get; set; }
        public decimal ProvisionalSumTotal { get; set; }
        public decimal PcSumTotal { get; set; }
        public decimal ContingencyTotal { get; set; }
        public int ProvisionalAndPcCount { get; set; }
        public int ContingencyCount { get; set; }
        public int AllowanceCount { get; set; }
        public List<string> UnconvertedCurrencies { get; set; } = new List<string>();
    }

    /// <summary>Bir bileşen satırı.</summary>
    public sealed class RollupLine
    {
        public string Key { get; set; } = "";
        public string Label { get; set; } = "";
        public decimal Amount { get; set; }
    }

    /// <summary>Kurulmuş keşif sonucu.</summary>
    public sealed class EstimateRollup
    {
        public string BaseCurrency { get; set; } = "";
        public decimal BoqBase { get; set; }
        public GenelGiderBozunum Preliminaries { get; set; } = new GenelGiderBozunum();
        public AllowanceBozunum Allowances { get; set; } = new AllowanceBozunum();
        public decimal EstimateTotal { get; set; }
        public List<RollupLine> Lines { get; set; } = new List<RollupLine>();
    }

    /// <summary>Keşif rollup (composition.py portu).</summary>
    public static class OcKeifRollup
    {
        public const string LineBoqBase = "boq_base";
        public const string LinePreliminaries = "preliminaries";
        public const string LineAllowances = "allowances";
        public const string LineContingency = "contingency";
        private const decimal Cents = 0.01m;

        private static decimal Q(decimal a) => Math.Round(a, 2, MidpointRounding.AwayFromZero);

        private static decimal ToDecimal(object value, decimal defaultVal = 0m)
        {
            if (value == null) return defaultVal;
            if (value is decimal d) return d;
            var s = Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim();
            if (string.IsNullOrEmpty(s)) return defaultVal;
            return decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var r) ? r : defaultVal;
        }

        private static decimal ConvertToBase(decimal amount, string code, IDictionary<string, string> fxMap, string baseCurrency)
        {
            var ccy = (code ?? "").Trim().ToUpperInvariant();
            var baseCur = (baseCurrency ?? "").Trim().ToUpperInvariant();
            if (ccy.Length > 0 && ccy != baseCur && fxMap != null && fxMap.TryGetValue(ccy, out var rate) && !string.IsNullOrEmpty(rate))
            {
                var converted = ToDecimal(rate);
                if (converted > 0) return amount * converted;
            }
            return amount;
        }

        public static GenelGiderBozunum PrelimBreakdownFromRollup(GenelGiderRollup rollup)
            => new GenelGiderBozunum
            {
                Total = Q(rollup.GrandTotal),
                FixedTotal = Q(rollup.FixedTotal),
                TimeRelatedTotal = Q(rollup.TimeRelatedTotal),
                ItemCount = rollup.ItemCount,
            };

        public static AllowanceBozunum FoldAllowancesToBase(RegisterSummary register, IDictionary<string, string> fxMap, string baseCurrency)
        {
            var baseCur = (baseCurrency ?? "").Trim().ToUpperInvariant();
            decimal total = 0m, provisional = 0m, pc = 0m, contingency = 0m;
            int provisionalAndPcCount = 0, contingencyCount = 0;
            var unconverted = new HashSet<string>(StringComparer.Ordinal);

            foreach (var currencyRow in register?.ByCurrency ?? new List<AllowanceCurrencyRow>())
            {
                var code = (currencyRow.Currency ?? "").Trim().ToUpperInvariant();
                if (code.Length > 0 && code != baseCur)
                {
                    var rate = fxMap != null && fxMap.TryGetValue(code, out var r) ? r : null;
                    if (string.IsNullOrEmpty(rate) || ToDecimal(rate) <= 0) unconverted.Add(code);
                }
                foreach (var typeRow in currencyRow.ByType)
                {
                    var amount = ConvertToBase(typeRow.Remaining, code, fxMap, baseCur);
                    total += amount;
                    if (typeRow.AllowanceType == AllowanceTypes.Contingency)
                    { contingency += amount; contingencyCount += typeRow.Count; }
                    else if (typeRow.AllowanceType == AllowanceTypes.PcSum)
    { pc += amount; provisionalAndPcCount += typeRow.Count; }
                    else
                    { provisional += amount; provisionalAndPcCount += typeRow.Count; }
                }
            }

            return new AllowanceBozunum
            {
                Total = Q(total),
                ProvisionalSumTotal = Q(provisional),
                PcSumTotal = Q(pc),
                ContingencyTotal = Q(contingency),
                ProvisionalAndPcCount = provisionalAndPcCount,
                ContingencyCount = contingencyCount,
                AllowanceCount = register?.AllowanceCount ?? 0,
                UnconvertedCurrencies = unconverted.OrderBy(c => c, StringComparer.Ordinal).ToList(),
            };
        }

        public static EstimateRollup ComposeEstimateRollup(string baseCurrency, decimal boqBase, GenelGiderBozunum preliminaries, AllowanceBozunum allowances)
        {
            var baseCur = (baseCurrency ?? "").Trim().ToUpperInvariant();
            var boqBaseQ = Q(boqBase);
            var estimateTotal = Q(boqBaseQ + preliminaries.Total + allowances.Total);

            var lines = new List<RollupLine> { new RollupLine { Key = LineBoqBase, Label = "BOQ base", Amount = boqBaseQ } };
            if (preliminaries.ItemCount > 0)
                lines.Add(new RollupLine { Key = LinePreliminaries, Label = "Preliminaries", Amount = preliminaries.Total });
            if (allowances.ProvisionalAndPcCount > 0)
                lines.Add(new RollupLine { Key = LineAllowances, Label = "Provisional and prime-cost sums", Amount = Q(allowances.Total - allowances.ContingencyTotal) });
            if (allowances.ContingencyCount > 0)
                lines.Add(new RollupLine { Key = LineContingency, Label = "Contingency", Amount = allowances.ContingencyTotal });

            return new EstimateRollup
            {
                BaseCurrency = baseCur,
                BoqBase = boqBaseQ,
                Preliminaries = preliminaries,
                Allowances = allowances,
                EstimateTotal = estimateTotal,
                Lines = lines,
            };
        }
    }
}