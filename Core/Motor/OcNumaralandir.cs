// ocERP/yeni proje portu: motor/numaralandir.py (saf kısım)
// Boru numaralandırma ve Select Simile işlemleri — AutoCAD bağımsız.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.Motor
{
    /// <summary>
    /// Boru numarası kaydı.
    /// </summary>
    public sealed class BoruNumarasi
    {
        public string Id { get; set; } = "";
        public string Baslangic { get; set; } = "";
        public string Bitis { get; set; } = "";
        public double Uzunluk { get; set; }
        public int Dn { get; set; }
        public int SiraNo { get; set; }
        public string Etiket { get; set; } = "";
        public bool Secili { get; set; }
        public string Kat { get; set; } = "";
    }

    /// <summary>
    /// Boru segmenti (numaralandırma girişi için).
    /// </summary>
    public sealed class NumaralandirmaSegmenti
    {
        public string Id { get; set; } = "";
        public Point2D BaslangicNokta { get; set; }
        public Point2D BitisNokta { get; set; }
        public double UzunlukM { get; set; }
        public int DnMm { get; set; }
        public string Kat { get; set; } = "";
    }

    /// <summary>
    /// Numaralandırma sonucu.
    /// </summary>
    public sealed class NumaralandirmaSonuc
    {
        public List<BoruNumarasi> Numaralar { get; set; } = new List<BoruNumarasi>();
        public int ToplamSegment { get; set; }
        public double ToplamUzunlukM { get; set; }
        public List<string> Uyarilar { get; set; } = new List<string>();
    }

    /// <summary>
    /// Boru numaralandırma ve Select Simile motoru.
    /// </summary>
    public static class OcNumaralandir
    {
        private static int _siraSayac = 0;

        /// <summary>
        /// Boru segmentlerini otomatik numaralandırır (akış yönüne göre sıralı).
        /// </summary>
        /// <param name="segmentler">Numaralandırılacak segmentler.</param>
        /// <param name="onEk">Numara öneki (örn: "P-", "B-").</param>
        /// <param name="baslangicNo">Başlangıç numarası.</param>
        /// <returns>Numaralandırma sonucu.</returns>
        public static NumaralandirmaSonuc OtomatikNumaralandir(
            IEnumerable<NumaralandirmaSegmenti> segmentler,
            string onEk = "P-",
            int baslangicNo = 1)
        {
            var sonuc = new NumaralandirmaSonuc();
            if (segmentler == null)
            {
                sonuc.Uyarilar.Add("Segment listesi null.");
                return sonuc;
            }

            var segList = segmentler.ToList();
            if (segList.Count == 0)
            {
                sonuc.Uyarilar.Add("Segment listesi boş.");
                return sonuc;
            }

            // Akış yönüne göre sırala: başlangıç noktası Y sonra X (aşağıdan yukarı, soldan sağa)
            var sirali = segList
                .OrderBy(s => s.BaslangicNokta?.Y ?? 0)
                .ThenBy(s => s.BaslangicNokta?.X ?? 0)
                .ToList();

            _siraSayac = baslangicNo - 1;
            double toplamUzunluk = 0.0;

            foreach (var seg in sirali)
            {
                _siraSayac++;
                string baslangicEtiket = $"N{seg.BaslangicNokta?.X:F0}_{seg.BaslangicNokta?.Y:F0}";
                string bitisEtiket = $"N{seg.BitisNokta?.X:F0}_{seg.BitisNokta?.Y:F0}";

                var bn = new BoruNumarasi
                {
                    Id = onEk + _siraSayac.ToString("D4"),
                    Baslangic = baslangicEtiket,
                    Bitis = bitisEtiket,
                    Uzunluk = Math.Round(seg.UzunlukM, 2),
                    Dn = seg.DnMm,
                    SiraNo = _siraSayac,
                    Etiket = $"{onEk}{_siraSayac:D4} DN{seg.DnMm} L={seg.UzunlukM:F2}m",
                    Secili = false
                };

                sonuc.Numaralar.Add(bn);
                toplamUzunluk += seg.UzunlukM;
            }

            sonuc.ToplamSegment = sirali.Count;
            sonuc.ToplamUzunlukM = Math.Round(toplamUzunluk, 2);

            return sonuc;
        }

        /// <summary>
        /// Boru segmentlerini numaralandırır (basit overload - OcHidrolik.BoruSegment uyumlu).
        /// </summary>
        public static NumaralandirmaSonuc Numaralandir(IEnumerable<BoruSegment> segmentler, string onEk = "P-", int baslangicNo = 1)
        {
            if (segmentler == null) return new NumaralandirmaSonuc { Uyarilar = { "Segment listesi null." } };

            var donusum = segmentler.Select(s => new NumaralandirmaSegmenti
            {
                Id = s.Id,
                BaslangicNokta = new Point2D(0, 0), // Koordinat yok, sadece ID kullanılır
                BitisNokta = new Point2D(0, 0),
                UzunlukM = s.UzunlukM,
                DnMm = (int)Math.Round(s.DnMm),
                Kat = ""
            }).ToList();

            return OtomatikNumaralandir(donusum, onEk, baslangicNo);
        }

        /// <summary>
        /// Select Simile: Seçilen numaraları işaretler / filtreler.
        /// </summary>
        /// <param name="numaralar">Tüm numaralar listesi.</param>
        /// <param name="secim">Seçim kriteri: "all", "dn:50", "kat:Zemin", "uzunluk>10", "id:P-0001", "secili".</param>
        /// <returns>Seçime uyan numaralar (Secili=true olarak güncellenir).</returns>
        public static List<BoruNumarasi> SelectSimile(List<BoruNumarasi> numaralar, string secim)
        {
            var sonuc = new List<BoruNumarasi>();
            if (numaralar == null || numaralar.Count == 0) return sonuc;
            if (string.IsNullOrWhiteSpace(secim)) return sonuc;

            secim = secim.Trim().ToLowerInvariant();

            // "secili" / "selected" durumunda önceki seçimi temizleme
            bool seciliModu = secim == "secili" || secim == "selected";
            if (!seciliModu)
            {
                foreach (var n in numaralar) n.Secili = false;
            }

            IEnumerable<BoruNumarasi> filtreli = numaralar;

            if (secim == "all" || secim == "*")
            {
                filtreli = numaralar;
            }
            else if (secim.StartsWith("dn:"))
            {
                if (int.TryParse(secim.Substring(3), out int dn))
                    filtreli = numaralar.Where(n => n.Dn == dn);
            }
            else if (secim.StartsWith("kat:"))
            {
                string kat = secim.Substring(4);
                filtreli = numaralar.Where(n => n.Kat != null && n.Kat.Equals(kat, StringComparison.OrdinalIgnoreCase));
            }
            else if (secim.StartsWith("uzunluk>"))
            {
                if (double.TryParse(secim.Substring(8), out double minUzunluk))
                    filtreli = numaralar.Where(n => n.Uzunluk > minUzunluk);
            }
            else if (secim.StartsWith("uzunluk<"))
            {
                if (double.TryParse(secim.Substring(8), out double maxUzunluk))
                    filtreli = numaralar.Where(n => n.Uzunluk < maxUzunluk);
            }
            else if (secim.StartsWith("id:"))
            {
                string id = secim.Substring(3);
                filtreli = numaralar.Where(n => n.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
            }
            else if (secim == "secili" || secim == "selected")
            {
                filtreli = numaralar.Where(n => n.Secili);
            }
            else
            {
                // ID veya etiket kısmı eşleşme
                filtreli = numaralar.Where(n =>
                    n.Id.IndexOf(secim, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.Etiket.IndexOf(secim, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            foreach (var n in filtreli)
            {
                n.Secili = true;
                sonuc.Add(n);
            }

            return sonuc;
        }

        /// <summary>
        /// Belirli bir numaranın özelliklerini günceller.
        /// </summary>
        /// <param name="numaralar">Numara listesi.</param>
        /// <param name="id">Güncellenecek numara ID.</param>
        /// <param name="yeniDn">Yeni DN (null = değiştirme).</param>
        /// <param name="yeniUzunluk">Yeni uzunluk (null = değiştirme).</param>
        /// <param name="yeniEtiket">Yeni etiket (null = değiştirme).</param>
        /// <returns>Güncellenme başarılı mı.</returns>
        public static bool NumarayiGuncelle(
            List<BoruNumarasi> numaralar,
            string id,
            int? yeniDn = null,
            double? yeniUzunluk = null,
            string yeniEtiket = null)
        {
            if (numaralar == null || string.IsNullOrWhiteSpace(id)) return false;

            var hedef = numaralar.FirstOrDefault(n => n.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
            if (hedef == null) return false;

            bool degisti = false;
            if (yeniDn.HasValue && hedef.Dn != yeniDn.Value)
            {
                hedef.Dn = yeniDn.Value;
                degisti = true;
            }
            if (yeniUzunluk.HasValue && Math.Abs(hedef.Uzunluk - yeniUzunluk.Value) > 0.001)
            {
                hedef.Uzunluk = Math.Round(yeniUzunluk.Value, 2);
                degisti = true;
            }
            if (!string.IsNullOrWhiteSpace(yeniEtiket) && hedef.Etiket != yeniEtiket)
            {
                hedef.Etiket = yeniEtiket;
                degisti = true;
            }

            if (degisti)
            {
                // Etiketi yeniden oluştur
                hedef.Etiket = $"{hedef.Id} DN{hedef.Dn} L={hedef.Uzunluk:F2}m";
            }

            return degisti;
        }

        /// <summary>
        /// Seçili numaraları temizler (Secili=false).
        /// </summary>
        public static void SecimiTemizle(List<BoruNumarasi> numaralar)
        {
            if (numaralar == null) return;
            foreach (var n in numaralar) n.Secili = false;
        }

        /// <summary>
        /// Seçili numaraların özetini döndürür.
        /// </summary>
        public static (int Adet, double ToplamUzunluk, int ToplamDn) SeciliOzet(List<BoruNumarasi> numaralar)
        {
            if (numaralar == null) return (0, 0.0, 0);
            var sec = numaralar.Where(n => n.Secili).ToList();
            return (sec.Count, Math.Round(sec.Sum(n => n.Uzunluk), 2), sec.Sum(n => n.Dn));
        }

        /// <summary>
        /// Numaraları DN'ye göre gruplayıp özetler.
        /// </summary>
        public static Dictionary<int, (int Adet, double ToplamUzunluk)> DnOzeti(List<BoruNumarasi> numaralar)
        {
            var sonuc = new Dictionary<int, (int, double)>();
            if (numaralar == null) return sonuc;

            var gruplar = numaralar.GroupBy(n => n.Dn);
            foreach (var g in gruplar)
            {
                sonuc[g.Key] = (g.Count(), Math.Round(g.Sum(n => n.Uzunluk), 2));
            }
            return sonuc;
        }

        /// <summary>
        /// Sayaç sıfırla (testler için).
        /// </summary>
        internal static void Sifirla() => _siraSayac = 0;
    }
}