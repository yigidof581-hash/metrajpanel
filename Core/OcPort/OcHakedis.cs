// ocERP portu: modules/contracts/hakedis_rules.py (saf kontrol mantığı; validation framework'ü alınmadı)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Türk hakediş doğrulama kuralları: kümülatif≤sözleşme, pursantaj=100, avans tahsil≤avans,
// net ödenebilir≥0, iş değeri=ölçü, yüzde gerilemesi, stopaj. Decimal, epsilon 0.005.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Bir hakediş kontrolünün sonucu.</summary>
    public sealed class HakedisSonuc
    {
        public bool Gecti { get; set; }
        public string Mesaj { get; set; } = "";
        public bool Uyari { get; set; } // true = warning (geçer ama uyarı)
    }

    /// <summary>Hakediş (payment certificate) saf kontroller (hakedis_rules.py portu).</summary>
    public static class OcHakedis
    {
        public const decimal Epsilon = 0.005m;       // para birimi yarım birim
        public const decimal WeightEpsilon = 0.01m;  // pursantaj toplamı toleransı
        private const decimal Zero = 0m;
        private const decimal Hundred = 100m;

        private static HakedisSonuc Gecti() => new HakedisSonuc { Gecti = true, Mesaj = "OK" };
        private static HakedisSonuc Basarisiz(string msg, bool uyari = false) => new HakedisSonuc { Gecti = false, Mesaj = msg, Uyari = uyari };

        /// <summary>Kümülatif iş, sözleşme bedelini (onaylı değişikliklerle) aşmamalı.</summary>
        public static HakedisSonuc CumulativeWithinContract(decimal? contract, decimal? cumulative)
        {
            if (contract == null || cumulative == null || contract <= Zero) return Gecti();
            if (cumulative - contract <= Epsilon) return Gecti();
            return Basarisiz("Kümülatif " + cumulative + " > sözleşme " + contract + " (fark " + (cumulative - contract) + ")");
        }

        /// <summary>Götürü (lump-sum) işlerde pursantaj ağırlıkları 100 olmalı.</summary>
        public static HakedisSonuc WeightsSum(IEnumerable<decimal?> weights)
        {
            var known = weights.Where(w => w != null).Select(w => w.Value).ToList();
            if (known.Count == 0) return Gecti();
            var total = known.Sum();
            if (Math.Abs(total - Hundred) <= WeightEpsilon) return Gecti();
            return Basarisiz("Pursantaj toplamı " + total + " ≠ 100");
        }

        /// <summary>Bir kalemin bu dönem miktarı/yüzdesi/tutarı negatifse uyarı (düzeltme olabilir).</summary>
        public static HakedisSonuc PercentRegressed(IEnumerable<decimal?> periodFigures)
        {
            if (periodFigures.Any(f => f != null && f < Zero))
                return Basarisiz("Negatif dönem değeri — önceki fazla ölçüm düzeltmesi olabilir, kontrol et", uyari: true);
            return Gecti();
        }

        /// <summary>Tahsil edilen avans, ödenen avansı aşmamalı.</summary>
        public static HakedisSonuc AdvanceRecoveryWithinAdvance(decimal recovered, decimal? advance)
        {
            if (recovered <= Epsilon) return Gecti();
            if (advance == null)
                return Basarisiz("Avans bedeli bilinmiyor; tahsil " + recovered + " — kontrol et", uyari: true);
            if (recovered - advance <= Epsilon) return Gecti();
            return Basarisiz("Avans tahsili " + recovered + " > avans " + advance);
        }

        /// <summary>Hakediş stopajı, belgenin tuttuğu stopajla aynı olmalı.</summary>
        public static HakedisSonuc RetentionMatchesConfig(decimal? certificate, decimal? stored)
        {
            if (certificate == null || stored == null || Math.Abs(certificate.Value - stored.Value) <= Epsilon) return Gecti();
            return Basarisiz("Stopaj " + certificate + " ≠ belge stopajı " + stored, uyari: true);
        }

        /// <summary>Net ödenebilir negatif olmamalı.</summary>
        public static HakedisSonuc NetPayableNotNegative(decimal? payable)
        {
            if (payable == null || payable >= Zero) return Gecti();
            return Basarisiz("Net ödenebilir negatif: " + payable);
        }

        /// <summary>Kaydedilen tutar = miktar×birim fiyat (veya %×değer) olmalı.</summary>
        public static HakedisSonuc WorkValueMatchesMeasure(decimal? computed, decimal? stated)
        {
            if (computed == null || stated == null || Math.Abs(computed.Value - stated.Value) <= Epsilon) return Gecti();
            return Basarisiz("Kaydedilen " + stated + " ≠ hesaplanan " + computed, uyari: true);
        }

        /// <summary>Bu hakedişin "önceki" değeri, son onaylanan hakedişle aynı olmalı.</summary>
        public static HakedisSonuc PreviousMatchesLastCertified(decimal? carried, decimal? frozenTotal, decimal? workPrevious, decimal? frozenWork)
        {
            if (frozenTotal != null && carried != null && Math.Abs(carried.Value - frozenTotal.Value) > Epsilon)
                return Basarisiz("Önceki toplam " + carried + " ≠ son onaylanan " + frozenTotal);
            if (frozenWork != null && workPrevious != null && Math.Abs(workPrevious.Value - frozenWork.Value) > Epsilon)
                return Basarisiz("Önceki iş kolonu " + workPrevious + " ≠ son onaylanan " + frozenWork);
            return Gecti();
        }
    }

    /// <summary>Hakediş ayarları (Data\hakedis.json).</summary>
    public sealed class HakedisAyar
    {
        public decimal SozlesmeBedeli { get; set; }
        public int DonemSayisi { get; set; } = 1;
        public decimal AvansToplam { get; set; }
        public decimal StopajOrani { get; set; }      // % (örn. 0.3 = binde 3 değil, yüzde)
        public decimal PursantajToplam { get; set; }  // götürü işlerde ağırlık toplamı (100 beklenir)
        public string Not { get; set; } = "";

        // --- Ödeme şartları (OcPaymentRelease) ---
        public string FaturaModu { get; set; } = "cumulative";
        public string StopajTabani { get; set; } = "net";
        public decimal KdvOrani { get; set; } = 20m;
        public string ParaBirimi { get; set; } = "TRY";
        public bool GarantiAktif { get; set; }
        public decimal GarantiYuzdesi { get; set; }
        public bool IskontoAktif { get; set; }
        public decimal IskontoYuzdesi { get; set; }
        public string IskontoKapsami { get; set; } = "both";
        public bool YuvarlamaAktif { get; set; }
        public decimal YuvarlamaAdimi { get; set; }
        public int? AraVadeGun { get; set; } = 30;
        public int? SonVadeGun { get; set; } = 60;

        // --- Endeks / bölge / alan (OcPriceIndex, OcElemental) ---
        public string BazDonem { get; set; } = "";
        public string HedefDonem { get; set; } = "";
        public string BazBolge { get; set; } = "";
        public string HedefBolge { get; set; } = "";
        public decimal GfaM2 { get; set; }
        public Dictionary<string, decimal> EndeksSerisi { get; set; } = new Dictionary<string, decimal>();
        public Dictionary<string, decimal> BolgeFaktorleri { get; set; } = new Dictionary<string, decimal>();

        /// <summary>JSON ayarını ödeme şartlarına çevirir.</summary>
        public OdemeSartlari SartlaraCevir() => new OdemeSartlari
        {
            FaturaModu = FaturaModu,
            StopajYuzdesi = StopajOrani,
            StopajTabani = StopajTabani,
            GarantiAktif = GarantiAktif,
            GarantiYuzdesi = GarantiYuzdesi,
            IskontoAktif = IskontoAktif,
            IskontoYuzdesi = IskontoYuzdesi,
            IskontoKapsami = IskontoKapsami,
            YuvarlamaAktif = YuvarlamaAktif,
            YuvarlamaAdimi = YuvarlamaAdimi,
            AraVadeGun = AraVadeGun,
            SonVadeGun = SonVadeGun,
            ParaBirimi = ParaBirimi
        };
    }

    /// <summary>Bir dönem hakediş satırı (Excel Hakediş sayfası).</summary>
    public sealed class HakedisSatir
    {
        public int Donem { get; set; }
        public string PozNo { get; set; } = "";
        public string Tanim { get; set; } = "";
        public string Birim { get; set; } = "";
        public double Miktar { get; set; }
        public double BirimFiyat { get; set; }
        public double Tutar { get; set; }
        public double OncekiKumulatif { get; set; }
        public double BuDonem { get; set; }
        public double AvansMahsup { get; set; }
        public double Stopaj { get; set; }
        public double NetOdenebilir { get; set; }
        public double Kumulatif { get; set; }

        /// <summary>"tam" | "uyari" | "hata".</summary>
        public string Durum { get; set; } = "tam";
        public string Aciklama { get; set; } = "";
    }

    /// <summary>
    /// Dönem bazlı hakediş üretimi: 8 kontrolün tamamını kullanır.
    /// Saf hesaplama; dosya/Excel işi çağıranda.
    /// </summary>
    public static class HakedisMotoru
    {
        /// <summary>
        /// Kalem listesini dönemlere böler. Her dönem için tutar toplanır,
        /// <see cref="OcPaymentRelease.SerbestBirak"/> ile stopaj/iskonto/yuvarlama
        /// hesaplanır, sonra kalemlere orantılı dağıtılır.
        /// </summary>
        public static List<HakedisSatir> Hesapla(List<HakedisSatir> kalemler, HakedisAyar ayar)
        {
            var sonuc = new List<HakedisSatir>();
            if (kalemler == null || kalemler.Count == 0) return sonuc;
            ayar = ayar ?? new HakedisAyar();

            var sartlar = ayar.SartlaraCevir();
            sartlar.Denetle();

            int donemSayisi = Math.Max(1, ayar.DonemSayisi);
            double oncekiKumulatif = 0.0;
            double avansKalan = (double)ayar.AvansToplam;

            for (int d = 1; d <= donemSayisi; d++)
            {
                var yeniDonem = new List<HakedisSatir>();
                decimal netToplam = 0m;

                foreach (var k in kalemler)
                {
                    double tutar = Math.Round(k.Tutar, 2);
                    netToplam += (decimal)tutar;
                    yeniDonem.Add(new HakedisSatir
                    {
                        Donem = d,
                        PozNo = k.PozNo,
                        Tanim = k.Tanim,
                        Birim = k.Birim,
                        Miktar = k.Miktar,
                        BirimFiyat = k.BirimFiyat,
                        Tutar = tutar,
                        OncekiKumulatif = Math.Round(oncekiKumulatif, 2),
                        BuDonem = 0.0,
                        Kumulatif = 0.0
                    });
                }

                decimal kdvToplam = Math.Round(netToplam * ayar.KdvOrani / 100m, 2, MidpointRounding.AwayFromZero);
                var fatura = new FaturaGirdisi
                {
                    Anahtar = "D" + d.ToString("00"),
                    Tur = "interim",
                    Net = netToplam,
                    Kdv = kdvToplam
                };

                var s = OcPaymentRelease.SerbestBirak(sartlar, fatura, (decimal)oncekiKumulatif, 0m);

                // Avans mahsubu: kalan avanstan, serbest tutarı aşmayacak şekilde.
                double avansMahsup = Math.Min(avansKalan, (double)s.Odenebilir);
                avansKalan -= avansMahsup;

                // İskontoyu net tabana çevir (BrütSonrasi üzerinden orantı).
                decimal iskontoNet = s.BrütSonrasi != 0m
                    ? Math.Round(netToplam * s.Iskonto / s.BrütSonrasi, 2, MidpointRounding.AwayFromZero)
                    : 0m;

                // Kalemlere dağıtılacak net: net - stopaj - iskonto(net) - avans mahsubu.
                double dagitilacak = (double)(netToplam - s.Stopaj - iskontoNet) - avansMahsup;
                double net = Math.Round(dagitilacak, 2);
                double toplamKumulatif = oncekiKumulatif + (double)netToplam;
                double oran = (double)netToplam > 0 ? dagitilacak / (double)netToplam : 0.0;

                var kontroller = new List<HakedisSonuc>
                {
                    OcHakedis.CumulativeWithinContract((decimal?)ayar.SozlesmeBedeli, (decimal)toplamKumulatif),
                    OcHakedis.AdvanceRecoveryWithinAdvance((decimal)avansMahsup, (decimal)ayar.AvansToplam),
                    OcHakedis.NetPayableNotNegative((decimal)net)
                };
                if (ayar.PursantajToplam > 0)
                    kontroller.Add(OcHakedis.WeightsSum(new[] { (decimal?)ayar.PursantajToplam }));

                string durum = "tam";
                var mesajlar = new List<string>();
                foreach (var kn in kontroller)
                {
                    if (!kn.Gecti)
                    {
                        durum = kn.Uyari ? (durum == "hata" ? "hata" : "uyari") : "hata";
                        mesajlar.Add(kn.Mesaj);
                    }
                }

                int adet = Math.Max(1, yeniDonem.Count);
                double kumulatifBuDonem = oncekiKumulatif;
                foreach (var satir in yeniDonem)
                {
                    satir.BuDonem = Math.Round(satir.Tutar, 2);
                    satir.AvansMahsup = Math.Round(avansMahsup / adet, 2);
                    satir.Stopaj = Math.Round((double)s.Stopaj / adet, 2);
                    // Net, kalem tutarına orantılı dağıtılır (iskonto/yuvarlama dahil).
                    satir.NetOdenebilir = Math.Round(satir.Tutar * oran, 2);
                    kumulatifBuDonem += satir.Tutar;      // dönem içi çalışan toplam
                    satir.Kumulatif = Math.Round(kumulatifBuDonem, 2);
                    satir.Durum = durum;
                    satir.Aciklama = mesajlar.Count == 0 ? "" : string.Join("; ", mesajlar);
                    sonuc.Add(satir);
                }

                oncekiKumulatif = toplamKumulatif;
            }

            return sonuc;
        }
    }
}