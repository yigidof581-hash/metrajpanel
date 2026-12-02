// OcPaymentTerms — sözleşme ödeme şartları ve tek fatura hakediş serbest bırakma matematiği.
// Port: OpenConstructionERP backend/app/modules/payment_release/release_math.py (saf Decimal).
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Kural sırası: net → net kesinti → KDV → brüt → stopaj → önceki serbest → yuvarlama → iskonto → ödenebilir.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Sözleşmenin ödeme şartları (kapalı özellikler varsayılan olarak kapalı).</summary>
    public sealed class OdemeSartlari
    {
        public string FaturaModu { get; set; } = "cumulative";   // cumulative | per_invoice
        public decimal StopajYuzdesi { get; set; }
        public string StopajTabani { get; set; } = "net";        // net | gross
        public bool GarantiAktif { get; set; }
        public decimal GarantiYuzdesi { get; set; }
        public bool IskontoAktif { get; set; }
        public decimal IskontoYuzdesi { get; set; }
        public int IskontoGunleri { get; set; }
        public string IskontoKapsami { get; set; } = "both";     // interim | final | both
        public bool YuvarlamaAktif { get; set; }
        public decimal YuvarlamaAdimi { get; set; }
        public int? AraVadeGun { get; set; }
        public int? SonVadeGun { get; set; }
        public string ParaBirimi { get; set; } = "";

        private static readonly HashSet<string> Modlar = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "cumulative", "per_invoice" };
        private static readonly HashSet<string> Tabanlar = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "net", "gross" };
        private static readonly HashSet<string> Kapsamlar = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "interim", "final", "both" };

        /// <summary>Bilinmeyen sözlük reddedilir (sessiz varsayılan yok).</summary>
        public void Denetle()
        {
            if (!Modlar.Contains(FaturaModu)) throw new GecersizDegerHatasi("bilinmeyen fatura modu: " + FaturaModu);
            if (!Tabanlar.Contains(StopajTabani)) throw new GecersizDegerHatasi("bilinmeyen stopaj tabanı: " + StopajTabani);
            if (!Kapsamlar.Contains(IskontoKapsami)) throw new GecersizDegerHatasi("bilinmeyen iskonto kapsamı: " + IskontoKapsami);
        }

        /// <summary>İskonto bu fatura türüne uygulanır mı? (alacak faturada asla).</summary>
        public bool IskontoUygulanir(string tur)
        {
            if (!IskontoAktif || IskontoYuzdesi <= 0 || tur == "credit_note") return false;
            if (tur == "final") return IskontoKapsami == "final" || IskontoKapsami == "both";
            return IskontoKapsami == "interim" || IskontoKapsami == "both";
        }
    }

    /// <summary>KDV'si kesintiye bağlı fatura satırı (oran yüzde, null = belirtilmemiş).</summary>
    public sealed class KdvSatiri
    {
        public decimal Net { get; set; }
        public decimal? Oran { get; set; }
    }

    /// <summary>Serbest bırakma hesabının okuduğu fatura.</summary>
    public sealed class FaturaGirdisi
    {
        public string Anahtar { get; set; } = "";
        public string Tur { get; set; } = "interim";     // interim | final | credit_note | daywork
        public DateTime? Tarih { get; set; }
        public decimal Net { get; set; }
        public decimal Kdv { get; set; }
        public decimal NetKesinti { get; set; }
        public decimal BrütKesinti { get; set; }
        public List<KdvSatiri> KdvSatirlari { get; set; } = new List<KdvSatiri>();
        public decimal? SabitStopaj { get; set; }
    }

    /// <summary>Bir faturanın serbest bırakma adımları (ekranda yazdırılan sıra).</summary>
    public sealed class SerbestBirakma
    {
        public string Anahtar { get; set; } = "";
        public string Tur { get; set; } = "";
        public decimal Net { get; set; }
        public decimal NetKesinti { get; set; }
        public decimal NetSonrasi { get; set; }
        public decimal Kdv { get; set; }
        public decimal KdvKesintisi { get; set; }
        public decimal KdvSonrasi { get; set; }
        public decimal Brüt { get; set; }
        public decimal BrütKesinti { get; set; }
        public decimal BrütSonrasi { get; set; }
        public decimal OncekiSerbest { get; set; }
        public bool OncekiSayildi { get; set; }
        public decimal StopajYuzdesi { get; set; }
        public decimal StopajTabani { get; set; }
        public decimal Stopaj { get; set; }
        public string StopajKaynagi { get; set; } = "";
        public decimal YuvarlamaOncesi { get; set; }
        public decimal Yuvarlama { get; set; }
        public decimal Serbest { get; set; }
        public decimal IskontoYuzdesi { get; set; }
        public decimal Iskonto { get; set; }
        public decimal Odenebilir { get; set; }
        public DateTime? Vade { get; set; }
        public DateTime? IskontoBitis { get; set; }
    }

    /// <summary>Serbest bırakma matematiği.</summary>
    public static class OcPaymentRelease
    {
        private const decimal Yuz = 100m;
        private static readonly decimal Cent = 0.01m;

        private static decimal Q(decimal deger) => Math.Round(deger, 2, MidpointRounding.AwayFromZero);

        /// <summary>Kuruşa kadar aşağı yuvarlar (ROUND_DOWN, negatifte sıfıra doğru).</summary>
        private static decimal Floor(decimal deger) => Math.Truncate(deger * 100m) / 100m;

        /// <summary>Ölçülen değer: miktar × birim fiyat, kuruşa yuvarlanır.</summary>
        public static decimal OlculenDeger(decimal miktar, decimal birimFiyat) => Q(miktar * birimFiyat);

        /// <summary>
        /// Net kesintinin düştüğü KDV. Kesinti satırlara net oranında dağıtılır
        /// (en büyük kalan yöntemi, kuruşu kuruşuna tutar), her pay kendi oranını alır.
        /// Oranı belirtilmeyen satır / satırsız fatura → faturanın bütün oranı (kdv/net).
        /// Ters çevrilmiş (reverse charge) satır oranı 0 kabul edilir, KDV üretmez.
        /// </summary>
        public static decimal KesintiKdv(decimal kesinti, decimal net, decimal kdv, IEnumerable<KdvSatiri> satirlar)
        {
            if (kesinti == 0) return Q(0m);

            decimal etkin = net != 0 ? (kdv / net * Yuz) : 0m;
            var agirliklar = (satirlar ?? Enumerable.Empty<KdvSatiri>())
                .Where(s => s.Net > 0)
                .Select(s => new { Agirlik = s.Net, Oran = s.Oran ?? etkin })
                .ToList();

            if (agirliklar.Count == 0)
                return Q(kesinti * etkin / Yuz);

            int isaret = kesinti > 0 ? 1 : -1;
            decimal toplam = Math.Abs(kesinti);
            decimal agirlikToplam = agirliklar.Sum(a => a.Agirlik);

            var paylar = new decimal[agirliklar.Count];
            var kalanlar = new List<(decimal Kalan, int Sira)>();
            for (int i = 0; i < agirliklar.Count; i++)
            {
                decimal tam = toplam * agirliklar[i].Agirlik / agirlikToplam;
                decimal asagi = Floor(tam);
                paylar[i] = asagi;
                kalanlar.Add((tam - asagi, i));
            }

            int kalanAdet = (int)((toplam - paylar.Sum()) / Cent);
            foreach (var item in kalanlar.OrderByDescending(x => x.Kalan).ThenBy(x => x.Sira).Take(kalanAdet))
                paylar[item.Sira] += Cent;

            decimal vergi = 0m;
            for (int i = 0; i < paylar.Length; i++)
                vergi += Q(paylar[i] * agirliklar[i].Oran / Yuz);

            return isaret * vergi;
        }

        /// <summary>Tek faturayı serbest bırakır (önceki serbest tutarları verilir).</summary>
        public static SerbestBirakma SerbestBirak(OdemeSartlari sartlar, FaturaGirdisi fatura,
            decimal seriOnceki, decimal tumOnceki)
        {
            sartlar = sartlar ?? new OdemeSartlari();
            sartlar.Denetle();
            fatura = fatura ?? new FaturaGirdisi();

            string tur = fatura.Tur ?? "";
            bool seride = tur == "interim" || tur == "final";
            bool kumulatif = seride && (tur == "final" || sartlar.FaturaModu == "cumulative");

            var s = new SerbestBirakma { Anahtar = fatura.Anahtar ?? "", Tur = tur };

            s.Net = Q(fatura.Net);
            s.NetKesinti = Q(fatura.NetKesinti);
            s.NetSonrasi = s.Net - s.NetKesinti;
            s.Kdv = Q(fatura.Kdv);
            s.KdvKesintisi = KesintiKdv(s.NetKesinti, s.Net, s.Kdv, fatura.KdvSatirlari);
            s.KdvSonrasi = s.Kdv - s.KdvKesintisi;
            s.Brüt = s.NetSonrasi + s.KdvSonrasi;
            s.BrütKesinti = Q(fatura.BrütKesinti);
            s.BrütSonrasi = s.Brüt - s.BrütKesinti;

            // Stopaj: fatura sabit stopaj taşıyorsa o, yoksa şartlar; günlük çalışmada/alacakta stopaj yok.
            if (fatura.SabitStopaj.HasValue)
            {
                s.StopajYuzdesi = 0m;
                s.StopajTabani = 0m;
                s.Stopaj = Q(fatura.SabitStopaj.Value);
                s.StopajKaynagi = "fatura";
            }
            else
            {
                s.StopajKaynagi = "sartlar";
                s.StopajYuzdesi = !seride ? 0m
                    : tur == "final" ? (sartlar.GarantiAktif ? sartlar.GarantiYuzdesi : 0m)
                    : sartlar.StopajYuzdesi;
                s.StopajTabani = sartlar.StopajTabani == "gross" ? s.BrütSonrasi : s.NetSonrasi;
                s.Stopaj = s.StopajYuzdesi != 0m ? Q(s.StopajTabani * s.StopajYuzdesi / Yuz) : Q(0m);
                if (s.StopajYuzdesi == 0m) s.StopajTabani = Q(s.StopajTabani);
            }

            s.OncekiSerbest = seride ? seriOnceki : tumOnceki;
            s.OncekiSayildi = kumulatif && !fatura.SabitStopaj.HasValue;
            s.YuvarlamaOncesi = s.BrütSonrasi - s.Stopaj - (s.OncekiSayildi ? seriOnceki : 0m);

            s.Yuvarlama = Q(0m);
            decimal adim = sartlar.YuvarlamaAdimi;
            if (sartlar.YuvarlamaAktif && adim > 0m && tur == "interim" && !fatura.SabitStopaj.HasValue && s.YuvarlamaOncesi > 0m)
            {
                decimal yuvarlanmis = Math.Floor(s.YuvarlamaOncesi / adim) * adim;
                s.Yuvarlama = Q(s.YuvarlamaOncesi - yuvarlanmis);
            }
            s.Serbest = s.YuvarlamaOncesi - s.Yuvarlama;

            s.IskontoYuzdesi = sartlar.IskontoUygulanir(tur) && s.Serbest > 0m ? sartlar.IskontoYuzdesi : 0m;
            s.Iskonto = s.IskontoYuzdesi != 0m ? Q(s.Serbest * s.IskontoYuzdesi / Yuz) : Q(0m);
            s.Odenebilir = s.Serbest - s.Iskonto;

            int vadeGun = tur == "final" ? (sartlar.SonVadeGun ?? 0) : (sartlar.AraVadeGun ?? 0);
            if (fatura.Tarih.HasValue && vadeGun != 0) s.Vade = fatura.Tarih.Value.AddDays(vadeGun);
            if (fatura.Tarih.HasValue && sartlar.IskontoAktif && sartlar.IskontoGunleri > 0)
                s.IskontoBitis = fatura.Tarih.Value.AddDays(sartlar.IskontoGunleri);

            return s;
        }
    }
}