// Disiplin bazlı standart denetimi (v1): sadece uyarı/bilgi üretir, metrajı DEĞİŞTİRMEZ.
// Yangın: NFPA 13 / NFPA 14 · Havalandırma: SMACNA · Isıtma: TS EN 12831 / TS 2164.
// Sayısal sınırlar resmî özetlerden alınmıştır; proje şartnamesi ve yerel yönetmelik esastır.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using MetrajPanel.Core;

namespace MetrajPanel.Core.Motor
{
    /// <summary>Tek bir denetim bulgusu.</summary>
    public sealed class DenetimMaddesi
    {
        public string Standart { get; set; } = "";
        public string Kural { get; set; } = "";
        public string Onem { get; set; } = "Bilgi"; // "Kritik" | "Uyarı" | "Bilgi"
        public string Mesaj { get; set; } = "";
        public int Adet { get; set; }
        public string Ilgili { get; set; } = "";
    }

    /// <summary>Bir disiplin için denetim sonucu.</summary>
    public sealed class DenetimSonucu
    {
        public string Profil { get; set; } = "";
        public string Standart { get; set; } = "";
        public List<DenetimMaddesi> Maddeler { get; } = new List<DenetimMaddesi>();

        public int UyariSayisi => Maddeler.Count(m => m.Onem != "Bilgi");
        public int BilgiSayisi => Maddeler.Count(m => m.Onem == "Bilgi");
        public int KritikSayisi => Maddeler.Count(m => m.Onem == "Kritik");
        public bool Temiz => Maddeler.Count == 0;
    }

    /// <summary>Panelde seçilen standart parametreleri.</summary>
    public sealed class DenetimParametreleri
    {
        /// <summary>Düşük | Orta | Yüksek</summary>
        public string TehlikeSinifi { get; set; } = "Dusuk";

        /// <summary>Ikisi | Sprinkler | Dolap</summary>
        public string YanginSistemi { get; set; } = "Ikisi";

        /// <summary>SMACNA basınç sınıfı (Pa).</summary>
        public int SmacnaBasincPa { get; set; } = 500;

        /// <summary>Isıtma hattında izolasyon zorunlu mu?</summary>
        public bool IzolasyonZorunlu { get; set; } = true;
    }

    /// <summary>Disiplin → standart eşlemesi ve kural motoru.</summary>
    public static class StandartDenetim
    {
        private static readonly Regex _kanalBoyut =
            new Regex(@"(\d{2,4})\s*[xX×]\s*(\d{2,4})", RegexOptions.Compiled);

        private static readonly Regex _yuvarlak =
            new Regex(@"[Ø⌀Φφ]\s*(\d{2,4})", RegexOptions.Compiled);

