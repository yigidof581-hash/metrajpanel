namespace MetrajPanel.Core.Motor;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;

/// <summary>
/// Poz eşleştirme sonucu.
/// </summary>
public sealed class EslesmeSonucu
{
    public string? PozNo { get; }
    public int Puan { get; }
    public string Durum { get; } // "tam" | "zayif" | "yok"
    public string Aciklama { get; }

    public EslesmeSonucu(string? pozNo, int puan, string durum, string aciklama)
    {
        PozNo = pozNo;
        Puan = puan;
        Durum = durum;
        Aciklama = aciklama;
    }
}

/// <summary>
/// Katalog malzeme öğesi.
/// </summary>
public sealed class MalzemeKatalog
{
    [JsonProperty("kod")] public string Kod { get; set; } = "";
    [JsonProperty("ad")] public string Ad { get; set; } = "";
    [JsonProperty("kategori")] public string Kategori { get; set; } = "";
    [JsonProperty("disiplin")] public string Disiplin { get; set; } = "";
    [JsonProperty("olcum_tipi")] public string OlcumTipi { get; set; } = "";
    [JsonProperty("dn")] public int Dn { get; set; }
    [JsonProperty("birim")] public string Birim { get; set; } = "";
    [JsonProperty("poz_no")] public string PozNo { get; set; } = "";
    [JsonProperty("birim_fiyat")] public double BirimFiyat { get; set; }
    [JsonProperty("etiketler")] public List<string> Etiketler { get; set; } = new();

    /// <summary>"*VANA*|*VALVE*" biçiminde tek desen alanı (profil şemasıyla uyumlu).</summary>
    [JsonProperty("eslesme_deseni")] public string EslesmeDeseni { get; set; } = "";

    [JsonProperty("blok_desenleri")] public List<string> BlokDesenleri { get; set; } = new();
    [JsonProperty("layer_desenleri")] public List<string> LayerDesenleri { get; set; } = new();

    /// <summary>Blok adı tutmasa da katman deseni yeterli sayılır (varsayılan: hayır).</summary>
    [JsonProperty("katman_yeterli")] public bool KatmanYeterli { get; set; }

    /// <summary>"Katman yeterli" eşleşmesinde kullanılan katman desenleri (profil desenlerinden bağımsız).</summary>
    [JsonProperty("katman_yeterli_desenleri")] public List<string> KatmanYeterliDesenleri { get; set; } = new();

    /// <summary>
    /// "a|b|c" desen metnini ölçüm tipine göre blok/katman listelerine dağıtır.
    /// Ölçüm tipi "nokta" ise blok, aksi halde katman deseni sayılır.
    /// </summary>
    public void DesenleriNormallestir()
    {
        if (string.IsNullOrWhiteSpace(EslesmeDeseni)) return;

        bool nokta = OlcumTipi == "nokta" || OlcumTipi == "fitting";
        var hedef = nokta ? BlokDesenleri : LayerDesenleri;

        foreach (var parca in EslesmeDeseni.Split('|'))
        {
            string desen = parca.Trim();
            if (desen.Length == 0) continue;
            if (!hedef.Exists(d => string.Equals(d, desen, StringComparison.OrdinalIgnoreCase)))
                hedef.Add(desen);
        }
    }
}

/// <summary>
/// Katalog kök nesnesi (JSON dosya yapısı).
/// </summary>
public sealed class KatalogDosya
{
    [JsonProperty("schema_version")] public int SchemaVersion { get; set; }
    [JsonProperty("yil")] public int Yil { get; set; }
    [JsonProperty("kaynak")] public string Kaynak { get; set; } = "";
    [JsonProperty("malzemeler")] public List<MalzemeKatalog> Malzemeler { get; set; } = new();
}

/// <summary>
/// Poz eşleştirme motoru — blok/katman/DN'ye göre katalogtan en iyi poz no'yu bulur.
/// Puanlama:
/// - Poz No tam eşleşme: +1000
/// - Blok adı desen eşleşmesi: +40
/// - Layer desen eşleşmesi: +40
/// - Çap (DN) eşit: +25 / farklı: -40
/// - Birim eşit (m, adet, m2): +5
/// Eşikler: <35 yok · 35-44 zayıf · ≥45 tam
/// </summary>
public static class OcPozEslestir
{
    private static readonly Regex _wildcardToRegexCache = new("^$"); // dummy, we'll compile per pattern
    private static readonly Dictionary<string, Regex> _regexCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Katalog JSON dosyasını yükler.
    /// </summary>
    public static List<MalzemeKatalog> KatalogYukle(string dosyaYolu)
    {
        if (!File.Exists(dosyaYolu))
            throw new FileNotFoundException($"Katalog dosyası bulunamadı: {dosyaYolu}");

        var json = File.ReadAllText(dosyaYolu);
        var katalogDosya = JsonConvert.DeserializeObject<KatalogDosya>(json);
        var liste = katalogDosya?.Malzemeler ?? new List<MalzemeKatalog>();

        // eslesme_deseni alanı varsa blok/katman desenlerine aç.
        foreach (var m in liste)
            m.DesenleriNormallestir();

        return liste;
    }

    /// <summary>
    /// Blok adı, katman ve DN'ye göre en iyi poz eşleşmesini bulur.
    /// </summary>
    public static EslesmeSonucu PozEslestir(string blokAdi, string layer, int? dn, List<MalzemeKatalog> katalog)
    {
        var malzeme = EslestirInternal(blokAdi, layer, dn, katalog, out int puan, out string aciklama);
        return new EslesmeSonucu(malzeme?.PozNo, puan, DurumMetni(puan), aciklama);
    }

