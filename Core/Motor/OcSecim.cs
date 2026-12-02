// ocERP/yeni proje portu: motor/secim.py (saf kısım)
// Gerçek AutoCAD entity seçimi (Select Simile) veri modeli ve mantığı — AutoCAD API çağrısı YOK.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.Motor
{
    /// <summary>
    /// Seçilen entity bilgisi (Handle, Layer, BlokAdi, Tip).
    /// </summary>
    public sealed class EntitySecim
    {
        public string Handle { get; set; } = "";
        public string Layer { get; set; } = "";
        public string BlokAdi { get; set; } = "";
        public string Tip { get; set; } = ""; // "LINE", "LWPOLYLINE", "BLOCKREF", "CIRCLE", "ARC" vb.
        public Point2D Konum { get; set; } = new Point2D();
        public double Uzunluk { get; set; } = 0.0;
        public int? Dn { get; set; }
        public bool Secili { get; set; } = false;

        public override string ToString()
        {
            return $"{Tip} | Handle:{Handle} | Layer:{Layer} | Blok:{BlokAdi} | DN:{Dn} | L:{Uzunluk:F2}";
        }
    }

    /// <summary>
    /// Seçim filtre kriterleri.
    /// </summary>
    public sealed class SecimFiltre
    {
        public string Layer { get; set; } = "";       // Layer adı (wildcard destekli: "FIRE*")
        public string Blok { get; set; } = "";        // Blok adı (wildcard destekli: "SPR*")
        public int? Dn { get; set; }                  // DN değeri
        public string Tip { get; set; } = "";         // Entity tipi: "LINE", "LWPOLYLINE", "BLOCKREF" vb.
        public double? MinUzunluk { get; set; }       // Minimum uzunluk
        public double? MaxUzunluk { get; set; }       // Maximum uzunluk
        public string Kat { get; set; } = "";         // Kat adı

        public bool BosMu =>
            string.IsNullOrWhiteSpace(Layer) &&
            string.IsNullOrWhiteSpace(Blok) &&
            !Dn.HasValue &&
            string.IsNullOrWhiteSpace(Tip) &&
            !MinUzunluk.HasValue &&
            !MaxUzunluk.HasValue &&
            string.IsNullOrWhiteSpace(Kat);
    }

    /// <summary>
    /// Seçim motoru: EntitySecim listesi üzerinde filtreleme, Select Simile işlemleri.
    /// Gerçek AutoCAD entegrasyonu için placeholder metodlar içerir (API çağrısı YAPILMAZ).
    /// </summary>
    public static class SecimMotoru
    {
        /// <summary>
        /// EntitySecim listesini verilen filtreye göre filtreler.
        /// </summary>
        public static List<EntitySecim> Filtrele(List<EntitySecim> secimler, SecimFiltre filtre)
        {
            var sonuc = new List<EntitySecim>();
            if (secimler == null || secimler.Count == 0) return sonuc;
            if (filtre == null || filtre.BosMu) return new List<EntitySecim>(secimler);

            IEnumerable<EntitySecim> filtreli = secimler;

            if (!string.IsNullOrWhiteSpace(filtre.Layer))
            {
                string desen = WildcardToRegex(filtre.Layer);
                var rx = new System.Text.RegularExpressions.Regex(desen, System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);
                filtreli = filtreli.Where(e => rx.IsMatch(e.Layer ?? ""));
            }

            if (!string.IsNullOrWhiteSpace(filtre.Blok))
            {
                string desen = WildcardToRegex(filtre.Blok);
                var rx = new System.Text.RegularExpressions.Regex(desen, System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);
                filtreli = filtreli.Where(e => rx.IsMatch(e.BlokAdi ?? ""));
            }

            if (filtre.Dn.HasValue)
            {
                filtreli = filtreli.Where(e => e.Dn.HasValue && e.Dn.Value == filtre.Dn.Value);
            }

            if (!string.IsNullOrWhiteSpace(filtre.Tip))
            {
                filtreli = filtreli.Where(e => e.Tip != null && e.Tip.Equals(filtre.Tip, StringComparison.OrdinalIgnoreCase));
            }

            if (filtre.MinUzunluk.HasValue)
            {
                filtreli = filtreli.Where(e => e.Uzunluk >= filtre.MinUzunluk.Value);
            }

            if (filtre.MaxUzunluk.HasValue)
            {
                filtreli = filtreli.Where(e => e.Uzunluk <= filtre.MaxUzunluk.Value);
            }

            if (!string.IsNullOrWhiteSpace(filtre.Kat))
            {
                filtreli = filtreli.Where(e => e.Konum != null && e.Konum.Y.ToString().Contains(filtre.Kat)); // Basit kat eşleşmesi (placeholder)
            }

            return filtreli.ToList();
        }

        /// <summary>
        /// Select Simile: Seçim kriterine göre entity'leri işaretler/seçer.
        /// Kriterler: "all", "layer:FIRE", "blok:SPR*", "dn:50", "tip:LINE", "uzunluk>10", "uzunluk<50", "kat:Zemin", "secili", "id:HANDLE123"
        /// </summary>
        public static List<EntitySecim> SelectSimile(List<EntitySecim> secimler, string kriter)
        {
            var sonuc = new List<EntitySecim>();
            if (secimler == null || secimler.Count == 0) return sonuc;
            if (string.IsNullOrWhiteSpace(kriter)) return sonuc;

            kriter = kriter.Trim().ToLowerInvariant();

            // "secili" modunda önceki seçim korunur, temizlenmez
            bool seciliModu = kriter == "secili" || kriter == "selected";
            if (!seciliModu)
            {
                foreach (var e in secimler) e.Secili = false;
            }

            IEnumerable<EntitySecim> filtreli = secimler;

            if (kriter == "all" || kriter == "*")
            {
                filtreli = secimler;
            }
            else if (kriter.StartsWith("layer:"))
            {
                string layer = kriter.Substring(6);
                string desen = WildcardToRegex(layer);
                var rx = new System.Text.RegularExpressions.Regex(desen, System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);
                filtreli = secimler.Where(e => rx.IsMatch(e.Layer ?? ""));
            }
            else if (kriter.StartsWith("blok:"))
            {
                string blok = kriter.Substring(5);
                string desen = WildcardToRegex(blok);
                var rx = new System.Text.RegularExpressions.Regex(desen, System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);
                filtreli = secimler.Where(e => rx.IsMatch(e.BlokAdi ?? ""));
            }
            else if (kriter.StartsWith("dn:"))
            {
                if (int.TryParse(kriter.Substring(3), out int dn))
                    filtreli = secimler.Where(e => e.Dn.HasValue && e.Dn.Value == dn);
            }
            else if (kriter.StartsWith("tip:"))
            {
                string tip = kriter.Substring(4);
                filtreli = secimler.Where(e => e.Tip != null && e.Tip.Equals(tip, StringComparison.OrdinalIgnoreCase));
            }
            else if (kriter.StartsWith("uzunluk>"))
            {
                if (double.TryParse(kriter.Substring(8), out double minL))
                    filtreli = secimler.Where(e => e.Uzunluk > minL);
            }
            else if (kriter.StartsWith("uzunluk<"))
            {
                if (double.TryParse(kriter.Substring(8), out double maxL))
                    filtreli = secimler.Where(e => e.Uzunluk < maxL);
            }
            else if (kriter.StartsWith("kat:"))
            {
                string kat = kriter.Substring(4);
                filtreli = secimler.Where(e => !string.IsNullOrWhiteSpace(e.Layer) && e.Layer.IndexOf(kat, StringComparison.OrdinalIgnoreCase) >= 0);
            }
            else if (kriter.StartsWith("id:"))
            {
                string handle = kriter.Substring(3);
                filtreli = secimler.Where(e => e.Handle.Equals(handle, StringComparison.OrdinalIgnoreCase));
            }
            else if (kriter == "secili" || kriter == "selected")
            {
                filtreli = secimler.Where(e => e.Secili);
            }
            else
            {
                // Genel arama: Handle, Layer, BlokAdi, Tip içinde
                filtreli = secimler.Where(e =>
                    (e.Handle ?? "").IndexOf(kriter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (e.Layer ?? "").IndexOf(kriter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (e.BlokAdi ?? "").IndexOf(kriter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (e.Tip ?? "").IndexOf(kriter, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            foreach (var e in filtreli)
            {
                e.Secili = true;
                sonuc.Add(e);
            }

            return sonuc;
        }

        /// <summary>
        /// Seçili entity'lerin özetini döndürür.
        /// </summary>
        public static (int Adet, double ToplamUzunluk, int ToplamDn) SeciliOzet(List<EntitySecim> secimler)
        {
            if (secimler == null) return (0, 0.0, 0);
            var sec = secimler.Where(e => e.Secili).ToList();
            return (sec.Count, Math.Round(sec.Sum(e => e.Uzunluk), 2), sec.Where(e => e.Dn.HasValue).Sum(e => e.Dn.Value));
        }

        /// <summary>
        /// Seçimi temizler (Secili=false).
        /// </summary>
        public static void SecimiTemizle(List<EntitySecim> secimler)
        {
            if (secimler == null) return;
            foreach (var e in secimler) e.Secili = false;
        }

        /// <summary>
        /// DN'ye göre seçim özeti.
        /// </summary>
        public static Dictionary<int, (int Adet, double ToplamUzunluk)> DnOzeti(List<EntitySecim> secimler)
        {
            var sonuc = new Dictionary<int, (int, double)>();
            if (secimler == null) return sonuc;

            var gruplar = secimler.Where(e => e.Dn.HasValue).GroupBy(e => e.Dn.Value);
            foreach (var g in gruplar)
            {
                sonuc[g.Key] = (g.Count(), Math.Round(g.Sum(e => e.Uzunluk), 2));
            }
            return sonuc;
        }

        /// <summary>
        /// Layer'e göre seçim özeti.
        /// </summary>
        public static Dictionary<string, (int Adet, double ToplamUzunluk)> LayerOzeti(List<EntitySecim> secimler)
        {
            var sonuc = new Dictionary<string, (int, double)>(StringComparer.OrdinalIgnoreCase);
            if (secimler == null) return sonuc;

            var gruplar = secimler.Where(e => !string.IsNullOrWhiteSpace(e.Layer)).GroupBy(e => e.Layer);
            foreach (var g in gruplar)
            {
                sonuc[g.Key] = (g.Count(), Math.Round(g.Sum(e => e.Uzunluk), 2));
            }
            return sonuc;
        }

        // ============================================================
        // PLACEHOLDER: Gerçek AutoCAD entegrasyonu için metod imzaları
        // Bu metodlar AutoCAD API çağrısı YAPMAZ, sadece veri modeli döner.
        // Gerçek implementasyon ayrı bir assembly'de (OcCadSecim) olacaktır.
        // ============================================================

        /// <summary>
        /// PLACEHOLDER: AutoCAD'dan kullanıcı seçim setini alır (Select Simile).
        /// Gerçek implementasyonda: Editor.GetSelection() veya Editor.SelectAll() çağrılır.
        /// </summary>
        /// <returns>Boş liste (test/placeholder).</returns>
        public static List<EntitySecim> SecimSetiAl()
        {
            // GERÇEK AUTOÇAD API ÇAĞRISI YAPILMAZ
            // Bu metod sadece imza ve dönüş tipi için placeholder'dır.
            // Gerçek kullanım: OcCadSecim.SecimSetiAl() çağrılmalıdır.
            return new List<EntitySecim>();
        }

        /// <summary>
        /// PLACEHOLDER: AutoCAD'dan filtreli seçim yapar (Layer, Blok, DN filtreleriyle).
        /// Gerçek implementasyonda: SelectionFilter ile Editor.SelectAll() çağrılır.
        /// </summary>
        public static List<EntitySecim> FiltreliSecimYap(SecimFiltre filtre)
        {
            // GERÇEK AUTOÇAD API ÇAĞRISI YAPILMAZ
            return new List<EntitySecim>();
        }

        /// <summary>
        /// PLACEHOLDER: Entity'leri Handle listesiyle seçer.
        /// </summary>
        public static List<EntitySecim> HandleIleSec(IEnumerable<string> handleler)
        {
            // GERÇEK AUTOÇAD API ÇAĞRISI YAPILMAZ
            return new List<EntitySecim>();
        }

        /// <summary>
        /// PLACEHOLDER: Seçili entity'leri vurgular (Highlight/Unhighlight).
        /// </summary>
        public static void Vurgula(List<EntitySecim> secimler, bool vurgula = true)
        {
            // GERÇEK AUTOÇAD API ÇAĞRISI YAPILMAZ (entity.Highlight()/Unhighlight())
        }

        private static string WildcardToRegex(string wildcard)
        {
            if (string.IsNullOrEmpty(wildcard)) return ".*";
            string ifade = System.Text.RegularExpressions.Regex.Escape(wildcard)
                .Replace("\\*", ".*")
                .Replace("\\?", ".");
            return "^" + ifade + "$";
        }
    }
}