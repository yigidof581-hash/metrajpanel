using System;
using Oda.DatabaseServices;
using Oda.Geometry;
using OdaOku.Model;

namespace OdaOku.Okuyucu
{
    /// <summary>Eğrisel varlıklar: Arc, Circle, Ellipse, Spline.</summary>
    internal static class Egriler
    {
        public static EntityKaydi Arc(Arc arc, string ebeveyn, int derinlik)
        {
            EntityKaydi k = Ortak.Baslangic(arc, ebeveyn, derinlik);

            try { k.Uzunluk = arc.Length; }
            catch
            {
                try { k.Uzunluk = Math.Abs(arc.Radius * arc.TotalAngle); }
                catch { k.Uzunluk = Ortak.Uzunluk(arc); }
            }

            try { k.KonumAta(arc.Center.X, arc.Center.Y, arc.Center.Z); }
            catch { }

            Ortak.Kutu(arc, k);
            return k;
        }

        public static EntityKaydi Circle(Circle c, string ebeveyn, int derinlik)
        {
            EntityKaydi k = Ortak.Baslangic(c, ebeveyn, derinlik);

            try { k.Uzunluk = c.Circumference; }
            catch
            {
                try { k.Uzunluk = 2.0 * Math.PI * c.Radius; }
                catch { k.Uzunluk = Ortak.Uzunluk(c); }
            }

            // Daire alanı: metrajda kapalı profil olarak işe yarar
            try { k.Alan = Math.PI * c.Radius * c.Radius; }
            catch { }

            try { k.KonumAta(c.Center.X, c.Center.Y, c.Center.Z); }
            catch { }

            Ortak.Kutu(c, k);
            return k;
        }

        public static EntityKaydi Ellipse(Ellipse e, string ebeveyn, int derinlik)
        {
            EntityKaydi k = Ortak.Baslangic(e, ebeveyn, derinlik);

            k.Uzunluk = Ortak.Uzunluk(e);

            if (k.Uzunluk <= 0.0)
            {
                try
                {
                    double a = e.MajorRadius;
                    double b = e.MinorRadius;
                    double tam = Ramanujan(a, b);
                    double oran = (e.EndParam - e.StartParam) / (2.0 * Math.PI);
                    if (oran <= 0.0 || oran > 1.0001) oran = 1.0;
                    k.Uzunluk = tam * oran;
                    k.Not = "yaklasik";
                }
                catch { }
            }

            try { k.KonumAta(e.Center.X, e.Center.Y, e.Center.Z); }
            catch { }

            Ortak.Kutu(e, k);
            return k;
        }

        public static EntityKaydi Spline(Spline s, string ebeveyn, int derinlik)
        {
            EntityKaydi k = Ortak.Baslangic(s, ebeveyn, derinlik);

            k.Uzunluk = Ortak.Uzunluk(s);

            if (k.Uzunluk <= 0.0)
            {
                try
                {
                    int n = s.NumControlPoints;
                    double toplam = 0.0;
                    for (int i = 1; i < n; i++)
                    {
                        Point3d a = s.GetControlPointAt(i - 1);
                        Point3d b = s.GetControlPointAt(i);
                        toplam += a.DistanceTo(b);
                    }
                    k.Uzunluk = toplam;
                    k.Not = "yaklasik";
                }
                catch { }
            }

            try
            {
                if (s.NumControlPoints > 0)
                {
                    Point3d p = s.GetControlPointAt(0);
                    k.KonumAta(p.X, p.Y, p.Z);
                }
            }
            catch { }

            Ortak.Kutu(s, k);
            return k;
        }

        /// <summary>Ramanujan yaklaşımı: elips çevresi.</summary>
        private static double Ramanujan(double a, double b)
        {
            double h = ((a - b) * (a - b)) / ((a + b) * (a + b));
            return Math.PI * (a + b) * (1.0 + (3.0 * h) / (10.0 + Math.Sqrt(4.0 - 3.0 * h)));
        }
    }
}
