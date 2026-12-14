using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace MetrajPanel.Core.Motor
{
    /// <summary>
    /// Özet satırı: gruplanmış metraj kalemi.
    /// </summary>
    public sealed class OzetSatiri
    {
        public string GrupAnahtari { get; }
        public string GrupEtiketi { get; }
        public string Kategori { get; }
        public double Toplam { get; }
        public string Birim { get; }
        public int Adet { get; }
        public IReadOnlyList<MetrajKalemi> AltKalemler { get; }

        public OzetSatiri(
            string grupAnahtari,
            string grupEtiketi,
            string kategori,
            double toplam,
            string birim,
            int adet,
            IReadOnlyList<MetrajKalemi> altKalemler)
        {
            GrupAnahtari = grupAnahtari ?? "";
            GrupEtiketi = grupEtiketi ?? "";
            Kategori = kategori ?? "";
            Toplam = toplam;
            Birim = birim ?? "";
            Adet = adet;
            AltKalemler = altKalemler ?? Array.Empty<MetrajKalemi>();
        }
    }

    /// <summary>
    /// Ham metraj kalemi (lineer / nokta / alan).
    /// </summary>
    public sealed class MetrajKalemi
    {
        public string Kod { get; }
        public string Ad { get; }
        public string Kategori { get; }
        public double Miktar { get; }
        public string Birim { get; }
        public int? Dn { get; }
        public string Layer { get; }
        public string Handle { get; }
        public string PozNo { get; }
        public string OlcumTipi { get; }
        public string Bmk { get; set; } = "";
        /// <summary>Ham miktar (çizim biriminde). 0 ise Miktar kullanılır.</summary>
        public double MiktarHam { get; set; }
        /// <summary>Ham miktarın birim etiketi (ör. "mm"). Boş ise Birim kullanılır.</summary>
        public string BirimEtiket { get; set; } = "";

        public MetrajKalemi(
            string kod,
            string ad,
            string kategori,
            double miktar,
            string birim,
            int? dn,
            string layer,
            string handle,
            string pozNo = null,
            string olcumTipi = "lineer")
        {
            Kod = kod ?? "";
            Ad = ad ?? "";
            Kategori = kategori ?? "";
            Miktar = miktar;
            Birim = birim ?? "";
            Dn = dn;
            Layer = layer;
            Handle = handle;
            PozNo = pozNo;
            OlcumTipi = olcumTipi ?? "lineer";
        }
    }

    /// <summary>
    /// Gruplama ve özet katmanı — motordan sonra, UI'dan önce.
    /// Ham metraj kalemlerini DN / kategori / malzeme / layer'e göre gruplar.
    /// İki değerli toplama: toplam (m / adet / m²) + adet (kalem sayısı).
    /// </summary>
    public static class OcGrouping
    {
        /// <summary>
        /// Kalemleri belirtilen alan adına göre gruplar ve özet satırları üretir.
        /// grup_alani: "Dn", "Kategori", "Layer", "Kod" vb. (MetrajKalemi property adı).
        /// </summary>
        public static List<OzetSatiri> Ozetle(List<MetrajKalemi> kalemler, string grupAlani)
        {
            if (kalemler == null || kalemler.Count == 0)
                return new List<OzetSatiri>();

            var gruplar = new Dictionary<(object Anahtar, string Kategori), GroupData>();

            foreach (var k in kalemler)
            {
                object anahtar = GetPropertyValue(k, grupAlani);
                var key = (anahtar, k.Kategori);

                if (!gruplar.TryGetValue(key, out var g))
                {
                    g = new GroupData { Birim = k.Birim };
                    gruplar[key] = g;
                }

                g.Toplam += k.Miktar;
                g.Adet += 1;
                g.Kalemler.Add(k);
            }

            var sonuc = new List<OzetSatiri>(gruplar.Count);
            foreach (var kvp in gruplar)
            {
                var key = kvp.Key;
                var v = kvp.Value;
                string anahtarStr = key.Anahtar?.ToString() ?? "";
                sonuc.Add(new OzetSatiri(
                    grupAnahtari: anahtarStr,
                    grupEtiketi: anahtarStr,
                    kategori: key.Kategori,
                    toplam: v.Toplam,
                    birim: v.Birim,
                    adet: v.Adet,
                    altKalemler: v.Kalemler
                ));
            }

            return sonuc;
        }

        /// <summary>
        /// Kullanıcı yazdığı wildcard deseni (ör. "*DN65*") ile filtreler.
        /// Layer, Kategori, Ad alanlarında arar.
        /// </summary>
        public static List<MetrajKalemi> Filtrele(List<MetrajKalemi> kalemler, string desen)
        {
            if (kalemler == null || kalemler.Count == 0)
                return new List<MetrajKalemi>();

            if (string.IsNullOrEmpty(desen))
                return new List<MetrajKalemi>(kalemler);

            // Wildcard -> Regex: * -> .*, ? -> .
            string ifade = Regex.Escape(desen)
                .Replace("\\*", ".*")
                .Replace("\\?", ".");

            var rx = new Regex(ifade, RegexOptions.IgnoreCase | RegexOptions.Compiled);

            return kalemler
                .Where(k =>
                    rx.IsMatch(k.Layer ?? "") ||
                    rx.IsMatch(k.Kategori ?? "") ||
                    rx.IsMatch(k.Ad ?? ""))
                .ToList();
        }

        /// <summary>
        /// Grup toplamı = ham satır toplamı doğrulaması.
        /// </summary>
        public static bool GrupToplamKontrol(List<OzetSatiri> gruplu, List<MetrajKalemi> ham)
        {
            if (gruplu == null || ham == null)
                return false;

            double grupToplam = gruplu.Sum(g => g.Toplam);
            double hamToplam = ham.Sum(k => k.Miktar);

            return Math.Abs(grupToplam - hamToplam) < 0.001;
        }

        private static object GetPropertyValue(MetrajKalemi k, string propertyName)
        {
            return propertyName switch
            {
                "Dn" => (object)k.Dn,
                "Kategori" => (object)k.Kategori,
                "Layer" => (object)k.Layer,
                "Kod" => (object)k.Kod,
                "Ad" => (object)k.Ad,
                "Birim" => (object)k.Birim,
                "PozNo" => (object)k.PozNo,
                "OlcumTipi" => (object)k.OlcumTipi,
                _ => null
            };
        }

        private sealed class GroupData
        {
            public double Toplam = 0.0;
            public int Adet = 0;
            public string Birim = "";
            public List<MetrajKalemi> Kalemler = new List<MetrajKalemi>();
        }
    }
}