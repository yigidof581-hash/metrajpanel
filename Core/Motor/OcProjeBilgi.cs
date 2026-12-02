// ocERP/yeni proje portu: motor/proje_bilgi.py (saf kısım)
// Proje bilgileri: şehir, iklim bölgesi, bina açısı, pencere tipi.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.Motor
{
    /// <summary>Pencere tipi.</summary>
    public enum PencereTipi
    {
        Plastik = 1,
        CiftCam = 2,
        Masif = 3
    }

    /// <summary>Bina açısı (yön).</summary>
    public enum BinaAcisi
    {
        Kuzey = 1,
        Guney = 2,
        Dogu = 3,
        Bati = 4,
        KuzeyDogu = 5,
        KuzeyBati = 6,
        GuneyDogu = 7,
        GuneyBati = 8
    }

    /// <summary>İklim bölgesi (yeni yönetmelik).</summary>
    public enum IklimBolgesi
    {
        Bolge1 = 1,  // En sıcak
        Bolge2 = 2,
        Bolge3 = 3,
        Bolge4 = 4,
        Bolge5 = 5   // En soğuk
    }

    /// <summary>Proje bilgileri modeli.</summary>
    public sealed class ProjeBilgiModeli
    {
        public string ProjeAdi { get; set; } = "";
        public string Sehir { get; set; } = "";
        public IklimBolgesi Iklim { get; set; } = IklimBolgesi.Bolge3;
        public BinaAcisi Acis { get; set; } = BinaAcisi.Kuzey;
        public PencereTipi Pencere { get; set; } = PencereTipi.CiftCam;
        public DateTime Tarih { get; set; } = DateTime.Now;
        public string Notlar { get; set; } = "";
    }

    /// <summary>Proje bilgileri motoru.</summary>
    public static class ProjeBilgiMotoru
    {
        private static ProjeBilgiModeli _mevcut = new ProjeBilgiModeli();

        /// <summary>Mevcut proje bilgisini döner.</summary>
        public static ProjeBilgiModeli Getir() => _mevcut;

        /// <summary>Proje bilgisini günceller.</summary>
        public static ProjeBilgiModeli Guncelle(ProjeBilgiModeli bilgi)
        {
            _mevcut = bilgi ?? throw new ArgumentNullException(nameof(bilgi));
            return _mevcut;
        }

        /// <summary>Şehre göre varsayılan iklim bölgesi önerir.</summary>
        public static IklimBolgesi IklimOner(string sehir)
        {
            if (string.IsNullOrWhiteSpace(sehir)) return IklimBolgesi.Bolge3;
            string s = sehir.ToLowerInvariant();
            // Basit eşleşme (gerçek uygulamada il listesi)
            if (s.Contains("istanbul") || s.Contains("izmir") || s.Contains("bursa")) return IklimBolgesi.Bolge3;
            if (s.Contains("ankara") || s.Contains("konya") || s.Contains("eski")) return IklimBolgesi.Bolge4;
            if (s.Contains("erzurum") || s.Contains("kars") || s.Contains("ardahan")) return IklimBolgesi.Bolge5;
            if (s.Contains("antalya") || s.Contains("mersin") || s.Contains("adana")) return IklimBolgesi.Bolge1;
            return IklimBolgesi.Bolge2;
        }

        /// <summary>Pencere tipine göre varsayılan ısı geçirgenlik katsayısı (W/m²K).</summary>
        public static double PencereKDeger(PencereTipi tip)
        {
            switch (tip)
            {
                case PencereTipi.Plastik: return 1.8;
                case PencereTipi.CiftCam: return 1.3;
                case PencereTipi.Masif: return 2.1;
                default: return 1.8;
            }
        }

        /// <summary>Proje bilgisini doğrular.</summary>
        public static (bool Gecerli, List<string> Hatalar) Dogrula(ProjeBilgiModeli bilgi)
        {
            var hatalar = new List<string>();
            if (bilgi == null) { hatalar.Add("Proje bilgisi boş."); return (false, hatalar); }
            if (string.IsNullOrWhiteSpace(bilgi.ProjeAdi)) hatalar.Add("Proje adı boş.");
            if (string.IsNullOrWhiteSpace(bilgi.Sehir)) hatalar.Add("Şehir boş.");
            return (hatalar.Count == 0, hatalar);
        }
    }
}