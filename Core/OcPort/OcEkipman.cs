// ocERP portu: modules/equipment/equipment_item.py
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Ekipman kalem modeli: ekipman tanımı, maliyet, stok bilgisi.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>
    /// Ekipman kalemi — proje/tesisattaki tekil ekipman kaydı.
    /// </summary>
    public sealed class EkipmanKalem
    {
        public string Kod { get; set; } = string.Empty;
        public string Ad { get; set; } = string.Empty;
        public string Kategori { get; set; } = string.Empty; // "pompa", "hidrant", "depo", "valve"
        public string Birim { get; set; } = "Adet";
        public double Miktar { get; set; }
        public double BirimFiyat { get; set; }
        public double ToplamFiyat => Math.Round(Miktar * BirimFiyat, 2);
        public string Tedarikci { get; set; } = string.Empty;
        public DateTime? SatinAlmaTarihi { get; set; }
        public string SeriNo { get; set; } = string.Empty;
        public string Durum { get; set; } = "stokta"; // "stokta", "kullanımda", "bakımda", "hurda"

        /// <summary>Katalog ile eşleşme önerisi.</summary>
        public string OnerilenKatalogKodu { get; set; } = string.Empty;
    }

    /// <summary>
    /// Ekipman filtreleme/seçim parametreleri.
    /// </summary>
    public sealed class EkipmanFiltre
    {
        public string Kategori { get; set; } = string.Empty;
        public string Durum { get; set; } = string.Empty;
        public string Tedarikci { get; set; } = string.Empty;
        public double? MinFiyat { get; set; }
        public double? MaxFiyat { get; set; }
    }

    /// <summary>
    /// Ekipman motoru — filtreleme, özetleme.
    /// </summary>
    public static class OcEkipman
    {
        /// <summary>
        /// Ekipman listesini filtrele.
        /// </summary>
        public static List<EkipmanKalem> Filtrele(List<EkipmanKalem> kaynak, EkipmanFiltre filtre)
        {
            if (kaynak == null) return new List<EkipmanKalem>();
            if (filtre == null) return kaynak.ToList();

            var sorgu = kaynak.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(filtre.Kategori))
                sorgu = sorgu.Where(e => e.Kategori.Equals(filtre.Kategori, StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(filtre.Durum))
                sorgu = sorgu.Where(e => e.Durum.Equals(filtre.Durum, StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(filtre.Tedarikci))
                sorgu = sorgu.Where(e => e.Tedarikci.Equals(filtre.Tedarikci, StringComparison.OrdinalIgnoreCase));

            if (filtre.MinFiyat.HasValue)
                sorgu = sorgu.Where(e => e.BirimFiyat >= filtre.MinFiyat.Value);

            if (filtre.MaxFiyat.HasValue)
                sorgu = sorgu.Where(e => e.BirimFiyat <= filtre.MaxFiyat.Value);

            return sorgu.ToList();
        }

        /// <summary>
        /// Kategoriye göre özet: adet ve toplam değer.
        /// </summary>
        public static List<(string Kategori, int Adet, double ToplamDeger)> KategoriOzeti(List<EkipmanKalem> kaynak)
        {
            if (kaynak == null) return new List<(string, int, double)>();

            return kaynak
                .GroupBy(e => e.Kategori ?? "Diğer")
                .Select(g => (Kategori: g.Key, Adet: g.Count(), ToplamDeger: g.Sum(x => x.ToplamFiyat)))
                .OrderBy(x => x.Kategori)
                .ToList();
        }
    }
}
