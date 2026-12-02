// OcNormFiyat — norm esaslı fiyatlandırma: kademeli saatlik ücret + işçi/makine/malzeme maliyet bileşenleri.
// Port: OpenConstructionERP core/norm_bases.py (graded_hourly_rate, cost_components) +
//       modules/norm_pricing/service.py (labour_rates) — saf hesaplama kısmı.
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Kural: V(baz) = ücret / saat, V(1) = V(baz) / k(baz), V(g) = V(1) × k(g); her adım kuruşa yuvarlanır.
// Kilit nokta: baz kademenin kendi ücreti V(baz)'dır, V(1)'den yeniden türetilmez (kuruş kayması olmaz).
using System;
using System.Collections.Generic;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Kademe katsayı tablosu (kademe → katsayı).</summary>
    public sealed class IsciKademelendirme
    {
        public int TabanKademe { get; set; } = 1;
        public Dictionary<int, decimal> Katsayilar { get; } = new Dictionary<int, decimal>();
        public int MinKademe { get; set; } = 1;
        public int MaxKademe { get; set; } = 9;

        public bool Aralikta(int kademe) => kademe >= MinKademe && kademe <= MaxKademe;

        public bool KatsayiVar(int kademe, out decimal katsayi) =>
            Katsayilar.TryGetValue(kademe, out katsayi) && katsayi > 0;
    }

    /// <summary>Saatlik ücret türetimi (kademe, baz kademe, ara değerler).</summary>
    public sealed class SaatlikUcret
    {
        public int Kademe { get; set; }
        public int TabanKademe { get; set; }
        public decimal TabanUcret { get; set; }      // V(baz)
        public decimal BirinciKademeUcreti { get; set; } // V(1)
        public decimal Katsayi { get; set; }
        public decimal Ucret { get; set; }           // V(g)
    }

    /// <summary>Norm maliyet kalemi: işçi, makine veya malzeme.</summary>
    public sealed class NormMaliyetKalemi
    {
        public string Tur { get; set; } = "";       // "isci" | "makine" | "malzeme"
        public decimal Miktar { get; set; }
        public decimal BirimFiyat { get; set; }
    }

    /// <summary>Norm fiyatlandırma saf hesapları.</summary>
    public static class OcNormFiyat
    {
        /// <summary>Kademeye göre saatlik ücret türetir.</summary>
        public static SaatlikUcret SaatlikUcretHesapla(
            decimal aylikUcret, decimal aylikSaat, int kademe, IsciKademelendirme derecelendirme)
        {
            if (aylikSaat <= 0)
                throw new GecersizDegerHatasi("aylık saat pozitif olmalı");
            if (derecelendirme == null)
                throw new GecersizDegerHatasi("kademe tablosu yok");
            if (!derecelendirme.Aralikta(kademe))
                throw new GecersizDegerHatasi(kademe + " kademesi ölçek dışında");
            if (!derecelendirme.KatsayiVar(kademe, out decimal k) ||
                !derecelendirme.KatsayiVar(derecelendirme.TabanKademe, out decimal kBaz))
                throw new GecersizDegerHatasi(kademe + " kademesi için katsayı yok");

            decimal tabanUcret = OcPriceIndex.ParaYuvarla(aylikUcret / aylikSaat);
            decimal birinci = OcPriceIndex.ParaYuvarla(tabanUcret / kBaz);
            decimal ucret = kademe == derecelendirme.TabanKademe ? tabanUcret : OcPriceIndex.ParaYuvarla(birinci * k);

            return new SaatlikUcret
            {
                Kademe = kademe,
                TabanKademe = derecelendirme.TabanKademe,
                TabanUcret = tabanUcret,
                BirinciKademeUcreti = birinci,
                Katsayi = k,
                Ucret = ucret
            };
        }

        /// <summary>
        /// İşçi / makine / malzeme toplamları. Her kalem kuruşa yuvarlanır;
        /// işçi bölge çarpanı yalnızca işçi tutarlarına, yuvarlama SONRASI uygulanır.
        /// </summary>
        public static Dictionary<string, decimal> MaliyetBilesenleri(
            IEnumerable<NormMaliyetKalemi> kalemler, decimal isciCarpani = 1m)
        {
            var toplam = new Dictionary<string, decimal>
            {
                { "isci", 0m }, { "makine", 0m }, { "malzeme", 0m }
            };

            if (kalemler == null) return Tamamla(toplam);

            foreach (var k in kalemler)
            {
                if (k == null) continue;
                decimal tutar = OcPriceIndex.ParaYuvarla(k.Miktar * k.BirimFiyat);
                if (k.Tur == "isci" && isciCarpani != 1m)
                    tutar = OcPriceIndex.ParaYuvarla(tutar * isciCarpani);

                if (!toplam.ContainsKey(k.Tur)) toplam[k.Tur] = 0m;
                toplam[k.Tur] += tutar;
            }

            return Tamamla(toplam);
        }

        private static Dictionary<string, decimal> Tamamla(Dictionary<string, decimal> t)
        {
            t["dogrudan"] = t["isci"] + t["makine"] + t["malzeme"];
            return t;
        }
    }
}