// ocERP portu: modules/cost_plan/engine.py (saf çekirdek; şema/markup cascade sadeleştirildi)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// NRM1 element rollup: kod normalizasyonu + yerleştirme + grup/element toplamları.
// Invariant: facilitating + building + addon + unallocated == direct_cost.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Katalog element (grup elemanı, örn. "2.5 External walls").</summary>
    public sealed class CatalogueElement
    {
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
    }

    /// <summary>Katalog grup (NRM1 grup; kind=works 0-8, addon 9-14).</summary>
    public sealed class CatalogueGroup
    {
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
        public string Kind { get; set; } = "works"; // "works" | "addon"
        public List<CatalogueElement> Elements { get; set; } = new List<CatalogueElement>();
        public CatalogueElement Element(string code) => Elements.FirstOrDefault(e => e.Code == code);
    }

    /// <summary>Element tablosu.</summary>
    public sealed class Catalogue
    {
        public string Standard { get; set; } = "NRM1";
        public List<CatalogueGroup> Groups { get; set; } = new List<CatalogueGroup>();
        public CatalogueGroup Group(string code) => Groups.FirstOrDefault(g => g.Code == code);
    }

    /// <summary>Yerleştirme sonucu.</summary>
    public sealed class Placement
    {
        public string Reason { get; set; } = "";
        public string GroupCode { get; set; }
        public string ElementCode { get; set; }
        public bool Allocated => GroupCode != null;
    }

    /// <summary>Yaprak (leaf) girdisi.</summary>
    public sealed class LeafInput
    {
        public string Id { get; set; } = "";
        public string Ordinal { get; set; } = "";
        public string Description { get; set; } = "";
        public decimal Amount { get; set; }
        public object Code { get; set; }
        public object InheritedCode { get; set; }
        public bool Placeholder { get; set; }
    }

    /// <summary>Sadeleştirilmiş maliyet planı sonucu.</summary>
    public sealed class CostPlanSonuc
    {
        public decimal DirectCost { get; set; }
        public decimal FacilitatingWorks { get; set; }   // grup 0
        public decimal BuildingWorks { get; set; }        // grup 1-8
        public decimal AddonGroups { get; set; }          // grup 9-14
        public decimal Unallocated { get; set; }
        public int PositionCount { get; set; }
        public int UnallocatedCount { get; set; }
        public Dictionary<string, decimal> ElementTotals { get; set; } = new Dictionary<string, decimal>();
        public Dictionary<string, decimal> GroupLevelTotals { get; set; } = new Dictionary<string, decimal>();
        public bool Invariant => FacilitatingWorks + BuildingWorks + AddonGroups + Unallocated == DirectCost;
    }

    /// <summary>Maliyet planı (engine.py saf çekirdek portu).</summary>
    public static class OcCostPlan
    {
        public const string FacilitatingGroup = "0";
        private static readonly Regex CodeRe = new Regex(@"^\d{1,3}(\.\d{1,3}){0,4}$", RegexOptions.Compiled);
        private const decimal Cent = 0.01m;

        /// <summary>Yazılan NRM kodunu kanonik noktalı forma indir ("02.05"→"2.5").</summary>
        public static string NormaliseCode(object raw)
        {
            string text = null;
            if (raw == null || raw is bool) return null;
            if (raw is string s) text = s;
            else text = Convert.ToString(raw, CultureInfo.InvariantCulture);
            text = text?.Trim();
            if (string.IsNullOrEmpty(text)) return null;
            text = text.TrimEnd('.');
            if (!CodeRe.IsMatch(text)) return null;
            return string.Join(".", text.Split('.').Select(seg => int.Parse(seg).ToString()));
        }

        /// <summary>Yazılan kodu element tablosuna yerleştir.</summary>
        public static Placement PlaceCode(object raw, Catalogue catalogue)
        {
            var text = raw == null || raw is bool ? null : (raw is string s ? s : Convert.ToString(raw, CultureInfo.InvariantCulture));
            if (string.IsNullOrWhiteSpace(text)) return new Placement { Reason = "no_code" };
            var code = NormaliseCode(raw);
            if (code == null) return new Placement { Reason = "invalid_code" };
            var segments = code.Split('.');
            var group = catalogue.Group(segments[0]);
            if (group == null) return new Placement { Reason = "unknown_group" };
            if (segments.Length == 1) return new Placement { Reason = "group_level", GroupCode = group.Code };
            var element = group.Element(segments[0] + "." + segments[1]);
            if (element == null) return new Placement { Reason = "unknown_element", GroupCode = group.Code };
            return new Placement { Reason = "matched", GroupCode = group.Code, ElementCode = element.Code };
        }

        /// <summary>Yaprakları NRM1 element yapısına dağıtır (sadeleştirilmiş).</summary>
        public static CostPlanSonuc BuildCostPlan(IEnumerable<LeafInput> leaves, Catalogue catalogue)
        {
            var elementBuckets = new Dictionary<string, decimal>();
            var elementCounts = new Dictionary<string, int>();
            var groupLevel = new Dictionary<string, decimal>();
            var groupLevelCodes = new Dictionary<string, HashSet<string>>();
            decimal unallocated = 0m; int unallocatedCount = 0;
            decimal directCost = 0m; int positionCount = 0;

            foreach (var leaf in leaves ?? Enumerable.Empty<LeafInput>())
            {
                if (leaf.Placeholder && leaf.Amount == 0m) continue;
                positionCount++;
                directCost += leaf.Amount;
                bool ownWritten = !(leaf.Code == null || (leaf.Code is string sc && string.IsNullOrWhiteSpace(sc)));
                var written = ownWritten ? leaf.Code : leaf.InheritedCode;
                var placement = PlaceCode(written, catalogue);
                if (placement.ElementCode != null)
                {
                    elementBuckets[placement.ElementCode] = elementBuckets.TryGetValue(placement.ElementCode, out var et) ? et + leaf.Amount : leaf.Amount;
                    elementCounts[placement.ElementCode] = elementCounts.TryGetValue(placement.ElementCode, out var ec) ? ec + 1 : 1;
                }
                else if (placement.GroupCode != null)
                {
                    groupLevel[placement.GroupCode] = groupLevel.TryGetValue(placement.GroupCode, out var gt) ? gt + leaf.Amount : leaf.Amount;
                    if (!groupLevelCodes.TryGetValue(placement.GroupCode, out var set)) { set = new HashSet<string>(); groupLevelCodes[placement.GroupCode] = set; }
                    set.Add(NormaliseCode(written) ?? placement.GroupCode);
                }
                else { unallocated += leaf.Amount; unallocatedCount++; }
            }

            // grup toplamları (element + group_level)
            decimal facilitating = 0m, building = 0m, addon = 0m;
            foreach (var g in catalogue.Groups)
            {
                decimal gTotal = 0m;
                foreach (var e in g.Elements)
                    gTotal += elementBuckets.TryGetValue(e.Code, out var et) ? et : 0m;
                gTotal += groupLevel.TryGetValue(g.Code, out var gt) ? gt : 0m;
                if (g.Kind == "addon") addon += gTotal;
                else if (g.Code == FacilitatingGroup) facilitating += gTotal;
        else building += gTotal;
            }

            return new CostPlanSonuc
            {
                DirectCost = directCost,
                FacilitatingWorks = facilitating,
                BuildingWorks = building,
                AddonGroups = addon,
                Unallocated = unallocated,
                PositionCount = positionCount,
                UnallocatedCount = unallocatedCount,
                ElementTotals = elementBuckets,
                GroupLevelTotals = groupLevel,
            };
        }
    }
}