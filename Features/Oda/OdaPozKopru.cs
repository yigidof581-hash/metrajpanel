// Data\Profiles\*.json -> KatalogMalzeme adaptörü + poz eşleştirme köprüsü.
// AutoCAD tipi kullanmaz. Hem panel içi hem testte çalışır.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MetrajPanel.Core.Motor;
using MetrajPanel.Core.Oda;
using MetrajPanel.Features.Panel;
using Newtonsoft.Json.Linq;

namespace MetrajPanel.Features.Oda
{
    /// <summary>Bir profil dosyasının kök yapısı (Data\Profiles\*.json).</summary>
    public sealed class ProfilKatalog
    {
        public string TesisatTipi { get; set; } = "";
        public List<string> LayerDesenleri { get; set; } = new List<string>();
        public List<KatalogMalzeme> Malzemeler { get; set; } = new List<KatalogMalzeme>();
        public int KaynakMalzemeSayisi { get; set; }
        public int ElenenMalzemeSayisi { get; set; }
    }

    /// <summary>Profil yükleme + poz eşleştirme sonuçları.</summary>
    public static class OdaPozKopru
    {
        private static readonly Regex DnDesen =
            new Regex(@"\bDN\s*[-_ :]?\s*(\d{1,4})\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>Katman adından DN okur (bulunamazsa 0).</summary>
        public static int DnOku(string metin)
        {
            if (string.IsNullOrEmpty(metin)) return 0;
            Match m = DnDesen.Match(metin);
            if (!m.Success) return 0;
            int dn;
            return int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out dn) ? dn : 0;
        }

        /// <summary>
        /// Data\Profiles altındaki tüm *.json dosyalarını katalog listesine çevirir.
        /// Şema farkları (Kod/poz_no, EslesmeDeseni/blok_desenleri, NesoeTuru/olcum_tipi)
        /// burada normalize edilir.
        /// </summary>
        public static List<ProfilKatalog> ProfilleriYukle(string profilKlasoru)
        {
            var sonuc = new List<ProfilKatalog>();
            if (string.IsNullOrEmpty(profilKlasoru) || !Directory.Exists(profilKlasoru)) return sonuc;

            foreach (var dosya in Directory.GetFiles(profilKlasoru, "*.json"))
            {
                try
                {
                    var p = TekProfilYukle(dosya);
                    if (p != null && p.Malzemeler.Count > 0) sonuc.Add(p);
                }
                catch { }
            }

            return sonuc.OrderBy(p => p.TesisatTipi).ToList();
        }

