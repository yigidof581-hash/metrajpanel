// OcPaymentPlan — ödeme planı: taksit tarihleri, müşteri durumu, yasal peşinat (kaparo) sınırı.
// Port: OpenConstructionERP backend/app/modules/contracts/payment_plan.py.
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
using System;
using System.Collections.Generic;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Taksitin tahsil edilebilir ve ödenebilir olacağı tarihler.</summary>
    public sealed class TaksitTarih
    {
        public DateTime? Ulasildi { get; set; }
        public DateTime? Vade { get; set; }
    }

    /// <summary>Yasal peşinat (kaparo) limiti.</summary>
    public sealed class PeşinatLimiti
    {
        public string ParaBirimi { get; set; } = "";
        public decimal? UstLimitOrani { get; set; }   // fiyatın yüzdesi
        public decimal? AsgariTutar { get; set; }     // taban
        public decimal? IsinmaEsligi { get; set; }    // fiyat <= bu ise limit uygulanmaz

        /// <summary>Fiyata göre tavan.</summary>
        public decimal Tavan(decimal fiyat)
        {
            decimal oranlı = UstLimitOrani.HasValue ? fiyat * UstLimitOrani.Value / 100m : 0m;
            if (AsgariTutar.HasValue && AsgariTutar.Value > oranlı) return AsgariTutar.Value;
            return oranlı;
        }
    }

    /// <summary>Peşinat kontrolü sonucu.</summary>
    public sealed class PeşinatKontrol
    {
        public string Sonuc { get; set; } = "";      // within | over | below_threshold | other_currency
        public PeşinatLimiti Limit { get; set; }
        public decimal? Tavan { get; set; }
        public decimal? Peşinat { get; set; }
    }

    /// <summary>Ödeme planı matematiği.</summary>
    public static class OcPaymentPlan
    {
        private static readonly HashSet<string> TakvimTetikleyen =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "completion", "approval" };

        /// <summary>
        /// Taksitin tarihlerini tahmin eder. Milestone tarihi sırası: gerçekten ulaşılan gün,
        /// bağlı iş takvimi aktivitesinin bitişi (takvim tetikliyorsa), sözleşmedeki planlı tarih.
        /// "date" tetikleyici takvimi yok sayar: sözleşme günü sabitlemiştir.
        /// </summary>
        public static TaksitTarih TarihleriTahminEt(string tetikleyici, DateTime? planliTarih,
            DateTime? aktiviteBitis, DateTime? ulasilanTarih, int gecikmeGunu = 0, int? vadeGunu = null)
        {
            DateTime? taban;
            if (ulasilanTarih.HasValue) taban = ulasilanTarih;
            else if (TakvimTetikleyen.Contains(tetikleyici ?? "") && aktiviteBitis.HasValue) taban = aktiviteBitis;
            else taban = planliTarih;

            if (!taban.HasValue) return new TaksitTarih();

            var ulasildi = taban.Value.AddDays(Math.Max(gecikmeGunu, 0));
            var vade = ulasildi.AddDays(Math.Max(vadeGunu ?? 0, 0));
            return new TaksitTarih { Ulasildi = ulasildi, Vade = vade };
        }

        /// <summary>
        /// Taksitin müşteriye nasıl göründüğü. "pending" tarih ne olursa olsun yaklaşmakta:
        /// milestone ulaşılmadan hiçbir şey borçlu değil.
        /// </summary>
        public static string MusteriDurumu(string milestoneDurumu, DateTime? vade, DateTime bugun)
        {
            if (milestoneDurumu == "paid") return "paid";
            if (milestoneDurumu != "reached" && milestoneDurumu != "invoiced") return "upcoming";
            if (vade.HasValue && vade.Value < bugun) return "overdue";
            return milestoneDurumu == "invoiced" ? "invoiced" : "due";
        }

        /// <summary>
        /// Planın istediği peşinatı yasal tavana göre karşılaştırır.
        /// Başka para birimi çevrilmez: mevzuat kendi para biriminde bir tutar verir.
        /// </summary>
        public static PeşinatKontrol PeşinatKontrol(PeşinatLimiti limit, decimal fiyat, decimal peşinat, string paraBirimi)
        {
            limit = limit ?? new PeşinatLimiti();
            if (!string.Equals((paraBirimi ?? "").ToUpperInvariant(), (limit.ParaBirimi ?? "").ToUpperInvariant()))
                return new PeşinatKontrol { Sonuc = "other_currency", Limit = limit };

            if (limit.IsinmaEsligi.HasValue && fiyat <= limit.IsinmaEsligi.Value)
                return new PeşinatKontrol { Sonuc = "below_threshold", Limit = limit };

            decimal tavan = limit.Tavan(fiyat);
            return new PeşinatKontrol
            {
                Sonuc = peşinat > tavan ? "over" : "within",
                Limit = limit,
                Tavan = tavan,
                Peşinat = peşinat
            };
        }
    }
}