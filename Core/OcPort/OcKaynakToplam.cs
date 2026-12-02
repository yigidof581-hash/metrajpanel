// ocERP portu: modules/resource_summary/aggregate.py (saf kısım; supplier_suggestion DB atlandı)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Kaynak talebini (resource split) satın alma tablosuna toplar: (kind,name,unit) gruplama,
// miktar/maliyet toplamı, para birimi fx dönüşümü, CSV render. Decimal.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Tek bir kaynak (resource) satırı.</summary>
    public sealed class ResourceLine
    {
        public string Kind { get; set; } = "";
        public string Name { get; set; } = "";
        public string Unit { get; set; } = "";
        public decimal Quantity { get; set; }
        public decimal Cost { get; set; }
        public int PositionCount { get; set; }
    }

    /// <summary>Bir kategori grubu.</summary>
    public sealed class ResourceKindGroup
    {
        public string Kind { get; set; } = "";
        public List<ResourceLine> Lines { get; set; } = new List<ResourceLine>();
        public string Label { get; set; } = "";
        public decimal TotalCost => Lines.Sum(l => l.Cost);
        public decimal TotalQuantity => Lines.Sum(l => l.Quantity);
    }

    /// <summary>Satın alma tablosu.</summary>
    public sealed class ResourceStatement
    {
        public string Currency { get; set; } = "";
        public List<ResourceKindGroup> Groups { get; set; } = new List<ResourceKindGroup>();
        public int PositionCount { get; set; }
        public decimal TotalCost => Groups.Sum(g => g.TotalCost);
        public decimal LaborHours => Groups.FirstOrDefault(g => g.Kind == ResourceKind.Labour)?.TotalQuantity ?? 0m;
        public int LineCount => Groups.Sum(g => g.Lines.Count);
    }

    /// <summary>Kaynak toplamı (aggregate.py saf kısım portu).</summary>
    public static class OcKaynakToplam
    {
        private static readonly string[] KindOrder = { ResourceKind.Labour, ResourceKind.Material, ResourceKind.Machinery, ResourceKind.Equipment, ResourceKind.Subcontract, ResourceKind.Other };
        private static readonly Dictionary<string, string> KindLabels = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ResourceKind.Labour]="Labour",[ResourceKind.Material]="Material",[ResourceKind.Machinery]="Machinery",
            [ResourceKind.Equipment]="Equipment",[ResourceKind.Subcontract]="Subcontract",[ResourceKind.Other]="Other",
        };

        public static decimal Dec(object value, decimal defaultVal = 0m)
        {
            if (value is decimal d) return d;
            if (value == null || value == "") return defaultVal;
            var s = Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim();
            if (string.IsNullOrEmpty(s)) return defaultVal;
            return decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var r) ? r : defaultVal;
        }

        private static decimal LineCostPerUnit(IDictionary<string, object> res)
        {
            var qty = res.TryGetValue("quantity", out var q) ? q : null;
            var rate = res.TryGetValue("unit_rate", out var r) ? r : null;
            if (qty != null && rate != null) return Dec(qty) * Dec(rate);
            return Dec(res.TryGetValue("total", out var t) ? t : null);
        }

        private static object Get(IDictionary<string, object> d, params string[] keys)
        { foreach (var k in keys) if (d != null && d.TryGetValue(k, out var v)) return v; return null; }

        private static List<IDictionary<string, object>> Resources(IDictionary<string, object> position)
        {
            var meta = (position.TryGetValue("metadata_", out var m) && m is IDictionary<string,object> md) ? md
                : (position.TryGetValue("metadata", out var m2) && m2 is IDictionary<string,object> md2) ? md2
                : null;
            if (meta == null || !meta.TryGetValue("resources", out var r) || !(r is IEnumerable<object> ro)) return new List<IDictionary<string,object>>();
            return ro.OfType<IDictionary<string, object>>().ToList();
        }

        /// <summary>Pozisyonların resource split'ini satın alma tablosuna toplar.</summary>
        public static ResourceStatement AggregateResourceStatement(IEnumerable<IDictionary<string, object>> positions, string currency = "", IDictionary<string, string> fxRates = null)
        {
            var baseCur = (currency ?? "").Trim().ToUpperInvariant();
            var fx = new Dictionary<string, string>(StringComparer.Ordinal);
            if (fxRates != null) foreach (var kv in fxRates) fx[kv.Key.Trim().ToUpperInvariant()] = kv.Value;
            var firstCurrency = "";

            var groups = new Dictionary<(string, string, string), Dictionary<string, object>>();
            var contributing = new HashSet<string>();
            int anon = 0;

            foreach (var position in positions ?? Enumerable.Empty<IDictionary<string, object>>())
            {
                var resources = Resources(position);
                if (resources.Count == 0) continue;
                var posQty = Dec(Get(position, "quantity"), 0m);
                var posId = (Get(position, "id") as string) ?? "";
                if (string.IsNullOrEmpty(posId)) { posId = "__anon_" + anon; anon++; }
                bool contributed = false;

                foreach (var res in resources)
                {
                    var kind = OcFiyatBozunum.CoerceKind(Get(res, "type", "resource_type", "kind"));
                    var name = (Get(res, "name", "description", "code") as string)?.Trim() ?? "";
                    if (name.Length == 0) name = "-";
                    var unit = (Get(res, "unit") as string)?.Trim() ?? "";
                    var resCurrency = ((Get(res, "currency") as string) ?? "").Trim().ToUpperInvariant();
                    if (resCurrency.Length > 0 && firstCurrency.Length == 0) firstCurrency = resCurrency;

                    var perUnitCost = LineCostPerUnit(res);
                    if (resCurrency.Length > 0 && baseCur.Length > 0 && resCurrency != baseCur && fx.TryGetValue(resCurrency, out var rateStr))
                    {
                        var rateDec = Dec(rateStr);
                        if (rateDec > 0) perUnitCost *= rateDec;
                    }
                    var lineQty = Dec(Get(res, "quantity"), 0m) * posQty;
                    var lineCost = perUnitCost * posQty;

                    var key = (kind, name.ToLowerInvariant(), unit.ToLowerInvariant());
                    if (!groups.TryGetValue(key, out var acc))
                    {
                        acc = new Dictionary<string, object> { ["name"]=name, ["unit"]=unit, ["quantity"]=0m, ["cost"]=0m, ["positions"]=new HashSet<string>() };
                        groups[key] = acc;
                    }
                    acc["quantity"] = (decimal)acc["quantity"] + lineQty;
                    acc["cost"] = (decimal)acc["cost"] + lineCost;
                    ((HashSet<string>)acc["positions"]).Add(posId);
                    contributed = true;
                }
                if (contributed) contributing.Add(posId);
            }

            var byKind = new Dictionary<string, List<ResourceLine>>();
            foreach (var kv in groups)
            {
                var acc = kv.Value;
                if (!byKind.TryGetValue(kv.Key.Item1, out var list)) { list = new List<ResourceLine>(); byKind[kv.Key.Item1] = list; }
                list.Add(new ResourceLine { Kind = kv.Key.Item1, Name = (string)acc["name"], Unit = (string)acc["unit"], Quantity = (decimal)acc["quantity"], Cost = (decimal)acc["cost"], PositionCount = ((HashSet<string>)acc["positions"]).Count });
            }

            var orderedGroups = new List<ResourceKindGroup>();
            foreach (var kind in KindOrder)
            {
                if (!byKind.TryGetValue(kind, out var lines) || lines.Count == 0) continue;
                lines = lines.OrderByDescending(l => l.Cost).ThenBy(l => l.Name.ToLowerInvariant()).ToList();
                orderedGroups.Add(new ResourceKindGroup { Kind = kind, Lines = lines, Label = KindLabels.TryGetValue(kind, out var lbl) ? lbl : kind });
            }

            return new ResourceStatement { Currency = baseCur.Length > 0 ? baseCur : (firstCurrency.Length > 0 ? firstCurrency : ""), Groups = orderedGroups, PositionCount = contributing.Count };
        }

        /// <summary>Satın alma tablosunu CSV'ye render eder.</summary>
        public static string RenderCsv(ResourceStatement st)
        {
            var sb = new StringBuilder();
            string Q(decimal v, int dp) => Math.Round(v, dp, MidpointRounding.AwayFromZero).ToString("F" + dp, CultureInfo.InvariantCulture);
            sb.AppendLine("Resource / procurement statement");
            sb.AppendLine("Currency," + st.Currency);
            sb.AppendLine("Total labour hours," + Q(st.LaborHours, 4));
            sb.AppendLine("Total cost," + Q(st.TotalCost, 2));
            sb.AppendLine();
            sb.AppendLine("Category,Resource,Unit,Quantity,Cost,Positions");
            foreach (var g in st.Groups)
            {
                foreach (var l in g.Lines)
                    sb.AppendLine(string.Join(",", new[] { g.Label, l.Name, l.Unit, Q(l.Quantity,4), Q(l.Cost,2), l.PositionCount.ToString() }));
                sb.AppendLine(g.Label + " subtotal,,,," + Q(g.TotalCost, 2) + ",");
                sb.AppendLine();
            }
            sb.AppendLine("Grand total,,,," + Q(st.TotalCost, 2) + ",");
            return sb.ToString();
        }
    }
}