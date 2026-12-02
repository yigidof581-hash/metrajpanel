// ocERP portu: modules/norm_expansion/price_math.py (saf kısım)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Birim fiyat build-up: işçilik-saat × saat ücreti + makine-saat × makine ücreti +
// her malzeme (net→brüt fire × birim maliyet). Toplam = birim fiyat. Decimal, 4dp.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Bir malzeme katsayısı için çözülmüş birim maliyet.</summary>
    public sealed class MalzemeFiyati
    {
        public decimal? UnitCost { get; set; }          // null = eşleşme yok (fiyatlanmamış)
        public string CostItemId { get; set; } = "";
        public string MatchedDescription { get; set; } = "";
        public decimal WasteFactor { get; set; } = 1m;  // net→brüt (>=1)
        public bool WasteMatched { get; set; }
        public string MatchMethod { get; set; } = "";
        public decimal? MatchConfidence { get; set; }
        public string MatchedCode { get; set; } = "";
        public string MatchedSource { get; set; } = "";
        public string PriceAsOf { get; set; } = "";
        public bool NeedsReview { get; set; }
    }

    /// <summary>Birim fiyat build-up'ın bir satırı.</summary>
    public sealed class FiyatSatiri
    {
        public string ResourceType { get; set; } = "";
        public string Kind { get; set; } = "";
        public string Description { get; set; } = "";
        public string Unit { get; set; } = "";
        public decimal Quantity { get; set; }
        public decimal UnitCost { get; set; }
        public decimal Total { get; set; }
        public bool Priced { get; set; }
        public decimal NetQty { get; set; }
        public decimal WastePct { get; set; }
        public decimal GrossQty { get; set; }
        public bool WasteMatched { get; set; }
        public string PriceSource { get; set; } = "";
        public decimal? MatchConfidence { get; set; }
        public string MatchedDescription { get; set; } = "";
        public string MatchedCode { get; set; } = "";
        public string MatchedSource { get; set; } = "";
        public string PriceAsOf { get; set; } = "";
        public bool NeedsReview { get; set; }
        public string Note { get; set; } = "";
        public string CostItemId { get; set; } = "";
    }

    /// <summary>Birim fiyat build-up sonucu.</summary>
    public sealed class FiyatBuildUp
    {
        public List<FiyatSatiri> Lines { get; set; } = new List<FiyatSatiri>();
        public decimal LaborCost { get; set; }
        public decimal MachineCost { get; set; }
        public decimal MaterialCost { get; set; }
        public decimal UnitRate { get; set; }
        public string Currency { get; set; } = "";
        public List<string> Unpriced { get; set; } = new List<string>();
        public List<string> NeedsReview { get; set; } = new List<string>();
        public bool Complete => Unpriced.Count == 0;
    }

    /// <summary>Norm fiyatlandırma (price_build_up) saf mantık.</summary>
    public static class OcFiyatKur
    {
        public const string Labor = "labor";
        public const string Equipment = "equipment";
        public const string Material = "material";
        public const string Unpriced = "unpriced";

        private static decimal Q4(decimal v) => Math.Round(v, 4, MidpointRounding.AwayFromZero);

        private static FiyatSatiri PriceLine(
            string resourceType, string description, string unit, decimal quantity,
            decimal? rate, string unpricedNote, decimal wasteFactor, bool wasteMatched,
            string priceSource, decimal? matchConfidence, string matchedDescription,
            string matchedCode, string matchedSource, string priceAsOf, bool needsReview,
            string costItemId = "")
        {
            var qty = Q4(quantity);
            var factor = wasteFactor < 1m ? 1m : wasteFactor; // FactorMin=1
            var gross = Q4(qty * factor);
            var wastePct = Q4((factor - 1m) * 100m);
            var kind = resourceType; // coerce_kind: labor/equipment/material = kimlik
            if (rate == null)
            {
                return new FiyatSatiri
                {
                    ResourceType = resourceType, Kind = kind, Description = description, Unit = unit,
                    Quantity = qty, UnitCost = 0m, Total = 0m, Priced = false,
                    NetQty = qty, WastePct = wastePct, GrossQty = gross, WasteMatched = wasteMatched,
                    PriceSource = Unpriced, MatchConfidence = null, MatchedDescription = matchedDescription,
                    MatchedCode = matchedCode, MatchedSource = matchedSource, PriceAsOf = priceAsOf,
                    NeedsReview = false, Note = unpricedNote, CostItemId = costItemId,
                };
            }
            var unitCost = Q4(rate.Value);
            return new FiyatSatiri
            {
                ResourceType = resourceType, Kind = kind, Description = description, Unit = unit,
                Quantity = qty, UnitCost = unitCost, Total = Q4(gross * unitCost), Priced = true,
                NetQty = qty, WastePct = wastePct, GrossQty = gross, WasteMatched = wasteMatched,
                PriceSource = priceSource, MatchConfidence = matchConfidence, MatchedDescription = matchedDescription,
                MatchedCode = matchedCode, MatchedSource = matchedSource, PriceAsOf = priceAsOf,
                NeedsReview = needsReview, Note = "", CostItemId = costItemId,
            };
        }

        /// <summary>Normun birim katsayılarını birim fiyata çevirir.</summary>
        public static FiyatBuildUp PriceBuildUp(
            NormKatsayilari norm,
            decimal? laborRate,
            decimal? machineRate,
            IList<MalzemeFiyati> materialPrices,
            string laborDescription = "Labour",
            string laborUnit = "h",
            string machineDescription = "Machine / equipment",
            string machineUnit = "h",
            string currency = "",
            string laborRateSource = "",
            string laborRateLabel = "",
            string machineRateSource = "",
            string machineRateLabel = "")
        {
            if (materialPrices == null) materialPrices = new List<MalzemeFiyati>();
            if (materialPrices.Count != norm.Materials.Count)
                throw new MeasurementError("material_prices (" + materialPrices.Count + ") must align with norm.materials (" + norm.Materials.Count + ")");

            var lines = new List<FiyatSatiri>();
            var unpriced = new List<string>();
            var needsReview = new List<string>();

            var laborQty = norm.LaborHoursPerUnit;
            if (laborQty > 0)
            {
                var line = PriceLine(Labor, laborDescription, laborUnit, laborQty, laborRate,
                    "no labour rate resolved", 1m, false, laborRateSource,
                    laborRate == null ? (decimal?)null : 1m, laborRateLabel, "", "", "", false);
                lines.Add(line);
                if (!line.Priced) unpriced.Add(line.Description);
            }

            var machineQty = norm.MachineHoursPerUnit;
            if (machineQty > 0)
            {
                var line = PriceLine(Equipment, machineDescription, machineUnit, machineQty, machineRate,
                    "no equipment rate resolved", 1m, false, machineRateSource,
                    machineRate == null ? (decimal?)null : 1m, machineRateLabel, "", "", "", false);
                lines.Add(line);
                if (!line.Priced) unpriced.Add(line.Description);
            }

            for (int i = 0; i < norm.Materials.Count; i++)
            {
                var coeff = norm.Materials[i];
                var price = materialPrices[i];
                var line = PriceLine(Material, coeff.Name, coeff.Unit, coeff.QtyPerUnit, price.UnitCost,
                    "no matching cost item", price.WasteFactor, price.WasteMatched, price.MatchMethod,
                    price.MatchConfidence, price.MatchedDescription, price.MatchedCode, price.MatchedSource,
                    price.PriceAsOf, price.NeedsReview, price.CostItemId);
                lines.Add(line);
                if (!line.Priced) unpriced.Add(line.Description);
                else if (line.NeedsReview) needsReview.Add(line.Description);
            }

            decimal laborCost = Q4(lines.Where(l => l.ResourceType == Labor).Sum(l => l.Total));
            decimal machineCost = Q4(lines.Where(l => l.ResourceType == Equipment).Sum(l => l.Total));
            decimal materialCost = Q4(lines.Where(l => l.ResourceType == Material).Sum(l => l.Total));
            decimal unitRate = Q4(laborCost + machineCost + materialCost);

            return new FiyatBuildUp
            {
                Lines = lines,
                LaborCost = laborCost,
                MachineCost = machineCost,
                MaterialCost = materialCost,
                UnitRate = unitRate,
                Currency = currency,
                Unpriced = unpriced,
                NeedsReview = needsReview,
            };
        }
    }
}