        /// <summary>Tek profil dosyasını okur.</summary>
        public static ProfilKatalog TekProfilYukle(string dosyaYolu)
        {
            if (string.IsNullOrEmpty(dosyaYolu) || !File.Exists(dosyaYolu)) return null;

            var kok = JObject.Parse(File.ReadAllText(dosyaYolu));
            var p = new ProfilKatalog
            {
                TesisatTipi = kok.Value<string>("TesisatTipi") ?? Path.GetFileNameWithoutExtension(dosyaYolu)
            };

            var layerDesenleri = kok["LayerDesenleri"] as JArray;
            if (layerDesenleri != null)
                foreach (var d in layerDesenleri) p.LayerDesenleri.Add(d.ToString());

            var malzemeler = kok["Malzemeler"] as JArray;
            if (malzemeler == null) return p;

            p.KaynakMalzemeSayisi = malzemeler.Count;

            foreach (var m in malzemeler)
            {
                var o = m as JObject;
                if (o == null) continue;

                string kod = o.Value<string>("Kod") ?? o.Value<string>("poz_no") ?? "";
                string ad = o.Value<string>("Ad") ?? "";
                string kategori = o.Value<string>("Kategori") ?? "";
                string birim = o.Value<string>("Birim") ?? "";
                int dn = o.Value<int?>("DN") ?? 0;
                double fiyat = o.Value<double?>("BirimFiyat") ?? 0.0;

                // Ölçüm tipi: NesneTuru (Blok/Boru/Fitting) -> nokta/lineer
                // Not: JSON'da alan adı "NesneTuru"; "NesoeTuru" yazımı hatalıdır, yine de kabul edilir.
                string nesneTuru = AdS(o, "NesneTuru") ?? AdS(o, "NesoeTuru")
                    ?? o.Value<string>("olcum_tipi") ?? "";
                string olcumTipi = OlcumTipiCevir(nesneTuru);

                // Blok desenleri: blok_desenleri dizisi VEYA EslesmeDeseni ("*"|" ile ayrılmış)
                // Desenler ölçüm tipine bakılmaksızın toplanır; seçim puanlamada yapılır.
                var blokDesenleri = DesneleriAyikla(o["blok_desenleri"] as JArray);
                var katmanDesenleri = DesneleriAyikla(o["layer_desenleri"] as JArray);

                // "Katman yeterli" (anonim bloklar icin) — varsayilan kapali, kalem bazinda acilir.
                bool katmanYeterli = o.Value<bool?>("KatmanYeterli") ?? false;
                var yeterliDesenleri = DesneleriAyikla(o["KatmanYeterliDesenleri"] as JArray);

                string eslesme = AdS(o, "EslesmeDeseni") ?? "";
                if (!string.IsNullOrEmpty(eslesme))
                {
                    bool blokTipi = olcumTipi == "nokta" || olcumTipi == "fitting";
                    foreach (var t in eslesme.Split('|'))
                    {
                        string x = t.Trim();
                        if (x.Length == 0) continue;

                        if (blokTipi)
                        { if (!blokDesenleri.Contains(x)) blokDesenleri.Add(x); }
                        else
                        { if (!katmanDesenleri.Contains(x)) katmanDesenleri.Add(x); }
                    }
                }

                // Profilin kendi LayerDesenleri'ni de ekle (boru/kanal için)
                foreach (var d in p.LayerDesenleri)
                    if (!katmanDesenleri.Contains(d)) katmanDesenleri.Add(d);

                // Elenen: poz no'su olmayan satırlar eşleşemez
                if (string.IsNullOrEmpty(kod))
                {
                    p.ElenenMalzemeSayisi++;
                    continue;
                }

                p.Malzemeler.Add(new KatalogMalzeme
                {
                    PozNo = kod,
                    Ad = ad,
                    Kategori = kategori,
                    Birim = birim,
                    BirimFiyat = fiyat,
                    Dn = dn > 0 ? (int?)dn : null,
                    OlcumTipi = olcumTipi,
                    BlokDesenleri = blokDesenleri,
                    LayerDesenleri = katmanDesenleri,
                    KatmanYeterli = katmanYeterli,
                    KatmanYeterliDesenleri = yeterliDesenleri
                });
            }

            return p;
        }

        /// <summary>NesneTuru -> motorun beklediği olcum_tipi ("nokta" | "lineer").</summary>
        public static string OlcumTipiCevir(string nesneTuru)
        {
            if (string.IsNullOrEmpty(nesneTuru)) return "";
            string t = nesneTuru.Trim().ToLowerInvariant();
            if (t == "blok") return "nokta";
            if (t == "boru" || t == "kanal") return "lineer";
            if (t == "fitting") return "fitting";
            return t; // zaten "nokta"/"lineer" ise aynen
        }

