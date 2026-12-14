// SembolVaryant — ogrenilmis sembol (blok geometrisi parmak izi + malzeme bagi).
// Amac: farkli projelerde blok adi ve sekli degisse de ayni malzeme taninsin.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace MetrajPanel.Core.Motor
{
    /// <summary>
    /// Bir malzemeye bagli ogrenilmis sembol varyanti.
    /// En fazla 5 varyant tutulur (SembolKutuphanesi.MaksimumVaryant).
    /// </summary>
    public sealed class SembolVaryant
    {
        [JsonProperty("id")] public string Id { get; set; } = "";
        [JsonProperty("malzeme_kodu")] public string MalzemeKodu { get; set; } = "";
        [JsonProperty("malzeme_ad")] public string MalzemeAdi { get; set; } = "";
        [JsonProperty("malzeme_birim")] public string MalzemeBirim { get; set; } = "adet";
        [JsonProperty("blok_adi")] public string BlokAdi { get; set; } = "";
        [JsonProperty("katman")] public string Katman { get; set; } = "";
        [JsonProperty("kaynak_proje")] public string KaynakProje { get; set; } = "";
        [JsonProperty("tarih")] public string Tarih { get; set; } = "";
        [JsonProperty("eslesme")] public int EslesmeSayaci { get; set; }

        /// <summary>Blok icindeki entity tipleri ve adetleri (or. CIRCLE:3, LINE:1).</summary>
        [JsonProperty("entity")] public Dictionary<string, int> EntityTurleri { get; set; } = new Dictionary<string, int>();

        /// <summary>Blok nitelik etiketleri (CAP, YUK, TIP...).</summary>
        [JsonProperty("nitelikler")] public List<string> NitelikEtiketleri { get; set; } = new List<string>();

        /// <summary>Blok icindeki alt katmanlar.</summary>
        [JsonProperty("ic_katmanlar")] public List<string> IcKatmanlar { get; set; } = new List<string>();

        /// <summary>En/boy orani (olcekten bagimsiz).</summary>
        [JsonProperty("en_boy_oran")] public double EnBoyOran { get; set; } = 1.0;

        /// <summary>Kucuk resim dosya adi (json ile ayni klasorde).</summary>
        [JsonProperty("png")] public string PngDosya { get; set; } = "";

        /// <summary>Diskteki json yolu (serilestirilmez).</summary>
        [JsonIgnore] public string Dosya { get; set; } = "";

        /// <summary>0..100 arasi sekil benzerligi. 85 ve uzeri "tanindi" sayilir.</summary>
        public int Benzerlik(SembolVaryant d)
        {
            if (d == null) return 0;

            double puan = 0;

            // Ayni blok adi tek basina yeterli degil (ayni isim, farkli sekil olabilir): 30 puan.
            if (!string.IsNullOrWhiteSpace(BlokAdi) &&
                string.Equals(BlokAdi, d.BlokAdi, StringComparison.OrdinalIgnoreCase))
                puan += 30;

            puan += 40.0 * HistogramBenzerlik(EntityTurleri, d.EntityTurleri);
            puan += 25.0 * KumeBenzerlik(NitelikEtiketleri, d.NitelikEtiketleri);
            puan += 20.0 * OranBenzerlik(EnBoyOran, d.EnBoyOran);
            puan += 15.0 * KumeBenzerlik(IcKatmanlar, d.IcKatmanlar);

            if (puan < 0) puan = 0;
            if (puan > 100) puan = 100;
            return (int)Math.Round(puan);
        }

        /// <summary>Entity histogram benzerligi: min toplami / max toplami (0..1).</summary>
        private static double HistogramBenzerlik(Dictionary<string, int> a, Dictionary<string, int> b)
        {
            if (a == null || b == null || a.Count == 0 || b.Count == 0) return 0;

            var anahtarlar = new HashSet<string>(a.Keys, StringComparer.OrdinalIgnoreCase);
            foreach (var k in b.Keys) anahtarlar.Add(k);

            double minToplam = 0, maxToplam = 0;
            foreach (var k in anahtarlar)
            {
                int va = 0, vb = 0;
                if (a.TryGetValue(k, out int x)) va = x;
                else
                {
                    var es = a.Keys.FirstOrDefault(z => string.Equals(z, k, StringComparison.OrdinalIgnoreCase));
                    if (es != null) va = a[es];
                }
                if (b.TryGetValue(k, out int y)) vb = y;
                else
                {
                    var es = b.Keys.FirstOrDefault(z => string.Equals(z, k, StringComparison.OrdinalIgnoreCase));
                    if (es != null) vb = b[es];
                }
                minToplam += Math.Min(va, vb);
                maxToplam += Math.Max(va, vb);
            }
            return maxToplam <= 0 ? 0 : minToplam / maxToplam;
        }

        /// <summary>Kume (Jaccard) benzerligi. Ikisi de bos ise notr (1.0).</summary>
        private static double KumeBenzerlik(List<string> a, List<string> b)
        {
            bool aBos = a == null || a.Count == 0;
            bool bBos = b == null || b.Count == 0;
            if (aBos && bBos) return 1.0;
            if (aBos || bBos) return 0.0;

            var kumeA = new HashSet<string>(a.Where(s => !string.IsNullOrWhiteSpace(s)), StringComparer.OrdinalIgnoreCase);
            var kumeB = new HashSet<string>(b.Where(s => !string.IsNullOrWhiteSpace(s)), StringComparer.OrdinalIgnoreCase);
            if (kumeA.Count == 0 && kumeB.Count == 0) return 1.0;

            int kesisim = kumeA.Count(x => kumeB.Contains(x));
            int birlesim = kumeA.Count + kumeB.Count - kesisim;
            return birlesim <= 0 ? 0 : (double)kesisim / birlesim;
        }

        private static double OranBenzerlik(double a, double b)
        {
            if (a <= 0 || b <= 0) return 0;
            double kucuk = Math.Min(a, b);
            double buyuk = Math.Max(a, b);
            return buyuk <= 0 ? 0 : kucuk / buyuk;
        }

        public SembolVaryant Kopyala()
        {
            return new SembolVaryant
            {
                Id = Id, MalzemeKodu = MalzemeKodu, MalzemeAdi = MalzemeAdi, MalzemeBirim = MalzemeBirim,
                BlokAdi = BlokAdi, Katman = Katman, KaynakProje = KaynakProje, Tarih = Tarih,
                EslesmeSayaci = EslesmeSayaci,
                EntityTurleri = new Dictionary<string, int>(EntityTurleri ?? new Dictionary<string, int>()),
                NitelikEtiketleri = new List<string>(NitelikEtiketleri ?? new List<string>()),
                IcKatmanlar = new List<string>(IcKatmanlar ?? new List<string>()),
                EnBoyOran = EnBoyOran, PngDosya = PngDosya, Dosya = Dosya
            };
        }
    }
}
