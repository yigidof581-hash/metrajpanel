// OcBoq — keşif (BOQ) çekirdeği: kalem tutarı, bölüm/poz toplamı, KDV, genel toplam.
// Port: OpenConstructionERP backend/app/modules/boq (saf tutar/toplam mantığı) +
//       costmodel/elemental.py (birim kanonikleştirme, element toplamı).
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Kural: tutar = miktar × birim fiyat (2 hane); toplamlar kalem bazında yuvarlanmış tutarların toplamıdır.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Keşif kalemi (poz).</summary>
    public sealed class BoqKalem
    {
        public string PozNo { get; set; } = "";
        public string Tanim { get; set; } = "";
        public string Kategori { get; set; } = "";
        public decimal Miktar { get; set; }
        public string Birim { get; set; } = "";
        public decimal BirimFiyat { get; set; }
        public decimal KdvOrani { get; set; }

        /// <summary>Kalemin kendi tutarı (2 hane).</summary>
        public decimal Tutar => OcElemental.ElementToplami(Miktar, BirimFiyat);

        /// <summary>KDV tutarı (2 hane).</summary>
        public decimal Kdv => Math.Round(Tutar * KdvOrani / 100m, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>Bölüm (kategori) toplamı.</summary>
    public sealed class BoqBolum
    {
        public string Kategori { get; set; } = "";
        public int KalemSayisi { get; set; }
        public decimal AraToplam { get; set; }
        public decimal Kdv { get; set; }
        public decimal GenelToplam { get; set; }
    }

    /// <summary>Keşif özeti.</summary>
    public sealed class BoqOzet
    {
        public int KalemSayisi { get; set; }
        public decimal AraToplam { get; set; }
        public decimal Kdv { get; set; }
        public decimal GenelToplam { get; set; }
        public List<BoqBolum> Bolumler { get; set; } = new List<BoqBolum>();
        public List<string> Uyarilar { get; set; } = new List<string>();
    }

    /// <summary>Keşif matematiği.</summary>
    public static class OcBoq
    {
        /// <summary>Kalem listesini özetler (bölüm bazında ara toplam + KDV + genel toplam).</summary>
        public static BoqOzet Ozetle(IEnumerable<BoqKalem> kalemler)
        {
            var ozet = new BoqOzet();
            if (kalemler == null) return ozet;

            var gruplar = new Dictionary<string, BoqBolum>(StringComparer.OrdinalIgnoreCase);

            foreach (var k in kalemler)
            {
                if (k == null) continue;

                decimal tutar = k.Tutar;
                decimal kdv = k.Kdv;

                ozet.KalemSayisi++;
                ozet.AraToplam += tutar;
                ozet.Kdv += kdv;

                string kategori = string.IsNullOrWhiteSpace(k.Kategori) ? "(bölümsüz)" : k.Kategori.Trim();
                if (!gruplar.TryGetValue(kategori, out var bolum))
                {
                    bolum = new BoqBolum { Kategori = kategori };
                    gruplar[kategori] = bolum;
                }
                bolum.KalemSayisi++;
                bolum.AraToplam += tutar;
                bolum.Kdv += kdv;
            }

            foreach (var b in gruplar.Values.OrderBy(x => x.Kategori, StringComparer.OrdinalIgnoreCase))
            {
                b.AraToplam = Math.Round(b.AraToplam, 2, MidpointRounding.AwayFromZero);
                b.Kdv = Math.Round(b.Kdv, 2, MidpointRounding.AwayFromZero);
                b.GenelToplam = Math.Round(b.AraToplam + b.Kdv, 2, MidpointRounding.AwayFromZero);
                ozet.Bolumler.Add(b);
            }

            ozet.AraToplam = Math.Round(ozet.AraToplam, 2, MidpointRounding.AwayFromZero);
            ozet.Kdv = Math.Round(ozet.Kdv, 2, MidpointRounding.AwayFromZero);
            ozet.GenelToplam = Math.Round(ozet.AraToplam + ozet.Kdv, 2, MidpointRounding.AwayFromZero);

            if (ozet.KalemSayisi == 0) ozet.Uyarilar.Add("Keşif kalemi yok.");
            if (ozet.AraToplam == 0m && ozet.KalemSayisi > 0)
                ozet.Uyarilar.Add("Ara toplam 0 — birim fiyatları boş olabilir.");

            return ozet;
        }

        /// <summary>
        /// Kalem miktarını kanonik birime çevirir (karşılaştırma/benchmark için).
        /// Birim desteklenmiyorsa hata verir; sessizce yok sayılmaz.
        /// </summary>
        public static Tuple<decimal, string> KanonikMiktar(BoqKalem kalem)
        {
            if (kalem == null) throw new GecersizDegerHatasi("kalem yok");
            return OcElemental.KanonikMiktar(kalem.Miktar, kalem.Birim);
        }

        /// <summary>Keşif toplamını GFA (m²) başına maliyete çevirir.</summary>
        public static decimal GfaBasiMaliyet(decimal araToplam, decimal gfaM2)
        {
            if (gfaM2 <= 0) throw new GecersizDegerHatasi("GFA sıfırdan büyük olmalı");
            return OcElemental.SürücüBasiMaliyet(araToplam, gfaM2, "m2");
        }
    }
}