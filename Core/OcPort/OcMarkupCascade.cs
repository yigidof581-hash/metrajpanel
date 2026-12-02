// ocERP portu: modules/cost_plan/engine.py (markup cascade saf kısım)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Markup (genel gider/kâr) zinciri: her satır base (direct_cost veya cumulative) + running_total.
// scoped varsa base hesaplanmaz (satır kendi kapsamında fiyatlanmıştır).
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Bir markup (genel gider/kâr) girdisi.</summary>
    public sealed class MarkupInput
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Category { get; set; } = "";
        public string MarkupType { get; set; } = "percentage"; // "percentage" | "fixed"
        public string ApplyTo { get; set; } = "direct_cost";    // "direct_cost" | "cumulative" | "subtotal"
        public decimal Amount { get; set; }
        public decimal? Percentage { get; set; }
        public decimal? FixedAmount { get; set; }
        public bool Scoped { get; set; }
    }

    /// <summary>Değerlendirilmiş markup satırı.</summary>
    public sealed class MarkupRow
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Category { get; set; } = "";
        public string MarkupType { get; set; } = "";
        public string ApplyTo { get; set; } = "";
        public decimal? Percentage { get; set; }
        public decimal? FixedAmount { get; set; }
        public decimal? Base { get; set; }
        public decimal RunningTotal { get; set; }
        public bool Scoped { get; set; }
        public decimal Amount { get; set; }
    }

    /// <summary>Markup cascade (engine.py saf kısım portu).</summary>
    public static class OcMarkupCascade
    {
        /// <summary>direct_cost + markup'lar → running_total'lı satırlar.</summary>
        public static List<MarkupRow> Compute(decimal directCost, IEnumerable<MarkupInput> markups)
        {
            var list = markups?.ToList() ?? new List<MarkupInput>();
            bool hasScoped = list.Any(m => m.Scoped);
            decimal running = directCost;
            var rows = new List<MarkupRow>();
            foreach (var line in list)
            {
                decimal? baseVal = null;
                var mt = (line.MarkupType ?? "percentage").Trim().ToLowerInvariant();
                if (!hasScoped && mt != "fixed")
                {
                    var applyTo = (line.ApplyTo ?? "direct_cost").Trim().ToLowerInvariant();
                    bool compounding = applyTo == "cumulative" || applyTo == "subtotal";
                    baseVal = compounding ? running : directCost;
                }
                running += line.Amount;
                rows.Add(new MarkupRow {
                    Id = line.Id,
                    Name = line.Name,
                    Category = line.Category,
                    MarkupType = line.MarkupType,
                    ApplyTo = line.ApplyTo,
                    Percentage = line.Percentage,
                    FixedAmount = line.FixedAmount,
                    Base = baseVal,
                    RunningTotal = running,
                    Scoped = line.Scoped,
                    Amount = line.Amount,
                });
            }
            return rows;
        }
    }
}