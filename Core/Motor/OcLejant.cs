// OcLejant — lejant (sembol listesi) okuma: saf model + parser + katalog eşleştirmesi.
// AutoCAD'den bağımsız kısım burada; çizim toplama Features\Panel\LejantOkuyucu.cs'te.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace MetrajPanel.Core.Motor
{
    /// <summary>Lejant bloğundan toplanan ham veri (AutoCAD'siz üretilebilir, test edilebilir).</summary>
    public sealed class LejantBlok
    {
        public string BlokAdi { get; set; } = "";
        public string Katman { get; set; } = "";
        public int Adet { get; set; } = 1;

        /// <summary>Blok attribute değerleri + blok içindeki metinler (sıra korunur).</summary>
        public List<string> Metinler { get; set; } = new List<string>();
    }

    /// <summary>Çözülmüş lejant satırı: sembol + ölçü + katalog eşleşmesi.</summary>
    public sealed class LejantSatiri
    {
        public string BlokAdi { get; set; } = "";
        public string Katman { get; set; } = "";
        public int Adet { get; set; }
        public int? Dn { get; set; }

        /// <summary>Metinlerin tek satıra indirilmiş özeti (Excel/log için).</summary>
        public string OzetMetin { get; set; } = "";

        public string MalzemeKodu { get; set; } = "";
        public string MalzemeAdi { get; set; } = "";
        public string Birim { get; set; } = "";

        /// <summary>"tam" | "zayif" | "yok".</summary>
        public string Durum { get; set; } = "yok";
        public int Puan { get; set; }
    }

    /// <summary>
    /// Lejant okuyucu (saf kısım).
    /// Lejant bloğu: adı LEJANT/LEGEND/SEMBOL/SYMBOL içeren blok referansı.
    /// Eşleşme: katalog deseni (OcPozEslestir) → yoksa "yok"; uydurma malzeme yazılmaz.
    /// </summary>
    public static class OcLejant
    {
        private static readonly string[] Anahtarlar = { "LEJANT", "LEGEND", "SEMBOL", "SYMBOL" };

        /// <summary>Blok adı lejant bloğu mu?</summary>
        public static bool LejantBlokMu(string blokAdi)
        {
            if (string.IsNullOrWhiteSpace(blokAdi)) return false;
            foreach (var a in Anahtarlar)
                if (blokAdi.IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>"DN 50", "DN:65", "DN-80" → 50/65/80; yoksa null.</summary>
        public static int? DnCoz(string metin)
        {
            if (string.IsNullOrWhiteSpace(metin)) return null;
            var m = Regex.Match(metin, @"\bDN\s*[-:]?\s*(\d{2,3})\b", RegexOptions.IgnoreCase);
            return m.Success ? (int?)int.Parse(m.Groups[1].Value) : null;
        }

        /// <summary>Ham blokları lejant satırlarına çevirir (eşleşmesiz).</summary>
        public static List<LejantSatiri> SatirlariUret(IEnumerable<LejantBlok> bloklar)
        {
            var sonuc = new List<LejantSatiri>();
            if (bloklar == null) return sonuc;

            foreach (var b in bloklar)
            {
                if (b == null || !LejantBlokMu(b.BlokAdi)) continue;

                var metinler = (b.Metinler ?? new List<string>())
                    .Where(t => !string.IsNullOrWhiteSpace(t))
                    .Select(t => t.Trim())
                    .ToList();

                int? dn = null;
                foreach (var t in metinler)
                {
                    dn = DnCoz(t);
                    if (dn.HasValue) break;
                }

                sonuc.Add(new LejantSatiri
                {
                    BlokAdi = b.BlokAdi ?? "",
                    Katman = b.Katman ?? "",
                    Adet = b.Adet > 0 ? b.Adet : 1,
                    Dn = dn,
                    OzetMetin = string.Join(" | ", metinler),
                    Durum = "yok"
                });
            }

            return sonuc;
        }

        /// <summary>
        /// Satırları katalogla eşleştirir. Blok adı + katman + DN kullanılır.
        /// Eşleşme yoksa MalzemeKodu boş kalır, Durum "yok" olur.
        /// </summary>
        public static List<LejantSatiri> Eslestir(IEnumerable<LejantSatiri> satirlar, List<MalzemeKatalog> katalog)
        {
            var sonuc = (satirlar ?? Enumerable.Empty<LejantSatiri>()).ToList();
            if (katalog == null || katalog.Count == 0) return sonuc;

            foreach (var s in sonuc)
            {
                try
                {
                    var malzeme = OcPozEslestir.PozEslestirMalzeme(
                        s.BlokAdi, s.Katman, s.Dn, katalog, out EslesmeSonucu eslesme);

                    // Blok adı eşleşmezse lejantın METNİ ile dene (SPRKL100, DN50 ...).
                    // Lejantı tanımanın yolu bu: sembol adı değil, üzerindeki yazı belirler.
                    if (malzeme == null || eslesme.Durum == "yok")
                    {
                        string birlesik = ((s.BlokAdi ?? "") + " " + (s.OzetMetin ?? "")).Trim();
                        if (birlesik.Length > 0 && !string.Equals(birlesik, s.BlokAdi, StringComparison.OrdinalIgnoreCase))
                        {
                            var m2 = OcPozEslestir.PozEslestirMalzeme(
                                birlesik, s.Katman, s.Dn, katalog, out EslesmeSonucu e2);
                            if (m2 != null && e2.Durum != "yok")
                            {
                                malzeme = m2;
                                eslesme = e2;
                            }
                        }
                    }

                    s.Puan = eslesme.Puan;
                    s.Durum = eslesme.Durum;

                    if (malzeme != null && eslesme.Durum != "yok")
                    {
                        s.MalzemeKodu = malzeme.PozNo ?? malzeme.Kod ?? "";
                        s.MalzemeAdi = malzeme.Ad ?? "";
                        s.Birim = malzeme.Birim ?? "";
                    }
                }
                catch
                {
                    s.Durum = "yok";
                }
            }

            return sonuc;
        }

        /// <summary>Eşleşmeyen satırları öneri dosyası için döner.</summary>
        public static List<LejantSatiri> EslesmemeyenleriAl(IEnumerable<LejantSatiri> satirlar)
        {
            return (satirlar ?? Enumerable.Empty<LejantSatiri>())
                .Where(s => s.Durum == "yok")
                .ToList();
        }
    }
}