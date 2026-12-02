// ocERP/yeni proje portu: motor/kanal.py (saf kısım)
// MEP havalandırma kanal boyutlandırma motoru — AutoCAD/ezdxf/UI bağımsız. Sadece double.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.Motor
{
    /// <summary>Standart dikdörtgen kanal ebatları (mm).</summary>
    public static class StandartEbatlar
    {
        public static readonly int[] Kareler = { 100, 150, 200, 250, 300, 400, 500 };
    }

    /// <summary>Kanal bileşeni: segment + hava debisi + hedef hız.</summary>
    public sealed class KanalBilesen
    {
        public Segment Segment { get; set; } = new Segment();
        public double HavaDebisiM3s { get; set; }
        public double HedefHizMs { get; set; } = 8.0;

        /// <summary>Gerekli kanal kesit alanı (m²) = HavaDebisi / HedefHiz.</summary>
        public double EnKanalM2 => HedefHizMs > 0 ? HavaDebisiM3s / HedefHizMs : 0.0;

        /// <summary>Segment uzunluğu (metre).</summary>
        public double UzunlukM => Segment?.Uzunluk ?? 0.0;
    }

    /// <summary>Dikdörtgen kanal ebat sonucu (metre cinsinden).</summary>
    public sealed class DikdortgenKanalEbat
    {
        public double EnM { get; set; }
        public double BoyM { get; set; }

        public DikdortgenKanalEbat() { }
        public DikdortgenKanalEbat(double enM, double boyM) { EnM = enM; BoyM = boyM; }

        /// <summary>Hidrolik çap (metre) = 4 * Alan / Çevre.</summary>
        public double HidrolikCapM =>
            (EnM + BoyM) > 0 ? (4.0 * EnM * BoyM) / (2.0 * (EnM + BoyM)) : 0.0;

        public double AlanM2 => EnM * BoyM;
    }

    /// <summary>Yuvarlak kanal ebat sonucu (metre cinsinden).</summary>
    public sealed class YuvarlakKanalEbat
    {
        public double CapM { get; set; }

        public YuvarlakKanalEbat() { }
        public YuvarlakKanalEbat(double capM) { CapM = capM; }

        public double HidrolikCapM => CapM;
        public double AlanM2 => Math.PI * CapM * CapM / 4.0;
    }

    /// <summary>Basınç kaybı hesaplama sonucu.</summary>
    public sealed class KanalBasincKaybi
    {
        public double BasincKaybiPa { get; set; }
        public double HizMs { get; set; }
        public double HidrolikCapM { get; set; }
        public double UzunlukM { get; set; }

        public KanalBasincKaybi() { }
        public KanalBasincKaybi(double basincKaybiPa, double hizMs, double hidrolikCapM, double uzunlukM)
        {
            BasincKaybiPa = basincKaybiPa;
            HizMs = hizMs;
            HidrolikCapM = hidrolikCapM;
            UzunlukM = uzunlukM;
        }
    }

    /// <summary>Kanal hesaplama genel sonucu.</summary>
    public sealed class KanalSonuc
    {
        public double ToplamUzunlukM { get; set; }
        public double ToplamBasincKaybiPa { get; set; }
        public int BilesenSayisi { get; set; }
        public List<KanalBasincKaybi> Detaylar { get; set; } = new List<KanalBasincKaybi>();

        public KanalSonuc() { }
        public KanalSonuc(double toplamUzunlukM, double toplamBasincKaybiPa, int bilesenSayisi)
        {
            ToplamUzunlukM = toplamUzunlukM;
            ToplamBasincKaybiPa = toplamBasincKaybiPa;
            BilesenSayisi = bilesenSayisi;
        }
    }

    /// <summary>Kanal boyutlandırma ve basınç kaybı hesaplama motoru.</summary>
    public static class KanalMotor
    {
        private const double Rho = 1.2;      // kg/m³ (hava yoğunluğu)
        private const double KatsayiF = 0.02; // Darcy sürtünme katsayısı (sabit yaklaşım)
        private static readonly int[] StandartCevreselMm = { 100, 150, 200, 250, 300, 400, 500 };

        /// <summary>
        /// Verilen alandan (m²) en yakın standart dikdörtgen ebadı üretir.
        /// En/boy oranı ~1.33 (400x300) civarında tutulur.
        /// </summary>
        public static DikdortgenKanalEbat DikdortgenEbatHesapla(double alanM2)
        {
            if (alanM2 <= 0) return new DikdortgenKanalEbat(0, 0);

            // Hedef en/boy oranı ~1.33
            const double Oran = 1.33;
            double hedefEnM = Math.Sqrt(alanM2 * Oran);
            double hedefBoyM = Math.Sqrt(alanM2 / Oran);

            // Standart mm'lere yuvarla (yukarı yuvarla — en az hedef alanı sağla)
            int enMm = StandartCevreselMm.FirstOrDefault(s => s >= hedefEnM * 1000);
            int boyMm = StandartCevreselMm.FirstOrDefault(s => s >= hedefBoyM * 1000);

            // Eğer standart bulunamazsa (çok büyük), en büyüğü kullan
            if (enMm == 0) enMm = StandartCevreselMm.Last();
            if (boyMm == 0) boyMm = StandartCevreselMm.Last();

            // Alan yeterli değilse bir üst boyutu dene
            double enM = enMm / 1000.0;
            double boyM = boyMm / 1000.0;
            if (enM * boyM < alanM2)
            {
                // Büyük tarafı bir üst standarta çek
                int enIdx = Array.IndexOf(StandartCevreselMm, enMm);
                int boyIdx = Array.IndexOf(StandartCevreselMm, boyMm);
                if (enM >= boyM && enIdx < StandartCevreselMm.Length - 1)
                    enMm = StandartCevreselMm[enIdx + 1];
                else if (boyIdx < StandartCevreselMm.Length - 1)
                    boyMm = StandartCevreselMm[boyIdx + 1];
                enM = enMm / 1000.0;
                boyM = boyMm / 1000.0;
            }

            return new DikdortgenKanalEbat(enM, boyM);
        }

        /// <summary>
        /// Verilen alandan (m²) en yakın standart yuvarlak çapı üretir.
        /// Çap = sqrt(4 * Alan / π), standart çapa yukarı yuvarlanır.
        /// </summary>
        public static YuvarlakKanalEbat YuvarlakEbatHesapla(double alanM2)
        {
            if (alanM2 <= 0) return new YuvarlakKanalEbat(0);

            double capM = Math.Sqrt(4.0 * alanM2 / Math.PI);
            int capMm = StandartCevreselMm.FirstOrDefault(s => s >= capM * 1000);
            if (capMm == 0) capMm = StandartCevreselMm.Last();
            return new YuvarlakKanalEbat(capMm / 1000.0);
        }

        /// <summary>
        /// Darcy-Weisbach basit formülü: ΔP = (f * L / d) * (ρ * v² / 2)
        /// f = 0.02 (sabit), ρ = 1.2 kg/m³
        /// </summary>
        public static KanalBasincKaybi BasincKaybiHesapla(double uzunlukM, double hidrolikCapM, double hizMs)
        {
            if (uzunlukM <= 0 || hidrolikCapM <= 0 || hizMs <= 0)
                return new KanalBasincKaybi(0, hizMs, hidrolikCapM, uzunlukM);

            double basincKaybi = (KatsayiF * uzunlukM / hidrolikCapM) * (Rho * hizMs * hizMs / 2.0);
            return new KanalBasincKaybi(basincKaybi, hizMs, hidrolikCapM, uzunlukM);
        }

        /// <summary>
        /// Kanal bileşen listesi için tam hesaplama: boyutlandırma + basınç kaybı toplama.
        /// </summary>
        public static KanalSonuc Hesapla(IEnumerable<KanalBilesen> kanalBilesenler)
        {
            var sonuc = new KanalSonuc();
            if (kanalBilesenler == null) return sonuc;

            foreach (var b in kanalBilesenler)
            {
                if (b == null || b.Segment == null) continue;

                double alanM2 = b.EnKanalM2;
                if (alanM2 <= 0) continue;

                // Dikdörtgen kanal varsayımı (isterseniz yuvarlak da seçilebilir)
                var ebat = DikdortgenEbatHesapla(alanM2);
                double hizMs = ebat.AlanM2 > 0 ? b.HavaDebisiM3s / ebat.AlanM2 : 0.0;

                var kayip = BasincKaybiHesapla(b.UzunlukM, ebat.HidrolikCapM, hizMs);
                sonuc.Detaylar.Add(kayip);
                sonuc.ToplamUzunlukM += b.UzunlukM;
                sonuc.ToplamBasincKaybiPa += kayip.BasincKaybiPa;
                sonuc.BilesenSayisi++;
            }

            return sonuc;
        }

        /// <summary>
        /// Yuvarlak kanal ile hesaplama (alternatif overload).
        /// </summary>
        public static KanalSonuc HesaplaYuvarlak(IEnumerable<KanalBilesen> kanalBilesenler)
        {
            var sonuc = new KanalSonuc();
            if (kanalBilesenler == null) return sonuc;

            foreach (var b in kanalBilesenler)
            {
                if (b == null || b.Segment == null) continue;

                double alanM2 = b.EnKanalM2;
                if (alanM2 <= 0) continue;

                var ebat = YuvarlakEbatHesapla(alanM2);
                double hizMs = ebat.AlanM2 > 0 ? b.HavaDebisiM3s / ebat.AlanM2 : 0.0;

                var kayip = BasincKaybiHesapla(b.UzunlukM, ebat.HidrolikCapM, hizMs);
                sonuc.Detaylar.Add(kayip);
                sonuc.ToplamUzunlukM += b.UzunlukM;
                sonuc.ToplamBasincKaybiPa += kayip.BasincKaybiPa;
                sonuc.BilesenSayisi++;
            }

            return sonuc;
        }
    }
}