// ocERP portu: modules/wip_report/logic.py (saf kısım)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// WIP (iş-üretimi) yüzdesi, cost-to-cost, fade, over/under-billing, backlog. Decimal, 2dp.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>WIP satırı girdileri (5 girdi).</summary>
    public sealed class WipInputs
    {
        public decimal ContractValue { get; set; }
        public decimal EstimatedCost { get; set; }
        public decimal CostToDate { get; set; }
        public decimal BilledToDate { get; set; }
        public decimal? PreviousGrossProfit { get; set; }
    }

    /// <summary>WIP satırı figürleri.</summary>
    public sealed class WipFigures
    {
        public decimal ContractValue { get; set; }
        public decimal EstimatedCost { get; set; }
        public decimal CostToDate { get; set; }
        public decimal CostToComplete { get; set; }
        public decimal PercentComplete { get; set; }
        public decimal PercentCompleteRaw { get; set; }
        public decimal EarnedRevenue { get; set; }
        public decimal BilledToDate { get; set; }
        public decimal OverBilling { get; set; }
        public decimal UnderBilling { get; set; }
        public decimal ProjectedGrossProfit { get; set; }
        public decimal ProjectedMarginPct { get; set; }
        public decimal GrossProfitToDate { get; set; }
        public decimal? PreviousGrossProfit { get; set; }
        public decimal? Fade { get; set; }
        public decimal Backlog { get; set; }
        public bool LossJob { get; set; }
        public List<string> Flags { get; set; } = new List<string>();
    }

    /// <summary>WIP (wip_report/logic.py portu).</summary>
    public static class OcWip
    {
        private const decimal Zero = 0m;
        private const decimal Hundred = 100m;
        private const decimal Cents = 0.01m;
        private const decimal Pct = 0.0001m;
        public const decimal DefaultFadeThresholdPct = 2m;

        public static decimal Dec(object value, decimal defaultVal = 0m)
        {
            if (value == null || value == "") return defaultVal;
            if (value is decimal d) return d;
            var s = Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim();
            if (string.IsNullOrEmpty(s)) return defaultVal;
            return decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var r) ? r : defaultVal;
        }

        public static decimal Q2(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

        public static WipFigures Compute(WipInputs inputs)
        {
            var contract = inputs.ContractValue;
            var eac = inputs.EstimatedCost;
            var ctd = inputs.CostToDate;
            var billed = inputs.BilledToDate;

            var raw = eac > 0 ? ctd / eac * Hundred : (ctd > 0 ? Hundred : Zero);
            var pct = Math.Min(Math.Max(raw, Zero), Hundred);
            var earned = contract * pct / Hundred;
            var diff = billed - earned;
            var gp = contract - eac;
            var margin = contract > 0 ? gp / contract * Hundred : Zero;
            var prev = inputs.PreviousGrossProfit;
            decimal? fade = prev != null ? Q2(gp - prev.Value) : (decimal?)null;

            var flags = new List<string>();
            if (eac <= 0 && ctd > 0) flags.Add("no_estimate");
            if (eac > 0 && eac < ctd) flags.Add("eac_below_cost_to_date");
            if (raw > Hundred) flags.Add("percent_over_100");
            if (contract > 0 && billed > contract) flags.Add("billed_exceeds_contract");
            if (gp < 0) flags.Add("loss_job");

            return new WipFigures
            {
                ContractValue = Q2(contract),
                EstimatedCost = Q2(eac),
                CostToDate = Q2(ctd),
                CostToComplete = Q2(Math.Max(eac - ctd, Zero)),
                PercentComplete = Math.Round(Math.Round(pct, 4, MidpointRounding.AwayFromZero), 2, MidpointRounding.AwayFromZero),
                PercentCompleteRaw = Math.Round(raw, 2, MidpointRounding.AwayFromZero),
                EarnedRevenue = Q2(earned),
                BilledToDate = Q2(billed),
                OverBilling = diff > 0 ? Q2(diff) : Q2(Zero),
                UnderBilling = diff < 0 ? Q2(-diff) : Q2(Zero),
                ProjectedGrossProfit = Q2(gp),
                ProjectedMarginPct = Math.Round(margin, 2, MidpointRounding.AwayFromZero),
                GrossProfitToDate = Q2(earned - ctd),
                PreviousGrossProfit = prev != null ? Q2(prev.Value) : (decimal?)null,
                Fade = fade,
                Backlog = Q2(Math.Max(contract - earned, Zero)),
                LossJob = gp < 0,
                Flags = flags,
            };
        }

        public static bool IsLargeFade(decimal? fade, decimal contractValue, decimal thresholdPct)
        {
            if (fade == null || fade >= 0 || contractValue <= 0) return false;
            return -fade.Value / contractValue * Hundred > thresholdPct;
        }

        private static readonly string[] TotalKeys = {
            "contract_value","estimated_cost","cost_to_date","cost_to_complete","earned_revenue",
            "billed_to_date","over_billing","under_billing","projected_gross_profit","backlog"
        };

        /// <summary>Portföy satırlarını para birimine göre topla (farklı para birimleri toplanmaz).</summary>
        public static List<Dictionary<string, object>> TotalsByCurrency(List<Dictionary<string, object>> rows)
        {
            var outp = new Dictionary<string, Dictionary<string, object>>();
            foreach (var row in rows ?? new List<Dictionary<string, object>>())
            {
                var ccy = Convert.ToString(row.TryGetValue("currency", out var cv) ? cv : "") ?? "";
                if (!outp.TryGetValue(ccy, out var bucket))
                {
                    bucket = new Dictionary<string, object> { ["currency"] = ccy, ["projects"] = 0 };
                    foreach (var k in TotalKeys) bucket[k] = Zero;
                    bucket["fade"] = Zero;
                    outp[ccy] = bucket;
                }
                bucket["projects"] = (int)bucket["projects"] + 1;
                foreach (var k in TotalKeys)
                    bucket[k] = (decimal)bucket[k] + Dec(row.TryGetValue(k, out var rv) ? rv : null);
                bucket["fade"] = (decimal)bucket["fade"] + Dec(row.TryGetValue("fade", out var fv) ? fv : null);
            }
            var result = new List<Dictionary<string, object>>();
            foreach (var ccy in outp.Keys.OrderBy(c => c, StringComparer.Ordinal))
            {
                var b = outp[ccy];
                foreach (var k in TotalKeys) b[k] = Q2((decimal)b[k]);
                b["fade"] = Q2((decimal)b["fade"]);
                var contract = (decimal)b["contract_value"];
                var earned = (decimal)b["earned_revenue"];
                b["percent_complete"] = contract > 0 ? Math.Round(earned / contract * Hundred, 2, MidpointRounding.AwayFromZero) : Q2(Zero);
                result.Add(b);
            }
            return result;
        }

        public static DateTime MonthEnd(string period)
        {
            var parts = period.Split('-');
            int year = int.Parse(parts[0]), month = int.Parse(parts[1]);
            return new DateTime(year, month, DateTime.DaysInMonth(year, month));
        }

        public static bool ValidPeriod(string period)
        {
            if (string.IsNullOrEmpty(period) || period.Length != 7 || period[4] != '-') return false;
            if (!int.TryParse(period.Substring(0, 4), out var year) || !int.TryParse(period.Substring(5), out var month)) return false;
            return 1900 < year && year < 3000 && 1 <= month && month <= 12;
        }
    }
}