// ocERP portu: modules/price_breakdown/presets.py (saf kısım)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Fiyat dökümü sunum preset'leri: 6 ülke/standart preset (international/efb/nrm/us_bid/hu_anyag_dij/cost_plus)
// + EFB221 görünümü + Markdown/CSV render. Model değişmez, sadece etiketleme/sıralama.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Sunum preset'i (etiketleme + sıralama).</summary>
    public sealed class FiyatPreset
    {
        public string Name { get; set; } = "";
        public string Label { get; set; } = "";
        public string Region { get; set; } = "";
        public List<(string Kind, string Label)> KindLabels { get; set; } = new List<(string, string)>();
        public string LabelI18nKey => "price_breakdown.preset." + Name;
    }

    /// <summary>Fiyat dökümü preset'leri (presets.py portu).</summary>
    public static class OcFiyatPreset
    {
        private static readonly FiyatPreset International = new FiyatPreset {
            Name="international", Label="Unit price analysis", Region="international",
            KindLabels = new List<(string,string)> {
                (ResourceKind.Labour,"Labour"),(ResourceKind.Material,"Material"),(ResourceKind.Machinery,"Machinery"),
                (ResourceKind.Equipment,"Equipment"),(ResourceKind.Subcontract,"Subcontract"),(ResourceKind.Other,"Other"),
            },
        };
        private static readonly FiyatPreset Efb = new FiyatPreset {
            Name="efb", Label="EFB price sheets (221/222/223)", Region="DE",
            KindLabels = new List<(string,string)> {
                (ResourceKind.Labour,"Lohnkosten (221)"),(ResourceKind.Material,"Stoffkosten (223)"),(ResourceKind.Machinery,"Geraetekosten"),
                (ResourceKind.Equipment,"Vorhaltekosten"),(ResourceKind.Subcontract,"Nachunternehmerleistungen (222)"),(ResourceKind.Other,"Sonstige Kosten"),
            },
        };
        private static readonly FiyatPreset Nrm = new FiyatPreset {
            Name="nrm", Label="Detailed rate (NRM / CESMM)", Region="UK",
            KindLabels = new List<(string,string)> {
                (ResourceKind.Labour,"Labour"),(ResourceKind.Material,"Materials"),(ResourceKind.Machinery,"Plant"),
                (ResourceKind.Equipment,"Temporary works / hire"),(ResourceKind.Subcontract,"Sublet"),(ResourceKind.Other,"Other"),
            },
        };
        private static readonly FiyatPreset UsBid = new FiyatPreset {
            Name="us_bid", Label="Bid cost breakdown", Region="US",
            KindLabels = new List<(string,string)> {
                (ResourceKind.Labour,"Labor"),(ResourceKind.Material,"Material"),(ResourceKind.Machinery,"Equipment"),
                (ResourceKind.Equipment,"Small tools and consumables"),(ResourceKind.Subcontract,"Subcontractor"),(ResourceKind.Other,"Other direct cost"),
            },
        };
        private static readonly FiyatPreset HuAnyagDij = new FiyatPreset {
            Name="hu_anyag_dij", Label="Anyag és díj bontás (material and fee split)", Region="HU",
            KindLabels = new List<(string,string)> {
                (ResourceKind.Material,"Anyag"),(ResourceKind.Labour,"Díj - munkadíj"),(ResourceKind.Machinery,"Díj - gépköltség"),
                (ResourceKind.Equipment,"Díj - eszközköltség"),(ResourceKind.Subcontract,"Díj - alvállalkozói teljesítés"),(ResourceKind.Other,"Díj - egyéb költség"),
            },
        };
        private static readonly FiyatPreset CostPlus = new FiyatPreset {
            Name="cost_plus", Label="Cost-plus breakdown", Region="international",
            KindLabels = new List<(string,string)> {
                (ResourceKind.Labour,"Labour cost"),(ResourceKind.Material,"Material cost"),(ResourceKind.Machinery,"Machinery cost"),
                (ResourceKind.Equipment,"Equipment cost"),(ResourceKind.Subcontract,"Subcontract cost"),(ResourceKind.Other,"Other cost"),
            },
        };

        private static readonly Dictionary<string, FiyatPreset> Presets = new Dictionary<string, FiyatPreset>(StringComparer.Ordinal)
        {
            ["international"]=International, ["efb"]=Efb, ["nrm"]=Nrm, ["us_bid"]=UsBid, ["hu_anyag_dij"]=HuAnyagDij, ["cost_plus"]=CostPlus,
        };

        private static readonly Dictionary<string, string> RegionAliases = new Dictionary<string, string>(StringComparer.Ordinal) { ["GB"]="UK" };

        private static readonly Dictionary<string, string> PresetByRegion = BuildRegionMap();
        private static Dictionary<string, string> BuildRegionMap()
        {
            var m = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var p in Presets.Values)
                if (!string.IsNullOrEmpty(p.Region) && p.Region.ToLowerInvariant() != "international")
                    m[p.Region.ToUpperInvariant()] = p.Name;
            return m;
        }

        public static FiyatPreset GetPreset(string name)
            => Presets.TryGetValue((name ?? "").Trim().ToLowerInvariant(), out var p) ? p : International;

        /// <summary>Ülke koduna göre preset adı (GB→UK; bilinmeyen→international).</summary>
        public static string PresetForCountry(string countryCode)
        {
            var code = (countryCode ?? "").Trim().ToUpperInvariant();
            if (code.Length == 0) return International.Name;
            var region = RegionAliases.TryGetValue(code, out var r) ? r : code;
            return PresetByRegion.TryGetValue(region, out var name) ? name : International.Name;
        }

        private static string Q(decimal v, int dp) => Math.Round(v, dp, MidpointRounding.AwayFromZero).ToString("F" + dp, CultureInfo.InvariantCulture);

        /// <summary>EFB 221 tarzı görünüm (kategori toplamları + markup).</summary>
        public static Dictionary<string, object> Efb221View(PriceBreakdown bd)
        {
            var kt = bd.KindTotals();
            var rows = new List<object>();
            foreach (var (kind, label) in Efb.KindLabels)
                rows.Add(new Dictionary<string, object> { ["kind"]=kind, ["label"]=label, ["amount"]=Q(kt.TryGetValue(kind, out var v) ? v : 0m, 2) });
            return new Dictionary<string, object> {
                ["position_ref"]=bd.PositionRef, ["unit"]=bd.Unit, ["currency"]=bd.Currency, ["rows"]=rows,
                ["direct_unit_cost"]=Q(bd.DirectUnitCost,2), ["overhead_amount"]=Q(bd.OverheadAmount,2),
                ["risk_amount"]=Q(bd.RiskAmount,2), ["profit_amount"]=Q(bd.ProfitAmount,2), ["unit_rate"]=Q(bd.UnitRate,2),
            };
        }

        /// <summary>Markdown fiyat dökümü tablosu.</summary>
        public static string RenderMarkdown(PriceBreakdown bd, string preset = "international")
        {
            var p = GetPreset(preset);
            var cur = bd.Currency;
            var labelByKind = p.KindLabels.ToDictionary(k => k.Kind, k => k.Label);
            var sb = new StringBuilder();
            sb.AppendLine("# " + p.Label + ": " + bd.PositionRef + " " + bd.Description);
            sb.AppendLine();
            sb.AppendLine("Unit: " + bd.Unit + "   Quantity: " + bd.PositionQuantity + "   Currency: " + cur);
            sb.AppendLine();
            sb.AppendLine("| Resource | Description | Qty | Unit cost | Amount |");
            sb.AppendLine("| --- | --- | ---: | ---: | ---: |");
            foreach (var c in bd.Components)
            {
                var lbl = labelByKind.TryGetValue(c.Kind, out var l) ? l : c.Kind;
                sb.AppendLine("| " + lbl + " | " + c.Description + " | " + c.Quantity + " | " + Q(c.UnitCost,2) + " | " + Q(c.Amount,2) + " |");
            }
            sb.AppendLine();
            sb.AppendLine("Direct cost per unit: " + Q(bd.DirectUnitCost,2) + " " + cur);
            if (bd.OverheadPct != 0) sb.AppendLine("Overhead (" + bd.OverheadPct + "%): " + Q(bd.OverheadAmount,2) + " " + cur);
            if (bd.RiskPct != 0) sb.AppendLine("Risk (" + bd.RiskPct + "%): " + Q(bd.RiskAmount,2) + " " + cur);
            if (bd.ProfitPct != 0) sb.AppendLine("Profit (" + bd.ProfitPct + "%): " + Q(bd.ProfitAmount,2) + " " + cur);
            sb.AppendLine("Unit rate: " + Q(bd.UnitRate,2) + " " + cur);
            sb.AppendLine("Position total: " + Q(bd.PositionTotal,2) + " " + cur);
            return sb.ToString();
        }

        /// <summary>CSV fiyat dökümü.</summary>
        public static string RenderCsv(PriceBreakdown bd, string preset = "international")
        {
            var p = GetPreset(preset);
            var cur = bd.Currency;
            var labelByKind = p.KindLabels.ToDictionary(k => k.Kind, k => k.Label);
            var sb = new StringBuilder();
            void Row(params string[] cols) => sb.AppendLine(string.Join(",", cols.Select(Esc)));
            string Esc(string s) => (s ?? "").Contains(",") || (s ?? "").Contains("\"") ? "\"" + (s ?? "").Replace("\"","\"\"") + "\"" : (s ?? "");
            Row("Price analysis", p.Label);
            Row("Position", bd.PositionRef, bd.Description);
            Row("Unit", bd.Unit, "Quantity", bd.PositionQuantity.ToString(), "Currency", cur);
            Row();
            Row("Kind","Description","Unit","Quantity","Unit cost","Amount");
            foreach (var c in bd.Components)
            {
                var lbl = labelByKind.TryGetValue(c.Kind, out var l) ? l : c.Kind;
                Row(lbl, c.Description, c.Unit, Q(c.Quantity,4), Q(c.UnitCost,2), Q(c.Amount,2));
            }
            Row();
            Row("Direct cost per unit","","","","",Q(bd.DirectUnitCost,2));
            Row("Overhead (" + bd.OverheadPct + "%)","","","","",Q(bd.OverheadAmount,2));
            Row("Risk (" + bd.RiskPct + "%)","","","","",Q(bd.RiskAmount,2));
            Row("Profit (" + bd.ProfitPct + "%)","","","","",Q(bd.ProfitAmount,2));
            Row("Unit rate","","","","",Q(bd.UnitRate,2));
            Row("Position total","","","","",Q(bd.PositionTotal,2));
            return sb.ToString();
        }
    }
}