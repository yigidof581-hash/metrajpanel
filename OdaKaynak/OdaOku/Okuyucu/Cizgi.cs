using System;
using Oda.DatabaseServices;
using Oda.Geometry;
using OdaOku.Model;

namespace OdaOku.Okuyucu
{
    /// <summary>Doğrusal varlıklar: Line, Polyline (bulge = yay dahil).</summary>
    internal static class Cizgi
    {
        public static EntityKaydi Line(Line ln, string ebeveyn, int derinlik)
        {
            EntityKaydi k = Ortak.Baslangic(ln, ebeveyn, derinlik);

            try { k.Uzunluk = ln.StartPoint.DistanceTo(ln.EndPoint); }
            catch { k.Uzunluk = Ortak.Uzunluk(ln); }

            try
            {
                Point3d a = ln.StartPoint;
                Point3d b = ln.EndPoint;
                k.KonumAta(a.X, a.Y, a.Z);
                k.ParcaEkle(a.X, a.Y, b.X, b.Y, k.Uzunluk);
            }
            catch { }

            Ortak.Kutu(ln, k);
            return k;
        }

        public static EntityKaydi Polyline(Polyline pl, string ebeveyn, int derinlik)
        {
            EntityKaydi k = Ortak.Baslangic(pl, ebeveyn, derinlik);

            try { k.Uzunluk = pl.Length; }
            catch { k.Uzunluk = Ortak.Uzunluk(pl); }

            // Uzunluk alınamadıysa köşe noktalarından topla
            if (k.Uzunluk <= 0.0)
            {
                try { k.Uzunluk = KoseToplami(pl); }
                catch { }
            }

            string not = null;
            try
            {
                if (pl.Closed) not = "kapali";
                if (pl.HasBulges) not = (not == null ? "" : not + "+") + "yay";
            }
            catch { }
            k.Not = not;

            try
            {
                if (pl.NumberOfVertices > 0)
                {
                    Point3d p = pl.GetPoint3dAt(0);
                    k.KonumAta(p.X, p.Y, p.Z);
                }
            }
            catch { }

            try { ParcalariEkle(pl, k); }
            catch { }

            Ortak.Kutu(pl, k);
            return k;
        }

        /// <summary>
        /// Polyline'ı köşe köşe parçalara böler. Geometri kiriş (chord), uzunluk ise
        /// mümkünse yay uzunluğudur (bulge'lu segmentlerde kiriş kısa kalır).
        /// </summary>
        private static void ParcalariEkle(Polyline pl, EntityKaydi k)
        {
            int n = pl.NumberOfVertices;
            if (n < 2) return;

            int son = pl.Closed ? n : n - 1;
            double toplanan = 0.0;

            for (int i = 0; i < son; i++)
            {
                int j = (i + 1) % n;
                Point3d a = pl.GetPoint3dAt(i);
                Point3d b = pl.GetPoint3dAt(j);

                double L = a.DistanceTo(b);

                // Yay varsa gerçek yay uzunluğunu dene (parametre = köşe indeksi)
                bool yay = false;
                try { yay = pl.HasBulges; } catch { }

                if (yay)
                {
                    try
                    {
                        double pa = pl.GetDistanceAtParameter(i);
                        double pb = pl.GetDistanceAtParameter(j);
                        double fark = Math.Abs(pb - pa);
                        if (fark > 0.0) L = fark;
                    }
                    catch { }
                }

                k.ParcaEkle(a.X, a.Y, b.X, b.Y, L);
                toplanan += L;
            }

            // Kapalı pollyline'da kapanış segmenti parametrelerin dışında kalır:
            // toplam uzunluk ile parça toplamı arasındaki farkı kapanışa ekle.
            if (pl.Closed && n >= 3 && k.Uzunluk > 0.0)
            {
                double kalan = k.Uzunluk - toplanan;
                if (kalan > 1e-6 && k.Parcalar != null && k.Parcalar.Count > 0)
                {
                    double[] ilk = k.Parcalar[k.Parcalar.Count - 1];
                    ilk[4] += kalan;
                }
            }
        }

        private static double KoseToplami(Polyline pl)
        {
            int n = pl.NumberOfVertices;
            if (n < 2) return 0.0;

            double toplam = 0.0;
            Point3d onceki = pl.GetPoint3dAt(0);

            for (int i = 1; i < n; i++)
            {
                Point3d simdiki = pl.GetPoint3dAt(i);
                toplam += onceki.DistanceTo(simdiki);
                onceki = simdiki;
            }

            if (pl.Closed)
            {
                Point3d ilk = pl.GetPoint3dAt(0);
                toplam += onceki.DistanceTo(ilk);
            }

            return toplam;
        }
    }
}