    /// <summary>Poz eşleştirmesi + eşleşen malzemenin kendisi (ad/birim/fiyat için).</summary>
    public static MalzemeKatalog? PozEslestirMalzeme(
        string blokAdi, string layer, int? dn, List<MalzemeKatalog> katalog, out EslesmeSonucu sonuc)
    {
        var malzeme = EslestirInternal(blokAdi, layer, dn, katalog, out int puan, out string aciklama);
        sonuc = new EslesmeSonucu(malzeme?.PozNo, puan, DurumMetni(puan), aciklama);
        return malzeme;
    }

    /// <summary>
    /// Malzemenin blok desenlerinden biri verilen blok adıyla eşleşiyor mu?
    /// Katman eşleşmesi tek başına "tam" sayılmasın diye ayrım yapılır.
    /// </summary>
    public static bool BlokDeseniEslesir(MalzemeKatalog malzeme, string blokAdi)
    {
        if (malzeme == null || malzeme.BlokDesenleri == null || malzeme.BlokDesenleri.Count == 0)
            return false;
        return malzeme.BlokDesenleri.Any(d => DesenEsles(d, blokAdi));
    }

    private static string DurumMetni(int puan) => puan >= 45 ? "tam" : (puan >= 35 ? "zayif" : "yok");

    private static MalzemeKatalog? EslestirInternal(
        string blokAdi, string layer, int? dn, List<MalzemeKatalog> katalog, out int enIyiPuan, out string enIyiAciklama)
    {
        enIyiPuan = 0;
        MalzemeKatalog? enIyiMalzeme = null;
        enIyiAciklama = "";

        if (katalog == null)
            return null;

        bool blokVar = !string.IsNullOrWhiteSpace(blokAdi);
        string beklenenTip = blokVar ? "nokta" : "lineer";

        foreach (var m in katalog)
        {
            // 1. Ölçüm tipi filtresi
            if (!string.IsNullOrEmpty(m.OlcumTipi) && m.OlcumTipi != beklenenTip)
                continue;

            int puan = 0;
            var aciklamalar = new List<string>();

            // 2. Blok adı desen eşleşmesi
            bool blokEslesmis = false;
            if (m.BlokDesenleri.Count > 0)
            {
                blokEslesmis = m.BlokDesenleri.Any(d => DesenEsles(d, blokAdi));
                if (blokEslesmis)
                {
                    puan += 40;
                    aciklamalar.Add("blok adı eşleşti");
                }
            }

            // Blok varsa ve blok deseni eslesmiyorsa katman tek basina yetmez.
            // Istisna: kalem "katman_yeterli" isaretliyse ve katman deseni tutuyorsa eslesme kurulur
            // (anonim *U123 gibi blok adlari icin).
            if (blokVar && !blokEslesmis)
            {
                bool katmandan = m.KatmanYeterli
                                 && m.KatmanYeterliDesenleri.Count > 0
                                 && m.KatmanYeterliDesenleri.Any(d => DesenEsles(d, layer));

                if (!katmandan)
                    continue;

                puan += 40;
                aciklamalar.Add("katmandan eşleşti (blok adı anlamsız)");
            }

            // 3. Layer desen eşleşmesi
            if (m.LayerDesenleri.Count > 0)
            {
                bool layerEslesmis = m.LayerDesenleri.Any(d => DesenEsles(d, layer));
                if (layerEslesmis)
                {
                    puan += 40;
                    aciklamalar.Add("layer eşleşti");
                }
            }

            // 4. DN eşleşmesi
            if (dn.HasValue && m.Dn > 0)
            {
                if (dn.Value == m.Dn)
                {
                    puan += 25;
                    aciklamalar.Add($"DN eşleşti (DN{dn.Value})");
                }
                else
                {
                    puan -= 40;
                    aciklamalar.Add($"DN farklı (DN{dn.Value} vs DN{m.Dn})");
                }
            }

            // 5. Poz No tam eşleşme (katalog poz_no varsa ve blok/katmanda geçiyorsa)
            if (!string.IsNullOrEmpty(m.PozNo))
            {
                if ((blokVar && blokAdi.IndexOf(m.PozNo, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(layer) && layer.IndexOf(m.PozNo, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    puan += 1000;
                    aciklamalar.Add("poz no tam eşleşme");
                }
            }

            // 6. Birim eşit
            if (m.Birim is "m" or "adet" or "m2")
            {
                puan += 5;
                aciklamalar.Add("birim eşleşti");
            }

            if (puan > enIyiPuan)
            {
                enIyiPuan = puan;
                enIyiMalzeme = m;
                enIyiAciklama = string.Join("; ", aciklamalar);
            }
        }

        return enIyiMalzeme;
    }

    /// <summary>
    /// Wildcard desen (*DIRSEK*) değerle eşleşir mi? (büyük/küçük harf duyarsız)
    /// </summary>
    private static bool DesenEsles(string desen, string? deger)
    {
        if (string.IsNullOrEmpty(desen) || string.IsNullOrEmpty(deger))
            return false;

        // Cache'te varsa kullan, yoksa derle
        if (!_regexCache.TryGetValue(desen, out var regex))
        {
            string pattern = Regex.Escape(desen)
                .Replace("\\*", ".*")
                .Replace("\\?", ".");
            regex = new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.Compiled);
            _regexCache[desen] = regex;
        }

        return regex.IsMatch(deger);
    }
}