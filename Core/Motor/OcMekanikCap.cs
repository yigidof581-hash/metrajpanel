// ocERP/yeni proje portu: Mekanik Tesisat Çaplandırma — Tüm profiller (Yangın, PPR, PVC, Isıtma, TemizSu, AtıkSu, Doğalgaz, BasınçlıHava, Havalandırma, İzolasyon)
// .NET Framework 4.8, AutoCAD 2021 uyumlu
// Sadece System, System.Collections.Generic, System.Linq, System.IO.
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using MetrajPanel.Core;

namespace MetrajPanel.Core.Motor
{
    #region Mekanik Tesisat Boru Segmenti

    /// <summary>
    /// Mekanik tesisat boru segmenti — her profil/tesisat tipi için genel model.
    /// </summary>
    public sealed class MekanikBoruSegmenti
    {
        public string Id { get; set; } = "";
        public string BaslangicDugum { get; set; } = "";
        public string BitisDugum { get; set; } = "";
        public double UzunlukM { get; set; }
        public double DebiLdk { get; set; }        // Toplam debi (L/dk) — bu segmente giren
        public int? DnMm { get; set; }             // Seçilen DN (mm)
        public double C { get; set; } = 120.0;     // Hazen-Williams C katsayısı
        public double BasincKaybiKpaPerMetre { get; set; } // Hesaplanan basınç kaybı (kPa/m)
        public string Malzeme { get; set; } = "";  // Karbonize / PPR / PVC / Bakır / Galvaniz / HDPE / Çelik
        public TesisatTipi Profil { get; set; }    // Tesisat profili

        /// <summary>
        /// Segment basınç kaybı (kPa) = kPa/m * uzunluk
        /// </summary>
        public double ToplamBasincKaybiKpa => Math.Round(BasincKaybiKpaPerMetre * UzunlukM, 2);

        /// <summary>
        /// Basınç kaybı (bar)
        /// </summary>
        public double ToplamBasincKaybiBar => Math.Round(ToplamBasincKaybiKpa / 100.0, 3);
    }

    #endregion

    #region Profil Bazlı DN/Çap Tabloları

    /// <summary>
    /// Tesisat profiline göre standart DN/çap tabloları ve Hesaplanacak C katsayıları.
    /// </summary>
    public static class MekanikCapTablolari
    {
        /// <summary>
        /// Profil için Hazen-Williams C katsayısı (varsayılan).
        /// </summary>
        public static double C_KatsayisiAl(TesisatTipi profil)
        {
            switch (profil)
            {
                case TesisatTipi.Yangin: return 120.0;      // Karbonize çelik (TS EN 10255)
                case TesisatTipi.PPR: return 150.0;         // PPR (polipropilen)
                case TesisatTipi.PVC: return 150.0;         // PVC-U
                case TesisatTipi.Isitma: return 130.0;      // Çelik / PEX-AL-PEX / Bakır
                case TesisatTipi.TemizSu: return 140.0;     // Bakır / PPR / PEX
                case TesisatTipi.AtikSuDrenaj: return 130.0; // PVC / PP / HDPE
                case TesisatTipi.Dogalgaz: return 120.0;    // Çelik (galvanizli)
                case TesisatTipi.BasincliHava: return 130.0; // Galvanizli çelik / Alüminyum
                case TesisatTipi.Havalandirma: return 100.0; // Kanal (şov/leğen) - hava için düşük C
                case TesisatTipi.Izolasyon: return 120.0;    // İzolasyon malzemesi bağlı (boru değil)
                default: return 120.0;
            }
        }

        /// <summary>
        /// Profil için varsayılan malzeme adı.
        /// </summary>
        public static string MalzemeAl(TesisatTipi profil)
        {
            switch (profil)
            {
                case TesisatTipi.Yangin: return "Karbonize Çelik";
                case TesisatTipi.PPR: return "PPR (Polipropilen)";
                case TesisatTipi.PVC: return "PVC-U";
                case TesisatTipi.Isitma: return "Çelik / PEX-AL-PEX";
                case TesisatTipi.TemizSu: return "Bakır / PPR";
                case TesisatTipi.AtikSuDrenaj: return "PVC / PP / HDPE";
                case TesisatTipi.Dogalgaz: return "Galvanizli Çelik";
                case TesisatTipi.BasincliHava: return "Galvanizli Çelik / Alüminyum";
                case TesisatTipi.Havalandirma: return "Galvanizli Çelik Kanal";
                case TesisatTipi.Izolasyon: return "İzolasyon";
                default: return "Bilinmeyen";
            }
        }

