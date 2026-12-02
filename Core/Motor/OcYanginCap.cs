// ocERP/yeni proje portu: yangın boru çaplandırma (DN tablosu, Karbonize, NFPA13/EN12845)
// .NET Framework 4.8, AutoCAD 2021 uyumlu
// Sadece System, System.Collections.Generic, System.Linq, System.IO.
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;

namespace MetrajPanel.Core.Motor
{
    #region Yangın Boru Segmenti

    /// <summary>
    /// Yangın boru segmenti — tek gaz/su tipi için basit model.
    /// </summary>
    public sealed class YanginBoruSegmenti
    {
        public string Id { get; set; } = "";
        public string BaslangicDugum { get; set; } = "";
        public string BitisDugum { get; set; } = "";
        public double UzunlukM { get; set; }
        public double DebiLdk { get; set; }        // Toplam debi (L/dk) — bu segmente giren
        public int? DnMm { get; set; }             // Seçilen DN (mm)
        public double C { get; set; } = 120.0;     // Hazen-Williams C katsayısı (karbon çelik)
        public double BasincKaybiKpaPerMetre { get; set; } // Hesaplanan basınç kaybı (kPa/m)
        public string Malzeme { get; set; } = "Karbonize"; // Karbonize / Galvanizli / HDPE

        /// <summary>
        /// Segment basınç kaybı (kPa) = kPa/m * uzunluk
        /// </summary>
        public double ToplamBasincKaybiKpa => Math.Round(BasincKaybiKpaPerMetre * UzunlukM, 2);
    }

    #endregion

    #region Yangın DN Tablosu (Karbonize DN25-200)

    /// <summary>
    /// Yangın sistemleri için standart DN (Nominal Çap) değerleri — Karbonize çelik boru (TS EN 10255, DIN 2440/2441).
    /// İç çaplar yaklaşık değerlerdir; tam değerler üretici kataloğundan alınmalıdır.
    /// </summary>
    public static class YanginCapi
    {
        /// <summary>
        /// Standart DN değerleri (mm) — Yangın sistemlerinde yaygın kullanılan aralık.
        /// </summary>
        public static readonly int[] StandartDn = new int[]
        {
            25, 32, 40, 50, 65, 80, 100, 125, 150, 200
        };

        /// <summary>
        /// DN'e göre iç çap (mm) — TS EN 10255 Serisi H (Orta ağırlık) referans değerleri.
        /// </summary>
        private static readonly Dictionary<int, double> IcCapTablo = new Dictionary<int, double>
        {
            { 25, 27.2 },   // DN25: 33.7 dış çap, ~3.2 kalınlık
            { 32, 35.9 },   // DN32: 42.4 dış çap, ~3.2 kalınlık
            { 40, 41.8 },   // DN40: 48.3 dış çap, ~3.2 kalınlık
            { 50, 53.0 },   // DN50: 60.3 dış çap, ~3.6 kalınlık
            { 65, 68.8 },   // DN65: 76.1 dış çap, ~3.6 kalınlık
            { 80, 80.8 },   // DN80: 88.9 dış çap, ~4.0 kalınlık
            { 100, 107.1 }, // DN100: 114.3 dış çap, ~3.6 kalınlık
            { 125, 132.5 }, // DN125: 139.7 dış çap, ~3.6 kalınlık
            { 150, 158.0 }, // DN150: 168.3 dış çap, ~4.5 kalınlık
            { 200, 206.5 }  // DN200: 219.1 dış çap, ~6.3 kalınlık
        };

        /// <summary>
        /// DN için iç çap (mm) döndürür. Tablo yoksa lineer interpolasyon.
        /// </summary>
        public static double IcCapMm(int dnMm)
        {
            if (IcCapTablo.TryGetValue(dnMm, out var ic)) return ic;

            // Lineer interpolasyon (yoksa en yakın büyüğü kullan)
            var sirali = StandartDn.Where(d => d >= dnMm).OrderBy(d => d).ToList();
            if (sirali.Count > 0) return IcCapTablo[sirali.First()];
            return IcCapTablo[StandartDn.Last()];
        }

