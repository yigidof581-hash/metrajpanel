// ocERP/yeni proje portu: faz4 — Lejant → BOM
// AutoCAD/ezdxf/UI YOK. Sadece System, System.Collections.Generic, System.Linq.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.Motor
{
    /// <summary>BOM satırı.</summary>
    public sealed class BomSatiri
    {
        public string BlokAdi { get; set; } = string.Empty;
        public int? DnMm { get; set; }
        public string MalzemeKodu { get; set; } = string.Empty;
        public string MalzemeAdi { get; set; } = string.Empty;
        public string Birim { get; set; } = string.Empty;
        public int Adet { get; set; }
        public double BirimFiyat { get; set; }
        public double ToplamFiyat => Adet * BirimFiyat;
    }

    /// <summary>BOM katalog kaydı.</summary>
    public sealed class BomMalzemeKatalog
    {
        public string BlokAdi { get; set; } = string.Empty;
        public int? DnMm { get; set; }
        public string MalzemeKodu { get; set; } = string.Empty;
        public string MalzemeAdi { get; set; } = string.Empty;
        public string Birim { get; set; } = "Adet";
        public double BirimFiyat { get; set; }
    }

    /// <summary>BOM motoru (saf mantık).</summary>
    public static class BomMotor
    {
        /// <summary>
        /// Blok listesini katalog ile eşleştirip BOM satırları üretir.
        /// </summary>
        public static List<BomSatiri> BloklardanBomOlustur(
            List<BlokPoco> bloklar, List<BomMalzemeKatalog> katalog)
        {
            var sonuc = new List<BomSatiri>();
            if (bloklar == null || bloklar.Count == 0 || katalog == null || katalog.Count == 0)
                return sonuc;

            var gruplar = bloklar
                .GroupBy(b => new { b.BlokAdi, Dn = b.Dn ?? 0 })
                .OrderBy(g => g.Key.BlokAdi)
                .ThenBy(g => g.Key.Dn)
                .ToList();

            foreach (var g in gruplar)
            {
                var kayit = katalog.FirstOrDefault(k =>
                    k.BlokAdi.Equals(g.Key.BlokAdi, StringComparison.OrdinalIgnoreCase) &&
                    (!k.DnMm.HasValue || k.DnMm.Value == 0 || k.DnMm.Value == g.Key.Dn));

                sonuc.Add(new BomSatiri
                {
                    BlokAdi = g.Key.BlokAdi,
                    DnMm = g.Key.Dn == 0 ? (int?)null : g.Key.Dn,
                    MalzemeKodu = kayit?.MalzemeKodu ?? "",
                    MalzemeAdi = kayit?.MalzemeAdi ?? "",
                    Birim = kayit?.Birim ?? "Adet",
                    Adet = g.Count(),
                    BirimFiyat = kayit?.BirimFiyat ?? 0.0
                });
            }

            return sonuc;
        }

        /// <summary>Toplam fiyat.</summary>
        public static double ToplamFiyatHesapla(List<BomSatiri> satirlar)
        {
            if (satirlar == null) return 0.0;
            double t = 0.0;
            foreach (var s in satirlar) t += s.ToplamFiyat;
            return t;
        }

        /// <summary>Katalogda eşleşmeyen bloklar.</summary>
        public static List<BlokPoco> BomsuzBloklar(
            List<BlokPoco> bloklar, List<BomMalzemeKatalog> katalog)
        {
            var eslesen = new HashSet<string>();
            if (katalog != null)
            {
                foreach (var k in katalog)
                    eslesen.Add(k.BlokAdi.ToUpperInvariant());
            }

            return bloklar?
                .Where(b => !eslesen.Contains((b.BlokAdi ?? "").ToUpperInvariant()))
                .Distinct(new BlokPocoKarsilastirici())
                .ToList() ?? new List<BlokPoco>();
        }
    }

    internal sealed class BlokPocoKarsilastirici : IEqualityComparer<BlokPoco>
    {
        public bool Equals(BlokPoco x, BlokPoco y)
        {
            if (ReferenceEquals(x, y)) return true;
            if (x == null || y == null) return false;
            return string.Equals(x.BlokAdi, y.BlokAdi, StringComparison.OrdinalIgnoreCase);
        }

        public int GetHashCode(BlokPoco obj)
        {
            return (obj.BlokAdi ?? "").ToUpperInvariant().GetHashCode();
        }
    }

    #region Sonuç Seçim Tablosu

    /// <summary>
    /// Sonuç seçim tablosu satırı — parametre ve önerilen malzeme.
    /// </summary>
    public sealed class SonucSecimSatiri
    {
        public string Parametre { get; set; } = string.Empty;
        public string Deger { get; set; } = string.Empty;
        public string OnerilenMalzemeKodu { get; set; } = string.Empty;
        public string OnerilenMalzemeAdi { get; set; } = string.Empty;
        public string Birim { get; set; } = string.Empty;
        public int? Adet { get; set; }
        public double? BirimFiyat { get; set; }
        public double? ToplamFiyat => Adet.HasValue && BirimFiyat.HasValue ? Math.Round(Adet.Value * BirimFiyat.Value, 2) : (double?)null;
    }

    /// <summary>
    /// Sonuç seçim tablosu üreticisi.
    /// </summary>
    public static class SonucSecimTablosu
    {
        /// <summary>
        /// Parametre listesi ve varsayılan önerilen malzemelerle seçim tablosu üretir.
        /// </summary>
        /// <param name="parametreler">Parametre anahtar/değer çiftleri.</param>
        /// <param name="katalog">Malzeme katalogu (opsiyonel).</param>
        /// <returns>Sonuç seçim tablosu satırları.</returns>
        public static List<SonucSecimSatiri> Olustur(
            Dictionary<string, string> parametreler,
            List<BomMalzemeKatalog> katalog = null)
        {
            var tablo = new List<SonucSecimSatiri>();
            if (parametreler == null) return tablo;

            foreach (var kvp in parametreler)
            {
                string adayKodu = "";
                string adayAdi = "";
                string birim = "";
                int? adet = null;
                double? fiyat = null;

                if (katalog != null && katalog.Count > 0)
                {
                    // Parametre adı ile blok adı eşleşen malzeme ara
                    var kayit = katalog.FirstOrDefault(k =>
                        k.BlokAdi.Equals(kvp.Key, StringComparison.OrdinalIgnoreCase) ||
                        k.MalzemeAdi.IndexOf(kvp.Key, StringComparison.OrdinalIgnoreCase) >= 0);

                    if (kayit != null)
                    {
                        adayKodu = kayit.MalzemeKodu;
                        adayAdi = kayit.MalzemeAdi;
                        birim = kayit.Birim;
                        adet = 1;
                        fiyat = kayit.BirimFiyat;
                    }
                }

                tablo.Add(new SonucSecimSatiri
                {
                    Parametre = kvp.Key,
                    Deger = kvp.Value,
                    OnerilenMalzemeKodu = adayKodu,
                    OnerilenMalzemeAdi = adayAdi,
                    Birim = birim,
                    Adet = adet,
                    BirimFiyat = fiyat
                });
            }

            return tablo;
        }
    }

    #endregion
}
