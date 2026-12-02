namespace MetrajPanel.Core.Motor;

using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Geometri motoru — kesişim, segment bölme, düğüm kurma.
/// AutoCAD/eDXF/UI bağımsız. Mevcut Point2D/Segment/Dugum tiplerini kullanır.
/// </summary>
public static class OcGeometri
{
    /// <summary>
    /// Kesişim noktası veri taşıyıcısı.
    /// </summary>
    public sealed class KesisimSonuc
    {
        public double X { get; }
        public double Y { get; }
        public int Segment1Index { get; }
        public int Segment2Index { get; }

        public KesisimSonuc(double x, double y, int segment1Index, int segment2Index)
        {
            X = x;
            Y = y;
            Segment1Index = segment1Index;
            Segment2Index = segment2Index;
        }
    }

    private const double DefaultTolerans = 1e-9;
    private const double ParalelTolerans = 1e-12;

    /// <summary>
    /// Counter-clockwise testi: (b-a) × (c-a). Pozitifse solda, negatifse sağda.
    /// </summary>
    private static double Ccw(Point2D a, Point2D b, Point2D c)
    {
        return (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
    }

    /// <summary>
    /// Nokta p, p1-p2 segmenti arasında (kapsanan) mı?
    /// </summary>
    private static bool NoktaAradaMi(Point2D p1, Point2D p2, Point2D p, double tolerans)
    {
        return (Math.Min(p1.X, p2.X) - tolerans <= p.X && p.X <= Math.Max(p1.X, p2.X) + tolerans &&
                Math.Min(p1.Y, p2.Y) - tolerans <= p.Y && p.Y <= Math.Max(p1.Y, p2.Y) + tolerans);
    }

    /// <summary>
    /// İki segmentin birbirini kestiğini döndürür.
    /// </summary>
    public static bool KesisirMi(Segment s1, Segment s2, double tolerans = DefaultTolerans)
    {
        var a = s1.Baslangic;
        var b = s1.Bitis;
        var c = s2.Baslangic;
        var d = s2.Bitis;

        // Hızlı bounding box testi
        if (Math.Max(a.X, b.X) < Math.Min(c.X, d.X) - tolerans) return false;
        if (Math.Max(c.X, d.X) < Math.Min(a.X, b.X) - tolerans) return false;
        if (Math.Max(a.Y, b.Y) < Math.Min(c.Y, d.Y) - tolerans) return false;
        if (Math.Max(c.Y, d.Y) < Math.Min(a.Y, b.Y) - tolerans) return false;

        var d1 = Ccw(c, d, a);
        var d2 = Ccw(c, d, b);
        var d3 = Ccw(a, b, c);
        var d4 = Ccw(a, b, d);

        if (((d1 > tolerans && d2 < -tolerans) || (d1 < -tolerans && d2 > tolerans)) &&
            ((d3 > tolerans && d4 < -tolerans) || (d3 < -tolerans && d4 > tolerans)))
        {
            return true;
        }

        // Üçgen collinear ve overlap durumu
        if (Math.Abs(d1) <= tolerans && NoktaAradaMi(c, d, a, tolerans)) return true;
        if (Math.Abs(d2) <= tolerans && NoktaAradaMi(c, d, b, tolerans)) return true;
        if (Math.Abs(d3) <= tolerans && NoktaAradaMi(a, b, c, tolerans)) return true;
        if (Math.Abs(d4) <= tolerans && NoktaAradaMi(a, b, d, tolerans)) return true;

        return false;
    }

    /// <summary>
    /// İki segmentin kesişim noktasını döndürür. Paralel ise null.
    /// </summary>
    public static Point2D? KesisimNoktasi(Segment s1, Segment s2)
    {
        var x1 = s1.Baslangic.X;
        var y1 = s1.Baslangic.Y;
        var x2 = s1.Bitis.X;
        var y2 = s1.Bitis.Y;
        var x3 = s2.Baslangic.X;
        var y3 = s2.Baslangic.Y;
        var x4 = s2.Bitis.X;
        var y4 = s2.Bitis.Y;

        var den = (x1 - x2) * (y3 - y4) - (y1 - y2) * (x3 - x4);
        if (Math.Abs(den) < ParalelTolerans)
        {
            return null; // Paralel
        }

        var px = ((x1 * y2 - y1 * x2) * (x3 - x4) - (x1 - x2) * (x3 * y4 - y3 * x4)) / den;
        var py = ((x1 * y2 - y1 * x2) * (y3 - y4) - (y1 - y2) * (x3 * y4 - y3 * x4)) / den;

        return new Point2D(px, py);
    }

    /// <summary>
    /// Segmenti belirtilen noktada ikiye böler. Nokta segment dışında ise null.
    /// </summary>
    public static (Segment, Segment)? BolSegment(Segment s, Point2D nokta, double tolerans = DefaultTolerans)
    {
        if (!NoktaAradaMi(s.Baslangic, s.Bitis, nokta, tolerans))
        {
            return null;
        }
        return (new Segment(s.Baslangic, nokta), new Segment(nokta, s.Bitis));
    }

    /// <summary>
    /// İki segmentin aynı doğru üzerinde mi?
    /// </summary>
    public static bool KollinearMi(Segment s1, Segment s2, double tolerans = DefaultTolerans)
    {
        return (Math.Abs(Ccw(s1.Baslangic, s1.Bitis, s2.Baslangic)) <= tolerans &&
                Math.Abs(Ccw(s1.Baslangic, s1.Bitis, s2.Bitis)) <= tolerans);
    }

    /// <summary>
    /// İki segmentin aynı yönde mi işaret ettiği.
    /// </summary>
    private static bool AyniYonluMu(Segment s1, Segment s2)
    {
        return Math.Abs(s1.AciDerece() - s2.AciDerece()) < DefaultTolerans;
    }

    /// <summary>
    /// Kollinear ve aynı yönde olan bitişik segmentleri birleştirir.
    /// </summary>
    public static List<Segment> BirlestirKollinear(List<Segment> segmentler, double tolerans = 0.01)
    {
        if (segmentler == null || segmentler.Count == 0)
        {
            return new List<Segment>();
        }

        // Başlangıç noktasına göre grupla
        var gruplar = new Dictionary<(double, double), List<Segment>>();
        foreach (var s in segmentler)
        {
            var anahtar = (Math.Round(s.Baslangic.X, 6), Math.Round(s.Baslangic.Y, 6));
            if (!gruplar.ContainsKey(anahtar))
            {
                gruplar[anahtar] = new List<Segment>();
            }
            gruplar[anahtar].Add(s);
        }

        var sonuc = new List<Segment>();
        var islenen = new HashSet<int>();

        for (int i = 0; i < segmentler.Count; i++)
        {
            if (islenen.Contains(i)) continue;

            var s = segmentler[i];
            var zincir = new List<Segment> { s };
            islenen.Add(i);
            var current = s;

            while (true)
            {
                bool bulundu = false;
                for (int j = 0; j < segmentler.Count; j++)
                {
                    if (islenen.Contains(j)) continue;

                    var diger = segmentler[j];
                    if (diger.Baslangic.Distance(current.Bitis) <= tolerans &&
                        AyniYonluMu(current, diger) &&
                        KollinearMi(current, diger, tolerans))
                    {
                        zincir.Add(diger);
                        islenen.Add(j);
                        current = diger;
                        bulundu = true;
                        break;
                    }
                }
                if (!bulundu) break;
            }

            if (zincir.Count == 1)
            {
                sonuc.Add(zincir[0]);
            }
            else
            {
                // Zincirin en başlangıç ve en bitiş noktası
                var baslangic = zincir.OrderBy(z => z.Baslangic.X).First().Baslangic; // approximate, then by Y
                var bitis = zincir.OrderByDescending(z => z.Bitis.X).First().Bitis;

                // More precise: sort by X then Y
                var baslangicCandidates = zincir.Select(z => z.Baslangic).OrderBy(p => p.X).ThenBy(p => p.Y).First();
                var bitisCandidates = zincir.Select(z => z.Bitis).OrderByDescending(p => p.X).ThenByDescending(p => p.Y).First();

                sonuc.Add(new Segment(baslangicCandidates, bitisCandidates));
            }
        }

        return sonuc;
    }

    /// <summary>
    /// Uniform grid ile O(n) yakınında kesişim noktaları bulur.
    /// </summary>
    public static List<KesisimSonuc> UniformGridKesisim(List<Segment> segmentler, double hucreBoyutu)
    {
        if (segmentler == null || segmentler.Count == 0)
        {
            return new List<KesisimSonuc>();
        }

        var minX = segmentler.Min(s => Math.Min(s.Baslangic.X, s.Bitis.X));
        var minY = segmentler.Min(s => Math.Min(s.Baslangic.Y, s.Bitis.Y));

        var grid = new Dictionary<(int, int), List<int>>();
        for (int i = 0; i < segmentler.Count; i++)
        {
            var s = segmentler[i];
            var cx = (int)Math.Floor((Math.Min(s.Baslangic.X, s.Bitis.X) - minX) / hucreBoyutu);
            var cy = (int)Math.Floor((Math.Min(s.Baslangic.Y, s.Bitis.Y) - minY) / hucreBoyutu);

            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    var anahtar = (cx + dx, cy + dy);
                    if (!grid.ContainsKey(anahtar))
                    {
                        grid[anahtar] = new List<int>();
                    }
                    grid[anahtar].Add(i);
                }
            }
        }

