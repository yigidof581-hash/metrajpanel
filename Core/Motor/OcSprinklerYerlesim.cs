// ocERP/yeni proje portu: motor/sprinkler_placement.py (saf kısım)
// AutoCAD/ezdxf/UI bağımsız. Sadece System, System.Collections.Generic, System.Linq. double.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.Motor
{
    /// <summary>Dikdörtgen alan (metre).</summary>
    public sealed class Rect
    {
        public double MinX { get; set; }
        public double MinY { get; set; }
        public double MaxX { get; set; }
        public double MaxY { get; set; }

        public Rect() { }

        public Rect(double minX, double minY, double maxX, double maxY)
        {
            MinX = minX; MinY = minY; MaxX = maxX; MaxY = maxY;
        }

        public double Genislik => MaxX - MinX;
        public double Yukseklik => MaxY - MinY;

        public bool Gecerli => Genislik > 0 && Yukseklik > 0;
    }

    /// <summary>Sprinkler yerleşim motoru (saf mantık, çizim yok).</summary>
    public static class SprinklerYerlesimMotor
    {
        /// <summary>
        /// Dikdörtgen alanda ızgara sprinkler noktaları üretir (kenar boşluğu bırakarak).
        /// </summary>
        /// <param name="alan">Yerleşim alanı</param>
        /// <param name="aralikM">Sprinkler arası mesafe (metre)</param>
        /// <param name="kenarBoslukM">Kenarlardan boşluk (metre)</param>
        /// <returns>Sprinkler merkez noktaları</returns>
        public static List<Point2D> IzgaraYerlesim(Rect alan, double aralikM, double kenarBoslukM)
        {
            var sonuc = new List<Point2D>();
            if (alan == null || !alan.Gecerli || aralikM <= 0 || kenarBoslukM < 0)
                return sonuc;

            double baslangicX = alan.MinX + kenarBoslukM;
            double baslangicY = alan.MinY + kenarBoslukM;
            double bitisX = alan.MaxX - kenarBoslukM;
            double bitisY = alan.MaxY - kenarBoslukM;

            if (baslangicX > bitisX || baslangicY > bitisY)
                return sonuc;

            for (double x = baslangicX; x <= bitisX + 1e-9; x += aralikM)
            {
                for (double y = baslangicY; y <= bitisY + 1e-9; y += aralikM)
                {
                    sonuc.Add(new Point2D(x, y));
                }
            }
            return sonuc;
        }

        /// <summary>
        /// Verilen köşe noktalarına sprinkler yerleştirir.
        /// </summary>
        /// <param name="koseNoktalari">Köşe noktaları</param>
        /// <returns>Köşe noktalarındaki sprinklerler</returns>
        public static List<Point2D> KoseYerlesim(List<Point2D> koseNoktalari)
        {
            var sonuc = new List<Point2D>();
            if (koseNoktalari == null) return sonuc;
            foreach (var p in koseNoktalari)
                if (p != null) sonuc.Add(new Point2D(p.X, p.Y));
            return sonuc;
        }

        /// <summary>
        /// Sprinklerler arası minimum ve maksimum mesafeyi kontrol eder.
        /// </summary>
        /// <param name="sprinklerler">Sprinkler noktaları</param>
        /// <param name="minAralikM">İzin verilen minimum mesafe (metre)</param>
        /// <param name="maxAralikM">İzin verilen maksimum mesafe (metre)</param>
        /// <returns>(Uygun mu, Uyarı listesi)</returns>
        public static (bool Uygun, List<string> Uyari) MesafeKontrol(
            List<Point2D> sprinklerler, double minAralikM, double maxAralikM)
        {
            var uyarilar = new List<string>();
            bool uygun = true;

            if (sprinklerler == null || sprinklerler.Count < 2)
                return (true, uyarilar);

            if (minAralikM < 0) minAralikM = 0;
            if (maxAralikM < 0) maxAralikM = double.MaxValue;

            for (int i = 0; i < sprinklerler.Count; i++)
            {
                for (int j = i + 1; j < sprinklerler.Count; j++)
                {
                    double mesafe = sprinklerler[i].Distance(sprinklerler[j]);
                    if (mesafe < minAralikM - 1e-9)
                    {
                        uygun = false;
                        uyarilar.Add($"Sprinkler {i}-{j}: mesafe {mesafe:F3}m < min {minAralikM}m");
                    }
                    else if (mesafe > maxAralikM + 1e-9)
                    {
                        uygun = false;
                        uyarilar.Add($"Sprinkler {i}-{j}: mesafe {mesafe:F3}m > max {maxAralikM}m");
                    }
                }
            }
            return (uygun, uyarilar);
        }
    }
}