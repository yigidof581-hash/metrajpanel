// ocERP/yeni proje portu: faz4 — Lejant → BOM
// AutoCAD/ezdxf/UI YOK. Sadece System, System.Collections.Generic, System.Linq.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace MetrajPanel.Core.Motor
{
    /// <summary>BOM satırı.</summary>
    public sealed class BomSatiri
    {
        public string BlokAdi { get; set; } = string.Empty;
        /// <summary>Bloğun bulunduğu katman — aynı blok adı farklı katmanlarda ayrı satır olarak görünür.</summary>
        public string Katman { get; set; } = string.Empty;
        public int? DnMm { get; set; }
        public string MalzemeKodu { get; set; } = string.Empty;
        public string MalzemeAdi { get; set; } = string.Empty;
        public string Kategori { get; set; } = string.Empty;
        public string Birim { get; set; } = string.Empty;
        public int Adet { get; set; }
        public double BirimFiyat { get; set; }
        public double ToplamFiyat => Adet * BirimFiyat;

        /// <summary>"tam" (katalog eşleşti) · "dn-belirsiz" (DN tahmini) · "yok" (katalogda yok).</summary>
        public string Durum { get; set; } = string.Empty;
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

        // ---- Ekipman BOM (panel) ----
        // Blok adı birebir tutmadığı için (SPRKL100, VANA-DN50...) katalog desenleriyle eşleştirir.

        private static readonly Dictionary<string, Regex> _desenOnbellek =
            new Dictionary<string, Regex>(StringComparer.OrdinalIgnoreCase);

        /// <summary>"*VANA*" gibi joker deseni metinle karşılaştırır (büyük/küçük harf duyarsız).</summary>
        internal static bool DesenEslesir(string desen, string metin)
        {
            if (string.IsNullOrWhiteSpace(desen) || string.IsNullOrWhiteSpace(metin)) return false;
            Regex rx;
            if (!_desenOnbellek.TryGetValue(desen, out rx))
            {
                string kalip = "^" + Regex.Escape(desen.Trim()).Replace(@"\*", ".*").Replace(@"\?", ".") + "$";
                rx = new Regex(kalip, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                _desenOnbellek[desen] = rx;
            }
            return rx.IsMatch(metin.Trim());
        }

        /// <summary>Blok adındaki açık DN yazısını okur: "VANA-DN50", "DN 100", "Ø110". Model kodu (SPRKL100) DN sayılmaz.</summary>
        public static int? AdDanDnCikar(string blokAdi)
        {
            if (string.IsNullOrWhiteSpace(blokAdi)) return null;
            var m = Regex.Match(blokAdi, @"(?:DN|Ø|d)\s*[-_ ]?\s*(\d{2,4})", RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            int dn;
            return int.TryParse(m.Groups[1].Value, out dn) && dn > 0 ? (int?)dn : null;
        }

        /// <summary>Katalog kaydının blok desenleri (eslesme_deseni + blok_desenleri birleşik).</summary>
        private static IEnumerable<string> BlokDesenleri(MalzemeKatalog k)
        {
            if (k == null) yield break;
            if (k.BlokDesenleri != null)
                foreach (var d in k.BlokDesenleri)
                    if (!string.IsNullOrWhiteSpace(d)) yield return d;
            if (!string.IsNullOrWhiteSpace(k.EslesmeDeseni))
                foreach (var d in k.EslesmeDeseni.Split('|'))
                    if (!string.IsNullOrWhiteSpace(d)) yield return d.Trim();
        }

        /// <summary>
        /// Blok listesini katalog desenleriyle eşleştirip ekipman BOM'u üretir.
        /// DN: blokta varsa (BlokPoco.Dn veya "DN50" yazısı) eşleşmede kullanılır; yoksa katalogun
        /// DN'siz kaydı tercih edilir, yalnız DN'li kayıt varsa "dn-belirsiz" olarak işaretlenir (uydurma yok).
        /// </summary>
        public static List<BomSatiri> EkipmanBomOlustur(List<BlokPoco> bloklar, List<MalzemeKatalog> katalog)
        {
            var sonuc = new List<BomSatiri>();
            if (bloklar == null || bloklar.Count == 0 || katalog == null || katalog.Count == 0)
                return sonuc;

            var uygunKatalog = katalog
                .Where(k => k != null && (string.IsNullOrWhiteSpace(k.OlcumTipi)
                                          || k.OlcumTipi == "nokta"
                                          || k.OlcumTipi == "fitting"))
                .ToList();
            if (uygunKatalog.Count == 0) return sonuc;

            var gruplar = bloklar
                .Where(b => b != null && !string.IsNullOrWhiteSpace(b.BlokAdi))
                .GroupBy(b => new { Ad = b.BlokAdi.Trim(), Dn = b.Dn ?? AdDanDnCikar(b.BlokAdi), Katman = b.Layer ?? "" })
                .OrderBy(g => g.Key.Ad, StringComparer.OrdinalIgnoreCase)
                .ThenBy(g => g.Key.Dn ?? 0)
                .ThenBy(g => g.Key.Katman, StringComparer.OrdinalIgnoreCase);

            foreach (var g in gruplar)
            {
                string ad = g.Key.Ad;
                int? dn = g.Key.Dn;
                string katman = g.Key.Katman;

                var adaylar = uygunKatalog
                    .Where(k => BlokDesenleri(k).Any(d => DesenEslesir(d, ad)))
                    .ToList();

                MalzemeKatalog secilen = null;
                string durum;

                if (adaylar.Count == 0)
                {
                    durum = "yok";
                }
                else if (dn.HasValue)
                {
                    secilen = adaylar.FirstOrDefault(k => k.Dn == dn.Value);
                    durum = "tam";
                    if (secilen == null)
                    {
                        secilen = adaylar.FirstOrDefault(k => k.Dn <= 0);
                        if (secilen != null) durum = "dn-belirsiz";
                    }
                    if (secilen == null) durum = "yok";
                }
                else
                {
                    secilen = adaylar.FirstOrDefault(k => k.Dn <= 0);
                    if (secilen != null)
                    {
                        durum = "tam";
                    }
                    else
                    {
                        // Blokta DN yok, katalogda yalnız DN'li kayıtlar var: en küçüğü öner, DN'yi yazma.
                        secilen = adaylar.OrderBy(k => k.Dn).First();
                        durum = "dn-belirsiz";
                    }
                }

                sonuc.Add(new BomSatiri
                {
                    BlokAdi = ad,
                    Katman = katman,
                    DnMm = dn,
                    MalzemeKodu = secilen?.Kod ?? "",
                    MalzemeAdi = secilen?.Ad ?? "",
                    Kategori = secilen?.Kategori ?? "",
                    Birim = secilen?.Birim ?? "Adet",
                    Adet = g.Count(),
                    BirimFiyat = secilen?.BirimFiyat ?? 0.0,
                    Durum = durum
                });
            }

            return sonuc;
        }

        /// <summary>Ekipman BOM'unda katalogda eşleşmeyen satırlar.</summary>
        public static List<BomSatiri> Eslesmeyenler(List<BomSatiri> satirlar)
        {
            return satirlar == null
                ? new List<BomSatiri>()
                : satirlar.Where(s => s.Durum == "yok").ToList();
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
