using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.Motor
{
    /// <summary>
    /// Boru segmenti (seri bağlı ağ için).
    /// </summary>
    public class BoruSegment
    {
        public string Id { get; set; }
        public string BaslangicDugum { get; set; }
        public string BitisDugum { get; set; }
        public double UzunlukM { get; set; }
        public double DnMm { get; set; }
        public double C { get; set; } = 120.0; // Çelik varsayılan Hazen-Williams C katsayısı
    }

    /// <summary>
    /// Düğüm hesabı: seri ağda her düğümde giriş = çıkış; en uzak noktadan debi birikimi.
    /// </summary>
    public class DugumHesabi
    {
        public string DugumAdi { get; set; }
        public double GirenDebiLdk { get; set; }
        public double CikanDebiLdk { get; set; }
        public double BirikimliDebiLdk { get; set; }
    }

    /// <summary>
    /// Segment sonucu: hesaplanan basınç kaybı.
    /// </summary>
    public class SegmentSonuc
    {
        public string SegmentId { get; set; }
        public double DebiLdk { get; set; }
        public double BasincKaybiKpa { get; set; }
        public double BasincKaybiKpaPerMetre { get; set; }
    }

    /// <summary>
    /// Hidrolik hesap sonucu.
    /// </summary>
    public class HidrolikSonuc
    {
        public double ToplamBasincKaybiKpa { get; set; }
        public double EnUzakNoktaBasinciKpa { get; set; }
        public double ToplamDebiLdk { get; set; }
        public List<SegmentSonuc> SegmentSonuclari { get; set; } = new List<SegmentSonuc>();
    }

    /// <summary>
    /// Yangın hidrolik hesap motoru — Hazen-Williams + Kutman-Kaplan (seri ağ).
    /// Formül: P[kPa/m] = 10.67 * Q^1.852 / (C^1.852 * d^4.87)
    /// Q: m³/dk, d: m, P: kPa/m
    /// 1 bar = 100 kPa = 10.2 mSS
    /// </summary>
    public static class OcHidrolik
    {
        private const double HW_KATSAYI = 10.67;
        private const double HW_Q_US = 1.852;
        private const double HW_C_US = 1.852;
        private const double HW_D_US = 4.87;
        private const double BAR_TO_KPA = 100.0;
        private const double BAR_TO_MSS = 10.2;

        /// <summary>
        /// Hazen-Williams basınç kaybı (kPa/m).
        /// Q_m3dk: debi (m³/dk), d_m: iç çap (m), C: Hazen-Williams katsayısı.
        /// </summary>
        public static double HazenWilliamsBasincKaybiKpaPerMetre(double Q_m3dk, double d_m, double C = 120.0)
        {
            if (Q_m3dk <= 0 || d_m <= 0 || C <= 0) return 0.0;
            double pay = HW_KATSAYI * Math.Pow(Q_m3dk, HW_Q_US);
            double payda = Math.Pow(C, HW_C_US) * Math.Pow(d_m, HW_D_US);
            return pay / payda; // kPa/m
        }

        /// <summary>
        /// L/dk → m³/dk dönüşümü.
        /// </summary>
        public static double LdkToM3dk(double Q_ldk) => Q_ldk / 1000.0;

        /// <summary>
        /// mm → m dönüşümü.
        /// </summary>
        public static double MmToM(double d_mm) => d_mm / 1000.0;

        /// <summary>
        /// Basınç birimi dönüşümleri.
        /// </summary>
        public static double BarToKpa(double bar) => bar * BAR_TO_KPA;
        public static double KpaToBar(double kpa) => kpa / BAR_TO_KPA;
        public static double BarToMss(double bar) => bar * BAR_TO_MSS;
        public static double MssToBar(double mss) => mss / BAR_TO_MSS;
        public static double KpaToMss(double kpa) => kpa * BAR_TO_MSS / BAR_TO_KPA;
        public static double MssToKpa(double mss) => mss * BAR_TO_KPA / BAR_TO_MSS;

        /// <summary>
        /// Seri bağlı sprinkler ağı hidrolik hesabı (Kutman-Kaplan: basınç biriktirme).
        /// Segmentler akış yönüne göre sıralı verilmeli (kaynak → en uzak).
        /// </summary>
        public static HidrolikSonuc Hesapla(
            IEnumerable<BoruSegment> boruSegmentler,
            double kaynakBasinciKpa,
            double sprinklerDebiLdk)
        {
            var sonuc = new HidrolikSonuc();
            var segmentList = boruSegmentler?.ToList() ?? new List<BoruSegment>();

            if (!segmentList.Any())
            {
                sonuc.ToplamBasincKaybiKpa = 0;
                sonuc.EnUzakNoktaBasinciKpa = kaynakBasinciKpa;
                sonuc.ToplamDebiLdk = 0;
                return sonuc;
            }

            // Seri ağ: en uzak noktadan başlayarak debi biriktir (tersine döngü)
            double birikimliDebiLdk = 0.0;
            double toplamBasincKaybiKpa = 0.0;

            for (int i = segmentList.Count - 1; i >= 0; i--)
            {
                var seg = segmentList[i];
                // Her segmentin bitiş düğümünde bir sprinkler varsayıyoruz (basit model)
                birikimliDebiLdk += sprinklerDebiLdk;

                double Q_m3dk = LdkToM3dk(birikimliDebiLdk);
                double d_m = MmToM(seg.DnMm);
                double C = seg.C > 0 ? seg.C : 120.0;

                double kpaPerMetre = HazenWilliamsBasincKaybiKpaPerMetre(Q_m3dk, d_m, C);
                double segmentKaybiKpa = kpaPerMetre * seg.UzunlukM;

                toplamBasincKaybiKpa += segmentKaybiKpa;

                sonuc.SegmentSonuclari.Insert(0, new SegmentSonuc
                {
                    SegmentId = seg.Id,
                    DebiLdk = birikimliDebiLdk,
                    BasincKaybiKpa = segmentKaybiKpa,
                    BasincKaybiKpaPerMetre = kpaPerMetre
                });
            }

            sonuc.ToplamBasincKaybiKpa = toplamBasincKaybiKpa;
            sonuc.EnUzakNoktaBasinciKpa = kaynakBasinciKpa - toplamBasincKaybiKpa;
            sonuc.ToplamDebiLdk = birikimliDebiLdk;

            return sonuc;
        }

        #region Su Deposu Hesabı

        /// <summary>
        /// Tehlike sınıfı (Açık/B Kapalı) için operasyon alanına göre su deposu ihtiyacı.
        /// TS 12828 standardına göre; yangın dolabı 200 L/dk, hidrant 400 L/dk,
        /// süper jungile 82 ton su depolaması varsayılır.
        /// </summary>
        /// <param name="tehlikeSinifi">"Açık" veya "Kapalı".</param>
        /// <param name="operasyonAlani_m2">İşletme alanı (m²).</param>
        /// <param name="yaziciDebiLdk">Yazıcı/debi cihazı debisi (L/dk).</param>
        /// <param name="yanginDolabiLdk">Yangın dolabı debisi (L/dk) — varsayılan 200.</param>
        /// <param name="hidrantLdk">Hidrant debisi (L/dk) — varsayılan 400.</param>
        /// <param name="superJungleTon">Süper jungile su depolaması (ton) — varsayılan 82.</param>
        /// <param name="branismanAnahtari">Branışman anahtarı (true/false).</param>
        /// <returns>Gerekli su deposu ihtiyacı (ton).</returns>
        public static double SuDeposuHesabi(
            string tehlikeSinifi,
            double operasyonAlani_m2,
            double yaziciDebiLdk,
            double yanginDolabiLdk = 200.0,
            double hidrantLdk = 400.0,
            double superJungleTon = 82.0,
            bool branismanAnahtari = false)
        {
            if (string.IsNullOrWhiteSpace(tehlikeSinifi))
                throw new ArgumentException("Tehlike sınıfı boş olamaz.", nameof(tehlikeSinifi));

            // Temel ihtiyaç: Operasyon alanı * 0.05 m³ (Açık) veya 0.03 m³ (Kapalı) — örnek kural
            double carpan = tehlikeSinifi.Equals("Açık", StringComparison.OrdinalIgnoreCase) ? 0.05 : 0.03;
            double temelIhtiyac_m3 = operasyonAlani_m2 * carpan;

            // Yazıcı debisi (L/dk) → m³/dk
            double yazici_m3dk = LdkToM3dk(yaziciDebiLdk);
            // Yangın dolabı + hidrant (L/dk) → m³/dk
            double yangin_m3dk = LdkToM3dk(yanginDolabiLdk + hidrantLdk);

            // Toplam depolama ihtiyacı (basit model: 10 dk servis süresi)
            double toplamIhtiyac_m3 = temelIhtiyac_m3 + (yazici_m3dk + yangin_m3dk) * 10.0 / 60.0;

            // Süper jungile katkısı (sadece Kapalı sınıf ve branışman anahtarı açıksa)
            if (tehlikeSinifi.Equals("Kapalı", StringComparison.OrdinalIgnoreCase) && branismanAnahtari)
            {
                toplamIhtiyac_m3 += superJungleTon; // 1 ton ≈ 1 m³
            }

            return Math.Round(toplamIhtiyac_m3, 2);
        }

        #endregion

        #region Pompa Gücü Hesabı

        /// <summary>
        /// Pompa gücü ve elektrik gücü hesabı.
        /// </summary>
        /// <param name="debi_m3dk">Pompa debisi (m³/dk).</param>
        /// <param name="basinc_bar">Pompa basıncı (bar).</param>
        /// <param name="verim">Hidrolik verim (0-1).</param>
        /// <param name="elektrikVerim">Elektrik motoru verimi (0-1) — varsayılan 0.9.</param>
        /// <returns>Pompa gücü (kW) ve elektrik gücü (kW).</returns>
        public static PompaGucu PompaGucuHesapla(
            double debi_m3dk,
            double basinc_bar,
            double verim,
            double elektrikVerim = 0.9)
        {
            if (debi_m3dk <= 0) throw new ArgumentOutOfRangeException(nameof(debi_m3dk));
            if (basinc_bar <= 0) throw new ArgumentOutOfRangeException(nameof(basinc_bar));
            if (verim <= 0 || verim > 1) throw new ArgumentOutOfRangeException(nameof(verim));
            if (elektrikVerim <= 0 || elektrikVerim > 1) throw new ArgumentOutOfRangeException(nameof(elektrikVerim));

            // P(kW) = Q(m³/dk) * H(bar) * 2.72 / verim
            double guc_kW = debi_m3dk * basinc_bar * 2.72 / verim;
            double elektrik_gucu_kW = guc_kW / elektrikVerim;

            return new PompaGucu
            {
                Debi_m3dk = debi_m3dk,
                Basinc_bar = basinc_bar,
                Verim = verim,
                Guc_kW = Math.Round(guc_kW, 2),
                ElektrikGucu_kW = Math.Round(elektrik_gucu_kW, 2)
            };
        }

        #endregion

        #region Yangın Drop Hesabı

        /// <summary>
        /// Yangın borusu drop (düğüm) sayısı ve basınç kontrolü.
        /// </summary>
        /// <param name="k_asis">K_asis katsayısı (bağıl tıkanıklık).</param>
        /// <param name="basincNoktalari">Basınç noktaları (bar).</param>
        /// <param name="dropAdedi">Başlangıç drop adedi.</param>
        /// <param name="dnsecimi">Seçilen DN (mm).</param>
        /// <returns>Drop adedi ve DN seçimi önerisi.</returns>
        public static YanginDropSonuc YanginDropHesabi(
            double k_asis,
            IEnumerable<double> basincNoktalari,
            int dropAdedi,
            double dnsecimi)
        {
            if (k_asis <= 0) throw new ArgumentOutOfRangeException(nameof(k_asis));
            if (basincNoktalari == null) throw new ArgumentNullException(nameof(basincNoktalari));
            if (dropAdedi < 0) throw new ArgumentOutOfRangeException(nameof(dropAdedi));
            if (dnsecimi <= 0) throw new ArgumentOutOfRangeException(nameof(dnsecimi));

            var basincList = basincNoktalari.ToList();
            double ortalamaBasinc = basincList.Count > 0 ? basincList.Average() : 0.0;

            // Basit model: ortalama basınç < 4 bar → drop adedi artır, DN seçimi küçült
            if (ortalamaBasinc < 4.0)
            {
                dropAdedi += (int)Math.Ceiling((4.0 - ortalamaBasinc) * 2.0);
                if (dnsecimi > 50.0) dnsecimi -= 10.0;
            }
            else if (ortalamaBasinc > 6.0)
            {
                // Basınç yüksekse DN büyüt, drop azalt
                if (dnsecimi < 150.0) dnsecimi += 10.0;
                dropAdedi = Math.Max(1, dropAdedi - 1);
            }

            return new YanginDropSonuc
            {
                K_asis = k_asis,
                OrtalamaBasinc_bar = Math.Round(ortalamaBasinc, 2),
                DropAdedi = dropAdedi,
                DNsecimi = dnsecimi
            };
        }

        #endregion
    }

    #region Yardımcı Modeller (Hidrolik)

    /// <summary>
    /// Pompa gücü sonucu.
    /// </summary>
    public sealed class PompaGucu
    {
        public double Debi_m3dk { get; set; }
        public double Basinc_bar { get; set; }
        public double Verim { get; set; }
        public double Guc_kW { get; set; }
        public double ElektrikGucu_kW { get; set; }
    }

    /// <summary>
    /// Yangın drop hesabı sonucu.
    /// </summary>
    public sealed class YanginDropSonuc
    {
        public double K_asis { get; set; }
        public double OrtalamaBasinc_bar { get; set; }
        public int DropAdedi { get; set; }
        public double DNsecimi { get; set; }
    }

    #endregion
}