        private static readonly Regex _kalinlik =
            new Regex(@"(\d+(?:[.,]\d+)?)\s*mm\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly string[] _sprinklerAnahtar =
            { "SPR", "SPRINK", "HEAD", "SPK", "PENDENT", "UPRIGHT", "YAGMURLAMA" };

        private static readonly string[] _kanalKatman =
            { "KANAL", "HAV", "DUCT", "GALV", "HVAC", "MAHAL" };

        private static readonly string[] _izoAnahtar =
            { "IZOL", "IZO", "INSUL", "YALITIM", "YALIT" };

        /// <summary>Profilin bağlı olduğu standardın adı.</summary>
        public static string StandartAdi(TesisatTipi? profil)
        {
            switch (profil)
            {
                case TesisatTipi.Yangin: return "NFPA 13 / NFPA 14";
                case TesisatTipi.Havalandirma: return "SMACNA";
                case TesisatTipi.Isitma: return "TS EN 12831 / TS 2164";
                case TesisatTipi.TemizSu: return "TS EN 806";
                case TesisatTipi.AtikSuDrenaj: return "TS EN 12056";
                case TesisatTipi.Dogalgaz: return "TS 7363";
                case TesisatTipi.BasincliHava: return "ISO 8573 / TS EN 1012";
                case TesisatTipi.Izolasyon: return "TS EN ISO 12241";
                default: return "Genel";
            }
        }

        /// <summary>Snapshot üzerinde denetim yapar; metrajı değiştirmez.</summary>
        public static DenetimSonucu Denetle(
            OlcumSnapshot snapshot,
            TesisatTipi? profil,
            DenetimParametreleri parametreler)
        {
            var sonuc = new DenetimSonucu
            {
                Profil = profil.HasValue ? profil.Value.ToString() : "GEN",
                Standart = StandartAdi(profil)
            };

            if (snapshot == null)
            {
                Ekle(sonuc, sonuc.Standart, "Girdi", "Uyarı", "Analiz verisi (snapshot) yok.");
                return sonuc;
            }

            var p = parametreler ?? new DenetimParametreleri();

            switch (profil)
            {
                case TesisatTipi.Yangin:
                    YanginDenetle(snapshot, p, sonuc);
                    break;
                case TesisatTipi.Havalandirma:
                    HavalandirmaDenetle(snapshot, p, sonuc);
                    break;
                case TesisatTipi.Isitma:
                    IsitmaDenetle(snapshot, p, sonuc);
                    break;
                default:
                    GenelDenetle(snapshot, sonuc);
                    break;
            }

            return sonuc;
        }

        // ---------------- YANGIN: NFPA 13 / NFPA 14 ----------------

        private static void YanginDenetle(OlcumSnapshot s, DenetimParametreleri p, DenetimSonucu son)
        {
            var borular = s.Lineer ?? new List<BoruPoco>();

            var dnsiz = borular.Where(b => !b.Dn.HasValue && b.UzunlukM > 1e-9).ToList();
            if (dnsiz.Count > 0)
            {
                Ekle(son, "NFPA 13", "DN tanımsız", "Uyarı",
                    $"{dnsiz.Count} boru parçasında DN yok ({Toplam(dnsiz):0.0} m). Çap kontrolü yapılamaz.",
                    dnsiz.Count);
            }

            bool sprinkler = p.YanginSistemi == "Sprinkler" || p.YanginSistemi == "Ikisi";
            bool dolap = p.YanginSistemi == "Dolap" || p.YanginSistemi == "Ikisi";

            if (sprinkler)
            {
                var kucuk = borular.Where(b => b.Dn.HasValue && b.Dn.Value < 25).ToList();
                if (kucuk.Count > 0)
                {
                    Ekle(son, "NFPA 13", "Asgari çap (DN25)", "Uyarı",
                        $"{kucuk.Count} boru parçası DN25 altında ({Toplam(kucuk):0.0} m). " +
                        "NFPA 13 çelik dal borusu asgarisi 1\" (DN25).", kucuk.Count);
                }
            }

            if (dolap)
            {
                var kucuk = borular.Where(b => b.Dn.HasValue && b.Dn.Value < 40).ToList();
                if (kucuk.Count > 0)
                {
                    Ekle(son, "NFPA 14", "Hortum bağlantısı (DN40)", "Uyarı",
                        $"{kucuk.Count} boru parçası DN40 altında ({Toplam(kucuk):0.0} m). " +
                        "Class II hortum bağlantısı asgari 1½\" (DN40).", kucuk.Count);
                }
            }

            var sprinklerler = (s.Nokta ?? new List<BlokPoco>())
                .Where(b => SprinklerMi(b.BlokAdi)).ToList();

            if (sprinklerler.Count == 0)
            {
                Ekle(son, "NFPA 13", "Sprinkler bulunamadı", "Bilgi",
                    "Sprinkler bloğu (SPR/HEAD/SPK) bulunamadı; aralık kontrolü yapılmadı.");
                return;
            }

            double limit = TehlikeAralik(p.TehlikeSinifi);
            const double yakinLimit = 1.8;

            int fazla = 0, cokYakin = 0;
            double enBuyuk = 0, enKucuk = double.MaxValue;

            for (int i = 0; i < sprinklerler.Count; i++)
            {
                double en = double.MaxValue;
                for (int j = 0; j < sprinklerler.Count; j++)
                {
                    if (i == j) continue;
                    double d = Mesafe(sprinklerler[i].Konum, sprinklerler[j].Konum);
                    if (d < en) en = d;
                }

                if (en == double.MaxValue) continue;
                if (en > limit) fazla++;
                if (en < yakinLimit) cokYakin++;
                if (en > enBuyuk) enBuyuk = en;
                if (en < enKucuk) enKucuk = en;
            }

            if (fazla > 0)
            {
                Ekle(son, "NFPA 13", "Sprinkler aralığı", "Uyarı",
                    $"{fazla} sprinklerın en yakın komşusu {limit:0.0} m'den uzak " +
                    $"(en büyük {enBuyuk:0.0} m).", fazla);
            }

            if (cokYakin > 0)
            {
                Ekle(son, "NFPA 13", "Minimum sprinkler aralığı", "Bilgi",
                    $"{cokYakin} sprinkler 1.8 m'den yakın; baffle gerekebilir " +
                    $"(en küçük {enKucuk:0.0} m).", cokYakin);
            }

            Ekle(son, "NFPA 13", "Koruma alanı", "Bilgi",
                $"Sprinkler sayısı: {sprinklerler.Count}. Koruma alanı (m²/sprinkler) oda sınırı " +
                $"olmadan hesaplanmadı; sınır: {TehlikeAlan(p.TehlikeSinifi):0.0} m².");
        }

        // ---------------- HAVALANDIRMA: SMACNA ----------------

        private static void HavalandirmaDenetle(OlcumSnapshot s, DenetimParametreleri p, DenetimSonucu son)
        {
            var metinler = s.Metinler ?? new List<MetinPoco>();

            var boyutlar = new List<(MetinPoco M, int W, int H, bool Yuvarlak)>();
            foreach (var m in metinler)
            {
                if (!string.IsNullOrEmpty(m.Layer) && !KanalKatmaniMi(m.Layer))
                    continue;

                var mb = _kanalBoyut.Match(m.Metin ?? "");
                if (mb.Success &&
                    int.TryParse(mb.Groups[1].Value, out int w) &&
                    int.TryParse(mb.Groups[2].Value, out int h))
                {
                    boyutlar.Add((m, w, h, false));
                    continue;
                }

                var my = _yuvarlak.Match(m.Metin ?? "");
                if (my.Success && int.TryParse(my.Groups[1].Value, out int d))
                    boyutlar.Add((m, d, d, true));
            }

            if (boyutlar.Count == 0)
            {
                Ekle(son, "SMACNA", "Kanal ölçüsü yok", "Uyarı",
                    "Kanal ölçü etiketi (ör. 600x400 veya Ø300) bulunamadı; " +
                    "SMACNA kalınlık kontrolü yapılamaz.");
                return;
            }

            var gorulen = new HashSet<string>();
            int bilgiAdet = 0;

            foreach (var b in boyutlar)
            {
                string anahtar = b.Yuvarlak ? ("Y" + b.W) : (b.W + "x" + b.H);
                if (!gorulen.Add(anahtar)) continue;

                int uzun = Math.Max(b.W, b.H);
                var (ga, minMm) = SmacnaMin(uzun, p.SmacnaBasincPa);
                string olcu = b.Yuvarlak ? ("Ø" + b.W) : (b.W + "x" + b.H);

                double? kalinlik = YakinKalinlik(metinler, b.M, 2.0);
                if (kalinlik.HasValue)
                {
                    if (kalinlik.Value + 0.01 < minMm)
                    {
                        Ekle(son, "SMACNA", "Kanal kalınlığı", "Uyarı",
                            $"{olcu}: belirtilen {kalinlik.Value:0.00} mm, SMACNA asgarisi " +
                            $"{minMm:0.00} mm ({ga}, {p.SmacnaBasincPa} Pa).", 1, olcu);
                    }
                }
                else if (bilgiAdet < 12)
                {
                    bilgiAdet++;
                    Ekle(son, "SMACNA", "Kanal kalınlığı", "Bilgi",
                        $"{olcu}: SMACNA asgarisi {minMm:0.00} mm ({ga}, {p.SmacnaBasincPa} Pa); " +
                        "kalınlık etiketi bulunamadı.", 1, olcu);
                }
            }

            if (gorulen.Count > 12 && bilgiAdet >= 12)
            {
                Ekle(son, "SMACNA", "Kanal kalınlığı", "Bilgi",
                    $"Toplam {gorulen.Count} farklı kanal ölçüsü var; ilk 12 ölçü listelendi.");
            }

            if (p.SmacnaBasincPa > 2000)
            {
                Ekle(son, "SMACNA", "Basınç sınıfı", "Bilgi",
                    $"{p.SmacnaBasincPa} Pa, 2000 Pa üstü: takviye/özel imalat gerekir.");
            }
        }

        /// <summary>
        /// SMACNA özet tablosundan (dikdörtgen kanal) asgari kalınlık.
        /// Basınç sınıfı ara değerse bir üst sınıf kullanılır (güvenli taraf).
        /// </summary>
        private static (string Ga, double Mm) SmacnaMin(int uzunMm, int basincPa)
        {
            int p = basincPa <= 250 ? 250 : basincPa <= 500 ? 500 : basincPa <= 1000 ? 1000 : 2000;
            int col = p == 250 ? 0 : p == 500 ? 1 : p == 1000 ? 2 : 3;

            int row = uzunMm <= 200 ? 0
                    : uzunMm <= 375 ? 1
                    : uzunMm <= 750 ? 2
                    : uzunMm <= 1250 ? 3
                    : uzunMm <= 2000 ? 4
                    : 5;

            int[,] ga =
            {
                { 30, 30, 28, 26 },
                { 30, 28, 26, 24 },
                { 28, 26, 24, 22 },
                { 26, 24, 22, 20 },
                { 24, 22, 20, 18 },
                { 22, 20, 18, 18 }
            };

            double[,] mm =
            {
                { 0.41, 0.41, 0.48, 0.55 },
                { 0.41, 0.48, 0.55, 0.71 },
                { 0.48, 0.55, 0.71, 0.85 },
                { 0.55, 0.71, 0.85, 1.02 },
                { 0.71, 0.85, 1.02, 1.27 },
                { 0.85, 1.02, 1.27, 1.27 }
            };

            return (ga[row, col] + " ga", mm[row, col]);
        }

        private static double? YakinKalinlik(List<MetinPoco> metinler, MetinPoco kaynak, double tolerans)
        {
            double? en = null;
            double enD = tolerans;

            foreach (var m in metinler)
            {
                if (ReferenceEquals(m, kaynak)) continue;

                var mm = _kalinlik.Match(m.Metin ?? "");
                if (!mm.Success) continue;

                if (!double.TryParse(mm.Groups[1].Value.Replace(',', '.'),
                        NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
                    continue;

                if (v <= 0 || v >= 5) continue;

                double d = Mesafe(m.Konum, kaynak.Konum);
                if (d < enD)
                {
                    enD = d;
                    en = v;
                }
            }

            return en;
        }

        // ---------------- ISITMA: TS EN 12831 / TS 2164 ----------------

        private static void IsitmaDenetle(OlcumSnapshot s, DenetimParametreleri p, DenetimSonucu son)
        {
            var borular = s.Lineer ?? new List<BoruPoco>();

            var dnsiz = borular.Where(b => !b.Dn.HasValue && b.UzunlukM > 1e-9).ToList();
            if (dnsiz.Count > 0)
            {
                Ekle(son, "TS EN 12831", "DN tanımsız", "Uyarı",
                    $"{dnsiz.Count} boru parçasında DN yok ({Toplam(dnsiz):0.0} m).", dnsiz.Count);
            }

            if (p.IzolasyonZorunlu)
            {
                bool izo = (s.Metinler ?? new List<MetinPoco>())
                               .Any(m => IzoMu(m.Metin) || IzoMu(m.Layer))
                           || borular.Any(b => IzoMu(b.Layer));

                if (!izo)
                {
                    Ekle(son, "TS EN 12831", "İzolasyon", "Uyarı",
                        "Isıtma hattında izolasyon katmanı/etiketi bulunamadı " +
                        "(IZOL/INSUL/YALITIM).");
                }
            }
        }

        // ---------------- GENEL ----------------

        private static void GenelDenetle(OlcumSnapshot s, DenetimSonucu son)
        {
            var borular = s.Lineer ?? new List<BoruPoco>();

            var dnsiz = borular.Where(b => !b.Dn.HasValue && b.UzunlukM > 1e-9).ToList();
            if (dnsiz.Count > 0)
            {
                Ekle(son, "Genel", "DN tanımsız", "Bilgi",
                    $"{dnsiz.Count} boru parçasında DN yok ({Toplam(dnsiz):0.0} m).", dnsiz.Count);
            }

            Ekle(son, "Genel", "Kural seti", "Bilgi",
                "Bu disiplin için v1 kural seti tanımlı değil.");
        }

        // ---------------- yardımcılar ----------------

        private static void Ekle(
            DenetimSonucu s,
            string standart,
            string kural,
            string onem,
            string mesaj,
            int adet = 0,
            string ilgili = "")
        {
            s.Maddeler.Add(new DenetimMaddesi
            {
                Standart = standart,
                Kural = kural,
                Onem = onem,
                Mesaj = mesaj,
                Adet = adet,
                Ilgili = ilgili
            });
        }

        private static double Toplam(List<BoruPoco> borular)
        {
            double t = 0;
            foreach (var b in borular) t += b.UzunlukM;
            return t;
        }

        private static double Mesafe(Point2D a, Point2D b)
        {
            double dx = a.X - b.X;
            double dy = a.Y - b.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        private static bool SprinklerMi(string blokAdi)
        {
            if (string.IsNullOrWhiteSpace(blokAdi)) return false;
            string ad = blokAdi.ToUpperInvariant();
            foreach (var k in _sprinklerAnahtar)
                if (ad.IndexOf(k, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        private static bool KanalKatmaniMi(string layer)
        {
            if (string.IsNullOrWhiteSpace(layer)) return true;
            string l = layer.ToUpperInvariant();
            foreach (var k in _kanalKatman)
                if (l.IndexOf(k, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        private static bool IzoMu(string metin)
        {
            if (string.IsNullOrWhiteSpace(metin)) return false;
            string m = metin.ToUpperInvariant();
            foreach (var k in _izoAnahtar)
                if (m.IndexOf(k, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        private static double TehlikeAralik(string tehlike)
        {
            return tehlike == "Yuksek" ? 3.7 : 4.6;
        }

        private static double TehlikeAlan(string tehlike)
        {
            if (tehlike == "Yuksek") return 9.3;
            if (tehlike == "Dusuk") return 20.9;
            return 12.1;
        }
    }
}