        /// <summary>
        /// Profil için standart DN/çap listesi (mm).
        /// </summary>
        public static int[] StandartDnAl(TesisatTipi profil)
        {
            switch (profil)
            {
                case TesisatTipi.Yangin:
                    // TS EN 10255 / DIN 2440/2441 - Karbonize çelik boru
                    return new int[] { 25, 32, 40, 50, 65, 80, 100, 125, 150, 200 };

                case TesisatTipi.PPR:
                    // DIN 8077/8078 / TS 9937 - PPR boru (SDR 7.4 / SDR 11)
                    return new int[] { 20, 25, 32, 40, 50, 63, 75, 90, 110 };

                case TesisatTipi.PVC:
                    // TS EN 1452 / TS 274 - PVC-U basınç borusu
                    return new int[] { 32, 40, 50, 63, 75, 90, 110, 125, 140, 160, 200, 225, 250, 315 };

                case TesisatTipi.Isitma:
                    // Isıtma: Çelik (DN), PEX-AL-PEX (mm), Bakır (mm)
                    return new int[] { 15, 18, 22, 28, 35, 42, 54, 76, 89, 108 };

                case TesisatTipi.TemizSu:
                    // Temiz su: Bakır (mm), PPR, PEX
                    return new int[] { 15, 18, 22, 28, 35, 42, 54, 76, 89 };

                case TesisatTipi.AtikSuDrenaj:
                    // Atık su: PVC kanal (SN4/SN8), PP, HDPE
                    return new int[] { 50, 75, 110, 125, 160, 200, 250, 315, 400, 500 };

                case TesisatTipi.Dogalgaz:
                    // Doğalgaz: Galvanizli çelik (DN), PE100 (mm)
                    return new int[] { 15, 20, 25, 32, 40, 50, 65, 80, 100, 125, 150 };

                case TesisatTipi.BasincliHava:
                    // Basınçlı hava: Galvanizli çelik, Alüminyum (AIRnet vb.)
                    return new int[] { 15, 20, 25, 32, 40, 50, 63, 80, 100, 150 };

                case TesisatTipi.Havalandirma:
                    // Havalandırma: Dikdörtgen/Yuvarlak kanal (mm)
                    return new int[] { 80, 100, 125, 150, 160, 200, 250, 315, 355, 400, 450, 500 };

                case TesisatTipi.Izolasyon:
                    // İzolasyon: Boru DN'sine göre kalınlık (mm) — çap tablosu değil
                    return new int[] { 15, 20, 25, 32, 40, 50, 65, 80, 100 };

                default:
                    return new int[] { 25, 32, 40, 50, 65, 80, 100 };
            }
        }

        /// <summary>
        /// Profil ve DN için iç çap (mm) — Hesaplamalar için kritik.
        /// </summary>
        public static double IcCapMm(TesisatTipi profil, int dnMm)
        {
            // Yangın (Karbonize Çelik) - TS EN 10255 Serisi H
            if (profil == TesisatTipi.Yangin)
            {
                var tablo = new Dictionary<int, double>
                {
                    { 25, 27.2 }, { 32, 35.9 }, { 40, 41.8 }, { 50, 53.0 },
                    { 65, 68.8 }, { 80, 80.8 }, { 100, 107.1 }, { 125, 132.5 },
                    { 150, 158.0 }, { 200, 206.5 }
                };
                if (tablo.TryGetValue(dnMm, out var ic)) return ic;
            }

            // PPR - SDR 7.4 (PN20) iç çaplar (yaklaşık)
            if (profil == TesisatTipi.PPR)
            {
                var tablo = new Dictionary<int, double>
                {
                    { 20, 14.4 }, { 25, 18.2 }, { 32, 23.4 }, { 40, 29.2 },
                    { 50, 36.6 }, { 63, 46.2 }, { 75, 55.0 }, { 90, 66.0 }, { 110, 80.8 }
                };
                if (tablo.TryGetValue(dnMm, out var ic)) return ic;
            }

            // PVC-U - TS EN 1452 Serisi 2 (PN16) iç çaplar (yaklaşık)
            if (profil == TesisatTipi.PVC)
            {
                var tablo = new Dictionary<int, double>
                {
                    { 32, 28.6 }, { 40, 36.0 }, { 50, 45.2 }, { 63, 57.2 },
                    { 75, 68.2 }, { 90, 81.8 }, { 110, 100.0 }, { 125, 113.6 },
                    { 140, 127.0 }, { 160, 145.2 }, { 200, 181.6 }, { 225, 204.2 },
                    { 250, 227.0 }, { 315, 285.6 }
                };
                if (tablo.TryGetValue(dnMm, out var ic)) return ic;
            }

            // Isıtma / Temiz Su - Bakır (EN 1057) iç çaplar
            if (profil == TesisatTipi.Isitma || profil == TesisatTipi.TemizSu)
            {
                var tablo = new Dictionary<int, double>
                {
                    { 15, 13.0 }, { 18, 15.8 }, { 22, 19.8 }, { 28, 25.8 },
                    { 35, 32.8 }, { 42, 39.8 }, { 54, 51.8 }, { 76, 73.6 }, { 89, 86.6 }, { 108, 105.6 }
                };
                if (tablo.TryGetValue(dnMm, out var ic)) return ic;
            }

            // Atık Su - PVC kanal iç çap ≈ DN (ince kalınlık)
            if (profil == TesisatTipi.AtikSuDrenaj)
            {
                return dnMm - 4.0; // Yaklaşım
            }

            // Doğalgaz - Galvanizli çelik (TS EN 10255) - Yangın ile aynı
            if (profil == TesisatTipi.Dogalgaz)
            {
                var tablo = new Dictionary<int, double>
                {
                    { 15, 16.0 }, { 20, 21.7 }, { 25, 27.2 }, { 32, 35.9 },
                    { 40, 41.8 }, { 50, 53.0 }, { 65, 68.8 }, { 80, 80.8 },
                    { 100, 107.1 }, { 125, 132.5 }, { 150, 158.0 }
                };
                if (tablo.TryGetValue(dnMm, out var ic)) return ic;
            }

            // Basınçlı Hava - Galvanizli çelik / Alüminyum
            if (profil == TesisatTipi.BasincliHava)
            {
                var tablo = new Dictionary<int, double>
                {
                    { 15, 16.0 }, { 20, 21.7 }, { 25, 27.2 }, { 32, 35.9 },
                    { 40, 41.8 }, { 50, 53.0 }, { 63, 59.0 }, { 80, 76.0 },
                    { 100, 97.0 }, { 150, 146.0 }
                };
                if (tablo.TryGetValue(dnMm, out var ic)) return ic;
            }

            // Havalandırma - Kanal iç çap ≈ DN
            if (profil == TesisatTipi.Havalandirma)
            {
                return dnMm;
            }

            // İzolasyon - Boru DN'si döndür (kalınlık ayrı hesaplanır)
            if (profil == TesisatTipi.Izolasyon)
            {
                return dnMm;
            }

            // Varsayılan: DN ≈ iç çap (mm)
            return dnMm;
        }

