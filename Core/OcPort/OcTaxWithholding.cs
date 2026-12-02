// OcTaxWithholding — dönemlik peşin vergi (stopaj) takvimi: eksik dönemler sonraya devreder.
// Port: OpenConstructionERP backend/app/modules/tax_withholding/place_of_supply.py (prepayment_schedule).
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Kural: brüt = tahsilat - alt yüklenici ödemesi - devreden; net = brüt / (1 + vergi/100);
//        peşin = brüt / (1 + vergi/100) × peşin/100; brüt <= 0 ise dönem peşinsiz, açık sonraya devreder.
using System;
using System.Collections.Generic;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Bir dönemin tahsilatı ve indirilebilir alt yüklenici ödemeleri (brüt).</summary>
    public sealed class DonemGirdisi
    {
        public string Donem { get; set; } = "";
        public decimal Tahsilat { get; set; }
        public decimal AltYukleniciOdemesi { get; set; }
        public decimal? KaydedilmisPeşin { get; set; }
    }

    /// <summary>Bir dönemin hesaplanan peşin vergisi.</summary>
    public sealed class DonemSonucu
    {
        public string Donem { get; set; } = "";
        public decimal Tahsilat { get; set; }
        public decimal AltYukleniciOdemesi { get; set; }
        public decimal Devreden { get; set; }
        public decimal BrütTaban { get; set; }
        public decimal NetTaban { get; set; }
        public decimal Peşin { get; set; }
        public decimal DevredenSonraki { get; set; }
        public decimal? KaydedilmisPeşin { get; set; }
        public decimal? Fark { get; set; }

        /// <summary>Kaydedilmiş bir değer varsa hesaplananla uyuşuyor mu?</summary>
        public bool? Uyustu => Fark == null ? (bool?)null : Fark.Value == 0m;
    }

    /// <summary>Peşin vergi takvimi.</summary>
    public static class OcTaxWithholding
    {
        private const decimal Yuz = 100m;
        private static readonly decimal Cent = 0.01m;

        private static decimal Q(decimal deger) => Math.Round(deger, 2, MidpointRounding.AwayFromZero);

        /// <summary>Dönemleri sırayla hesaplar, açıkları sonraya devreder.</summary>
        public static List<DonemSonucu> Takvim(IEnumerable<DonemGirdisi> donemler,
            decimal vergiOraniYuzde, decimal pesinOraniYuzde, decimal devreden = 0m)
        {
            var sonuc = new List<DonemSonucu>();
            if (donemler == null) return sonuc;

            decimal bolen = 1m + vergiOraniYuzde / Yuz;
            decimal pesin = pesinOraniYuzde / Yuz;
            decimal devir = devreden;

            foreach (var d in donemler)
            {
                if (d == null) continue;

                decimal tahsilat = d.Tahsilat;
                decimal alt = d.AltYukleniciOdemesi;
                decimal brut = tahsilat - alt - devir;

                decimal net, hesaplanan;
                decimal sonrakiDevir;

                if (brut > 0m)
                {
                    net = Q(brut / bolen);
                    hesaplanan = Q(brut / bolen * pesin);
                    sonrakiDevir = 0m;
                }
                else
                {
                    net = 0m;
                    hesaplanan = 0m;
                    sonrakiDevir = -brut;
                }

                decimal? kaydedilmis = d.KaydedilmisPeşin;
                sonuc.Add(new DonemSonucu
                {
                    Donem = d.Donem ?? "",
                    Tahsilat = tahsilat,
                    AltYukleniciOdemesi = alt,
                    Devreden = devir,
                    BrütTaban = tahsilat - alt,
                    NetTaban = net,
                    Peşin = hesaplanan,
                    DevredenSonraki = sonrakiDevir,
                    KaydedilmisPeşin = kaydedilmis,
                    Fark = kaydedilmis.HasValue ? Q(kaydedilmis.Value - hesaplanan) : (decimal?)null
                });

                devir = sonrakiDevir;
            }

            return sonuc;
        }
    }
}