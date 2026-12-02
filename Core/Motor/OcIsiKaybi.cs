namespace MetrajPanel.Core.Motor
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    public enum BilesenTur
    {
        DisDuvar,
        IsDuvar,
        Zemin,
        Cati,
        Taban,
        AcikGecit,
        Pencere
    }

    public sealed class MahalBilesen
    {
        public BilesenTur Tur { get; set; }
        public double AlanM2 { get; set; }
        public double KDeger { get; set; }
    }

    public sealed class Mahal
    {
        public string Ad { get; set; } = string.Empty;
        public int Kat { get; set; }
        public List<MahalBilesen> Bilesenler { get; set; } = new();
        public double SicaklikFarkiK { get; set; } = 20.0;

        public double IsiKaybiW => Bilesenler.Sum(b => b.KDeger * b.AlanM2) * SicaklikFarkiK;
    }

    public sealed class MahalSonuc
    {
        public string MahalAd { get; set; } = string.Empty;
        public double IsiKaybiW { get; set; }
        public int RadyatorAdedi { get; set; }
    }

    public sealed class IsiKaybiSonuc
    {
        public double ToplamIsiKaybiW { get; set; }
        public int MahalSayisi { get; set; }
        public int RadyatorAdedi { get; set; }
        public List<MahalSonuc> MahalSonuclari { get; set; } = new();
    }

    public static class IsiKaybiMotoru
    {
        public const double VarsayilanRadyatorGucuW = 1500.0;

        public static IsiKaybiSonuc Hesapla(IEnumerable<Mahal> mahaller, double artirimFaktoru = 1.0)
        {
            var sonuc = new IsiKaybiSonuc();
            var mahalListesi = mahaller?.ToList() ?? new List<Mahal>();

            sonuc.MahalSayisi = mahalListesi.Count;
            sonuc.ToplamIsiKaybiW = 0;
            sonuc.RadyatorAdedi = 0;
            sonuc.MahalSonuclari = new List<MahalSonuc>();

            foreach (var mahal in mahalListesi)
            {
                double mahalIsiKaybi = mahal.IsiKaybiW * artirimFaktoru;
                int radyatorSayisi = (int)Math.Ceiling(mahalIsiKaybi / VarsayilanRadyatorGucuW);

                sonuc.MahalSonuclari.Add(new MahalSonuc
                {
                    MahalAd = mahal.Ad,
                    IsiKaybiW = mahalIsiKaybi,
                    RadyatorAdedi = radyatorSayisi
                });

                sonuc.ToplamIsiKaybiW += mahalIsiKaybi;
                sonuc.RadyatorAdedi += radyatorSayisi;
            }

            return sonuc;
        }
    }

    public sealed class RadyatorDonanimi
    {
        public string DonanimKodu { get; set; } = string.Empty;
        public double IsiKazanciW { get; set; }
        public double Fanil { get; set; }
        public double Verf { get; set; }
        public double AlanM2 { get; set; }
        public string MontajBirimi { get; set; } = string.Empty;
    }

    public sealed class MahalKontrol
    {
        public double AlanM2 { get; set; }
        public string UstNokta { get; set; } = string.Empty;
        public string AltNokta { get; set; } = string.Empty;
        public bool IsilmayanMi { get; set; }
        public string KontrolSonucu { get; set; } = string.Empty;
    }

    public static class KDegerYonetimi
    {
        // IZODER/Tuptan K değerleri (W/m2K)
        public static readonly Dictionary<string, double> IZODERKTablosu = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
        {
            ["Duvar"] = 0.5,
            ["IsıDuvar"] = 0.35,
            ["Zemin"] = 0.4,
            ["Cati"] = 0.3,
            ["Taban"] = 0.45,
            ["AcikGecit"] = 1.2,
            ["Pencere"] = 1.8
        };

        public static readonly Dictionary<string, double> TuptanKTablosu = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
        {
            ["Duvar"] = 0.45,
            ["IsıDuvar"] = 0.30,
            ["Zemin"] = 0.35,
            ["Cati"] = 0.25,
            ["Taban"] = 0.40,
            ["AcikGecit"] = 1.0,
            ["Pencere"] = 1.5
        };

        public static double FugaArtirimi(double kDeger, double fugaOrani = 0.15)
        {
            if (kDeger <= 0) return 0;
            return kDeger * (1 + fugaOrani);
        }

        public static double Yuzde10Artir(double kDeger)
        {
            if (kDeger <= 0) return 0;
            return kDeger * 1.10;
        }

        public static double KIzODERAl(string bilesenAdi)
        {
            if (string.IsNullOrWhiteSpace(bilesenAdi)) return 0;
            return IZODERKTablosu.TryGetValue(bilesenAdi, out var k) ? k : 0;
        }

        public static double KTuptanAl(string bilesenAdi)
        {
            if (string.IsNullOrWhiteSpace(bilesenAdi)) return 0;
            return TuptanKTablosu.TryGetValue(bilesenAdi, out var k) ? k : 0;
        }
    }
}