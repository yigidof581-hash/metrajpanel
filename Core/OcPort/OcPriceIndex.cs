// OcPriceIndex — fiyat endeksi ile baz dönemi paradan bugünkü paraya uyarlama.
// Port: OpenConstructionERP backend/app/modules/price_index/index_math.py (saf Decimal matematiği).
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Kural: iki bağımsız çarpan — zaman (hedef endeks / baz endeks) ve bölge (hedef bölge / baz bölge).
// Para 2 hane (ROUND_HALF_UP), çarpan 6 hane. float yok, her şey decimal.
using System;
using System.Collections.Generic;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Endeks serisinde olmayan dönem.</summary>
    public sealed class DonemBulunamadiHatasi : Exception
    {
        public string Donem { get; }
        public DonemBulunamadiHatasi(string donem)
            : base("endeks serisinde dönem yok: " + donem) { Donem = donem; }
    }

    /// <summary>Baz dönemi/ bölgesi geçersiz (sıfır veya negatif endeks).</summary>
    public sealed class GecersizDegerHatasi : Exception
    {
        public GecersizDegerHatasi(string mesaj) : base(mesaj) { }
    }

    /// <summary>Boyutsuz çarpan (6 hane) ve para (2 hane) matematiği.</summary>
    public static class OcPriceIndex
    {
        public const decimal Karsaylik = 0.01m;      // para: 2 hane
        public const decimal FaktorHaneSayisi = 0.000001m; // çarpan: 6 hane

        /// <summary>Çarpanı 6 haneye yuvarlar (HALF_UP).</summary>
        public static decimal FaktorYuvarla(decimal deger) =>
            Math.Round(deger, 6, MidpointRounding.AwayFromZero);

        /// <summary>Parayı 2 haneye yuvarlar (HALF_UP).</summary>
        public static decimal ParaYuvarla(decimal deger) =>
            Math.Round(deger, 2, MidpointRounding.AwayFromZero);

        /// <summary>Tarihin ISO yıl-ay dönem anahtarı "yyyy-MM".</summary>
        public static string DonemAnahtari(DateTime gun) =>
            gun.Year.ToString("0000") + "-" + gun.Month.ToString("00");

        private static Dictionary<string, decimal> NormalizeEt(IDictionary<string, decimal> noktalar)
        {
            var sonuc = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            if (noktalar == null) return sonuc;
            foreach (var kvp in noktalar)
            {
                if (string.IsNullOrWhiteSpace(kvp.Key)) continue;
                sonuc[kvp.Key.Trim()] = kvp.Value;
            }
            return sonuc;
        }

        /// <summary>
        /// Zaman çarpanı: hedef dönem endeksi / baz dönem endeksi.
        /// 1'den büyükse maliyet artmış, küçükse düşmüş, 1 ise aynı dönem.
        /// </summary>
        public static decimal ZamanCarpani(IDictionary<string, decimal> seri, string bazDonem, string hedefDonem)
        {
            var tablo = NormalizeEt(seri);
            string b = (bazDonem ?? "").Trim();
            string h = (hedefDonem ?? "").Trim();

            if (!tablo.ContainsKey(b)) throw new DonemBulunamadiHatasi(bazDonem);
            if (!tablo.ContainsKey(h)) throw new DonemBulunamadiHatasi(hedefDonem);

            decimal bazDeger = tablo[b];
            if (bazDeger <= 0)
                throw new GecersizDegerHatasi("baz dönem " + bazDonem + " endeksi sıfır/negatif");

            return FaktorYuvarla(tablo[h] / bazDeger);
        }

        /// <summary>
        /// Bölge çarpanı: hedef bölge faktörü / baz bölge faktörü.
        /// Boş bölge veya kayıtlı faktör yoksa 1 (ulusal baz kabul edilir).
        /// </summary>
        public static decimal BolgeCarpani(IDictionary<string, decimal> bolgeFaktorleri, string bazBolge, string hedefBolge)
        {
            var tablo = NormalizeEt(bolgeFaktorleri);

            decimal Coz(string bolge)
            {
                if (string.IsNullOrWhiteSpace(bolge)) return 1m;
                if (tablo.TryGetValue(bolge.Trim(), out var deger) && deger > 0) return deger;
                return 1m;
            }

            decimal baz = Coz(bazBolge);
            decimal hedef = Coz(hedefBolge);
            if (baz <= 0) throw new GecersizDegerHatasi("baz bölge faktörü pozitif olmalı");

            return FaktorYuvarla(hedef / baz);
        }

        /// <summary>Tek uygulanan çarpan: zaman × bölge (6 hane).</summary>
        public static decimal BirlesikCarpan(decimal zamanCarpani, decimal bolgeCarpani) =>
            FaktorYuvarla(zamanCarpani * bolgeCarpani);

        /// <summary>
        /// Uyarlanmış para: tutar × zaman × bölge, en sonda 2 haneye yuvarlanır.
        /// Çarpım tam hassasiyette yapılıp sonra yuvarlandığı için kuruş kayması olmaz.
        /// </summary>
        public static decimal Uyarla(decimal tutar, decimal zamanCarpani, decimal bolgeCarpani) =>
            ParaYuvarla(tutar * zamanCarpani * bolgeCarpani);
    }
}