        /// <summary>
        /// Belirli bir debi (L/dk) ve maksimum izin verilen basınç kaybına (kPa/m) göre minimum DN seçimi.
        /// Hazen-Williams: P[kPa/m] = 10.67 * Q^1.852 / (C^1.852 * d^4.87)
        /// Q: m³/dk, d: m (iç çap)
        /// </summary>
        /// <param name="debiLdk">Debi (L/dk)</param>
        /// <param name="maxBasincKaybiKpaPerMetre">Maksimum izin verilen basınç kaybı (kPa/m)</param>
        /// <param name="C">Hazen-Williams C katsayısı (karbonize çelik: 120, galvanizli: 130, HDPE: 140-150)</param>
        /// <returns>Seçilen DN (mm)</returns>
        public static int DnSec(double debiLdk, double maxBasincKaybiKpaPerMetre = 150.0, double C = 120.0)
        {
            if (debiLdk <= 0) return StandartDn[0];

            double Q_m3dk = debiLdk / 1000.0;

            foreach (int dn in StandartDn)
            {
                double d_m = IcCapMm(dn) / 1000.0; // mm → m
                double pay = 10.67 * Math.Pow(Q_m3dk, 1.852);
                double payda = Math.Pow(C, 1.852) * Math.Pow(d_m, 4.87);
                double kpaPerMetre = pay / payda;

                if (kpaPerMetre <= maxBasincKaybiKpaPerMetre)
                    return dn;
            }

            // Hiçbiri uygun değilse en büyüğü döndür (veya exception atılabilir)
            return StandartDn.Last();
        }

        /// <summary>
        /// DN, debi ve C katsayısı verildiğinde basınç kaybı (kPa/m) hesaplar.
        /// </summary>
        public static double BasincKaybiHesapla(int dnMm, double debiLdk, double C = 120.0)
        {
            if (debiLdk <= 0 || dnMm <= 0) return 0.0;
            double Q_m3dk = debiLdk / 1000.0;
            double d_m = IcCapMm(dnMm) / 1000.0;
            double pay = 10.67 * Math.Pow(Q_m3dk, 1.852);
            double payda = Math.Pow(C, 1.852) * Math.Pow(d_m, 4.87);
            return pay / payda;
        }

        /// <summary>
        /// DN ve uzunluk verildiğinde toplam basınç kaybı (kPa) hesaplar.
        /// </summary>
        public static double ToplamBasincKaybiHesapla(int dnMm, double debiLdk, double uzunlukM, double C = 120.0)
        {
            return Math.Round(BasincKaybiHesapla(dnMm, debiLdk, C) * uzunlukM, 2);
        }

        /// <summary>
        /// Tüm standart DN'ler için debi-basınç kaybı tablosu üretir (CSV/Excel için).
        /// </summary>
        public static List<YanginCapTabloSatiri> CapTablosuOlustur(
            double maxBasincKaybiKpaPerMetre = 150.0,
            double C = 120.0,
            double debiBaslangic = 0,
            double debiBitis = 2000,
            double debiArtis = 10.0)
        {
            var tablo = new List<YanginCapTabloSatiri>();

            for (double debi = debiBaslangic; debi <= debiBitis + 1e-9; debi += debiArtis)
            {
                if (debi == 0)
                {
                    tablo.Add(new YanginCapTabloSatiri
                    {
                        DebiLdk = 0,
                        OnerilenDnMm = StandartDn[0],
                        BasincKaybiKpaPerMetre = 0,
                        UygunMu = true
                    });
                    continue;
                }

                int dn = DnSec(debi, maxBasincKaybiKpaPerMetre, C);
                double basincKaybi = BasincKaybiHesapla(dn, debi, C);
                bool uygun = basincKaybi <= maxBasincKaybiKpaPerMetre + 1e-9;

                tablo.Add(new YanginCapTabloSatiri
                {
                    DebiLdk = Math.Round(debi, 1),
                    OnerilenDnMm = dn,
                    BasincKaybiKpaPerMetre = Math.Round(basincKaybi, 2),
                    UygunMu = uygun
                });
            }

            return tablo;
        }
    }

