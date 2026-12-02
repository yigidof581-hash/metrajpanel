// FabrikasyonMotoru — videodan (Trimble/EC-CAD) uyarlanan uygulanabilir fikirler 4-11.
// Saf hesaplama: AutoCAD/UI bağımsız. Değerleri StandartMotoru kural setleriyle birleştirir.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.Motor
{
    /// <summary>İzolasyon sonucu (fikir 4).</summary>
    public sealed class IzolasyonSonuc
    {
        public double IzolasyonKalınlığıMm;
        public double BoruDisCapMm;
        public double AskıIcCapMm;   // izolasyon dışı = boru dış + 2×izolasyon
        public double RodBoyuMm;     // askı rod kesim boyu (izolasyon payı dahil)
        public double OversizeArtışMm => AskıIcCapMm - BoruDisCapMm;
    }

    /// <summary>Eğim sonucu (fikir 5).</summary>
    public sealed class EgimSonuc
    {
        public double EgimOranı;       // birim başına düşey (m/m)
        public double UzunlukM;
        public double DuseyFarkM;      // uzunluk × eğim
        public int CouplingSayısı;     // her coupling başına askı
        public double CouplingAralığıM = 3.0;
        public List<double> RodKesimM = new List<double>();
    }

    /// <summary>Spool (fikir 6).</summary>
    public sealed class Spool
    {
        public string Etiket;
        public List<string> Kalemler = new List<string>();
        public double ToplamUzunlukM;
    }

    /// <summary>Çakışma kontrolü sonucu (fikir 7).</summary>
    public sealed class CakismaSonuc
    {
        public bool Uygun;
        public List<string> Uyari = new List<string>();
    }

    public static class FabrikasyonMotoru
    {
        /// <summary>Fikir 4: İzolasyon kalınlığına göre askı iç çapı + rod boyu (oversize).</summary>
        public static IzolasyonSonuc IzolasyonOversize(double boruDisCapMm, double izolasyonKalınlıkMm, double rodBoyuMm = 300.0)
        {
            var s = new IzolasyonSonuc
            {
                IzolasyonKalınlığıMm = izolasyonKalınlıkMm,
                BoruDisCapMm = boruDisCapMm,
                AskıIcCapMm = boruDisCapMm + 2.0 * izolasyonKalınlıkMm,
                RodBoyuMm = rodBoyuMm
            };
            return s;
        }

        /// <summary>Fikir 5: Eğim + coupling başına askı + rod kesim listesi.</summary>
        public static EgimSonuc EgimHesapla(double uzunlukM, double egimOranı, double couplingAralığıM = 3.0)
        {
            var e = new EgimSonuc
            {
                EgimOranı = egimOranı,
                UzunlukM = uzunlukM,
                DuseyFarkM = uzunlukM * egimOranı,
                CouplingAralığıM = couplingAralığıM
            };
            if (couplingAralığıM > 0)
                e.CouplingSayısı = (int)Math.Floor(uzunlukM / couplingAralığıM);
            // Her coupling iki yanında askı → rod kesim (varsayılan 0.3 m).
            for (int i = 0; i < e.CouplingSayısı; i++) e.RodKesimM.Add(0.3);
            return e;
        }

        /// <summary>Fikir 6: Kalemleri spool etiketiyle gruplar.</summary>
        public static List<Spool> SpoolGrupla(IEnumerable<string> kalemEtiketleri, double toplamUzunlukM)
        {
            var spool = new List<Spool>();
            int n = 1;
            foreach (var et in kalemEtiketleri ?? Enumerable.Empty<string>())
                spool.Add(new Spool { Etiket = "SP-" + n++, Kalemler = new List<string> { et } });
            if (spool.Count > 0)
            {
                spool[0].ToplamUzunlukM = toplamUzunlukM;
            }
            return spool;
        }

        /// <summary>Fikir 7: Askı etki alanı (circle of influence) çakışma kontrolü.</summary>
        public static CakismaSonuc CakismaKontrol(List<(double X, double Y)> askilar, double etkiAlanıM)
        {
            var s = new CakismaSonuc { Uygun = true };
            if (askilar == null || askilar.Count < 2) return s;
            for (int i = 0; i < askilar.Count; i++)
                for (int j = i + 1; j < askilar.Count; j++)
                {
                    double dx = askilar[i].X - askilar[j].X;
                    double dy = askilar[i].Y - askilar[j].Y;
                    double mesafe = Math.Sqrt(dx * dx + dy * dy);
                    if (mesafe < etkiAlanıM)
                    {
                        s.Uygun = false;
                        s.Uyari.Add($"Askı {i}-{j}: mesafe {mesafe:F2}m < etki alanı {etkiAlanıM}m (çakışma).");
                    }
                }
            return s;
        }

        /// <summary>Fikir 9: Parametrik pompa/tank veri üretici (model değil, bağlantı + metraj verisi).</summary>
        public static Dictionary<string, object> ParametrikEkipman(string tip, double kapasite, double yukseklik, int baglantiSayısı)
        {
            return new Dictionary<string, object>
            {
                ["tip"] = tip,
                ["kapasite"] = kapasite,
                ["yukseklik_m"] = yukseklik,
                ["baglanti_sayisi"] = baglantiSayısı,
                ["flans_cap_mm"] = 50,
                ["metraj"] = new { adet = 1, baglanti = baglantiSayısı }
            };
        }
    }
}