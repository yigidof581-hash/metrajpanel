// ocERP/yeni proje portu: motor/yerden_isitma.py (saf kısım)
// Yerden ısıtma hesabı — AutoCAD bağımsız.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.Motor
{
    /// <summary>Yerden ısıtma mahali.</summary>
    public sealed class YerdenIsitmaMahal
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);
        public string Ad { get; set; } = "";
        public double AlanM2 { get; set; }
        public double BoruAraligiM { get; set; } = 0.15;  // m
        public double IsiYukKW { get; set; }               // kW (mahale verilecek ısı)
        public double GerekliBoruM { get; set; }            // hesaplanan boru uzunluğu
        public int DevreSayisi { get; set; }                // devre sayısı
        public double DebiLdk { get; set; }                 // toplam debi
    }

    /// <summary>Yerden ısıtma motoru.</summary>
    public static class YerdenIsitmaMotoru
    {
        private static readonly List<YerdenIsitmaMahal> _mahal = new List<YerdenIsitmaMahal>();

        public static void Temizle() => _mahal.Clear();

        /// <summary>Mahal ekler ve boru hesabı yapar.</summary>
        public static YerdenIsitmaMahal Ekle(string ad, double alanM2, double boruAraligiM, double isiYukKW)
        {
            if (string.IsNullOrWhiteSpace(ad)) throw new ArgumentException("Mahal adı boş.", nameof(ad));
            if (alanM2 <= 0) throw new ArgumentOutOfRangeException(nameof(alanM2));
            if (boruAraligiM <= 0) throw new ArgumentOutOfRangeException(nameof(boruAraligiM));
            if (isiYukKW <= 0) throw new ArgumentOutOfRangeException(nameof(isiYukKW));

            // Basit model: boru uzunluğu = alan / aralık * 1.1 (kıvrım payı)
            double boruM = alanM2 / boruAraligiM * 1.1;
            // Devre sayısı: her devre max 100 m
            int devre = (int)Math.Ceiling(boruM / 100.0);
            // Debi: 1 kW ≈ 60 L/dk (basit)
            double debi = isiYukKW * 60.0;

            var m = new YerdenIsitmaMahal
            {
                Ad = ad.Trim(),
                AlanM2 = alanM2,
                BoruAraligiM = boruAraligiM,
                IsiYukKW = isiYukKW,
                GerekliBoruM = Math.Round(boruM, 2),
                DevreSayisi = devre,
                DebiLdk = Math.Round(debi, 1)
            };
            _mahal.Add(m);
            return m;
        }

        /// <summary>Tüm mahalleri listeler.</summary>
        public static List<YerdenIsitmaMahal> Listele() => new List<YerdenIsitmaMahal>(_mahal);

        /// <summary>Özet döner.</summary>
        public static (int Adet, double ToplamAlan, double ToplamBoru, int ToplamDevre, double ToplamIsi) Ozetle()
        {
            return (_mahal.Count,
                Math.Round(_mahal.Sum(m => m.AlanM2), 2),
                Math.Round(_mahal.Sum(m => m.GerekliBoruM), 2),
                _mahal.Sum(m => m.DevreSayisi),
                Math.Round(_mahal.Sum(m => m.IsiYukKW), 2));
        }

        /// <summary>CSV döner.</summary>
        public static string CsvOlustur()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Ad,Alan_m2,BoruAraligi_m,IsiYuk_kW,Boru_m,Devre,Debi_Ldk");
            foreach (var m in _mahal)
                sb.AppendLine($"{m.Ad},{m.AlanM2},{m.BoruAraligiM},{m.IsiYukKW},{m.GerekliBoruM},{m.DevreSayisi},{m.DebiLdk}");
            return sb.ToString();
        }
    }
}