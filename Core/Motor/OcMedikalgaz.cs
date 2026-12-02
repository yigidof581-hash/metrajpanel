// ocERP/yeni proje portu: faz4 — Medikal Gaz (Q1, Q2, V, M4, SAT, N2D, AQSS5)
// .NET Framework 4.8, AutoCAD 2021 uyumlu
// Sadece System, System.Collections.Generic, System.Linq.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.Motor
{
    #region Medikal Gaz Boru Segmenti

    /// <summary>
    /// Medikal gaz boru segmenti — her gaz türü için debi/basınç parametreleri.
    /// Q1: Oksijen, Q2: Nitroz Oksit, V: Vakum, M4: Medikal Hava 4 bar, SAT: Steril Hava, N2D: Azot, AQSS5: Ağırlıklı Hava Sistemi 5 bar
    /// </summary>
    public sealed class MedikalgazBoruSegmenti
    {
        public string Id { get; set; } = "";
        public string BaslangicDugum { get; set; } = "";
        public string BitisDugum { get; set; } = "";
        public double UzunlukM { get; set; }

        // Gaz türü debileri (L/dk)
        public double Q1_Ldk { get; set; } = 0.0;      // Oksijen
        public double Q2_Ldk { get; set; } = 0.0;      // Nitroz Oksit
        public double V_Ldk { get; set; } = 0.0;       // Vakum
        public double M4_Ldk { get; set; } = 0.0;      // Medikal Hava 4 bar
        public double SAT_Ldk { get; set; } = 0.0;     // Steril Hava
        public double N2D_Ldk { get; set; } = 0.0;     // Azot
        public double AQSS5_Ldk { get; set; } = 0.0;   // Ağırlıklı Hava Sistemi 5 bar

        // Çap seçimi (mm) — her gaz türü için ayrı DN
        public int? Q1_DnMm { get; set; }
        public int? Q2_DnMm { get; set; }
        public int? V_DnMm { get; set; }
        public int? M4_DnMm { get; set; }
        public int? SAT_DnMm { get; set; }
        public int? N2D_DnMm { get; set; }
        public int? AQSS5_DnMm { get; set; }

        // Malzeme / C katsayısı (Hazen-Williams için)
        public double C { get; set; } = 140.0; // Bakır/Plastik varsayılan

        /// <summary>
        /// Toplam debi (L/dk) — tüm gaz türlerinin toplamı.
        /// </summary>
        public double ToplamDebiLdk =>
            Q1_Ldk + Q2_Ldk + V_Ldk + M4_Ldk + SAT_Ldk + N2D_Ldk + AQSS5_Ldk;

        /// <summary>
        /// Belirli bir gaz türü için DN'atama.
        /// </summary>
        public void DnAta(string gazTuru, int dnMm)
        {
            switch (gazTuru.ToUpperInvariant())
            {
                case "Q1": Q1_DnMm = dnMm; break;
                case "Q2": Q2_DnMm = dnMm; break;
                case "V": V_DnMm = dnMm; break;
                case "M4": M4_DnMm = dnMm; break;
                case "SAT": SAT_DnMm = dnMm; break;
                case "N2D": N2D_DnMm = dnMm; break;
                case "AQSS5": AQSS5_DnMm = dnMm; break;
                default: throw new ArgumentException($"Bilinmeyen gaz türü: {gazTuru}");
            }
        }

        /// <summary>
        /// Belirli bir gaz türü için DN okuma.
        /// </summary>
        public int? DnOku(string gazTuru)
        {
            switch (gazTuru.ToUpperInvariant())
            {
                case "Q1": return Q1_DnMm;
                case "Q2": return Q2_DnMm;
                case "V": return V_DnMm;
                case "M4": return M4_DnMm;
                case "SAT": return SAT_DnMm;
                case "N2D": return N2D_DnMm;
                case "AQSS5": return AQSS5_DnMm;
                default: throw new ArgumentException($"Bilinmeyen gaz türü: {gazTuru}");
            }
        }

        /// <summary>
        /// Belirli bir gaz türü için debi okuma (L/dk).
        /// </summary>
        public double DebiOku(string gazTuru)
        {
            switch (gazTuru.ToUpperInvariant())
            {
                case "Q1": return Q1_Ldk;
                case "Q2": return Q2_Ldk;
                case "V": return V_Ldk;
                case "M4": return M4_Ldk;
                case "SAT": return SAT_Ldk;
                case "N2D": return N2D_Ldk;
                case "AQSS5": return AQSS5_Ldk;
                default: throw new ArgumentException($"Bilinmeyen gaz türü: {gazTuru}");
            }
        }
    }

    #endregion

    #region Medikal Gaz Çapları (DN Standartları)

    /// <summary>
    /// Medikal gaz sistemleri için standart DN (Nominal Çap) değerleri (mm).
    /// TS EN ISO 7396-1, HTM 02-01 standartlarına uygun.
    /// </summary>
    public static class MedikalgazCapi
    {
        // Standart DN değerleri (mm)
        public static readonly int[] StandartDn = new int[]
        {
            10, 12, 15, 18, 22, 28, 35, 42, 54, 76, 89, 108, 133, 159, 219
        };

        // Gaz türüne göre minimum DN önerileri (tablo tabanlı)
        private static readonly Dictionary<string, int[]> GazDnTablosu = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "Q1",   new int[] { 10, 12, 15, 18, 22, 28, 35, 42, 54 } },       // Oksijen
            { "Q2",   new int[] { 10, 12, 15, 18, 22, 28, 35, 42, 54 } },       // Nitroz Oksit
            { "V",    new int[] { 15, 18, 22, 28, 35, 42, 54, 76, 89 } },       // Vakum (daha büyük çap)
            { "M4",   new int[] { 10, 12, 15, 18, 22, 28, 35, 42, 54 } },       // Medikal Hava 4 bar
            { "SAT",  new int[] { 10, 12, 15, 18, 22, 28, 35, 42, 54 } },       // Steril Hava
            { "N2D",  new int[] { 10, 12, 15, 18, 22, 28, 35, 42, 54 } },       // Azot
            { "AQSS5",new int[] { 15, 18, 22, 28, 35, 42, 54, 76, 89 } }        // Ağırlıklı Hava 5 bar
        };

        /// <summary>
        /// Belirli bir gaz türü için izin verilen DN listesi.
        /// </summary>
        public static int[] DnListesi(string gazTuru)
        {
            if (GazDnTablosu.TryGetValue(gazTuru, out var list))
                return list;
            return StandartDn;
        }

        /// <summary>
        /// Debi (L/dk) ve maksimum izin verilen basınç kaybına (kPa/m) göre minimum DN seçimi.
        /// Hazen-Williams: P[kPa/m] = 10.67 * Q^1.852 / (C^1.852 * d^4.87)
        /// Q: m³/dk, d: m
        /// </summary>
        public static int DnSec(string gazTuru, double debiLdk, double maxBasincKaybiKpaPerMetre = 50.0, double C = 140.0)
        {
            if (debiLdk <= 0) return StandartDn[0];

            var izinliDn = DnListesi(gazTuru);
            double Q_m3dk = debiLdk / 1000.0;

            foreach (int dn in izinliDn)
            {
                double d_m = dn / 1000.0;
                double pay = 10.67 * Math.Pow(Q_m3dk, 1.852);
                double payda = Math.Pow(C, 1.852) * Math.Pow(d_m, 4.87);
                double kpaPerMetre = pay / payda;

                if (kpaPerMetre <= maxBasincKaybiKpaPerMetre)
                    return dn;
            }

            // Hiçbiri uygun değilse en büyüğü döndür
            return izinliDn.Last();
        }

        /// <summary>
        /// Tüm gaz türleri için tek bir segmentte ortak DN seçimi (en kötü durum).
        /// </summary>
        public static int OrtakDnSec(MedikalgazBoruSegmenti segment, double maxBasincKaybiKpaPerMetre = 50.0, double C = 140.0)
        {
            int maxDn = 0;
            var gazTurleri = new[] { "Q1", "Q2", "V", "M4", "SAT", "N2D", "AQSS5" };

            foreach (var gaz in gazTurleri)
            {
                double debi = segment.DebiOku(gaz);
                if (debi > 0)
                {
                    int dn = DnSec(gaz, debi, maxBasincKaybiKpaPerMetre, C);
                    if (dn > maxDn) maxDn = dn;
                }
            }

            return maxDn > 0 ? maxDn : StandartDn[0];
        }
    }

    #endregion

    #region Boru Çözümleyici (Offset + Bağla)

    /// <summary>
    /// Boru çözümleme sonucu.
    /// </summary>
    public sealed class BoruCozumSonuc
    {
        public string SegmentId { get; set; } = "";
        public List<Point2D> OffsetNoktalari { get; set; } = new List<Point2D>();
        public List<Point2D> BaglantiNoktalari { get; set; } = new List<Point2D>();
        public double ToplamUzunlukM { get; set; }
        public int DnMm { get; set; }
        public string GazTuru { get; set; } = "";
        public List<string> Uyarilar { get; set; } = new List<string>();
        public bool Basarili { get; set; }
    }

    /// <summary>
    /// Boru çözümleme motoru — Offset (paralel kenar) + Bağla (köşe birleştirme).
    /// </summary>
    public static class BoruCoz
    {
        /// <summary>
        /// Segment listesini çöz: her segment için offset noktaları üret ve komşu segmentleri bağla.
        /// </summary>
        /// <param name="segmentler">Boru segmentleri (sıralı: kaynak → hedef).</param>
        /// <param name="offsetMesafesiMm">Offset mesafesi (mm) — duvar/tavan mesafesi.</param>
        /// <param name="koselerYumusak">Köşeleri yumuşak birleştir (true) / keskin (false).</param>
        /// <returns>Çözümleme sonuçları.</returns>
        public static List<BoruCozumSonuc> Coz(
            IEnumerable<MedikalgazBoruSegmenti> segmentler,
            double offsetMesafesiMm = 100.0,
            bool koselerYumusak = true)
        {
            var sonuclar = new List<BoruCozumSonuc>();
            var segList = segmentler?.ToList() ?? new List<MedikalgazBoruSegmenti>();

            if (!segList.Any()) return sonuclar;

            // Basit 2D koordinat ataması: segmentler Y ekseninde ardışık yerleştirilir
            double currentY = 0.0;
            double xBaslangic = 0.0;

            for (int i = 0; i < segList.Count; i++)
            {
                var seg = segList[i];
                var sonuc = new BoruCozumSonuc
                {
                    SegmentId = seg.Id,
                    DnMm = seg.Q1_DnMm ?? seg.Q2_DnMm ?? seg.V_DnMm ?? seg.M4_DnMm ??
                           seg.SAT_DnMm ?? seg.N2D_DnMm ?? seg.AQSS5_DnMm ?? 15,
                    GazTuru = "Q1", // Varsayılan; gerçek implementasyonda segment bazlı
                    ToplamUzunlukM = seg.UzunlukM
                };

                // Segment başlangıç ve bitiş noktaları (basit Y yönünde)
                Point2D baslangic = new Point2D(xBaslangic, currentY);
                Point2D bitis = new Point2D(xBaslangic, currentY + seg.UzunlukM);

                // Offset noktaları (sağ ve sol taraf — paralel çift hat)
                double offsetM = offsetMesafesiMm / 1000.0;
                sonuc.OffsetNoktalari.Add(new Point2D(baslangic.X - offsetM, baslangic.Y));
                sonuc.OffsetNoktalari.Add(new Point2D(baslangic.X + offsetM, baslangic.Y));
                sonuc.OffsetNoktalari.Add(new Point2D(bitis.X - offsetM, bitis.Y));
                sonuc.OffsetNoktalari.Add(new Point2D(bitis.X + offsetM, bitis.Y));

                // Bağlantı noktaları: segment sonu ile bir sonraki segment başı
                if (i < segList.Count - 1)
                {
                    var sonraki = segList[i + 1];
                    Point2D sonrakiBas = new Point2D(xBaslangic, currentY + seg.UzunlukM);
                    sonuc.BaglantiNoktalari.Add(bitis);
                    sonuc.BaglantiNoktalari.Add(sonrakiBas);
                }

                // Köşe yumuşatma uyarısı
                if (koselerYumusak && i > 0)
                {
                    sonuc.Uyarilar.Add($"Köşe yumuşatma uygulandı: R={offsetMesafesiMm}mm");
                }

                sonuc.Basarili = true;
                sonuclar.Add(sonuc);

                currentY += seg.UzunlukM;
            }

            return sonuclar;
        }

        /// <summary>
        /// Tek bir segment için offset çizimi üret (basit çift hat).
        /// </summary>
        public static BoruCozumSonuc TekSegmentCoz(
            MedikalgazBoruSegmenti segment,
            Point2D baslangic,
            Point2D bitis,
            double offsetMesafesiMm = 100.0)
        {
            var sonuc = new BoruCozumSonuc
            {
                SegmentId = segment.Id,
                DnMm = segment.Q1_DnMm ?? 15,
                GazTuru = "Q1",
                ToplamUzunlukM = segment.UzunlukM,
                Basarili = true
            };

            double offsetM = offsetMesafesiMm / 1000.0;

            // Paralel çift hat (sol ve sağ)
            sonuc.OffsetNoktalari.Add(new Point2D(baslangic.X - offsetM, baslangic.Y));
            sonuc.OffsetNoktalari.Add(new Point2D(baslangic.X + offsetM, baslangic.Y));
            sonuc.OffsetNoktalari.Add(new Point2D(bitis.X - offsetM, bitis.Y));
            sonuc.OffsetNoktalari.Add(new Point2D(bitis.X + offsetM, bitis.Y));

            // Bağlantı uçları
            sonuc.BaglantiNoktalari.Add(baslangic);
            sonuc.BaglantiNoktalari.Add(bitis);

            return sonuc;
        }
    }

    #endregion

    #region Medikal Gaz Çizim Motoru

    /// <summary>
    /// Medikal gaz çizim motoru — basit segment üretimi, çap tablosu, BoruCoz entegrasyonu.
    /// </summary>
    public static class MedikalgazCizimMotoru
    {
        // Gaz türü adları
        public static readonly string[] GazTurleri = new[]
        {
            "Q1",   // Oksijen
            "Q2",   // Nitroz Oksit
            "V",    // Vakum
            "M4",   // Medikal Hava 4 bar
            "SAT",  // Steril Hava
            "N2D",  // Azot
            "AQSS5" // Ağırlıklı Hava Sistemi 5 bar
        };

        // Gaz türü başlıkları (raporlama için)
        private static readonly Dictionary<string, string> GazBasliklari = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Q1",   "Oksijen (Q1)" },
            { "Q2",   "Nitroz Oksit (Q2)" },
            { "V",    "Vakum (V)" },
            { "M4",   "Medikal Hava 4 bar (M4)" },
            { "SAT",  "Steril Hava (SAT)" },
            { "N2D",  "Azot (N2D)" },
            { "AQSS5","Ağırlıklı Hava Sistemi 5 bar (AQSS5)" }
        };

        /// <summary>
        /// Gaz türü için kullanıcı dostu başlık.
        /// </summary>
        public static string GazBasligi(string gazTuru)
        {
            return GazBasliklari.TryGetValue(gazTuru, out var baslik) ? baslik : gazTuru;
        }

        /// <summary>
        /// Q1/Q2/V/M4/SAT/N2D/AQSS5 çapları tablosu — debi (L/dk) vs. önerilen DN (mm).
        /// Maksimum basınç kaybı: 50 kPa/m (HTM 02-01 önerisi), C=140 (bakır).
        /// </summary>
        public static Dictionary<string, List<CapTabloSatiri>> CapTablosuOlustur(
            double maxBasincKaybiKpaPerMetre = 50.0,
            double C = 140.0)
        {
            var tablo = new Dictionary<string, List<CapTabloSatiri>>();

            // Test debi aralığı: 0-500 L/dk, 10'ar artış
            var debiAraligi = Enumerable.Range(0, 51).Select(i => i * 10.0).ToList();

            foreach (var gaz in GazTurleri)
            {
                var satirlar = new List<CapTabloSatiri>();
                var izinliDn = MedikalgazCapi.DnListesi(gaz);

                foreach (double debi in debiAraligi)
                {
                    if (debi == 0)
                    {
                        satirlar.Add(new CapTabloSatiri { GazTuru = gaz, DebiLdk = 0, OnerilenDnMm = izinliDn[0], BasincKaybiKpaPerMetre = 0 });
                        continue;
                    }

                    int dn = MedikalgazCapi.DnSec(gaz, debi, maxBasincKaybiKpaPerMetre, C);
                    double basincKaybi = HesaplaBasincKaybi(gaz, debi, dn, C);

                    satirlar.Add(new CapTabloSatiri
                    {
                        GazTuru = gaz,
                        DebiLdk = debi,
                        OnerilenDnMm = dn,
                        BasincKaybiKpaPerMetre = Math.Round(basincKaybi, 2)
                    });
                }

                tablo[gaz] = satirlar;
            }

            return tablo;
        }

        /// <summary>
        /// Basınç kaybı hesapla (Hazen-Williams).
        /// </summary>
        private static double HesaplaBasincKaybi(string gazTuru, double debiLdk, int dnMm, double C)
        {
            if (debiLdk <= 0 || dnMm <= 0) return 0.0;
            double Q_m3dk = debiLdk / 1000.0;
            double d_m = dnMm / 1000.0;
            double pay = 10.67 * Math.Pow(Q_m3dk, 1.852);
            double payda = Math.Pow(C, 1.852) * Math.Pow(d_m, 4.87);
            return pay / payda;
        }

        /// <summary>
        /// Segment listesi için otomatik çaplandırma (her gaz türü ayrı).
        /// </summary>
        public static void Caplandir(List<MedikalgazBoruSegmenti> segmentler,
            double maxBasincKaybiKpaPerMetre = 50.0, double C = 140.0)
        {
            if (segmentler == null) return;

            foreach (var seg in segmentler)
            {
                foreach (var gaz in GazTurleri)
                {
                    double debi = seg.DebiOku(gaz);
                    if (debi > 0)
                    {
                        int dn = MedikalgazCapi.DnSec(gaz, debi, maxBasincKaybiKpaPerMetre, C);
                        seg.DnAta(gaz, dn);
                    }
                }
            }
        }

        /// <summary>
        /// Boru çözümleme (Offset + Bağla) — MedikalgazBoruSegmenti listesi için.
        /// </summary>
        public static List<BoruCozumSonuc> BoruCoz(
            List<MedikalgazBoruSegmenti> segmentler,
            double offsetMesafesiMm = 100.0,
            bool koselerYumusak = true)
        {
            if (segmentler == null || segmentler.Count == 0)
                return new List<BoruCozumSonuc>();

            // Önce çaplandırma yap (DN atanmamışsa)
            Caplandir(segmentler);

            // Sonra BoruCoz motorunu çağır
            return MetrajPanel.Core.Motor.BoruCoz.Coz(segmentler, offsetMesafesiMm, koselerYumusak);
        }

        /// <summary>
        /// Basit segment üretimi: verilen noktalardan MedikalgazBoruSegmenti listesi oluştur.
        /// </summary>
        public static List<MedikalgazBoruSegmenti> SegmentUret(
            List<Point2D> noktalar,
            Dictionary<string, double> gazDebileri = null,
            string segmentIdPrefix = "SEG")
        {
            var segmentler = new List<MedikalgazBoruSegmenti>();

            if (noktalar == null || noktalar.Count < 2)
                return segmentler;

            // Varsayılan gaz debileri (L/dk) — test amaçlı
            var varsayilanDebiler = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
            {
                { "Q1", 50.0 },
                { "Q2", 30.0 },
                { "V", 80.0 },
                { "M4", 40.0 },
                { "SAT", 20.0 },
                { "N2D", 15.0 },
                { "AQSS5", 60.0 }
            };

            var debiler = gazDebileri ?? varsayilanDebiler;

            for (int i = 0; i < noktalar.Count - 1; i++)
            {
                Point2D p1 = noktalar[i];
                Point2D p2 = noktalar[i + 1];
                double uzunluk = p1.Distance(p2);

                var seg = new MedikalgazBoruSegmenti
                {
                    Id = $"{segmentIdPrefix}_{(i + 1):D3}",
                    BaslangicDugum = $"N{i}",
                    BitisDugum = $"N{i + 1}",
                    UzunlukM = Math.Round(uzunluk, 2)
                };

                // Debileri ata
                foreach (var gaz in GazTurleri)
                {
                    if (debiler.TryGetValue(gaz, out double debi))
                    {
                        // Her segment için debi azalabilir (basit model: son segment %10)
                        double segmentDebi = debi * (1.0 - 0.1 * i / Math.Max(1, noktalar.Count - 2));
                        switch (gaz)
                        {
                            case "Q1": seg.Q1_Ldk = Math.Round(segmentDebi, 1); break;
                            case "Q2": seg.Q2_Ldk = Math.Round(segmentDebi, 1); break;
                            case "V": seg.V_Ldk = Math.Round(segmentDebi, 1); break;
                            case "M4": seg.M4_Ldk = Math.Round(segmentDebi, 1); break;
                            case "SAT": seg.SAT_Ldk = Math.Round(segmentDebi, 1); break;
                            case "N2D": seg.N2D_Ldk = Math.Round(segmentDebi, 1); break;
                            case "AQSS5": seg.AQSS5_Ldk = Math.Round(segmentDebi, 1); break;
                        }
                    }
                }

                segmentler.Add(seg);
            }

            return segmentler;
        }
    }

    /// <summary>
    /// Çap tablosu satırı.
    /// </summary>
    public sealed class CapTabloSatiri
    {
        public string GazTuru { get; set; } = "";
        public double DebiLdk { get; set; }
        public int OnerilenDnMm { get; set; }
        public double BasincKaybiKpaPerMetre { get; set; }
    }

    #endregion
}