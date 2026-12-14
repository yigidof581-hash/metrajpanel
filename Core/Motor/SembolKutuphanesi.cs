// SembolKutuphanesi — ogrenilmis sembolleri diskte tutar ve eslestirir.
// Duzen: Data\Kutuphane\Semboller\<MALZEME_KODU>\vN.json + vN.png
// Malzeme basina en fazla 5 varyant (kullanici karari).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace MetrajPanel.Core.Motor
{
    public sealed class SembolKutuphanesi
    {
        public const int MaksimumVaryant = 5;

        private readonly List<SembolVaryant> _varyantlar = new List<SembolVaryant>();

        /// <summary>Yuklenen tum varyantlar.</summary>
        public IReadOnlyList<SembolVaryant> Varyantlar => _varyantlar;

        public int VaryantSayisi => _varyantlar.Count;

        /// <summary>Varsayilan depo koku: DLL yanindaki Data\Kutuphane.</summary>
        public static string VarsayilanKok =>
            Path.Combine(Path.GetDirectoryName(typeof(SembolKutuphanesi).Assembly.Location) ?? ".", "Data", "Kutuphane");

        public static SembolKutuphanesi Yukle(string kutuphaneKoku)
        {
            var k = new SembolKutuphanesi();
            try
            {
                string sembolKok = Path.Combine(kutuphaneKoku ?? VarsayilanKok, "Semboller");
                if (!Directory.Exists(sembolKok)) return k;

                foreach (var json in Directory.EnumerateFiles(sembolKok, "*.json", SearchOption.AllDirectories))
                {
                    // Yedek dosyalari atla.
                    if (json.EndsWith(".yedek", StringComparison.OrdinalIgnoreCase) ||
                        json.Contains(".yedek-")) continue;
                    try
                    {
                        var v = JsonConvert.DeserializeObject<SembolVaryant>(File.ReadAllText(json));
                        if (v == null || string.IsNullOrWhiteSpace(v.MalzemeKodu)) continue;
                        v.Dosya = json;
                        k._varyantlar.Add(v);
                    }
                    catch { /* bozuk tek kayit tum kutuphaneyi dusurmesin */ }
                }
            }
            catch { }
            return k;
        }

        /// <summary>Aday sembole en cok benzeyen varyanti bulur (puan 0..100).</summary>
        public SembolVaryant EnIyiEslesme(SembolVaryant aday, out int puan)
        {
            puan = 0;
            SembolVaryant enIyi = null;
            if (aday == null) return null;

            foreach (var v in _varyantlar)
            {
                int p = aday.Benzerlik(v);
                if (p > puan)
                {
                    puan = p;
                    enIyi = v;
                }
            }
            return enIyi;
        }

        public List<SembolVaryant> MalzemeVaryantlari(string malzemeKodu)
        {
            if (string.IsNullOrWhiteSpace(malzemeKodu)) return new List<SembolVaryant>();
            return _varyantlar
                .Where(v => string.Equals(v.MalzemeKodu, malzemeKodu, StringComparison.OrdinalIgnoreCase))
                .OrderBy(v => v.Dosya)
                .ToList();
        }

        /// <summary>
        /// Varyanti kaydeder. hata = "DOLU" ise malzemenin 5 varyanti dolu demektir
        /// (kullanici once birini silmeli). Basarida kaydedilen varyant doner.
        /// </summary>
        public SembolVaryant Kaydet(SembolVaryant varyant, byte[] pngBayt, out string hata)
        {
            hata = "";
            if (varyant == null) { hata = "Varyant bos."; return null; }
            if (string.IsNullOrWhiteSpace(varyant.MalzemeKodu)) { hata = "Malzeme kodu bos."; return null; }

            try
            {
                string klasor = Path.Combine(VarsayilanKok, "Semboller", GuvenliAd(varyant.MalzemeKodu));
                Directory.CreateDirectory(klasor);

                var mevcut = MalzemeVaryantlari(varyant.MalzemeKodu);
                if (mevcut.Count >= MaksimumVaryant)
                {
                    hata = "DOLU";
                    return null;
                }

                int numara = 1;
                while (mevcut.Any(v => string.Equals(Path.GetFileNameWithoutExtension(v.Dosya), "v" + numara, StringComparison.OrdinalIgnoreCase)))
                    numara++;

                string kok = "v" + numara;
                varyant.Id = string.IsNullOrWhiteSpace(varyant.Id) ? Guid.NewGuid().ToString("N").Substring(0, 8) : varyant.Id;
                varyant.Tarih = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                varyant.PngDosya = pngBayt != null && pngBayt.Length > 0 ? kok + ".png" : "";

                string jsonYol = Path.Combine(klasor, kok + ".json");
                if (File.Exists(jsonYol))
                    File.Copy(jsonYol, jsonYol + ".yedek", true);

                if (varyant.PngDosya.Length > 0)
                    File.WriteAllBytes(Path.Combine(klasor, varyant.PngDosya), pngBayt);

                varyant.Dosya = jsonYol;
                File.WriteAllText(jsonYol, JsonConvert.SerializeObject(varyant, Formatting.Indented));

                _varyantlar.Add(varyant);
                return varyant;
            }
            catch (Exception ex)
            {
                hata = ex.Message;
                return null;
            }
        }

        public bool Sil(SembolVaryant varyant, out string hata)
        {
            hata = "";
            if (varyant == null) return false;
            try
            {
                if (!string.IsNullOrWhiteSpace(varyant.Dosya) && File.Exists(varyant.Dosya))
                    File.Delete(varyant.Dosya);

                if (!string.IsNullOrWhiteSpace(varyant.PngDosya) && !string.IsNullOrWhiteSpace(varyant.Dosya))
                {
                    string png = Path.Combine(Path.GetDirectoryName(varyant.Dosya) ?? ".", varyant.PngDosya);
                    if (File.Exists(png)) File.Delete(png);
                }

                _varyantlar.Remove(varyant);
                return true;
            }
            catch (Exception ex)
            {
                hata = ex.Message;
                return false;
            }
        }

        /// <summary>
        /// Mevcut varyantin malzeme bagini gunceller ve JSON'u yerinde yazar.
        /// Dosya tasinmaz (yukleme tum alt klasorleri taradigi icin sorun olmaz).
        /// </summary>
        public bool Guncelle(SembolVaryant varyant, string yeniMalzemeKodu, string yeniMalzemeAdi, string yeniBirim, out string hata)
        {
            hata = "";
            if (varyant == null) { hata = "Varyant bos."; return false; }
            if (string.IsNullOrWhiteSpace(yeniMalzemeKodu)) { hata = "Malzeme kodu bos."; return false; }
            if (string.IsNullOrWhiteSpace(varyant.Dosya) || !File.Exists(varyant.Dosya))
            {
                hata = "Varyant dosyasi bulunamadi.";
                return false;
            }

            try
            {
                varyant.MalzemeKodu = yeniMalzemeKodu.Trim();
                varyant.MalzemeAdi = (yeniMalzemeAdi ?? "").Trim();
                varyant.MalzemeBirim = string.IsNullOrWhiteSpace(yeniBirim) ? "adet" : yeniBirim.Trim();
                File.WriteAllText(varyant.Dosya, JsonConvert.SerializeObject(varyant, Formatting.Indented));
                return true;
            }
            catch (Exception ex)
            {
                hata = ex.Message;
                return false;
            }
        }

        private static string GuvenliAd(string ad)
        {
            var gecersiz = Path.GetInvalidFileNameChars();
            var sb = new System.Text.StringBuilder();
            foreach (char c in (ad ?? "").Trim())
                sb.Append(gecersiz.Contains(c) ? '_' : c);
            string s = sb.ToString();
            return string.IsNullOrWhiteSpace(s) ? "GENEL" : s;
        }
    }
}