        var kesisimler = new List<KesisimSonuc>();
        var gozlenen = new HashSet<(int, int)>();

        foreach (var indeksler in grid.Values)
        {
            for (int iIdx = 0; iIdx < indeksler.Count; iIdx++)
            {
                for (int jIdx = iIdx + 1; jIdx < indeksler.Count; jIdx++)
                {
                    var idx1 = indeksler[iIdx];
                    var idx2 = indeksler[jIdx];
                    var cift = (Math.Min(idx1, idx2), Math.Max(idx1, idx2));
                    if (gozlenen.Contains(cift)) continue;
                    gozlenen.Add(cift);

                    if (KesisirMi(segmentler[idx1], segmentler[idx2]))
                    {
                        var kn = KesisimNoktasi(segmentler[idx1], segmentler[idx2]);
                        if (kn != null)
                        {
                            kesisimler.Add(new KesisimSonuc(kn.X, kn.Y, idx1, idx2));
                        }
                    }
                }
            }
        }

        return kesisimler;
    }

    /// <summary>
    /// Kesişim noktalarında segmentleri bölüp düğümler oluşturur.
    /// </summary>
    public static List<Segment> DugumKur(List<Segment> segmentler, List<KesisimSonuc> kesisimler, double tolerans = 0.01)
    {
        var segmentKesisimler = new Dictionary<int, List<Point2D>>();
        for (int i = 0; i < segmentler.Count; i++)
        {
            segmentKesisimler[i] = new List<Point2D>();
        }

        foreach (var kn in kesisimler)
        {
            segmentKesisimler[kn.Segment1Index].Add(new Point2D(kn.X, kn.Y));
            segmentKesisimler[kn.Segment2Index].Add(new Point2D(kn.X, kn.Y));
        }

        var yeniSegmentler = new List<Segment>();
        for (int i = 0; i < segmentler.Count; i++)
        {
            var s = segmentler[i];
            var noktalar = new List<Point2D> { s.Baslangic, s.Bitis };
            if (segmentKesisimler.TryGetValue(i, out var kesisimNoktalari))
            {
                noktalar.AddRange(kesisimNoktalari);
            }

            // Benzersiz noktalar
            var benzersiz = new List<Point2D>();
            foreach (var p in noktalar)
            {
                var mevcut = benzersiz.Any(b => p.Distance(b) <= tolerans);
                if (!mevcut)
                {
                    benzersiz.Add(p);
                }
            }

            // Segment yönüne göre sırala
            var dx = Math.Abs(s.Bitis.X - s.Baslangic.X);
            var dy = Math.Abs(s.Bitis.Y - s.Baslangic.Y);

            if (dx >= dy)
            {
                benzersiz = benzersiz.OrderBy(p => p.X).ToList();
            }
            else
            {
                benzersiz = benzersiz.OrderBy(p => p.Y).ToList();
            }

            // Eşek segmentler oluştur
            for (int k = 0; k < benzersiz.Count - 1; k++)
            {
                yeniSegmentler.Add(new Segment(benzersiz[k], benzersiz[k + 1]));
            }
        }

        return yeniSegmentler;
    }
}