        /// <summary>
        /// Snapshot'tan poz bazlı metraj satırları üretir.
        /// Eşleşme yoksa PozNo = "EŞLEŞMEDİ", Durum = "yok".
        /// </summary>
        public static List<MetrajSatiri> MetrajSatirlari(OlcumSnapshot snapshot, List<KatalogMalzeme> katalog)
        {
            var satirlar = new List<MetrajSatiri>();
            if (snapshot == null || katalog == null) return satirlar;

            var indeks = katalog.Where(m => !string.IsNullOrEmpty(m.PozNo))
                                .GroupBy(m => m.PozNo, StringComparer.OrdinalIgnoreCase)
                                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            // --- Lineer (boru/kanal): poz + DN bazında uzunluk ---
            var toplamlar = new Dictionary<string, MetrajSatiri>();
            var eslesmePuani = new Dictionary<string, int>();

            foreach (var boru in snapshot.Lineer)
            {
                int dn = boru.Dn ?? DnOku(boru.Layer);
                var es = PozEslestir("", boru.Layer ?? "", dn > 0 ? (int?)dn : null, katalog);
                string anahtar = (es.PozNo ?? "ESLESTIRILMEDI") + "|" + dn;

                if (!toplamlar.TryGetValue(anahtar, out var satir))
                {
                    satir = new MetrajSatiri
                    {
                        PozNo = es.PozNo ?? "EŞLEŞMEDİ",
                        Kategori = "Boru",
                        Birim = "m",
                        Dn = dn > 0 ? (int?)dn : null,
                        Durum = es.Durum,
                        Kaynak = "boru"
                    };
                    toplamlar[anahtar] = satir;
                    eslesmePuani[anahtar] = es.Puan;
                }

                satir.Miktar += boru.UzunlukM;

                indeks.TryGetValue(satir.PozNo, out var malzeme);
                if (malzeme != null)
                {
                    satir.Tanim = TemizAd(malzeme.Ad, dn);
                    satir.BirimFiyat = malzeme.BirimFiyat;
                    satir.Kategori = malzeme.Kategori;
                }
                else
                {
                    satir.Tanim = dn > 0 ? "Boru DN" + dn : "Boru (DN tanımsız)";
                }

                if (es.Puan > eslesmePuani[anahtar])
                {
                    eslesmePuani[anahtar] = es.Puan;
                    satir.Durum = es.Durum;
                }
            }

            // --- Nokta (blok): poz + blok adı bazında adet ---
            var adetler = new Dictionary<string, MetrajSatiri>();

            foreach (var blok in snapshot.Nokta)
            {
                var es = PozEslestir(blok.BlokAdi ?? "", blok.Layer ?? "", blok.Dn, katalog);
                string anahtar = (es.PozNo ?? "ESLESTIRILMEDI") + "|" + (blok.BlokAdi ?? "");

                if (!adetler.TryGetValue(anahtar, out var satir))
                {
                    satir = new MetrajSatiri
                    {
                        PozNo = es.PozNo ?? "EŞLEŞMEDİ",
                        Kategori = "Ekipman",
                        Birim = "adet",
                        Durum = es.Durum,
                        Kaynak = "blok"
                    };
                    adetler[anahtar] = satir;
                    eslesmePuani[anahtar] = es.Puan;
                }

                satir.Miktar += 1.0;

                indeks.TryGetValue(satir.PozNo, out var malzeme);
                if (malzeme != null)
                {
                    satir.Tanim = malzeme.Ad;
                    satir.BirimFiyat = malzeme.BirimFiyat;
                    satir.Kategori = malzeme.Kategori;
                    satir.Dn = malzeme.Dn;
                }
                else
                {
                    satir.Tanim = blok.BlokAdi ?? "Blok";
                }

                if (es.Puan > eslesmePuani[anahtar])
                {
                    eslesmePuani[anahtar] = es.Puan;
                    satir.Durum = es.Durum;
                }
            }

            satirlar.AddRange(toplamlar.Values);
            satirlar.AddRange(adetler.Values);

            // Miktar (m) büyükten küçüğe, sonra poz no
            return satirlar
                .OrderByDescending(s => s.Birim == "m" ? s.Miktar : -1)
                .ThenBy(s => s.PozNo, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>Metraj satırlarını ProjeBilgisi + EkipmanKalem'e dönüştürür.</summary>
        public static ProjeBilgisi ProjeOlustur(
            CizimBelgesi belge,
            List<MetrajSatiri> satirlar,
            string projeAdi)
        {
            var proje = new ProjeBilgisi
            {
                Ad = string.IsNullOrEmpty(projeAdi) ? "Metraj" : projeAdi,
                DosyaYolu = belge != null ? (belge.Dosya ?? "") : "",
                Notlar = string.Format(CultureInfo.InvariantCulture,
                    "OdaOku headless metraj | {0} kalem | {1}",
                    satirlar != null ? satirlar.Count : 0,
                    belge != null ? belge.Ozet() : "")
            };

            if (satirlar == null) return proje;

            foreach (var s in satirlar)
            {
                proje.Ekipmanlar.Add(new MetrajPanel.Core.OcPort.EkipmanKalem
                {
                    Kod = s.PozNo ?? "",
                    Ad = s.Tanim ?? "",
                    Kategori = s.Kategori ?? "",
                    Birim = s.Birim ?? "",
                    Miktar = s.Miktar,
                    BirimFiyat = s.BirimFiyat,
                    Durum = s.Durum ?? ""
                });
            }

            return proje;
        }

        /// <summary>Tek bir poz için puanlama (OcExcelCikti.PozEslestir ile aynı mantık).</summary>
        public static EslesmeSonucu PozEslestir(string blokAdi, string layer, int? dn, List<KatalogMalzeme> katalog)
        {
            int enIyiPuan = 0;
            KatalogMalzeme enIyi = null;
            string aciklama = "";

            bool blokVar = !string.IsNullOrWhiteSpace(blokAdi);
            string beklenenTip = blokVar ? "nokta" : "lineer";

            foreach (var m in katalog)
            {
                // "fitting" katalog tipi hem blok hem boru tarafında eşleşmeye açıktır.
                bool tipUygun = string.IsNullOrEmpty(m.OlcumTipi)
                    || m.OlcumTipi == beklenenTip
                    || m.OlcumTipi == "fitting"
                    || (beklenenTip == "nokta" && m.OlcumTipi == "lineer" && m.BlokDesenleri.Count == 0);
                if (!tipUygun) continue;

                // Blok deseni olan malzeme, blok adı verilmeden (boru/kanal) yalnızca
                // katman adıyla eşleşiyorsa boru sayılır; aksi halde elenir.
                if (m.BlokDesenleri.Count > 0)
                {
                    // Blok deseni olan malzeme boru/kanal satırına girmez (boru deseni
                    // katman adıyla eşleşse bile). Blok tarafında desen kontrolü yapılır.
                    if (!blokVar) continue;
                }

                int puan = 0;
                var notlar = new List<string>();

                string hedef = blokVar ? blokAdi : layer;

                // Blok deseni eşleşmesi (yalnızca blok tarafında)
                bool blokDeseniTutti = blokVar && m.BlokDesenleri.Count > 0
                    && DesenListesiEsles(m.BlokDesenleri, blokAdi);

                // Fitting: blok deseni yoksa poz no / katman deseni ile deneme
                bool fittingEslesme = !blokDeseniTutti && m.OlcumTipi == "fitting"
                    && (DesenIkiYonlu(m.PozNo, hedef) || DesenListesiEsles(m.LayerDesenleri, hedef));

                if (fittingEslesme)
                { puan += 40; notlar.Add("fitting eşleşti"); }
                else if (blokDeseniTutti)
                { puan += 40; notlar.Add("blok eşleşti"); }
                else if (m.BlokDesenleri.Count > 0)
                {
                    // Blok adı verilmiş ama blok deseni tutmadı -> bu malzeme olmaz.
                    continue;
                }

                if (!blokVar && m.LayerDesenleri.Count > 0 && DesenListesiEsles(m.LayerDesenleri, layer))
                {
                    // Fitting zaten yukarıda puanlandı; fitting değilse katman puanı eklenir.
                    if (m.OlcumTipi != "fitting") { puan += 40; notlar.Add("layer eşleşti"); }
                }

                int kDn = m.Dn ?? 0;
                if (dn.HasValue && kDn != 0)
                {
                    if (dn.Value == kDn) { puan += 25; notlar.Add("DN" + dn.Value); }
                    else { puan -= 40; notlar.Add("DN farklı"); }
                }

                if (!string.IsNullOrEmpty(m.PozNo) &&
                    (blokAdi.IndexOf(m.PozNo, StringComparison.OrdinalIgnoreCase) >= 0 ||
                     layer.IndexOf(m.PozNo, StringComparison.OrdinalIgnoreCase) >= 0 ||
                     m.PozNo.IndexOf(blokAdi, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    puan += 1000; notlar.Add("poz no tam");
                }

                if (m.Birim == "m" || m.Birim == "adet" || m.Birim == "m2") { puan += 5; notlar.Add("birim"); }

                if (puan > enIyiPuan)
                {
                    enIyiPuan = puan;
                    enIyi = m;
                    aciklama = string.Join("; ", notlar);
                }
            }

            string durum = enIyiPuan >= 45 ? "tam" : (enIyiPuan >= 35 ? "zayif" : "yok");
            return new EslesmeSonucu(enIyi != null ? enIyi.PozNo : null, enIyiPuan, durum, aciklama);
        }

        /// <summary>
        /// Desen listesi: "*" joker içerir. "|" ile ayrılmış alternatifler ayrı desenlere bölünür.
        /// </summary>
        private static List<string> DesneleriAyikla(JArray dizi)
        {
            var sonuc = new List<string>();
            if (dizi == null) return sonuc;

            foreach (JToken t in dizi)
            {
                if (t == null || t.Type == JTokenType.Null) continue;
                foreach (var parca in t.ToString().Split('|'))
                {
                    string x = parca.Trim();
                    if (x.Length > 0 && !sonuc.Contains(x)) sonuc.Add(x);
                }
            }
            return sonuc;
        }

        private static bool DesenEsles(string desen, string deger)
        {
            if (string.IsNullOrEmpty(desen) || string.IsNullOrEmpty(deger)) return false;

            // "*" jokerini regex'e çevir: önce yıldızları ayır, sonra her parçayı kaçır.
            var sb = new System.Text.StringBuilder();
            foreach (var parca in desen.Split('*'))
            {
                if (parca.Length == 0) continue;
                if (sb.Length > 0) sb.Append(".*");
                sb.Append(Regex.Escape(parca));
            }

            if (sb.Length == 0) return false;
            return Regex.IsMatch(deger, sb.ToString(), RegexOptions.IgnoreCase);
        }

        /// <summary>JSON alanını büyük/küçük harf duyarsız okur (şema yazımı farklarına karşı).</summary>
        private static string AdS(JObject o, string ad)
        {
            if (o == null || string.IsNullOrEmpty(ad)) return null;

            JToken t;
            if (o.TryGetValue(ad, StringComparison.OrdinalIgnoreCase, out t))
                return t == null || t.Type == JTokenType.Null ? null : t.ToString();

            return null;
        }

        /// <summary>Wildcard desen listesi eşleşir mi? (iki yönlü deneme)</summary>
        private static bool DesenListesiEsles(IEnumerable<string> desenler, string deger)
        {
            if (desenler == null || string.IsNullOrEmpty(deger)) return false;
            foreach (var d in desenler)
                if (DesenIkiYonlu(d, deger)) return true;
            return false;
        }

        /// <summary>Wildcard desenine karşı iki yönlü deneme (kısa ↔ uzun).</summary>
        private static bool DesenIkiYonlu(string desen, string deger)
        {
            return DesenEsles(desen, deger) || DesenEsles(deger, desen);
        }

        private static string TemizAd(string ad, int dn)
        {
            if (string.IsNullOrEmpty(ad)) return "";
            string t = Regex.Replace(ad, @"\s*DN\s*\d+", "", RegexOptions.IgnoreCase).Trim();
            return dn > 0 ? t + " DN" + dn : t + " (DN tanımsız)";
        }
    }
}