    /// <summary>
    /// Çap tablosu satırı (CSV/Excel export için).
    /// </summary>
    public sealed class YanginCapTabloSatiri
    {
        public double DebiLdk { get; set; }
        public int OnerilenDnMm { get; set; }
        public double BasincKaybiKpaPerMetre { get; set; }
        public bool UygunMu { get; set; }
    }

    #endregion

    #region Basınç Sınırları (NFPA 13 / EN 12845)

    /// <summary>
    /// Yangın sistemleri için basınç sınırları ve standart referansları.
    /// </summary>
    public static class BasincSinirlari
    {
        /// <summary>
        /// NFPA 13'e göre sprinkler çalışma basınç aralığı (bar).
        /// </summary>
        public const double Nfpa13_SprinklerMinBar = 1.0;  // Minimum çalışma basıncı
        public const double Nfpa13_SprinklerMaxBar = 12.0; // Maksimum çalışma basıncı (standart başlıklar için)

        /// <summary>
        /// NFPA 13'e göre pompa basıncı üst limiti (bar) — jockey pompa hariç.
        /// </summary>
        public const double Nfpa13_PompaMaxBar = 17.0;

        /// <summary>
        /// EN 12845'e göre sistem tasarım basıncı (bar).
        /// </summary>
        public const double En12845_SistemTasarimMinBar = 1.0;
        public const double En12845_SistemTasarimMaxBar = 16.0;

        /// <summary>
        /// Boru sınıfları (PN) maksimum çalışma basınçları (bar) — TS EN 10255 / ISO 65.
        /// </summary>
        public static readonly Dictionary<string, double> PnSinirlari = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
        {
            { "PN6", 6.0 },
            { "PN10", 10.0 },
            { "PN16", 16.0 },
            { "PN25", 25.0 },
            { "PN40", 40.0 }
        };

        /// <summary>
        /// Sprinkler tipi için minimum basınç (bar) — tipik değerler.
        /// </summary>
        public static readonly Dictionary<string, double> SprinklerMinBasinc = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
        {
            { "Standart", 1.0 },
            { "HizliYanit", 0.7 },
            { "ESFR", 3.5 },
            { "CMSA", 2.5 },
            { "Koridor", 0.5 }
        };

        /// <summary>
        /// Maksimum izin verilen basınç kaybı (kPa/m) — NFPA 13 / EN 12845 tipik kriterler.
        /// </summary>
        public static readonly Dictionary<string, double> MaxBasincKaybiKpaPerMetre = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
        {
            { "NFPA13_AnaHat", 150.0 },     // Ana hatlar için tipik limit
            { "NFPA13_Dagitim", 200.0 },    // Dağıtım hatları için tipik limit
            { "EN12845_AnaHat", 100.0 },    // EN 12845 daha sıkı
            { "EN12845_Dagitim", 150.0 },
            { "GenelVarsayilan", 150.0 }
        };

        /// <summary>
        /// Standart ve hat tipine göre maksimum basınç kaybı (kPa/m) döndürür.
        /// </summary>
        public static double MaxBasincKaybiAl(string standart, string hatTuru = "AnaHat")
        {
            string key = $"{standart}_{hatTuru}";
            if (MaxBasincKaybiKpaPerMetre.TryGetValue(key, out var val)) return val;
            return MaxBasincKaybiKpaPerMetre["GenelVarsayilan"];
        }

        /// <summary>
        /// Kaynak basıncı (bar) verildiğinde, sistemdeki minimum kalacak basıncı kontrol eder.
        /// </summary>
        public static bool KaynakBasinciYeterliMi(double kaynakBasinciBar, double toplamBasincKaybiKpa, double enUzakSprinklerMinBasincBar = 1.0)
        {
            double kalanBasincBar = kaynakBasinciBar - (toplamBasincKaybiKpa / 100.0);
            return kalanBasincBar >= enUzakSprinklerMinBasincBar;
        }
    }

    #endregion

    #region Yangın Çaplandırma Motoru

