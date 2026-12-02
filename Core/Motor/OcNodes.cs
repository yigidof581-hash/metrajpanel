// ocERP/yeni proje portu: motor/nodes.py (hizli ve dogru kısım)
// Segment uçlarını tolerans içinde birleştirip düğüm kurar. AutoCAD bağımsız.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.Motor
{
    /// <summary>Düğüm: birleşen segment uçları + açılar.</summary>
    public sealed class Dugum
    {
        public Point2D Konum { get; set; } = new Point2D();
        public List<Segment> BagliSegmentler { get; set; } = new List<Segment>();
        public List<double> AciDizisi { get; set; } = new List<double>();
        public int SegmentSayisi => BagliSegmentler.Count;
    }

    public static class DugumKurma
    {
        /// <summary>
        /// Segment uçlarını tolerans içinde birleştirip düğüm kurar.
        /// X sıralı listede yalnızca tolerans mesafesindeki komşular kontrol edilir;
        /// segment bağlantıları tek geçişte dictionary ile kurulur.
        /// </summary>
        public static List<Dugum> DugumKur(IList<Segment> segmentler, double tolerans = 0.01)
        {
            if (segmentler == null || segmentler.Count == 0)
                return new List<Dugum>();

            // 1) Tüm uç noktaları topla ve X'e gore sirala.
            var tumNoktalar = new List<Point2D>(segmentler.Count * 2);
            foreach (var s in segmentler)
            {
                tumNoktalar.Add(s.Baslangic);
                tumNoktalar.Add(s.Bitis);
            }

            var sirali = tumNoktalar
                .Select((p, i) => new { p, i })
                .OrderBy(x => Math.Round(x.p.X, 6))
                .ThenBy(x => Math.Round(x.p.Y, 6))
                .ToList();

            // 2) Tolerans içinde benzersiz noktalari bul.
            var benzersiz = new List<Point2D>();
            var grupIndeks = new int[tumNoktalar.Count];

            for (int i = 0; i < sirali.Count; i++)
            {
                int idx = sirali[i].i;
                bool bulundu = false;

                // X sirali oldugu icin geriye dogru yalnizca tolerans yakinligindakiler.
                for (int j = i - 1; j >= 0; j--)
                {
                    if (sirali[i].p.X - sirali[j].p.X > tolerans)
                        break;

                    int b = grupIndeks[sirali[j].i];
                    if (sirali[i].p.Distance(benzersiz[b]) <= tolerans)
                    {
                        grupIndeks[idx] = b;
                        bulundu = true;
                        break;
                    }
                }

                if (!bulundu)
                {
                    grupIndeks[idx] = benzersiz.Count;
                    benzersiz.Add(sirali[i].p);
                }
            }

            // 3) Her benzersiz noktaya bagli segmentleri tek geçiste kur.
            var baglantilar = new Dictionary<int, List<Segment>>();
            for (int j = 0; j < segmentler.Count; j++)
            {
                int g1 = grupIndeks[j * 2];
                int g2 = grupIndeks[j * 2 + 1];

                if (!baglantilar.TryGetValue(g1, out var l1))
                {
                    l1 = new List<Segment>();
                    baglantilar[g1] = l1;
                }
                l1.Add(segmentler[j]);

                if (g2 != g1)
                {
                    if (!baglantilar.TryGetValue(g2, out var l2))
                    {
                        l2 = new List<Segment>();
                        baglantilar[g2] = l2;
                    }
                    l2.Add(segmentler[j]);
                }
            }

            var dugumler = new List<Dugum>(baglantilar.Count);
            foreach (var kvp in baglantilar)
            {
                var bagli = kvp.Value;
                dugumler.Add(new Dugum
                {
                    Konum = benzersiz[kvp.Key],
                    BagliSegmentler = bagli,
                    AciDizisi = bagli.Select(s => s.AciDerece()).ToList()
                });
            }

            return dugumler;
        }

        /// <summary>İki segment arasındaki açık açı (0–180 derece).</summary>
        public static double IkiSegmentArasiAci(Segment s1, Segment s2)
        {
            double a1 = s1.AciDerece();
            double a2 = s2.AciDerece();
            double fark = Math.Abs(a1 - a2) % 360.0;
            return Math.Min(fark, 360.0 - fark);
        }
    }
}
