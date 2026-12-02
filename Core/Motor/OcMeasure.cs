// ocERP/yeni proje portu: motor/measure.py (saf kısım)
// AutoCAD/ezdxf/UI bağımsız. Kendi Point2D/Segment tipleri (double).
using System;
using System.Collections.Generic;

namespace MetrajPanel.Core.Motor
{
    /// <summary>2B nokta (metre).</summary>
    public sealed class Point2D
    {
        public double X { get; set; }
        public double Y { get; set; }
        public Point2D() { }
        public Point2D(double x, double y) { X = x; Y = y; }
        public double Distance(Point2D other) =>
            Math.Sqrt((X - other.X) * (X - other.X) + (Y - other.Y) * (Y - other.Y));
    }

    /// <summary>Doğru parçası.</summary>
    public sealed class Segment
    {
        public Point2D Baslangic { get; set; } = new Point2D();
        public Point2D Bitis { get; set; } = new Point2D();
        public Segment() { }
        public Segment(Point2D baslangic, Point2D bitis) { Baslangic = baslangic; Bitis = bitis; }

        public double Uzunluk => Baslangic.Distance(Bitis);
        public Point2D OrtaNokta => new Point2D((Baslangic.X + Bitis.X) / 2.0, (Baslangic.Y + Bitis.Y) / 2.0);

        /// <summary>Segmentin x eksenine göre açısı (0–360 derece).</summary>
        public double AciDerece()
        {
            double dx = Bitis.X - Baslangic.X;
            double dy = Bitis.Y - Baslangic.Y;
            double a = Math.Atan2(dy, dx) * (180.0 / Math.PI);
            return ((a % 360.0) + 360.0) % 360.0;
        }
    }

    /// <summary>Ölçüm yardımcıları.</summary>
    public static class Olcum
    {
        public static double UzunlukToplam(IEnumerable<Segment> segmentler)
        {
            double t = 0;
            foreach (var s in segmentler) t += s.Uzunluk;
            return t;
        }

        /// <summary>Shoelace ile kapalı polyline alanı (m²).</summary>
        public static double AlanHesapla(IList<Point2D> kosegenler)
        {
            if (kosegenler == null || kosegenler.Count < 3) return 0.0;
            double alan = 0.0;
            int n = kosegenler.Count;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                alan += kosegenler[i].X * kosegenler[j].Y;
                alan -= kosegenler[j].X * kosegenler[i].Y;
            }
            return Math.Abs(alan) / 2.0;
        }

        public static int AdetHesapla(IEnumerable<object> bloklar)
        {
            int n = 0;
            foreach (var _ in bloklar) n++;
            return n;
        }
    }
}