        /// <summary>
        /// Profil için maksimum izin verilen basınç kaybı (kPa/m) — tipik kriterler.
        /// </summary>
        public static double MaxBasincKaybiKpaPerMetreAl(TesisatTipi profil, string hatTuru = "AnaHat")
        {
            // Profil bazlı varsayılanlar
            var defaults = new Dictionary<TesisatTipi, double>
            {
                { TesisatTipi.Yangin, 150.0 },        // NFPA 13 / EN 12845
                { TesisatTipi.PPR, 100.0 },           // Temiz su / Isıtma dağıtım
                { TesisatTipi.PVC, 100.0 },           // Basınç boruları
                { TesisatTipi.Isitma, 50.0 },         // Isıtma dağıtım (düşük ΔP tercih edilir)
                { TesisatTipi.TemizSu, 50.0 },        // Temiz su dağıtım
                { TesisatTipi.AtikSuDrenaj, 0.0 },    // Yerçekimli - basınç kaybı kriteri değil
                { TesisatTipi.Dogalgaz, 10.0 },       // Doğalgaz çok düşük ΔP (mbar/m)
                { TesisatTipi.BasincliHava, 50.0 },   // Basınçlı hava
                { TesisatTipi.Havalandirma, 1.0 },    // Pa/m cinsinden (1 Pa/m = 0.001 kPa/m)
                { TesisatTipi.Izolasyon, 0.0 }        // Uygulanmaz
            };

            if (defaults.TryGetValue(profil, out var val)) return val;
            return 100.0;
        }

        /// <summary>
        /// Profil için tipik çalışma basıncı aralığı (bar).
        /// </summary>
        public static (double MinBar, double MaxBar) CalismaBasinciAraligiAl(TesisatTipi profil)
        {
            switch (profil)
            {
                case TesisatTipi.Yangin: return (1.0, 16.0);       // NFPA 13 / EN 12845
                case TesisatTipi.PPR: return (0.5, 20.0);          // PN10-PN25
                case TesisatTipi.PVC: return (0.5, 16.0);          // PN6-PN16
                case TesisatTipi.Isitma: return (0.5, 10.0);       // Kombi/merkezi sistem
                case TesisatTipi.TemizSu: return (1.0, 10.0);      // Şehir suyu / pompa
                case TesisatTipi.AtikSuDrenaj: return (0.0, 0.0);  // Yerçekimli
                case TesisatTipi.Dogalgaz: return (0.02, 0.5);     // 20-500 mbar
                case TesisatTipi.BasincliHava: return (4.0, 13.0); // 4-13 bar tipik
                case TesisatTipi.Havalandirma: return (0.0, 0.01); // Çok düşük basınç (Pa)
                case TesisatTipi.Izolasyon: return (0.0, 0.0);
                default: return (1.0, 10.0);
            }
        }
    }

    #endregion

    #region Çap Seçim Motoru (Hazen-Williams + Yerçekimli)

    /// <summary>
    /// Mekanik tesisat çap seçim motoru — Tüm profiller için.
    /// </summary>
    public static class MekanikCapMotoru
    {
        private const double HW_KATSAYI = 10.67;
        private const double HW_Q_US = 1.852;
        private const double HW_C_US = 1.852;
        private const double HW_D_US = 4.87;

        /// <summary>
        /// Hazen-Williams basınç kaybı (kPa/m) — Basınçlı sistemler için (Su, Yangın, Hava, Gaz).
        /// Q: m³/dk, d: m (iç çap), C: Hazen-Williams katsayısı.
        /// </summary>
        public static double HazenWilliamsBasincKaybiKpaPerMetre(double Q_m3dk, double d_m, double C)
        {
            if (Q_m3dk <= 0 || d_m <= 0 || C <= 0) return 0.0;
            double pay = HW_KATSAYI * Math.Pow(Q_m3dk, HW_Q_US);
            double payda = Math.Pow(C, HW_C_US) * Math.Pow(d_m, HW_D_US);
            return pay / payda; // kPa/m
        }

        /// <summary>
        /// L/dk → m³/dk dönüşümü.
        /// </summary>
        public static double LdkToM3dk(double Q_ldk) => Q_ldk / 1000.0;

