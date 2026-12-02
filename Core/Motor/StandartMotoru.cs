// StandartMotoru — disiplin bazlı standart kural seti (NFPA/SMACNA/TS...).
// Data\Kurallar\<disiplin>.json dosyasını yükler; askı aralığı / sprinkler aralığı / max boru boyu
// kurallarını verir ve yerleştirilen kalemde ihlal kontrolü yapar.
// Saf mantık: AutoCAD/Newtonsoft bağımlılığı yok (JSON için Newtonsoft kullanılır, zaten referans var).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace MetrajPanel.Core.Motor
{
    /// <summary>Bir disipline ait standart kural seti.</summary>
    public sealed class StandartKural
    {
        public string Disiplin { get; set; } = "";
        public string Standart { get; set; } = "";
        public double MaxBoruBoyuM { get; set; } = 6.0;
        public double VarsayilanAskiM { get; set; } = 3.0;
        public double SprinklerMaxAralikM { get; set; }
        public double SprinklerKenarBoslukM { get; set; }
        public Dictionary<int, double> AskiAraligiM { get; set; } = new Dictionary<int, double>();

        /// <summary>Çapa göre askı aralığı (tablo yoksa varsayılan).</summary>
        public double AskiAraligi(int dn)
        {
            if (dn > 0 && AskiAraligiM.TryGetValue(dn, out var v)) return v;
            return VarsayilanAskiM;
        }

        public static StandartKural Yukle(string json)
        {
            var o = JObject.Parse(json);
            var k = new StandartKural
            {
                Disiplin = o["disiplin"]?.ToString() ?? "",
                Standart = o["standart"]?.ToString() ?? "",
                MaxBoruBoyuM = o["max_boru_boyu_m"]?.Value<double>() ?? 6.0,
                VarsayilanAskiM = o["varsayilan_aski_m"]?.Value<double>() ?? 3.0
            };
            if (o["sprinkler"] is JObject sp)
            {
                k.SprinklerMaxAralikM = sp["max_aralik_m"]?.Value<double>() ?? 0;
                k.SprinklerKenarBoslukM = sp["kenar_bosluk_m"]?.Value<double>() ?? 0;
            }
            if (o["aski_araligi_m"] is JObject aa)
            {
                foreach (var p in aa.Properties())
                    if (int.TryParse(p.Name, out int dn))
                        k.AskiAraligiM[dn] = p.Value.Value<double>();
            }
            return k;
        }
    }

    /// <summary>Standart motoru — disiplin kural setlerini yükler ve kontrol eder.</summary>
    public static class StandartMotoru
    {
        private static readonly Dictionary<string, StandartKural> _cache =
            new Dictionary<string, StandartKural>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Kurallar klasörü (derleme konumundan yukarı doğru Data\Kurallar).</summary>
        public static string KurallarKlasoru()
        {
            string taban = Path.GetDirectoryName(typeof(StandartMotoru).Assembly.Location) ?? "";
            for (int i = 0; i < 6 && !string.IsNullOrEmpty(taban); i++)
            {
                string aday = Path.Combine(taban, "Data", "Kurallar");
                if (Directory.Exists(aday)) return aday;
                var ust = Directory.GetParent(taban);
                taban = ust == null ? null : ust.FullName;
            }
            return Path.Combine(taban ?? "", "Data", "Kurallar");
        }

        /// <summary>Disiplin kuralını yükler (önbellekten). Bulunamazsa null.</summary>
        public static StandartKural Kural(string disiplin)
        {
            if (string.IsNullOrWhiteSpace(disiplin)) return null;
            if (_cache.TryGetValue(disiplin, out var k)) return k;

            string yol = Path.Combine(KurallarKlasoru(), disiplin.ToLowerInvariant() + ".json");
            if (!File.Exists(yol)) return null;
            try
            {
                k = StandartKural.Yukle(File.ReadAllText(yol));
                _cache[disiplin] = k;
                return k;
            }
            catch { return null; }
        }

        /// <summary>Mevcut disiplin kural setlerini listeler.</summary>
        public static List<string> MevcutDisiplinler()
        {
            var sonuc = new List<string>();
            try
            {
                foreach (var f in Directory.GetFiles(KurallarKlasoru(), "*.json"))
                    sonuc.Add(Path.GetFileNameWithoutExtension(f));
            }
            catch { }
            return sonuc;
        }

        /// <summary>
        /// Yerleştirilen kalemi standart kurala göre kontrol eder.
        /// Dönen: (uygun mu, uyarı listesi).
        /// </summary>
        public static (bool Uygun, List<string> Uyari) KontrolEt(string disiplin, int dn, double uzunlukM, bool sprinklerMi)
        {
            var uyarilar = new List<string>();
            var k = Kural(disiplin);
            if (k == null) return (true, uyarilar); // kural yoksa uyarısız geç

            if (uzunlukM > k.MaxBoruBoyuM + 1e-6)
                uyarilar.Add($"{k.Standart}: hat boyu {uzunlukM:F1}m > max {k.MaxBoruBoyuM}m (ek yeri gerekli).");

            if (sprinklerMi && k.SprinklerMaxAralikM > 0 && uzunlukM > k.SprinklerMaxAralikM + 1e-6)
                uyarilar.Add($"{k.Standart}: sprinkler aralığı {uzunlukM:F1}m > max {k.SprinklerMaxAralikM}m.");

            return (uyarilar.Count == 0, uyarilar);
        }

        /// <summary>Çapa göre önerilen askı aralığını verir (kural yoksa -1).</summary>
        public static double OnerilenAskiM(string disiplin, int dn)
        {
            var k = Kural(disiplin);
            return k?.AskiAraligi(dn) ?? -1;
        }

        /// <summary>
        /// Toplam boru uzunluğunu standart boya böler (fikir 1 — pipe links).
        /// Dönen: (tamParcaSayısı, kalanParçaM, kesimListesiM). Standart boy &lt;= 0 ise tek parça.
        /// </summary>
        public static (int TamSayi, double Kalan, List<double> Kesim) StandartBoyunaBol(
            string disiplin, double toplamUzunlukM)
        {
            var kesim = new List<double>();
            if (toplamUzunlukM <= 0) return (0, 0, kesim);

            var k = Kural(disiplin);
            double standart = k?.MaxBoruBoyuM ?? 6.0;
            if (standart <= 0) { kesim.Add(toplamUzunlukM); return (0, toplamUzunlukM, kesim); }

            int tam = (int)Math.Floor(toplamUzunlukM / standart);
            for (int i = 0; i < tam; i++) kesim.Add(standart);
            double kalan = Math.Round(toplamUzunlukM - tam * standart, 3);
            if (kalan > 1e-6) kesim.Add(kalan);
            return (tam, kalan, kesim);
        }
    }
}