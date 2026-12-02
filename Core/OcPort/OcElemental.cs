// OcElemental — element (bölüm) maliyet matematiği: birim kanonikleştirme, element toplamı,
// bölgesel faktör, sürücü başına maliyet (m²/m³/m/adet).
// Port: OpenConstructionERP backend/app/modules/costmodel/elemental.py.
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Kural: her değer canonical metrik (m2/m3/m/unit) tutulur; para 2 hane HALF_UP; faktör > 0 zorunlu.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Birimin fiziksel boyutu.</summary>
    public static class BirimBoyutu
    {
        public const string Alan = "area";
        public const string Hacim = "volume";
        public const string Uzunluk = "length";
        public const string Adet = "count";
    }

    /// <summary>Element maliyet matematiği.</summary>
    public static class OcElemental
    {
        private const decimal Yuz = 100m;

        private static readonly Dictionary<string, string> Kanonik =
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { BirimBoyutu.Alan, "m2" },
                { BirimBoyutu.Hacim, "m3" },
                { BirimBoyutu.Uzunluk, "m" },
                { BirimBoyutu.Adet, "unit" }
            };

        /// <summary>normalize edilmiş birim → (boyut, kanonik faktör).</summary>
        private static readonly Dictionary<string, Tuple<string, decimal>> BirimTablosu =
            new Dictionary<string, Tuple<string, decimal>>(StringComparer.Ordinal)
            {
                // Alan (kanonik m2)
                { "m2", C(BirimBoyutu.Alan, "1") }, { "sqm", C(BirimBoyutu.Alan, "1") }, { "sm", C(BirimBoyutu.Alan, "1") },
                { "cm2", C(BirimBoyutu.Alan, "0.0001") }, { "mm2", C(BirimBoyutu.Alan, "0.000001") },
                { "km2", C(BirimBoyutu.Alan, "1000000") }, { "ha", C(BirimBoyutu.Alan, "10000") },
                { "ft2", C(BirimBoyutu.Alan, "0.09290304") }, { "sqft", C(BirimBoyutu.Alan, "0.09290304") },
                { "sf", C(BirimBoyutu.Alan, "0.09290304") }, { "yd2", C(BirimBoyutu.Alan, "0.83612736") },
                { "sqyd", C(BirimBoyutu.Alan, "0.83612736") }, { "ac", C(BirimBoyutu.Alan, "4046.8564224") },
                { "acre", C(BirimBoyutu.Alan, "4046.8564224") },
                // Hacim (kanonik m3)
                { "m3", C(BirimBoyutu.Hacim, "1") }, { "cum", C(BirimBoyutu.Hacim, "1") },
                { "cm3", C(BirimBoyutu.Hacim, "0.000001") },
                { "l", C(BirimBoyutu.Hacim, "0.001") }, { "liter", C(BirimBoyutu.Hacim, "0.001") },
                { "litre", C(BirimBoyutu.Hacim, "0.001") },
                { "ft3", C(BirimBoyutu.Hacim, "0.028316846592") }, { "cft", C(BirimBoyutu.Hacim, "0.028316846592") },
                { "cf", C(BirimBoyutu.Hacim, "0.028316846592") },
                { "yd3", C(BirimBoyutu.Hacim, "0.764554857984") }, { "cuyd", C(BirimBoyutu.Hacim, "0.764554857984") },
                // Uzunluk (kanonik m)
                { "m", C(BirimBoyutu.Uzunluk, "1") }, { "mm", C(BirimBoyutu.Uzunluk, "0.001") },
                { "cm", C(BirimBoyutu.Uzunluk, "0.01") }, { "km", C(BirimBoyutu.Uzunluk, "1000") },
                { "ft", C(BirimBoyutu.Uzunluk, "0.3048") }, { "in", C(BirimBoyutu.Uzunluk, "0.0254") },
                { "inch", C(BirimBoyutu.Uzunluk, "0.0254") }, { "yd", C(BirimBoyutu.Uzunluk, "0.9144") },
                { "mi", C(BirimBoyutu.Uzunluk, "1609.344") },
                // Adet (boyutsuz)
                { "unit", C(BirimBoyutu.Adet, "1") }, { "units", C(BirimBoyutu.Adet, "1") },
                { "each", C(BirimBoyutu.Adet, "1") }, { "ea", C(BirimBoyutu.Adet, "1") },
                { "nr", C(BirimBoyutu.Adet, "1") }, { "no", C(BirimBoyutu.Adet, "1") },
                { "pcs", C(BirimBoyutu.Adet, "1") }, { "item", C(BirimBoyutu.Adet, "1") },
                { "lsum", C(BirimBoyutu.Adet, "1") }, { "ls", C(BirimBoyutu.Adet, "1") },
                // Türkçe kısaltmalar (aynı boyuta eşlenir)
                { "adet", C(BirimBoyutu.Adet, "1") }, { "takım", C(BirimBoyutu.Adet, "1") },
                { "set", C(BirimBoyutu.Adet, "1") }, { "çift", C(BirimBoyutu.Adet, "1") }
            };

        private static Tuple<string, decimal> C(string boyut, string faktor) =>
            Tuple.Create(boyut, decimal.Parse(faktor, System.Globalization.CultureInfo.InvariantCulture));

        private static decimal Para(decimal deger) => Math.Round(deger, 2, MidpointRounding.AwayFromZero);

        /// <summary>Serbest metin birimi → arama anahtarı (m²→m2, m^2→m2, boşluk/nokta atılır).</summary>
        public static string BirimiNormalizeEt(string birim)
        {
            string t = (birim ?? "").Trim().ToLowerInvariant();
            t = t.Replace("²", "2").Replace("³", "3");
            return t.Replace("^", "").Replace(" ", "").Replace(".", "");
        }

        private static Tuple<string, decimal> Tablo(string birim)
        {
            string t = BirimiNormalizeEt(birim);
            if (BirimTablosu.TryGetValue(t, out var e)) return e;
            throw new GecersizDegerHatasi(
                "desteklenmeyen birim: " + birim + ". m2, ft2, m3, m, unit gibi birimler ya da kanonik değer kullanın.");
        }

        /// <summary>Birimin boyutu: area | volume | length | count.</summary>
        public static string BirimBoyut(string birim) => Tablo(birim).Item1;

        /// <summary>Kanonik metrik değere çevirir (alan m2, hacim m3, uzunluk m, adet unit).</summary>
        public static Tuple<decimal, string> KanonikMiktar(decimal miktar, string birim)
        {
            if (miktar < 0) throw new GecersizDegerHatasi("miktar sıfır veya pozitif olmalı, gelen: " + miktar);
            var e = Tablo(birim);
            return Tuple.Create(miktar * e.Item2, Kanonik[e.Item1]);
        }

        /// <summary>Kanonik metrik değeri istenen birime çevirir (yalnız gösterim için).</summary>
        public static decimal KanoniktanMiktar(decimal kanonik, string birim)
        {
            if (kanonik < 0) throw new GecersizDegerHatasi("miktar sıfır veya pozitif olmalı, gelen: " + kanonik);
            return kanonik / Tablo(birim).Item2;
        }

        /// <summary>Desteklenen birimleri boyuta göre gruplar (UI açılır listesi için).</summary>
        public static Dictionary<string, List<string>> DesteklenenBirimler()
        {
            var sonuc = new Dictionary<string, List<string>>();
            foreach (var kvp in BirimTablosu)
            {
                if (!sonuc.TryGetValue(kvp.Value.Item1, out var liste))
                {
                    liste = new List<string>();
                    sonuc[kvp.Value.Item1] = liste;
                }
                liste.Add(kvp.Key);
            }
            foreach (var liste in sonuc.Values) liste.Sort(StringComparer.Ordinal);
            return sonuc;
        }

        /// <summary>Element toplamı: miktar × birim fiyat (2 hane).</summary>
        public static decimal ElementToplami(decimal miktar, decimal birimFiyat)
        {
            if (miktar < 0) throw new GecersizDegerHatasi("miktar sıfır veya pozitif olmalı, gelen: " + miktar);
            if (birimFiyat < 0) throw new GecersizDegerHatasi("birim fiyat sıfır veya pozitif olmalı, gelen: " + birimFiyat);
            return Para(miktar * birimFiyat);
        }

        /// <summary>Bölgesel maliyet faktörünü uygular (faktör > 0; varsayılan 1 = dünya geneli).</summary>
        public static decimal BolgeselFaktorUygula(decimal tutar, decimal faktor = 1m)
        {
            if (faktor <= 0)
                throw new GecersizDegerHatasi("bölgesel faktör sıfırdan büyük olmalı; 1 = dünya geneli varsayılanı");
            return Para(tutar * faktor);
        }

        /// <summary>Sürücü başına maliyet (ör. GFA m² başına maliyet); sürücü kanonik birime çevrilir.</summary>
        public static decimal SürücüBasiMaliyet(decimal toplam, decimal sürücüMiktarı, string sürücüBirimi = "m2")
        {
            var (kanonik, birim) = KanonikMiktar(sürücüMiktarı, sürücüBirimi);
            if (kanonik == 0) throw new GecersizDegerHatasi("sürücü miktarı sıfır olamaz");
            return Para(toplam / kanonik);
        }
    }
}