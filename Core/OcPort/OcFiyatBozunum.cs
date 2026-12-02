// ocERP portu: modules/price_breakdown/model.py + mapping.py (saf kısım)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Birim fiyat dökümü: direct + overhead + risk + profit (her biri çalışan alt-toplam üzerinden).
// Kaynak türü çok-dilli alias (labor/material/machinery/equipment/subcontractor/other). Decimal.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Kaynak türü kanonik token'ları.</summary>
    public static class ResourceKind
    {
        public const string Labour = "labor";
        public const string Material = "material";
        public const string Machinery = "machinery";
        public const string Equipment = "equipment";
        public const string Subcontract = "subcontractor";
        public const string Other = "other";
        public static readonly string[] All = { Labour, Material, Machinery, Equipment, Subcontract, Other };
    }

    /// <summary>Birim fiyat dökümü bileşeni.</summary>
    public sealed class CostComponent
    {
        public string Kind { get; set; } = "";
        public string Description { get; set; } = "";
        public decimal Quantity { get; set; }
        public decimal UnitCost { get; set; }
        public string Unit { get; set; } = "";
        public decimal Amount { get; set; }

        public CostComponent Normalised()
        {
            var qty = Quantity != 0 ? Quantity : 1m;
            var amount = Amount != 0 ? Amount : qty * UnitCost;
            return new CostComponent {
                Kind = OcFiyatBozunum.CoerceKind(Kind),
                Description = string.IsNullOrWhiteSpace(Description) ? "-" : Description.Trim(),
                Quantity = qty,
                UnitCost = UnitCost,
                Unit = Unit ?? "",
                Amount = amount,
            };
        }
    }

    /// <summary>Birim fiyat dökümü.</summary>
    public sealed class PriceBreakdown
    {
        public string PositionRef { get; set; } = "";
        public string Description { get; set; } = "";
        public string Unit { get; set; } = "";
        public decimal PositionQuantity { get; set; }
        public List<CostComponent> Components { get; set; } = new List<CostComponent>();
        public decimal OverheadPct { get; set; }
        public decimal RiskPct { get; set; }
        public decimal ProfitPct { get; set; }
        public string Currency { get; set; } = "EUR";

        public decimal DirectUnitCost => Components.Sum(c => c.Amount);
        public decimal OverheadAmount => DirectUnitCost * OverheadPct / 100m;
        public decimal RiskAmount => (DirectUnitCost + OverheadAmount) * RiskPct / 100m;
        public decimal ProfitAmount => (DirectUnitCost + OverheadAmount + RiskAmount) * ProfitPct / 100m;
        public decimal UnitRate => DirectUnitCost + OverheadAmount + RiskAmount + ProfitAmount;
        public decimal PositionTotal => UnitRate * PositionQuantity;
        public Dictionary<string, decimal> KindTotals()
        {
            var t = new Dictionary<string, decimal>();
            foreach (var k in ResourceKind.All) t[k] = 0m;
            foreach (var c in Components) t[OcFiyatBozunum.CoerceKind(c.Kind)] = t[OcFiyatBozunum.CoerceKind(c.Kind)] + c.Amount;
            return t;
        }
    }

    /// <summary>Birim fiyat dökümü (model+mapping portu).</summary>
    public static class OcFiyatBozunum
    {
        public const decimal MaxMarkupPct = 1000m;
        private const decimal Cent = 0.01m;

        private static readonly Dictionary<string, string> KindAliases = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["labor"]=ResourceKind.Labour,["labour"]=ResourceKind.Labour,["wage"]=ResourceKind.Labour,["wages"]=ResourceKind.Labour,
            ["operator"]=ResourceKind.Labour,["crew"]=ResourceKind.Labour,
            ["material"]=ResourceKind.Material,["materials"]=ResourceKind.Material,
            ["machinery"]=ResourceKind.Machinery,["machine"]=ResourceKind.Machinery,["plant"]=ResourceKind.Machinery,
            ["equipment"]=ResourceKind.Equipment,["subcontractor"]=ResourceKind.Subcontract,["subcontract"]=ResourceKind.Subcontract,["sub"]=ResourceKind.Subcontract,
            ["overhead"]=ResourceKind.Other,["other"]=ResourceKind.Other,["misc"]=ResourceKind.Other,
            // Almanca
            ["lohn"]=ResourceKind.Labour,["lohnkosten"]=ResourceKind.Labour,["arbeit"]=ResourceKind.Labour,["arbeitskosten"]=ResourceKind.Labour,
            ["stoffkosten"]=ResourceKind.Material,["baustoff"]=ResourceKind.Material,["baustoffe"]=ResourceKind.Material,
            ["maschine"]=ResourceKind.Machinery,["maschinen"]=ResourceKind.Machinery,["geraet"]=ResourceKind.Equipment,["geraete"]=ResourceKind.Equipment,
            ["vorhaltekosten"]=ResourceKind.Equipment,["nachunternehmer"]=ResourceKind.Subcontract,["sonstiges"]=ResourceKind.Other,["sonstige"]=ResourceKind.Other,
            // Fransızca
            ["main d'oeuvre"]=ResourceKind.Labour,["main-d'oeuvre"]=ResourceKind.Labour,["mo"]=ResourceKind.Labour,
            ["materiau"]=ResourceKind.Material,["materiaux"]=ResourceKind.Material,["fourniture"]=ResourceKind.Material,["fournitures"]=ResourceKind.Material,
            ["engin"]=ResourceKind.Machinery,["engins"]=ResourceKind.Machinery,["materiel"]=ResourceKind.Equipment,
            ["sous-traitant"]=ResourceKind.Subcontract,["sous-traitance"]=ResourceKind.Subcontract,["divers"]=ResourceKind.Other,
            // İspanyolca
            ["mano de obra"]=ResourceKind.Labour,["materiales"]=ResourceKind.Material,["maquinaria"]=ResourceKind.Machinery,
            ["equipo"]=ResourceKind.Equipment,["equipos"]=ResourceKind.Equipment,["subcontrata"]=ResourceKind.Subcontract,["subcontratista"]=ResourceKind.Subcontract,["otros"]=ResourceKind.Other,
            // İtalyanca
            ["manodopera"]=ResourceKind.Labour,["mano d'opera"]=ResourceKind.Labour,["materiale"]=ResourceKind.Material,["materiali"]=ResourceKind.Material,
            ["macchina"]=ResourceKind.Machinery,["macchinari"]=ResourceKind.Machinery,["noli"]=ResourceKind.Machinery,
            ["attrezzatura"]=ResourceKind.Equipment,["attrezzature"]=ResourceKind.Equipment,["subappalto"]=ResourceKind.Subcontract,["subappaltatore"]=ResourceKind.Subcontract,["altro"]=ResourceKind.Other,
            // Rusça
            ["труд"]=ResourceKind.Labour,["рабочие"]=ResourceKind.Labour,["зарплата"]=ResourceKind.Labour,["оплата труда"]=ResourceKind.Labour,["трудозатраты"]=ResourceKind.Labour,
            ["материал"]=ResourceKind.Material,["материалы"]=ResourceKind.Material,["машины"]=ResourceKind.Machinery,["механизмы"]=ResourceKind.Machinery,
            ["оборудование"]=ResourceKind.Equipment,["субподряд"]=ResourceKind.Subcontract,["субподрядчик"]=ResourceKind.Subcontract,["прочее"]=ResourceKind.Other,["прочие"]=ResourceKind.Other,
        };

        public static string CoerceKind(object value)
            => KindAliases.TryGetValue(Convert.ToString(value ?? "")?.Trim().ToLowerInvariant() ?? "", out var k) ? k : ResourceKind.Other;

        public static string KindI18nKey(string kind) => "price_breakdown.kind." + CoerceKind(kind);

        public static decimal Dec(object value, decimal defaultVal = 0m)
        {
            if (value is decimal d) return d;
            if (value == null || value == "") return defaultVal;
            var s = Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim();
            if (string.IsNullOrEmpty(s)) return defaultVal;
            return decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var r) ? r : defaultVal;
        }

        private static decimal ClampPct(decimal v) => v < 0 ? 0m : (v > MaxMarkupPct ? MaxMarkupPct : v);

        /// <summary>Duvar/iskonto zinciri: direct + overhead + risk + profit.</summary>
        public static PriceBreakdown BuildBreakdown(string positionRef, string description, string unit, object positionQuantity,
            IEnumerable<object> components, object overheadPct = null, object riskPct = null, object profitPct = null, string currency = "EUR")
        {
            var comps = new List<CostComponent>();
            foreach (var raw in components ?? Enumerable.Empty<object>())
            {
                if (raw is CostComponent cc) { comps.Add(cc.Normalised()); continue; }
                var dict = raw as IDictionary<string, object>;
                object Get(params string[] keys) { foreach (var k in keys) if (dict != null && dict.TryGetValue(k, out var v)) return v; return null; }
                comps.Add(new CostComponent {
                    Kind = CoerceKind(Get("kind","resource_type")),
                    Description = (Get("description","name") as string) ?? "-",
                    Quantity = Dec(Get("quantity","factor"), 1m),
                    UnitCost = Dec(Get("unit_cost","unit_rate","price")),
                    Unit = (Get("unit") as string) ?? "",
                    Amount = Get("amount") != null && Get("amount") != "" ? Dec(Get("amount")) : 0m,
                }.Normalised());
            }
            if (comps.Count == 0) throw new MeasurementError("a price breakdown needs at least one cost component");
            return new PriceBreakdown {
                PositionRef = (positionRef ?? "").Trim(),
                Description = (description ?? "").Trim(),
                Unit = unit ?? "",
                PositionQuantity = Dec(positionQuantity, 1m),
                Components = comps,
                OverheadPct = ClampPct(Dec(overheadPct)),
                RiskPct = ClampPct(Dec(riskPct)),
                ProfitPct = ClampPct(Dec(profitPct)),
                Currency = string.IsNullOrWhiteSpace(currency) ? "EUR" : currency.Trim(),
            };
        }

        private static decimal MarkupPct(IEnumerable<IDictionary<string, object>> markups, string category)
        {
            decimal total = 0m;
            foreach (var m in markups ?? Enumerable.Empty<IDictionary<string, object>>())
            {
                var cat = (m.TryGetValue("category", out var c) ? Convert.ToString(c) : "")?.Trim().ToLowerInvariant();
                if (cat != category) continue;
                var mt = (m.TryGetValue("markup_type", out var t) ? Convert.ToString(t) : "percentage")?.Trim().ToLowerInvariant();
                if (mt != "percentage") continue;
                total += Dec(m.TryGetValue("percentage", out var p) ? p : null);
            }
            return total;
        }

        /// <summary>Bir BOQ pozisyonundan fiyat dökümü kurar (mapping.py).</summary>
        public static PriceBreakdown FromPosition(IDictionary<string, object> position,
            IEnumerable<IDictionary<string, object>> markups = null, object overheadPct = null, object profitPct = null, string currency = null)
        {
            var meta = (position.TryGetValue("metadata_", out var m) && m is IDictionary<string,object> md) ? md
                : (position.TryGetValue("metadata", out var m2) && m2 is IDictionary<string,object> md2) ? md2
                : new Dictionary<string, object>();
            var resources = (meta.TryGetValue("resources", out var resObj) && resObj is IEnumerable<object> ro) ? ro.Cast<IDictionary<string,object>>().ToList() : new List<IDictionary<string,object>>();
            var qty = Dec(position.TryGetValue("quantity", out var q) ? q : null, 1m);
            var cur = currency ?? (position.TryGetValue("currency", out var c) ? Convert.ToString(c) : null) ?? (resources.Count>0 ? Convert.ToString(resources[0].TryGetValue("currency", out var rc) ? rc : null) : null) ?? "EUR";

            var components = new List<object>();
            foreach (var res in resources)
            {
                var perUnit = Dec(res.TryGetValue("total", out var t) ? t : null);
                if (perUnit == 0m)
                    perUnit = Dec(res.TryGetValue("quantity", out var rq) ? rq : null, 1m) * Dec(res.TryGetValue("unit_rate", out var ur) ? ur : null);
                components.Add(new CostComponent {
                    Kind = (res.TryGetValue("type", out var ty) ? ty : res.TryGetValue("resource_type", out var rt) ? rt : null) as string,
                    Description = (res.TryGetValue("name", out var n) ? n : res.TryGetValue("description", out var d) ? d : "-") as string ?? "-",
                    Unit = (res.TryGetValue("unit", out var u) ? u : "") as string ?? "",
                    Quantity = Dec(res.TryGetValue("quantity", out var rq2) ? rq2 : null, 1m),
                    UnitCost = Dec(res.TryGetValue("unit_rate", out var ur2) ? ur2 : null),
                    Amount = perUnit,
                });
            }
            if (components.Count == 0)
            {
                components.Add(new CostComponent {
                    Kind = "other",
                    Description = (position.TryGetValue("description", out var pd) ? pd : "Unit rate") as string ?? "Unit rate",
                    Unit = (position.TryGetValue("unit", out var pu) ? pu : "") as string ?? "",
                    Quantity = 1m,
                    UnitCost = Dec(position.TryGetValue("unit_rate", out var pur) ? pur : null),
                    Amount = Dec(position.TryGetValue("unit_rate", out var pur2) ? pur2 : null),
                });
            }

            var oh = overheadPct != null ? Dec(overheadPct) : MarkupPct(markups, "overhead");
            var pr = profitPct != null ? Dec(profitPct) : MarkupPct(markups, "profit");

            return BuildBreakdown(
                (position.TryGetValue("ordinal", out var o) ? o : position.TryGetValue("reference_code", out var rc2) ? rc2 : "") as string ?? "",
                (position.TryGetValue("description", out var pd2) ? pd2 : "") as string ?? "",
                (position.TryGetValue("unit", out var pu2) ? pu2 : "") as string ?? "",
                qty, components, oh, pr, 0m, cur);
        }
    }
}