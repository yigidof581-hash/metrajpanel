// ocERP/yeni proje portu: motor/araçlar.py (saf kısım)
// Çeşitli yardımcı araçlar — AutoCAD/DXF bağımsız.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.Motor
{
    /// <summary>
    /// Çeşitli yardımcı araçlar — tüm işlemler saf C#; AutoCAD erişimi YOK.
    /// </summary>
    public static class OcAraclar
    {
        /// <summary>
        /// Kod listesine sıralı numara verir.
        /// </summary>
        public static List<(string Kod, int Numara)> Numaralandir(List<string> kodlar, string onEk = "")
        {
            var sonuc = new List<(string, int)>();
            if (kodlar == null) return sonuc;

            int sira = 1;
            foreach (var k in kodlar)
            {
                string kod = string.IsNullOrEmpty(onEk) ? k : onEk + k;
                sonuc.Add((kod, sira++));
            }
            return sonuc;
        }

        /// <summary>
        /// Bitrişik koridorları (segmentleri) birleştirir.
        /// </summary>
        public static List<Segment> KoridorBirlestir(List<Segment> segmentler, double tolerans = 0.1)
        {
            if (segmentler == null || segmentler.Count == 0)
                return new List<Segment>();

            var kalan = new List<Segment>(segmentler);
            var birlestirilmis = new List<Segment>();

            while (kalan.Count > 0)
            {
                var mevcut = kalan[0];
                kalan.RemoveAt(0);
                bool birlesti = true;

                while (birlesti)
                {
                    birlesti = false;
                    for (int i = kalan.Count - 1; i >= 0; i--)
                    {
                        if (BitrişikMi(mevcut, kalan[i], tolerans))
                        {
                            mevcut = Birlestir(mevcut, kalan[i]);
                            kalan.RemoveAt(i);
                            birlesti = true;
                        }
                    }
                }
                birlestirilmis.Add(mevcut);
            }

            return birlestirilmis;
        }

        /// <summary>
        /// Noktalardan koruma alanı (dikdörtgen buffer) çokgeni üretir.
        /// </summary>
        public static List<Point2D> KorumaAlaniTasarla(List<Point2D> noktalar, double yaricap)
        {
            if (noktalar == null || noktalar.Count == 0)
                return new List<Point2D>();

            double minX = noktalar.Min(p => p.X) - yaricap;
            double maxX = noktalar.Max(p => p.X) + yaricap;
            double minY = noktalar.Min(p => p.Y) - yaricap;
            double maxY = noktalar.Max(p => p.Y) + yaricap;

            return new List<Point2D>
            {
                new Point2D(minX, minY),
                new Point2D(maxX, minY),
                new Point2D(maxX, maxY),
                new Point2D(minX, maxY)
            };
        }

        /// <summary>
        /// Metin listesinde eski değeri yeni değerle değiştirir.
        /// </summary>
        public static List<string> YaziyiGuncelle(List<string> metinler, string eski, string yeni)
        {
            if (metinler == null) return new List<string>();
            return metinler.Select(m => m.Replace(eski, yeni)).ToList();
        }

        private static bool BitrişikMi(Segment s1, Segment s2, double tol)
        {
            return s1.Baslangic.Distance(s2.Baslangic) <= tol ||
                   s1.Baslangic.Distance(s2.Bitis) <= tol ||
                   s1.Bitis.Distance(s2.Baslangic) <= tol ||
                   s1.Bitis.Distance(s2.Bitis) <= tol;
        }

        private static Segment Birlestir(Segment s1, Segment s2)
        {
            var noktalar = new[] { s1.Baslangic, s1.Bitis, s2.Baslangic, s2.Bitis };
            var benzersiz = new List<Point2D>();
            foreach (var p in noktalar)
            {
                bool varMi = benzersiz.Any(b => b.Distance(p) <= 0.001);
                if (!varMi) benzersiz.Add(p);
            }

            if (benzersiz.Count == 2)
                return new Segment(benzersiz[0], benzersiz[1]);

            if (benzersiz.Count == 3)
            {
                var gruplar = noktalar.GroupBy(p => new { X = Math.Round(p.X, 3), Y = Math.Round(p.Y, 3) })
                                      .OrderByDescending(g => g.Count())
                                      .ToList();
                if (gruplar.Count >= 1 && gruplar[0].Count() >= 2)
                {
                    var ortakP = gruplar[0].First();
                    var geriKalan = benzersiz.Where(p => p.Distance(ortakP) > 0.001).ToList();
                    if (geriKalan.Count == 2)
                        return new Segment(geriKalan[0], geriKalan[1]);
                }
            }

            return s1;
        }
    }
}
