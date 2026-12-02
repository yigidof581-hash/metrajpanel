// ocERP/yeni proje portu: motor/layer.py (saf kısım)
// Layer (katman) yönetimi — AutoCAD/DXF bağımsız.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.Motor
{
    /// <summary>
    /// Layer durumu.
    /// </summary>
    public sealed class LayerDurumu
    {
        public string Ad { get; set; } = "";
        public bool Acik { get; set; }
        public string Renk { get; set; } = "";
    }

    /// <summary>
    /// Layer yardımcıları — tüm işlemler saf C#; AutoCAD erişimi YOK.
    /// </summary>
    public static class OcLayer
    {
        /// <summary>
        /// Pozisyon katmanlarını açar/kapar (toggle).
        /// </summary>
        public static List<LayerDurumu> PosLayerAcKapa(List<string> katmanAdlari, bool acik)
        {
            var sonuc = new List<LayerDurumu>();
            if (katmanAdlari == null) return sonuc;

            foreach (var ad in katmanAdlari)
            {
                if (!string.IsNullOrWhiteSpace(ad))
                    sonuc.Add(new LayerDurumu { Ad = ad, Acik = acik });
            }
            return sonuc;
        }

        /// <summary>
        /// Tesisat tipine göre otomatik layer listesi üretir.
        /// </summary>
        public static List<string> OtomatikLayerlar(string tesisatTipi)
        {
            if (string.IsNullOrWhiteSpace(tesisatTipi))
                return new List<string> { "GENEL" };

            string temel = tesisatTipi.ToUpperInvariant();
            return new List<string>
            {
                temel + "_BORU",
                temel + "_ARMATUR",
                temel + "_DESTEK",
                temel + "_ETIKET"
            };
        }

        /// <summary>
        /// Nokta bulutundan görünüm yönünü hesaplar (en küçük sınırlayıcı kutu yönü).
        /// </summary>
        public static string GorunumYonu(List<Point2D> noktalar)
        {
            if (noktalar == null || noktalar.Count < 2) return "BELIRSIZ";

            double minX = noktalar.Min(p => p.X);
            double maxX = noktalar.Max(p => p.X);
            double minY = noktalar.Min(p => p.Y);
            double maxY = noktalar.Max(p => p.Y);

            double dx = maxX - minX;
            double dy = maxY - minY;

            if (dx > dy) return "YATAY";
            if (dy > dx) return "DIKEY";
            return "KARE";
        }
    }
}