    /// <summary>
    /// Yangın boru çaplandırma motoru — Otomatik DN atama, basınç kontrolü, raporlama.
    /// </summary>
    public static class YanginCapMotoru
    {
        /// <summary>
        /// Segment listesine otomatik çaplandırma uygular (her segment için bağımsız DN seçimi).
        /// Segmentler akış yönüne göre sıralı olmalı (kaynak → en uzak).
        /// Seri ağ için: en uzak segmentten başlayarak debi birikimi hesaplanır (Kutman-Kaplan).
        /// </summary>
        /// <param name="segmentler">Segment listesi (sıralı: kaynak → en uzak)</param>
        /// <param name="sprinklerDebiLdk">Sprinkler başına debi (L/dk) — her segment bitişinde bir sprinkler varsayılır</param>
        /// <param name="maxBasincKaybiKpaPerMetre">Maksimum izin verilen basınç kaybı (kPa/m)</param>
        /// <param name="C">Hazen-Williams C katsayısı (karbonize: 120)</param>
        /// <param name="kaynakBasinciBar">Kaynak basıncı (bar) — basınç yeterlilik kontrolü için</param>
        /// <returns>Hidrolik hesap sonucu (basınç kaybı, yeterlilik)</returns>
        public static YanginHidrolikSonuc OtomatikCaplandir(
            List<YanginBoruSegmenti> segmentler,
            double sprinklerDebiLdk = 80.0,
            double maxBasincKaybiKpaPerMetre = 150.0,
            double C = 120.0,
            double kaynakBasinciBar = 10.0)
        {
            var sonuc = new YanginHidrolikSonuc();
            if (segmentler == null || segmentler.Count == 0) return sonuc;

            // Seri ağ: en uzak noktadan başlayarak debi biriktir (tersine döngü)
            double birikimliDebiLdk = 0.0;
            double toplamBasincKaybiKpa = 0.0;

            for (int i = segmentler.Count - 1; i >= 0; i--)
            {
                var seg = segmentler[i];
                // Her segmentin bitiş düğümünde bir sprinkler varsayıyoruz
                birikimliDebiLdk += sprinklerDebiLdk;
                seg.DebiLdk = birikimliDebiLdk;

                // DN seç
                int dn = YanginCapi.DnSec(birikimliDebiLdk, maxBasincKaybiKpaPerMetre, C);
                seg.DnMm = dn;
                seg.C = C;

                // Basınç kaybı hesapla
                double kpaPerMetre = YanginCapi.BasincKaybiHesapla(dn, birikimliDebiLdk, C);
                seg.BasincKaybiKpaPerMetre = Math.Round(kpaPerMetre, 2);

                double segmentKaybiKpa = kpaPerMetre * seg.UzunlukM;
                toplamBasincKaybiKpa += segmentKaybiKpa;

                sonuc.SegmentSonuclari.Insert(0, new YanginSegmentSonuc
                {
                    SegmentId = seg.Id,
                    DebiLdk = birikimliDebiLdk,
                    BasincKaybiKpa = Math.Round(segmentKaybiKpa, 2),
                    BasincKaybiKpaPerMetre = seg.BasincKaybiKpaPerMetre
                });
            }

            sonuc.ToplamBasincKaybiKpa = Math.Round(toplamBasincKaybiKpa, 2);
            sonuc.EnUzakNoktaBasinciKpa = Math.Round((kaynakBasinciBar * 100.0) - toplamBasincKaybiKpa, 2); // kPa
            sonuc.ToplamDebiLdk = birikimliDebiLdk;
            sonuc.KaynakBasinciYeterliMi = BasincSinirlari.KaynakBasinciYeterliMi(kaynakBasinciBar, toplamBasincKaybiKpa);

            return sonuc;
        }

        /// <summary>
        /// Tek bir segment için DN seçer ve basınç kaybı hesaplar.
        /// </summary>
        public static void CapSec(YanginBoruSegmenti segment, double debiLdk, double maxBasincKaybiKpaPerMetre = 150.0, double C = 120.0)
        {
            if (segment == null) throw new ArgumentNullException(nameof(segment));
            segment.DebiLdk = debiLdk;
            int dn = YanginCapi.DnSec(debiLdk, maxBasincKaybiKpaPerMetre, C);
            segment.DnMm = dn;
            segment.C = C;
            segment.BasincKaybiKpaPerMetre = Math.Round(YanginCapi.BasincKaybiHesapla(dn, debiLdk, C), 2);
        }

