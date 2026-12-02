// ocERP/yeni proje portu: motor/mahal.py (saf kısım)
// Mahal/alan yönetimi — AutoCAD bağımsız.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.Motor
{
    /// <summary>Mahal (alan) bilgisi.</summary>
    public sealed class MahalBilgisi
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);
        public string Ad { get; set; } = "";
        public string Kat { get; set; } = "";
        public double AlanM2 { get; set; }
        public Point2D UstNokta { get; set; } = new Point2D();
        public Point2D AltNokta { get; set; } = new Point2D();
        public bool IsilmayanMi { get; set; }
        public string Numara { get; set; } = "";
        public double SicaklikFarkiK { get; set; } = 20.0;
    }

    /// <summary>Mahal motoru — saf mantık.</summary>
    public static class MahalMotoru
    {
        private static readonly List<MahalBilgisi> _mahal = new List<MahalBilgisi>();

        public static void Temizle() => _mahal.Clear();

        /// <summary>Yeni mahal ekler.</summary>
        public static MahalBilgisi Ekle(string ad, string kat, double alanM2, Point2D ust, Point2D alt, bool isilmayan = false)
        {
            if (string.IsNullOrWhiteSpace(ad)) throw new ArgumentException("Mahal adı boş olamaz.", nameof(ad));
            if (alanM2 < 0) throw new ArgumentOutOfRangeException(nameof(alanM2));
            var m = new MahalBilgisi
            {
                Ad = ad.Trim(),
                Kat = kat ?? "",
                AlanM2 = alanM2,
                UstNokta = ust ?? new Point2D(),
                AltNokta = alt ?? new Point2D(),
                IsilmayanMi = isilmayan
            };
            _mahal.Add(m);
            return m;
        }

        /// <summary>Poligon noktalarından alan (m²) hesaplar (shoelace).</summary>
        public static double AlanHesapla(IEnumerable<Point2D> noktalar)
        {
            if (noktalar == null) return 0;
            var pts = noktalar.ToList();
            if (pts.Count < 3) return 0;
            double toplam = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                var p1 = pts[i];
                var p2 = pts[(i + 1) % pts.Count];
                toplam += p1.X * p2.Y - p2.X * p1.Y;
            }
            return Math.Round(Math.Abs(toplam) / 2.0, 2);
        }

        /// <summary>Isılmayan mahalleri tespit eder (IsilmayanMi=true olanlar).</summary>
        public static List<MahalBilgisi> IsilmayanlariTespit()
        {
            return _mahal.Where(m => m.IsilmayanMi).ToList();
        }

        /// <summary>Mahal numaralarını günceller (Kod-001 formatı).</summary>
        public static void NumaralariGuncelle(string onEk = "M")
        {
            int sira = 1;
            foreach (var m in _mahal.OrderBy(m => m.Kat).ThenBy(m => m.Ad))
            {
                m.Numara = $"{onEk}-{sira:D3}";
                sira++;
            }
        }

        /// <summary>Tüm mahalleri listeler.</summary>
        public static List<MahalBilgisi> Listele() => new List<MahalBilgisi>(_mahal);

        /// <summary>Kata göre mahalleri listeler.</summary>
        public static List<MahalBilgisi> Listele(string kat)
        {
            return _mahal.Where(m => m.Kat == kat).ToList();
        }

        /// <summary>Mahal özetini döner.</summary>
        public static (int Adet, double ToplamAlan, int Isilmayan) Ozetle()
        {
            return (_mahal.Count, Math.Round(_mahal.Sum(m => m.AlanM2), 2), _mahal.Count(m => m.IsilmayanMi));
        }
    }
}