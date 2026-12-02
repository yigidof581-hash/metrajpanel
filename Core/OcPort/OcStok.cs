// ocERP portu: modules/stock/stock_catalog.py
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Stok kataloğu: malzeme kayıtları, stok seviyeleri, minimum/maksimum stok.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>
    /// Stok kataloğu kalemi.
    /// </summary>
    public sealed class StokKatalogKalemi
    {
        public string MalzemeKodu { get; set; } = string.Empty;
        public string MalzemeAdi { get; set; } = string.Empty;
        public string Kategori { get; set; } = string.Empty;
        public string Birim { get; set; } = "Adet";
        public double MevcutStok { get; set; }
        public double MinimumStok { get; set; }
        public double MaksimumStok { get; set; }
        public double BirimFiyat { get; set; }
        public string DepoKonumu { get; set; } = string.Empty;

        /// <summary>Stok durumu: "normal", "kritik", "fazla".</summary>
        public string StokDurumu
        {
            get
            {
                if (MevcutStok <= 0) return "kritik";
                if (MevcutStok < MinimumStok) return "kritik";
                if (MevcutStok > MaksimumStok) return "fazla";
                return "normal";
            }
        }

        /// <summary>Stok eksik miktarı (0 ise yok).</summary>
        public double EksikMiktar => MevcutStok < MinimumStok ? MinimumStok - MevcutStok : 0;

        /// <summary>Stok fazla miktarı (0 ise yok).</summary>
        public double FazlaMiktar => MevcutStok > MaksimumStok ? MevcutStok - MaksimumStok : 0;
    }

    /// <summary>
    /// Stok motoru — kontrol, özet, eksik/fazla listesi.
    /// </summary>
    public static class OcStok
    {
        /// <summary>
        /// Kritik stok listesi (minimum altı).
        /// </summary>
        public static List<StokKatalogKalemi> KritikStokListesi(List<StokKatalogKalemi> katalog)
        {
            if (katalog == null) return new List<StokKatalogKalemi>();
            return katalog.Where(s => s.StokDurumu == "kritik").OrderBy(s => s.EksikMiktar).ToList();
        }

        /// <summary>
        /// Fazla stok listesi (maksimum üstü).
        /// </summary>
        public static List<StokKatalogKalemi> FazlaStokListesi(List<StokKatalogKalemi> katalog)
        {
            if (katalog == null) return new List<StokKatalogKalemi>();
            return katalog.Where(s => s.StokDurumu == "fazla").OrderByDescending(s => s.FazlaMiktar).ToList();
        }

        /// <summary>
        /// Kategoriye göre stok özeti.
        /// </summary>
        public static List<(string Kategori, int KalemSayisi, double ToplamDeger)> KategoriOzeti(List<StokKatalogKalemi> katalog)
        {
            if (katalog == null) return new List<(string, int, double)>();

            return katalog
                .GroupBy(s => s.Kategori ?? "Diğer")
                .Select(g => (Kategori: g.Key, KalemSayisi: g.Count(), ToplamDeger: g.Sum(x => x.MevcutStok * x.BirimFiyat)))
                .OrderBy(x => x.Kategori)
                .ToList();
        }

        /// <summary>
        /// Stoktakip Excel çıktısı (CSV formatında basit).
        /// </summary>
        public static string StokTakipCsv(List<StokKatalogKalemi> katalog)
        {
            if (katalog == null || katalog.Count == 0) return string.Empty;

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Kod,Ad,Kategori,Birim,Mevcut,Min,Max,Durum,BirimFiyat,Depo");

            foreach (var s in katalog.OrderBy(x => x.Kategori).ThenBy(x => x.MalzemeKodu))
            {
                sb.AppendLine(string.Format("{0},{1},{2},{3},{4},{5},{6},{7},{8},{9}",
                    CsvEsc(s.MalzemeKodu),
                    CsvEsc(s.MalzemeAdi),
                    CsvEsc(s.Kategori),
                    CsvEsc(s.Birim),
                    s.MevcutStok.ToString("0.##"),
                    s.MinimumStok.ToString("0.##"),
                    s.MaksimumStok.ToString("0.##"),
                    s.StokDurumu,
                    s.BirimFiyat.ToString("0.00"),
                    CsvEsc(s.DepoKonumu)));
            }

            return sb.ToString();
        }

        private static string CsvEsc(string deger)
        {
            if (string.IsNullOrEmpty(deger)) return "";
            if (deger.Contains(",") || deger.Contains("\"") || deger.Contains("\n"))
                return "\"" + deger.Replace("\"", "\"\"") + "\"";
            return deger;
        }
    }
}