        /// <summary>
        /// Debi (L/dk) ve maksimum izin verilen basınç kaybına (kPa/m) göre minimum DN seçimi.
        /// Basınçlı sistemler için (Yangın, PPR, PVC, Isıtma, TemizSu, Doğalgaz, BasınçlıHava).
        /// </summary>
        public static int DnSecBasincli(
            TesisatTipi profil,
            double debiLdk,
            double maxBasincKaybiKpaPerMetre = 0.0, // 0 = profil varsayılanı
            double C = 0.0) // 0 = profil varsayılanı
        {
            if (debiLdk <= 0) return MekanikCapTablolari.StandartDnAl(profil)[0];

            if (maxBasincKaybiKpaPerMetre <= 0)
                maxBasincKaybiKpaPerMetre = MekanikCapTablolari.MaxBasincKaybiKpaPerMetreAl(profil);
            if (C <= 0)
                C = MekanikCapTablolari.C_KatsayisiAl(profil);

            double Q_m3dk = LdkToM3dk(debiLdk);
            var standartDn = MekanikCapTablolari.StandartDnAl(profil);

            foreach (int dn in standartDn)
            {
                double d_m = MekanikCapTablolari.IcCapMm(profil, dn) / 1000.0; // mm → m
                double kpaPerMetre = HazenWilliamsBasincKaybiKpaPerMetre(Q_m3dk, d_m, C);

                if (kpaPerMetre <= maxBasincKaybiKpaPerMetre)
                    return dn;
            }

            return standartDn.Last(); // En büyüğü döndür
        }

        /// <summary>
        /// Yerçekimli atık su / drenaj için DN seçimi (Manning / Akış hızı kriteri).
        /// Basit model: V = 0.7 - 1.5 m/s arası, doluluk oranı %70 altı.
        /// Q (L/s) = V * A * doluluk
        /// </summary>
        public static int DnSecYercekimli(
            double debiLdk, // L/dk
            double egim = 0.01, // m/m (1%)
            double manningN = 0.013, // PVC/PP
            double hedefHizM_Sn = 1.0,
            double maxDolulukOrani = 0.7)
        {
            if (debiLdk <= 0) return 110; // Minimum atık su DN

            double Q_m3sn = debiLdk / 1000.0 / 60.0; // L/dk → m³/sn
            // Basit: A = Q / (V * doluluk)
            double gerekliAlan_m2 = Q_m3sn / (hedefHizM_Sn * maxDolulukOrani);
            double gerekliCap_m = Math.Sqrt(4.0 * gerekliAlan_m2 / Math.PI);
            int gerekliDnMm = (int)Math.Ceiling(gerekliCap_m * 1000.0);

            // Standart atık su DN'lerine yuvarla (yukarı)
            var standartDn = MekanikCapTablolari.StandartDnAl(TesisatTipi.AtikSuDrenaj);
            foreach (int dn in standartDn)
            {
                if (dn >= gerekliDnMm) return dn;
            }
            return standartDn.Last();
        }

        /// <summary>
        /// Havalandırma için kanal boyutlandırma (eşit çevre hız kriteri).
        /// Basit: Q = V * A → A = Q/V
        /// </summary>
        public static int DnSecHavalandirma(
            double debiM3Saat, // m³/saat
            double hedefHizM_Sn = 5.0, // Kanal hızı m/sn
            bool yuvarlakMi = true)
        {
            if (debiM3Saat <= 0) return 100;

            double Q_m3sn = debiM3Saat / 3600.0;
            double alan_m2 = Q_m3sn / hedefHizM_Sn;

            double cap_m;
            if (yuvarlakMi)
            {
                cap_m = Math.Sqrt(4.0 * alan_m2 / Math.PI);
            }
            else
            {
                // Dikdörtgen: yükseklik = genişlik/1.5 varsayımı
                double genislik = Math.Sqrt(alan_m2 * 1.5);
                cap_m = genislik; // Eşdeğer hidrolik çap için genişlik baz alınır
            }

            int dnMm = (int)Math.Ceiling(cap_m * 1000.0);
            var standartDn = MekanikCapTablolari.StandartDnAl(TesisatTipi.Havalandirma);
            foreach (int dn in standartDn)
            {
                if (dn >= dnMm) return dn;
            }
            return standartDn.Last();
        }

        /// <summary>
        /// Profil tipine göre uygun DN seçim fonksiyonunu çağırır.
        /// </summary>
        public static int DnSec(
            TesisatTipi profil,
            double debiLdk,
            double maxBasincKaybiKpaPerMetre = 0.0,
            double C = 0.0,
            double egim = 0.01,
            double debiM3Saat = 0.0)
        {
            switch (profil)
            {
                case TesisatTipi.AtikSuDrenaj:
                    return DnSecYercekimli(debiLdk, egim);
                case TesisatTipi.Havalandirma:
                    return DnSecHavalandirma(debiM3Saat > 0 ? debiM3Saat : debiLdk * 60.0 / 1000.0); // L/dk → m³/sa approx
                case TesisatTipi.Izolasyon:
                    // İzolasyon için boru DN'si döndür (kalınlık hesaplama ayrı)
                    return MekanikCapTablolari.StandartDnAl(profil)[0];
                default:
                    // Basınçlı sistemler (Yangın, PPR, PVC, Isıtma, TemizSu, Doğalgaz, BasınçlıHava)
                    return DnSecBasincli(profil, debiLdk, maxBasincKaybiKpaPerMetre, C);
            }
        }

