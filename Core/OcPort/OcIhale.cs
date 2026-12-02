// ocERP portu: modules/tendering/award_math.py (saf kısım)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// İhale sonucu → sözleşme toplamı/tipi/satırları. Götürü satırlar pro-rata yayılır (son satır kalan).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Teklif satırı (miktar × birim fiyat).</summary>
    public sealed class OfferLine
    {
        public decimal Quantity { get; set; }
        public decimal UnitRate { get; set; }
        public decimal Total => Quantity * UnitRate;
    }

    /// <summary>İhale girdileri.</summary>
    public sealed class AwardInputs
    {
        public List<OfferLine> Lines { get; set; } = new List<OfferLine>();
        public string PricingMode { get; set; } = "unit_price"; // "unit_price" | "lump_sum"
        public decimal BidTotal { get; set; }
        public decimal? OfferLumpSum { get; set; }
        public decimal? TermsLumpSum { get; set; }
        public decimal DiscountPercent { get; set; }
        public decimal? RetentionCapPercent { get; set; }
    }

    /// <summary>İhale figürleri.</summary>
    public sealed class AwardFigures
    {
        public string ContractType { get; set; } = "";
        public decimal LinesTotal { get; set; }
        public decimal OfferTotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal ContractSum { get; set; }
        public List<decimal> LineTotals { get; set; } = new List<decimal>();
        public List<decimal> LineRates { get; set; } = new List<decimal>();
        public decimal? RetentionCapAmount { get; set; }
        public string LumpSumSource { get; set; } = "";
        public bool LinesReconcile => LineTotals.Count == 0 || LineTotals.Sum() == ContractSum;
    }

    /// <summary>İhale (award_math.py portu).</summary>
    public static class OcIhale
    {
        public const string UnitPrice = "unit_price";
        public const string LumpSum = "lump_sum";
        private const decimal Cent = 0.01m;
        private const decimal RateQuantum = 0.0001m;
        private const decimal Hundred = 100m;

        public static decimal ToDecimal(object value)
        {
            if (value == null || value == "" || value is bool) return 0m;
            var s = Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim();
            if (string.IsNullOrEmpty(s)) return 0m;
            return decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var r) ? r : 0m;
        }

        public static decimal Money(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

        /// <summary>target'ı satırlara oranla yayar; son satır kalanı alır (toplam=target).</summary>
        public static List<decimal> SpreadProRata(IList<decimal> lineTotals, decimal target)
        {
            if (lineTotals == null || lineTotals.Count == 0) return new List<decimal>();
            decimal baseSum = lineTotals.Sum();
            target = Money(target);
            if (baseSum == 0m)
            {
                var r = new List<decimal>();
                for (int i = 0; i < lineTotals.Count - 1; i++) r.Add(0m);
                r.Add(target);
                return r;
            }
            var shares = new List<decimal>();
            for (int i = 0; i < lineTotals.Count - 1; i++)
                shares.Add(Money(lineTotals[i] * target / baseSum));
            shares.Add(target - shares.Sum());
            return shares;
        }

        public static AwardFigures ComputeAward(AwardInputs inputs)
        {
            decimal linesTotal = inputs.Lines.Sum(l => l.Total);
            decimal? lumpSum = null;
            string source = "";
            if (inputs.TermsLumpSum != null) { lumpSum = inputs.TermsLumpSum; source = "terms"; }
            else if (inputs.OfferLumpSum != null) { lumpSum = inputs.OfferLumpSum; source = "offer"; }
            else if (inputs.PricingMode == LumpSum || linesTotal == 0m) { lumpSum = inputs.BidTotal; source = "bid"; }

            var contractType = lumpSum != null ? LumpSum : UnitPrice;
            var offerTotal = Money(lumpSum ?? linesTotal);
            var discount = inputs.DiscountPercent;
            var contractSum = Money(offerTotal * (Hundred - discount) / Hundred);
            var discountAmount = offerTotal - contractSum;

            var totals = inputs.Lines.Select(l => l.Total).ToList();
            List<decimal> lineTotals;
            if (totals.Count == 0)
                lineTotals = new List<decimal>();
            else if (Money(linesTotal) == contractSum && totals.All(t => Money(t) == t))
                lineTotals = totals.Select(Money).ToList();
            else
                lineTotals = SpreadProRata(totals, contractSum);

            var factor = (Hundred - discount) / Hundred;
            List<decimal> lineRates;
            if (contractType == LumpSum || discount == 0m)
                lineRates = inputs.Lines.Select(l => l.UnitRate).ToList();
            else
                lineRates = inputs.Lines.Select(l => Math.Round(l.UnitRate * factor, 4, MidpointRounding.AwayFromZero)).ToList();

            var cap = inputs.RetentionCapPercent;
            return new AwardFigures
            {
                ContractType = contractType,
                LinesTotal = Money(linesTotal),
                OfferTotal = offerTotal,
                DiscountAmount = discountAmount,
                ContractSum = contractSum,
                LineTotals = lineTotals,
                LineRates = lineRates,
                RetentionCapAmount = cap != null ? Money(contractSum * cap.Value / Hundred) : (decimal?)null,
                LumpSumSource = source,
            };
        }
    }
}