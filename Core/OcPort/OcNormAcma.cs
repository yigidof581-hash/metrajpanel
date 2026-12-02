// ocERP portu: modules/norm_expansion/expand_math.py (saf kısım)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Üretim normu açma: birim katsayıları (işçilik-saat, makine-saat, malzeme) × miktar
// → fiyatlanmamış kaynak talebi. Tüm aritmetik decimal; 4dp ROUND_HALF_UP. float reddedilir.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Bir malzemenin birim başına talebi.</summary>
    public sealed class MalzemeKatsayisi
    {
        public string Name { get; set; } = "";
        public string Unit { get; set; } = "";
        public decimal QtyPerUnit { get; set; }
    }

    /// <summary>Bir iş kaleminin birim başına üretim norm katsayıları.</summary>
    public sealed class NormKatsayilari
    {
        public decimal LaborHoursPerUnit { get; set; }
        public decimal MachineHoursPerUnit { get; set; }
        public List<MalzemeKatsayisi> Materials { get; set; } = new List<MalzemeKatsayisi>();
    }

    /// <summary>Açılmış, fiyatlanmamış malzeme talebi.</summary>
    public sealed class MalzemeTalebi
    {
        public string Name { get; set; } = "";
        public string Unit { get; set; } = "";
        public decimal Qty { get; set; }
    }

    /// <summary>Miktarın arkasındaki fiyatlanmamış kaynak talebi.</summary>
    public sealed class AcmaSonucu
    {
        public decimal LaborHours { get; set; }
        public decimal MachineHours { get; set; }
        public List<MalzemeTalebi> Materials { get; set; } = new List<MalzemeTalebi>();
    }

    /// <summary>Norm açma (expand) saf mantık.</summary>
    public static class OcNormAcma
    {
        public const decimal Quant = 0.0001m; // 4dp

        /// <summary>Katsayı/miktarı finite Decimal'e çevir; float/bool/NaN reddedilir.</summary>
        public static decimal ToDecimal(object value)
        {
            if (value == null) throw new MeasurementError("coefficient must not be null");
            if (value is bool) throw new MeasurementError("coefficient must not be a bool");
            if (value is float || value is double) throw new MeasurementError("coefficient must be Decimal/int/string, not float");
            decimal dec;
            if (value is decimal d) dec = d;
            else
            {
                var s = Convert.ToString(value, CultureInfo.InvariantCulture);
                if (!decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out dec))
                    throw new MeasurementError("invalid decimal value: " + s);
            }
            return dec;
        }

        private static decimal Q4(decimal v) => Math.Round(v, 4, MidpointRounding.AwayFromZero);

        /// <summary>Bir iş kaleminin miktarını fiyatlanmamış kaynak talebine açar.</summary>
        public static AcmaSonucu Expand(NormKatsayilari norm, object quantity)
        {
            var qty = ToDecimal(quantity);
            if (qty < 0) throw new MeasurementError("quantity must be non-negative");
            var r = new AcmaSonucu
            {
                LaborHours = Q4(ToDecimal(norm.LaborHoursPerUnit) * qty),
                MachineHours = Q4(ToDecimal(norm.MachineHoursPerUnit) * qty),
            };
            foreach (var m in norm.Materials)
            {
                r.Materials.Add(new MalzemeTalebi
                {
                    Name = m.Name,
                    Unit = m.Unit,
                    Qty = Q4(ToDecimal(m.QtyPerUnit) * qty),
                });
            }
            return r;
        }

        /// <summary>Çoklu (norm, miktar) çiftini açar (sırayı korur).</summary>
        public static List<AcmaSonucu> ExpandMany(IEnumerable<KeyValuePair<NormKatsayilari, object>> pairs)
        {
            var list = new List<AcmaSonucu>();
            foreach (var kv in pairs) list.Add(Expand(kv.Key, kv.Value));
            return list;
        }
    }
}