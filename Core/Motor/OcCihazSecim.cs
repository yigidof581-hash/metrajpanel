// ocERP/yeni proje portu: motor/cihaz_secim.py (saf kısım)
// Cihaz seçim siteleri entegrasyonu — placeholder (gerçek API çağrısı yok).
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.Motor
{
    /// <summary>Cihaz seçim sitesi.</summary>
    public sealed class CihazSecimSitesi
    {
        public string Id { get; set; } = "";
        public string Ad { get; set; } = "";
        public string Url { get; set; } = "";
        public string Disiplin { get; set; } = "";  // "Isitma", "Sogutma", "Yangin", "Havalandirma"
        public bool Aktif { get; set; } = true;
    }

    /// <summary>Cihaz seçim motoru.</summary>
    public static class CihazSecimMotoru
    {
        private static readonly List<CihazSecimSitesi> _siteler = new List<CihazSecimSitesi>
        {
            new CihazSecimSitesi { Id = "S1", Ad = "Daikin", Url = "https://www.daikin.com", Disiplin = "Isitma" },
            new CihazSecimSitesi { Id = "S2", Ad = "Viessmann", Url = "https://www.viessmann.com", Disiplin = "Isitma" },
            new CihazSecimSitesi { Id = "S3", Ad = "Bosch", Url = "https://www.bosch.com", Disiplin = "Sogutma" },
            new CihazSecimSitesi { Id = "S4", Ad = "Systemair", Url = "https://www.systemair.com", Disiplin = "Havalandirma" },
            new CihazSecimSitesi { Id = "S5", Ad = "Tyco", Url = "https://www.tyco.com", Disiplin = "Yangin" }
        };

        /// <summary>Disipline göre siteleri listeler.</summary>
        public static List<CihazSecimSitesi> Listele(string disiplin = null)
        {
            if (string.IsNullOrWhiteSpace(disiplin)) return new List<CihazSecimSitesi>(_siteler);
            return _siteler.Where(s => s.Disiplin == disiplin && s.Aktif).ToList();
        }

        /// <summary>Aktif siteleri listeler.</summary>
        public static List<CihazSecimSitesi> AktifSiteler()
        {
            return _siteler.Where(s => s.Aktif).ToList();
        }

        /// <summary>Site ekler.</summary>
        public static CihazSecimSitesi Ekle(string ad, string url, string disiplin)
        {
            var s = new CihazSecimSitesi { Id = Guid.NewGuid().ToString("N").Substring(0, 6), Ad = ad, Url = url, Disiplin = disiplin };
            _siteler.Add(s);
            return s;
        }

        /// <summary>Site pasifleştirir.</summary>
        public static bool Pasiflestir(string id)
        {
            var s = _siteler.FirstOrDefault(x => x.Id == id);
            if (s == null) return false;
            s.Aktif = false;
            return true;
        }

        /// <summary>Özet döner.</summary>
        public static (int Toplam, int Aktif, int DisiplinSayisi) Ozetle()
        {
            return (_siteler.Count, _siteler.Count(s => s.Aktif), _siteler.Select(s => s.Disiplin).Distinct().Count());
        }

        /// <summary>CSV döner.</summary>
        public static string CsvOlustur()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Id,Ad,Url,Disiplin,Aktif");
            foreach (var s in _siteler)
                sb.AppendLine($"{s.Id},{s.Ad},{s.Url},{s.Disiplin},{s.Aktif}");
            return sb.ToString();
        }
    }
}