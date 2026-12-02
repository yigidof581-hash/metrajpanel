// ocERP/yeni proje portu: motor/radyator.py (saf kısım)
// Radyatör donanım çetveli — 22 PKK, 600 vb.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.Motor
{
    /// <summary>Radyatör donanım kaydı.</summary>
    public sealed class RadyatorDonanim
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);
        public string DonanimKodu { get; set; } = "";   // "22PKK", "600", "11PKK"
        public string Tip { get; set; } = "";           // "PKP", "PKK", "Panel"
        public double IsiKazanciW { get; set; }         // W (ΔT50)
        public double YukseklikMm { get; set; }         // mm
        public double UzunlukMm { get; set; }           // mm
        public double DerinlikMm { get; set; }          // mm
        public double HacimL { get; set; }              // L (su hacmi)
        public double AgirlikKg { get; set; }           // kg
        public int KanatSayisi { get; set; }            // kanat/dilim sayısı
        public string Malzeme { get; set; } = "Çelik";
    }

    /// <summary>Radyatör çetveli motoru.</summary>
    public static class RadyatorMotoru
    {
        private static readonly List<RadyatorDonanim> _cetvel = new List<RadyatorDonanim>();

        /// <summary>Varsayılan çetveli yükler (22 PKK, 600 vb.).</summary>
        public static void VarsayilanYukle()
        {
            _cetvel.Clear();
            _cetvel.Add(new RadyatorDonanim { DonanimKodu = "22PKK", Tip = "PKK", IsiKazanciW = 1836.0, YukseklikMm = 600, UzunlukMm = 1000, DerinlikMm = 100, HacimL = 8.5, AgirlikKg = 22.0, KanatSayisi = 22 });
            _cetvel.Add(new RadyatorDonanim { DonanimKodu = "21PKK", Tip = "PKK", IsiKazanciW = 1598.0, YukseklikMm = 600, UzunlukMm = 1000, DerinlikMm = 100, HacimL = 7.8, AgirlikKg = 21.0, KanatSayisi = 21 });
            _cetvel.Add(new RadyatorDonanim { DonanimKodu = "11PKK", Tip = "PKK", IsiKazanciW = 1105.0, YukseklikMm = 600, UzunlukMm = 1000, DerinlikMm = 60, HacimL = 4.2, AgirlikKg = 11.0, KanatSayisi = 11 });
            _cetvel.Add(new RadyatorDonanim { DonanimKodu = "600", Tip = "Panel", IsiKazanciW = 950.0, YukseklikMm = 600, UzunlukMm = 1000, DerinlikMm = 100, HacimL = 6.0, AgirlikKg = 18.0, KanatSayisi = 0 });
            _cetvel.Add(new RadyatorDonanim { DonanimKodu = "300", Tip = "Panel", IsiKazanciW = 480.0, YukseklikMm = 300, UzunlukMm = 1000, DerinlikMm = 100, HacimL = 3.5, AgirlikKg = 9.0, KanatSayisi = 0 });
        }

        /// <summary>Kod ile radyatör seçer.</summary>
        public static RadyatorDonanim Sec(string kod)
        {
            if (string.IsNullOrWhiteSpace(kod)) return null;
            string f = kod.Trim().ToLowerInvariant();
            return _cetvel.FirstOrDefault(r => r.DonanimKodu.ToLowerInvariant() == f);
        }

        /// <summary>Seçilen radyatörün mahal ısı ihtiyacına göre adet hesabı.</summary>
        public static int AdetHesapla(string kod, double isiIhtiyaciW)
        {
            var r = Sec(kod);
            if (r == null || r.IsiKazanciW <= 0 || isiIhtiyaciW <= 0) return 0;
            return (int)Math.Ceiling(isiIhtiyaciW / r.IsiKazanciW);
        }

        /// <summary>Tüm çetveli listeler.</summary>
        public static List<RadyatorDonanim> Listele() => new List<RadyatorDonanim>(_cetvel);

        /// <summary>Çetveli CSV döner.</summary>
        public static string CsvOlustur()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Kod,Tip,IsiKazanciW,Yukseklik_mm,Uzunluk_mm,Derinlik_mm,Hacim_L,Agirlik_kg,Kanat");
            foreach (var r in _cetvel)
                sb.AppendLine($"{r.DonanimKodu},{r.Tip},{r.IsiKazanciW},{r.YukseklikMm},{r.UzunlukMm},{r.DerinlikMm},{r.HacimL},{r.AgirlikKg},{r.KanatSayisi}");
            return sb.ToString();
        }

        /// <summary>Çetveli temizler.</summary>
        public static void Temizle() => _cetvel.Clear();
    }
}