        /// <summary>
        /// Çaplandırma sonuçlarını CSV formatında string olarak döndürür.
        /// </summary>
        public static string CapSonuclariCsv(List<YanginBoruSegmenti> segmentler, string baslik = "Yangın Çaplandırma Sonuçları")
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(baslik);
            sb.AppendLine("Segment ID,Başlangıç Düğüm,Bitiş Düğüm,Uzunluk (m),Debi (L/dk),DN (mm),Basınç Kaybı (kPa/m),Toplam Basınç Kaybı (kPa),Malzeme,C Katsayısı");

            foreach (var seg in segmentler)
            {
                sb.AppendLine($"{seg.Id},{seg.BaslangicDugum},{seg.BitisDugum},{seg.UzunlukM:F2},{seg.DebiLdk:F1},{seg.DnMm},{seg.BasincKaybiKpaPerMetre:F2},{seg.ToplamBasincKaybiKpa:F2},{seg.Malzeme},{seg.C:F0}");
            }

            return sb.ToString();
        }

        /// <summary>
        /// Çaplandırma sonuçlarını CSV dosyasına yazar.
        /// </summary>
        public static void CapSonuclariCsvYaz(List<YanginBoruSegmenti> segmentler, string dosyaYolu, string baslik = "Yangın Çaplandırma Sonuçları")
        {
            string csv = CapSonuclariCsv(segmentler, baslik);
            Directory.CreateDirectory(Path.GetDirectoryName(dosyaYolu) ?? ".");
            File.WriteAllText(dosyaYolu, csv, System.Text.Encoding.UTF8);
        }

        /// <summary>
        /// DN seçimi referans tablosunu CSV olarak dışa aktarır (Excel/CSV şablonu).
        /// </summary>
        public static void CapTablosuCsvYaz(string dosyaYolu,
            double maxBasincKaybiKpaPerMetre = 150.0,
            double C = 120.0,
            double debiBaslangic = 0,
            double debiBitis = 2000,
            double debiArtis = 10.0)
        {
            var tablo = YanginCapi.CapTablosuOlustur(maxBasincKaybiKpaPerMetre, C, debiBaslangic, debiBitis, debiArtis);

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Yangın Boru Çap Tablosu (Karbonize DN25-200, C={C}, Max ΔP={maxBasincKaybiKpaPerMetre} kPa/m)");
            sb.AppendLine("Debi (L/dk),Önerilen DN (mm),Basınç Kaybı (kPa/m),Uygun mu");

            foreach (var satir in tablo)
            {
                sb.AppendLine($"{satir.DebiLdk:F1},{satir.OnerilenDnMm},{satir.BasincKaybiKpaPerMetre:F2},{satir.UygunMu}");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(dosyaYolu) ?? ".");
            File.WriteAllText(dosyaYolu, sb.ToString(), System.Text.Encoding.UTF8);
        }
    }

    #endregion

    #region Yardımcı Modeller (OcHidrolik ile uyumlu)

    /// <summary>
    /// Hidrolik hesap sonucu (OcHidrolik.HidrolikSonuc ile aynı yapıda).
    /// </summary>
    public class YanginHidrolikSonuc
    {
        public double ToplamBasincKaybiKpa { get; set; }
        public double EnUzakNoktaBasinciKpa { get; set; }
        public double ToplamDebiLdk { get; set; }
        public bool KaynakBasinciYeterliMi { get; set; }
        public List<YanginSegmentSonuc> SegmentSonuclari { get; set; } = new List<YanginSegmentSonuc>();
    }

    /// <summary>
    /// Segment sonucu.
    /// </summary>
    public class YanginSegmentSonuc
    {
        public string SegmentId { get; set; }
        public double DebiLdk { get; set; }
        public double BasincKaybiKpa { get; set; }
        public double BasincKaybiKpaPerMetre { get; set; }
    }

    #endregion
}