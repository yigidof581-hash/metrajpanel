// ocERP portu: modules/waste_factors/waste_math.py
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Sadece saf hesap kismi alindi; servis/ORM katmani alinmadi.
// Kural: brut = net x faktor, faktor >= 1 (1.10 = %10 fazla siparis).
// Tum degerler decimal; 4 ondalik, ROUND_HALF_UP (away-from-zero).
using System;
using System.Collections.Generic;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>
    /// Fire (zayiat) faktoru motoru — net olcumden brut siparis miktarina.
    /// </summary>
    public static class OcFire
    {
        // Miktarlar 4 ondalikta tasinir (metraj/kesif tablosuyla ayni hassasiyet).
        public static readonly decimal QtyPlaces = 0.0001m;
        // Faktor en az 1 olmali; 1'den kucuk faktor miktari dusurur.
        public static readonly decimal FactorMin = 1m;
        // Kutuphanede karsiligi olmayan kategori: net miktar oldugu gibi gecer.
        public static readonly decimal DefaultFactor = 1.0m;

        /// <summary>Miktari 4 ondaliga, yarim-yukari yuvarlar.</summary>
        public static decimal QuantizeQty(decimal value)
        {
            return Math.Round(value, 4, MidpointRounding.AwayFromZero);
        }

        /// <summary>Kategori anahtarini sadelestirir: kirpar, kucuk harfe cevirir.</summary>
        public static string NormalizeCategory(string category)
        {
            return (category ?? string.Empty).Trim().ToLowerInvariant();
        }

        /// <summary>Tek satir icin brut miktar: brut = net x faktor (4 ondalik).</summary>
        public static decimal Apply(decimal netQty, decimal factor)
        {
            return QuantizeQty(netQty * factor);
        }

        /// <summary>Kategori icin faktoru buyuk/kucuk harf duyarsiz cozer.</summary>
        /// <returns>(faktor, eslesti_mi)</returns>
        public static (decimal factor, bool matched) ResolveFactor(
            string category,
            IReadOnlyDictionary<string, decimal> factors,
            decimal? @default = null)
        {
            var def = @default ?? DefaultFactor;
            var lookup = BuildLookup(factors);
            var key = NormalizeCategory(category);
            if (lookup.TryGetValue(key, out var value))
                return (value, true);
            return (def, false);
        }

        /// <summary>Her net satiri brute cevirir; faktoru kategoriye gore cozer.</summary>
        public static IList<GrossLine> BatchNetToGross(
            IEnumerable<NetLine> lines,
            IReadOnlyDictionary<string, decimal> factors,
            decimal? @default = null)
        {
            var def = @default ?? DefaultFactor;
            var lookup = BuildLookup(factors);
            var result = new List<GrossLine>();
            if (lines == null) return result;

            foreach (var line in lines)
            {
                var key = NormalizeCategory(line.Category);
                var matched = lookup.TryGetValue(key, out var f);
                var factor = matched ? f : def;
                result.Add(new GrossLine
                {
                    Category = line.Category,
                    NetQty = QuantizeQty(line.NetQty),
                    Factor = factor,
                    GrossQty = Apply(line.NetQty, factor),
                    Matched = matched
                });
            }
            return result;
        }

        private static Dictionary<string, decimal> BuildLookup(IReadOnlyDictionary<string, decimal> factors)
        {
            var lookup = new Dictionary<string, decimal>(StringComparer.Ordinal);
            if (factors == null) return lookup;
            foreach (var kv in factors)
                lookup[NormalizeCategory(kv.Key)] = kv.Value;
            return lookup;
        }
    }

    /// <summary>Toplu cevrim icin tek net satir.</summary>
    public sealed class NetLine
    {
        public string Category { get; set; } = string.Empty;
        public decimal NetQty { get; set; }
    }

    /// <summary>Cevrilmis satir: cozulen faktor ve brut miktar.</summary>
    public sealed class GrossLine
    {
        public string Category { get; set; } = string.Empty;
        public decimal NetQty { get; set; }
        public decimal Factor { get; set; }
        public decimal GrossQty { get; set; }
        // Matched false ise kategori kutuphanede yoktu, varsayilan faktor (1.0) kullanildi.
        public bool Matched { get; set; }
    }
}