        /// <summary>
        /// DN, debi, profil ve C katsayısı verildiğinde basınç kaybı (kPa/m) hesaplar.
        /// Sadece basınçlı sistemler için.
        /// </summary>
        public static double BasincKaybiHesapla(TesisatTipi profil, int dnMm, double debiLdk, double C = 0.0)
        {
            if (debiLdk <= 0 || dnMm <= 0) return 0.0;
            if (C <= 0) C = MekanikCapTablolari.C_KatsayisiAl(profil);
            double Q_m3dk = LdkToM3dk(debiLdk);
            double d_m = MekanikCapTablolari.IcCapMm(profil, dnMm) / 1000.0;
            return HazenWilliamsBasincKaybiKpaPerMetre(Q_m3dk, d_m, C);
        }

        /// <summary>
        /// DN ve uzunluk verildiğinde toplam basınç kaybı (kPa) hesaplar.
        /// </summary>
        public static double ToplamBasincKaybiHesapla(TesisatTipi profil, int dnMm, double debiLdk, double uzunlukM, double C = 0.0)
        {
            return Math.Round(BasincKaybiHesapla(profil, dnMm, debiLdk, C) * uzunlukM, 2);
        }

        /// <summary>
        /// Tüm standart DN'ler için debi-basınç kaybı tablosu üretir (CSV/Excel için).
        /// </summary>
        public static List<MekanikCapTabloSatiri> CapTablosuOlustur(
            TesisatTipi profil,
            double maxBasincKaybiKpaPerMetre = 0.0,
            double C = 0.0,
            double debiBaslangic = 0,
            double debiBitis = 0,
            double debiArtis = 10.0)
        {
            if (maxBasincKaybiKpaPerMetre <= 0)
                maxBasincKaybiKpaPerMetre = MekanikCapTablolari.MaxBasincKaybiKpaPerMetreAl(profil);
            if (C <= 0)
                C = MekanikCapTablolari.C_KatsayisiAl(profil);
            if (debiBitis <= 0)
            {
                // Profil için makul bir üst limit
                var defaults = new Dictionary<TesisatTipi, double>
                {
                    { TesisatTipi.Yangin, 2000 },
                    { TesisatTipi.PPR, 500 },
                    { TesisatTipi.PVC, 1000 },
                    { TesisatTipi.Isitma, 300 },
                    { TesisatTipi.TemizSu, 300 },
                    { TesisatTipi.Dogalgaz, 200 },
                    { TesisatTipi.BasincliHava, 1000 },
                };
                debiBitis = defaults.TryGetValue(profil, out var v) ? v : 500;
            }

            var tablo = new List<MekanikCapTabloSatiri>();

            for (double debi = debiBaslangic; debi <= debiBitis + 1e-9; debi += debiArtis)
            {
                if (debi == 0)
                {
                    tablo.Add(new MekanikCapTabloSatiri
                    {
                        Profil = profil,
                        DebiLdk = 0,
                        OnerilenDnMm = MekanikCapTablolari.StandartDnAl(profil)[0],
                        BasincKaybiKpaPerMetre = 0,
                        UygunMu = true
                    });
                    continue;
                }

                int dn = DnSecBasincli(profil, debi, maxBasincKaybiKpaPerMetre, C);
                double basincKaybi = BasincKaybiHesapla(profil, dn, debi, C);
                bool uygun = basincKaybi <= maxBasincKaybiKpaPerMetre + 1e-9;

                tablo.Add(new MekanikCapTabloSatiri
                {
                    Profil = profil,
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
    /// Çap tablosu satırı (CSV/Excel export için) — Profil bilgisi eklendi.
    /// </summary>
    public sealed class MekanikCapTabloSatiri
    {
        public TesisatTipi Profil { get; set; }
        public double DebiLdk { get; set; }
        public int OnerilenDnMm { get; set; }
        public double BasincKaybiKpaPerMetre { get; set; }
        public bool UygunMu { get; set; }
    }

    #endregion

    #region Otomatik Çaplandırma Motoru (Seri Ağ - Kutman-Kaplan)

    /// <summary>
    /// Otomatik çaplandırma sonucu.
    /// </summary>
    public class CaplandirmaSonucu
    {
        public TesisatTipi Profil { get; set; }
        public double ToplamBasincKaybiKpa { get; set; }
        public double EnUzakNoktaBasinciKpa { get; set; }
        public double ToplamDebiLdk { get; set; }
        public bool KaynakBasinciYeterliMi { get; set; }
        public List<MekanikSegmentSonuc> MekanikSegmentSonuclari { get; set; } = new List<MekanikSegmentSonuc>();
        public List<string> Uyarilar { get; set; } = new List<string>();
    }

    /// <summary>
    /// Segment sonucu.
    /// </summary>
    public class MekanikSegmentSonuc
    {
        public string SegmentId { get; set; }
        public double DebiLdk { get; set; }
        public double BasincKaybiKpa { get; set; }
        public double BasincKaybiKpaPerMetre { get; set; }
        public int DnMm { get; set; }
    }

    /// <summary>
    /// Mekanik tesisat otomatik çaplandırma motoru — Seri bağlı ağlar için (Kutman-Kaplan).
    /// </summary>
    public static class OtomatikCaplandirMotoru
    {
        /// <summary>
        /// Segment listesine otomatik çaplandırma uygular.
        /// Segmentler akış yönüne göre sıralı olmalı (kaynak → en uzak).
        /// Seri ağ için: en uzak segmentten başlayarak debi birikimi hesaplanır.
        /// </summary>
        /// <param name="segmentler">Segment listesi (sıralı: kaynak → en uzak)</param>
        /// <param name="profil">Tesisat profili</param>
        /// <param name="birimDebiLdk">Birim cihaz/çıkış debisi (L/dk) — her segment bitişinde bir çıkış varsayılır</param>
        /// <param name="maxBasincKaybiKpaPerMetre">Maksimum izin verilen basınç kaybı (kPa/m) — 0 = profil varsayılanı</param>
        /// <param name="C">Hazen-Williams C katsayısı — 0 = profil varsayılanı</param>
        /// <param name="kaynakBasinciBar">Kaynak basıncı (bar) — basınç yeterlilik kontrolü için (0 = kontrol yok)</param>
        /// <param name="egim">Eğim (m/m) — sadece atık su için</param>
        /// <param name="debiM3Saat">Havalandırma debisi (m³/saat) — sadece havalandırma için</param>
        /// <returns>Çaplandırma sonucu</returns>
        public static CaplandirmaSonucu Caplandir(
            List<MekanikBoruSegmenti> segmentler,
            TesisatTipi profil,
            double birimDebiLdk = 80.0,
            double maxBasincKaybiKpaPerMetre = 0.0,
            double C = 0.0,
            double kaynakBasinciBar = 0.0,
            double egim = 0.01,
            double debiM3Saat = 0.0)
        {
            var sonuc = new CaplandirmaSonucu { Profil = profil };
            if (segmentler == null || segmentler.Count == 0) return sonuc;

            // Profil varsayılanları
            if (maxBasincKaybiKpaPerMetre <= 0)
                maxBasincKaybiKpaPerMetre = MekanikCapTablolari.MaxBasincKaybiKpaPerMetreAl(profil);
            if (C <= 0)
                C = MekanikCapTablolari.C_KatsayisiAl(profil);

            double birikimliDebiLdk = 0.0;
            double toplamBasincKaybiKpa = 0.0;

            // Atık su / Havalandırma için farklı işlem
            if (profil == TesisatTipi.AtikSuDrenaj)
            {
                // Her segment kendi debisiyle boyutlanır (yerçekimli, seri birikim yok)
                for (int i = 0; i < segmentler.Count; i++)
                {
                    var seg = segmentler[i];
                    seg.Profil = profil;
                    seg.Malzeme = MekanikCapTablolari.MalzemeAl(profil);
                    seg.C = C;

                    // Atık suda her segment kendi debisiyle hesaplanır
                    double segDebi = seg.DebiLdk > 0 ? seg.DebiLdk : birimDebiLdk;
                    int dn = MekanikCapMotoru.DnSecYercekimli(segDebi, egim);
                    seg.DnMm = dn;
                    seg.BasincKaybiKpaPerMetre = 0; // Yerçekimli - basınç kaybı kriteri değil

                    sonuc.MekanikSegmentSonuclari.Add(new MekanikSegmentSonuc
                    {
                        SegmentId = seg.Id,
                        DebiLdk = segDebi,
                        BasincKaybiKpa = 0,
                        BasincKaybiKpaPerMetre = 0,
                        DnMm = dn
                    });

                    if (seg.DebiLdk <= 0) seg.DebiLdk = segDebi;
                    birikimliDebiLdk += segDebi;
                }

                sonuc.ToplamDebiLdk = birikimliDebiLdk;
                sonuc.ToplamBasincKaybiKpa = 0;
                sonuc.KaynakBasinciYeterliMi = true; // Yerçekimli için geçerli değil
                return sonuc;
            }

            if (profil == TesisatTipi.Havalandirma)
            {
                // Havalandırma: Her segment kendi debisiyle (m³/sa)
                for (int i = 0; i < segmentler.Count; i++)
                {
                    var seg = segmentler[i];
                    seg.Profil = profil;
                    seg.Malzeme = MekanikCapTablolari.MalzemeAl(profil);
                    seg.C = C;

                    double segDebiM3Saat = debiM3Saat > 0 ? debiM3Saat : (seg.DebiLdk > 0 ? seg.DebiLdk * 60.0 / 1000.0 : 100.0);
                    int dn = MekanikCapMotoru.DnSecHavalandirma(segDebiM3Saat);
                    seg.DnMm = dn;
                    seg.BasincKaybiKpaPerMetre = 0.001; // Pa/m cinsinden çok düşük

                    sonuc.MekanikSegmentSonuclari.Add(new MekanikSegmentSonuc
                    {
                        SegmentId = seg.Id,
                        DebiLdk = segDebiM3Saat * 1000.0 / 60.0, // m³/sa → L/dk approx
                        BasincKaybiKpa = 0,
                        BasincKaybiKpaPerMetre = 0,
                        DnMm = dn
                    });

                    birikimliDebiLdk += seg.DebiLdk > 0 ? seg.DebiLdk : segDebiM3Saat * 1000.0 / 60.0;
                }

                sonuc.ToplamDebiLdk = birikimliDebiLdk;
                sonuc.ToplamBasincKaybiKpa = 0;
                sonuc.KaynakBasinciYeterliMi = true;
                return sonuc;
            }

            // Basınçlı sistemler (Yangın, PPR, PVC, Isıtma, TemizSu, Doğalgaz, BasınçlıHava)
            // Seri ağ: en uzak noktadan başlayarak debi biriktir (tersine döngü)
            for (int i = segmentler.Count - 1; i >= 0; i--)
            {
                var seg = segmentler[i];
                seg.Profil = profil;
                seg.Malzeme = MekanikCapTablolari.MalzemeAl(profil);
                seg.C = C;

                // Her segmentin bitiş düğümünde bir çıkış/sprinkler varsayıyoruz
                birikimliDebiLdk += birimDebiLdk;
                seg.DebiLdk = birikimliDebiLdk;

                // DN seç
                int dn = MekanikCapMotoru.DnSecBasincli(profil, birikimliDebiLdk, maxBasincKaybiKpaPerMetre, C);
                seg.DnMm = dn;

                // Basınç kaybı hesapla
                double kpaPerMetre = MekanikCapMotoru.BasincKaybiHesapla(profil, dn, birikimliDebiLdk, C);
                seg.BasincKaybiKpaPerMetre = Math.Round(kpaPerMetre, 2);

                double segmentKaybiKpa = kpaPerMetre * seg.UzunlukM;
                toplamBasincKaybiKpa += segmentKaybiKpa;

                sonuc.MekanikSegmentSonuclari.Insert(0, new MekanikSegmentSonuc
                {
                    SegmentId = seg.Id,
                    DebiLdk = birikimliDebiLdk,
                    BasincKaybiKpa = Math.Round(segmentKaybiKpa, 2),
                    BasincKaybiKpaPerMetre = seg.BasincKaybiKpaPerMetre,
                    DnMm = dn
                });
            }

            sonuc.ToplamBasincKaybiKpa = Math.Round(toplamBasincKaybiKpa, 2);
            sonuc.EnUzakNoktaBasinciKpa = kaynakBasinciBar > 0
                ? Math.Round((kaynakBasinciBar * 100.0) - toplamBasincKaybiKpa, 2)
                : 0;
            sonuc.ToplamDebiLdk = birikimliDebiLdk;

            if (kaynakBasinciBar > 0)
            {
                var (minBar, maxBar) = MekanikCapTablolari.CalismaBasinciAraligiAl(profil);
                double kalanBasincBar = kaynakBasinciBar - (toplamBasincKaybiKpa / 100.0);
                sonuc.KaynakBasinciYeterliMi = kalanBasincBar >= minBar;

                if (!sonuc.KaynakBasinciYeterliMi)
                {
                    sonuc.Uyarilar.Add($"UYARI: Kaynak basıncı ({kaynakBasinciBar} bar) yetersiz! Kalan: {kalanBasincBar:F2} bar, Minimum: {minBar} bar");
                }
            }

            return sonuc;
        }

        /// <summary>
        /// Tek bir segment için DN seçer ve basınç kaybı hesaplar.
        /// </summary>
        public static void CapSec(MekanikBoruSegmenti segment, TesisatTipi profil, double debiLdk,
            double maxBasincKaybiKpaPerMetre = 0.0, double C = 0.0,
            double egim = 0.01, double debiM3Saat = 0.0)
        {
            if (segment == null) throw new ArgumentNullException(nameof(segment));
            segment.Profil = profil;
            segment.Malzeme = MekanikCapTablolari.MalzemeAl(profil);
            segment.DebiLdk = debiLdk;

            if (C <= 0) C = MekanikCapTablolari.C_KatsayisiAl(profil);
            segment.C = C;

            if (profil == TesisatTipi.AtikSuDrenaj)
            {
                int dn = MekanikCapMotoru.DnSecYercekimli(debiLdk, egim);
                segment.DnMm = dn;
                segment.BasincKaybiKpaPerMetre = 0;
            }
            else if (profil == TesisatTipi.Havalandirma)
            {
                int dn = MekanikCapMotoru.DnSecHavalandirma(debiM3Saat > 0 ? debiM3Saat : debiLdk * 60.0 / 1000.0);
                segment.DnMm = dn;
                segment.BasincKaybiKpaPerMetre = 0;
            }
            else
            {
                if (maxBasincKaybiKpaPerMetre <= 0)
                    maxBasincKaybiKpaPerMetre = MekanikCapTablolari.MaxBasincKaybiKpaPerMetreAl(profil);

                int dn = MekanikCapMotoru.DnSecBasincli(profil, debiLdk, maxBasincKaybiKpaPerMetre, C);
                segment.DnMm = dn;
                segment.BasincKaybiKpaPerMetre = Math.Round(MekanikCapMotoru.BasincKaybiHesapla(profil, dn, debiLdk, C), 2);
            }
        }
    }

    #endregion

    #region CSV/Excel Export Yardımcıları

    /// <summary>
    /// Çaplandırma sonuçlarını CSV formatında string olarak döndürür.
    /// </summary>
    public static class CapExport
    {
        public static string CapSonuclariCsv(List<MekanikBoruSegmenti> segmentler, TesisatTipi profil, string baslik = "")
        {
            var sb = new System.Text.StringBuilder();
            string t = string.IsNullOrEmpty(baslik) ? $"{profil} Çaplandırma Sonuçları" : baslik;
            sb.AppendLine(t);
            sb.AppendLine("Profil,Segment ID,Başlangıç Düğüm,Bitiş Düğüm,Uzunluk (m),Debi (L/dk),DN (mm),Basınç Kaybı (kPa/m),Toplam Basınç Kaybı (kPa),Malzeme,C Katsayısı");

            foreach (var seg in segmentler)
            {
                sb.AppendLine($"{profil},{seg.Id},{seg.BaslangicDugum},{seg.BitisDugum},{seg.UzunlukM:F2},{seg.DebiLdk:F1},{seg.DnMm},{seg.BasincKaybiKpaPerMetre:F2},{seg.ToplamBasincKaybiKpa:F2},{seg.Malzeme},{seg.C:F0}");
            }

            return sb.ToString();
        }

        public static void CapSonuclariCsvYaz(List<MekanikBoruSegmenti> segmentler, TesisatTipi profil, string dosyaYolu, string baslik = "")
        {
            string csv = CapSonuclariCsv(segmentler, profil, baslik);
            Directory.CreateDirectory(Path.GetDirectoryName(dosyaYolu) ?? ".");
            File.WriteAllText(dosyaYolu, csv, System.Text.Encoding.UTF8);
        }

        /// <summary>
        /// DN seçimi referans tablosunu CSV olarak dışa aktarır (Excel/CSV şablonu).
        /// </summary>
        public static void CapTablosuCsvYaz(TesisatTipi profil, string dosyaYolu,
            double maxBasincKaybiKpaPerMetre = 0.0,
            double C = 0.0,
            double debiBaslangic = 0,
            double debiBitis = 0,
            double debiArtis = 10.0)
        {
            var tablo = MekanikCapMotoru.CapTablosuOlustur(profil, maxBasincKaybiKpaPerMetre, C, debiBaslangic, debiBitis, debiArtis);

            var sb = new System.Text.StringBuilder();
            double useMaxDp = maxBasincKaybiKpaPerMetre <= 0 ? MekanikCapTablolari.MaxBasincKaybiKpaPerMetreAl(profil) : maxBasincKaybiKpaPerMetre;
            double useC = C <= 0 ? MekanikCapTablolari.C_KatsayisiAl(profil) : C;
            string malzeme = MekanikCapTablolari.MalzemeAl(profil);

            sb.AppendLine($"{profil} Boru Çap Tablosu ({malzeme}, C={useC}, Max ΔP={useMaxDp} kPa/m)");
            sb.AppendLine("Profil,Debi (L/dk),Önerilen DN (mm),Basınç Kaybı (kPa/m),Uygun mu");

            foreach (var satir in tablo)
            {
                sb.AppendLine($"{satir.Profil},{satir.DebiLdk:F1},{satir.OnerilenDnMm},{satir.BasincKaybiKpaPerMetre:F2},{satir.UygunMu}");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(dosyaYolu) ?? ".");
            File.WriteAllText(dosyaYolu, sb.ToString(), System.Text.Encoding.UTF8);
        }

        /// <summary>
        /// Tüm profiller için tek bir dosyada birleşik çap tablosu üretir.
        /// </summary>
        public static void TumProfillerCapTablosuCsvYaz(string dosyaYolu,
            double maxBasincKaybiKpaPerMetre = 0.0,
            double debiArtis = 50.0)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Birleşik Mekanik Tesisat Çap Tabloları");
            sb.AppendLine("Profil,Debi (L/dk),Önerilen DN (mm),Basınç Kaybı (kPa/m),Uygun mu,Malzeme,C Katsayısı,Max ΔP (kPa/m)");

            var profiller = Enum.GetValues(typeof(TesisatTipi)).Cast<TesisatTipi>().ToList();

            foreach (var profil in profiller)
            {
                if (profil == TesisatTipi.AtikSuDrenaj || profil == TesisatTipi.Havalandirma || profil == TesisatTipi.Izolasyon)
                    continue; // Bu profiller için tablo formatı farklı

                double useMaxDp = maxBasincKaybiKpaPerMetre <= 0 ? MekanikCapTablolari.MaxBasincKaybiKpaPerMetreAl(profil) : maxBasincKaybiKpaPerMetre;
                double useC = MekanikCapTablolari.C_KatsayisiAl(profil);
                double debiBitis = 0;
                var defaults = new Dictionary<TesisatTipi, double>
                {
                    { TesisatTipi.Yangin, 2000 },
                    { TesisatTipi.PPR, 500 },
                    { TesisatTipi.PVC, 1000 },
                    { TesisatTipi.Isitma, 300 },
                    { TesisatTipi.TemizSu, 300 },
                    { TesisatTipi.Dogalgaz, 200 },
                    { TesisatTipi.BasincliHava, 1000 },
                };
                debiBitis = defaults.TryGetValue(profil, out var v) ? v : 500;

                var tablo = MekanikCapMotoru.CapTablosuOlustur(profil, useMaxDp, useC, 0, debiBitis, debiArtis);
                string malzeme = MekanikCapTablolari.MalzemeAl(profil);

                foreach (var satir in tablo)
                {
                    sb.AppendLine($"{satir.Profil},{satir.DebiLdk:F1},{satir.OnerilenDnMm},{satir.BasincKaybiKpaPerMetre:F2},{satir.UygunMu},{malzeme},{useC:F0},{useMaxDp:F0}");
                }
            }

            Directory.CreateDirectory(Path.GetDirectoryName(dosyaYolu) ?? ".");
            File.WriteAllText(dosyaYolu, sb.ToString(), System.Text.Encoding.UTF8);
        }
    }

    #endregion
}