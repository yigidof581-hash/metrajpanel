// ocERP portu: modules/measurement_book/service.py (saf kısım; DB/FastAPI katmanı alınmadı)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Keşif/mizanpaj: No×L×B×H miktar + poz bazlı kümülatif ölçülen/kontrol edilen + %mesafe + value_to_date.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Bir ölçüm (mizanpaj) girişi.</summary>
    public sealed class OlcumGirisi
    {
        public string BoqPositionId { get; set; } = "";
        public decimal Quantity { get; set; }
        public decimal? CheckQuantity { get; set; }
        public string CheckStatus { get; set; } = "unchecked"; // "checked" | "disputed" | "unchecked"
    }

    /// <summary>BOQ pozisyonu (ölçülecek kalem).</summary>
    public sealed class Pozisyon
    {
        public string Id { get; set; } = "";
        public string BoqId { get; set; } = "";
        public string Ordinal { get; set; } = "";
        public string Description { get; set; } = "";
        public string Unit { get; set; } = "";
        public decimal Quantity { get; set; }
        public decimal UnitRate { get; set; }
        public string ParentId { get; set; } = "";
    }

    /// <summary>Poz bazlı özet satırı (running bill).</summary>
    public sealed class OzetSatir
    {
        public string BoqPositionId { get; set; } = "";
        public string BoqId { get; set; } = "";
        public string Ordinal { get; set; } = "";
        public string Description { get; set; } = "";
        public string Unit { get; set; } = "";
        public decimal BoqQuantity { get; set; }
        public decimal UnitRate { get; set; }
        public decimal MeasuredQuantity { get; set; }
        public decimal CheckedQuantity { get; set; }
        public int EntryCount { get; set; }
        public int UncheckedCount { get; set; }
        public decimal PercentMeasured { get; set; }
        public decimal ValueToDate { get; set; }
    }

    /// <summary>Ölçüm defteri (measurement book) saf mantık.</summary>
    public static class OcOlcumDefteri
    {
        public const decimal QtyPlaces = 0.0001m;  // 4dp
        public const decimal MoneyPlaces = 0.01m;   // 2dp
        private const decimal Hundred = 100m;

        /// <summary>BOQ string/sayıyı Decimal oku; okunamayan 0.</summary>
        public static decimal ToDec(object value)
        {
            var s = Convert.ToString(value, CultureInfo.InvariantCulture);
            s = (s ?? "").Trim();
            if (s.Length == 0) s = "0";
            return decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var r) ? r : 0m;
        }

        /// <summary>Bir ölçüm satırının miktarı: direkt miktar veya No×L×B×H. Eksik boyut=1.</summary>
        public static decimal ComputeQuantity(decimal? length, decimal? breadth, decimal? height, decimal? number, decimal? directQuantity)
        {
            if (directQuantity != null)
                return Math.Round(directQuantity.Value, 4, MidpointRounding.AwayFromZero);
            var dims = new[] { length, breadth, height };
            bool anyDim = length != null || breadth != null || height != null;
            if (!anyDim && number == null)
                throw new MeasurementError("Give at least one dimension, a number, or a direct quantity");
            decimal qty = number ?? 1m;
            foreach (var d in dims) if (d != null) qty *= d.Value;
            return Math.Round(qty, 4, MidpointRounding.AwayFromZero);
        }

        /// <summary>Kontrol edilen girişin katkısı: kontrol değeri varsa onu, yoksa ölçülen.</summary>
        public static decimal AcceptedQuantity(OlcumGirisi e)
            => e.CheckQuantity ?? e.Quantity;

        /// <summary>Poz bazlı kümülatif ölçülen/kontrol + %mesafe + value_to_date (running bill).</summary>
        public static List<OzetSatir> Summarize(IEnumerable<Pozisyon> positions, IEnumerable<OlcumGirisi> entries)
        {
            var byPos = new Dictionary<string, List<OlcumGirisi>>(StringComparer.Ordinal);
            foreach (var e in entries)
            {
                if (!byPos.TryGetValue(e.BoqPositionId, out var l)) { l = new List<OlcumGirisi>(); byPos[e.BoqPositionId] = l; }
                l.Add(e);
            }
            var outp = new List<OzetSatir>();
            foreach (var p in positions)
            {
                var rows = byPos.TryGetValue(p.Id, out var r) ? r : new List<OlcumGirisi>();
                decimal measured = 0m;
                foreach (var e in rows) measured += e.Quantity;
                decimal checkedQ = 0m;
                foreach (var e in rows) if (e.CheckStatus == "checked") checkedQ += AcceptedQuantity(e);
                decimal pct = p.Quantity > 0
                    ? Math.Round(measured / p.Quantity * Hundred, 2, MidpointRounding.AwayFromZero)
                    : 0m;
                int uncheckedCount = 0;
                foreach (var e in rows) if (e.CheckStatus != "checked") uncheckedCount++;
                outp.Add(new OzetSatir
                {
                    BoqPositionId = p.Id,
                    BoqId = p.BoqId,
                    Ordinal = p.Ordinal ?? "",
                    Description = p.Description ?? "",
                    Unit = p.Unit ?? "",
                    BoqQuantity = p.Quantity,
                    UnitRate = p.UnitRate,
                    MeasuredQuantity = measured,
                    CheckedQuantity = checkedQ,
                    EntryCount = rows.Count,
                    UncheckedCount = uncheckedCount,
                    PercentMeasured = pct,
                    ValueToDate = Math.Round(checkedQ * p.UnitRate, 2, MidpointRounding.AwayFromZero),
                });
            }
            return outp;
        }

        /// <summary>Kontrol edilen miktarların toplam değeri (running bill total_value).</summary>
        public static decimal ToplamDeger(IEnumerable<OzetSatir> satirlar)
        {
            decimal t = 0m;
            foreach (var s in satirlar) t += s.ValueToDate;
            return t;
        }
    }
}