// Kotalı çakışma denetimi (v1): 2D çizimde kullanıcının elle girdiği kotlar
// üzerinden gerçek 3D çakışma tespiti. Kot girilmeyen kalem denetime girmez.
// AutoCAD/UI bağımsızdır; sadece nokta + kot alır.
using System;
using System.Collections.Generic;
using System.Globalization;
using MetrajPanel.Core;

namespace MetrajPanel.Core.Motor
{
    /// <summary>Çakışma denetimine girecek bir kalem (boru/tava) ve kotu.</summary>
    public sealed class KotKaydi
    {
        public string Handle { get; set; } = "";
        public string Layer { get; set; } = "";
        public Point2D Baslangic { get; set; } = new Point2D();
        public Point2D Bitis { get; set; } = new Point2D();
        public int? Dn { get; set; }
        public string Etiket { get; set; } = "";

        /// <summary>Kullanıcının elle girdiği kot (metre). Boş = denetime girmez.</summary>
        public string Kot { get; set; } = "";

        /// <summary>DataGrid gösterimi için DN metni.</summary>
        public string DnGoster => Dn.HasValue ? ("DN" + Dn.Value) : "";

        public double? KotDeger()
        {
            if (string.IsNullOrWhiteSpace(Kot)) return null;
            string s = Kot.Trim().Replace(',', '.');
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
                return v;
            return null;
        }
    }

    /// <summary>Tek bir çakışma bulgusu.</summary>
    public sealed class CakismaMaddesi
    {
        public string KalemA { get; set; } = "";
        public string KalemB { get; set; } = "";
        public double KotA { get; set; }
        public double KotB { get; set; }
        public double KotFark { get; set; }
        public string KesimNoktasi { get; set; } = "";
        public string Onem { get; set; } = "Çakışma";
    }

    /// <summary>Çakışma motoru.</summary>
    public static class CakismaMotoru
    {
        /// <summary>
        /// Kotu girilmiş kalemler arasında 2D kesişim + kot farkı kontrolü yapar.
        /// esikM: kot farkı bu değerden küçükse çakışma sayılır (metre).
        /// </summary>
        public static List<CakismaMaddesi> Denetle(IList<KotKaydi> kalemler, double esikM = 0.10)
        {
            var sonuc = new List<CakismaMaddesi>();
            if (kalemler == null) return sonuc;

            // Kotu girilmiş olanlar; koordinatlar çizim biriminde (kesişim için sorun değil).
            var girenler = new List<KotKaydi>();
            foreach (var k in kalemler)
                if (k.KotDeger().HasValue) girenler.Add(k);

            for (int i = 0; i < girenler.Count; i++)
            {
                var a = girenler[i];
                double kotA = a.KotDeger().Value;

                for (int j = i + 1; j < girenler.Count; j++)
                {
                    var b = girenler[j];

                    // Aynı AutoCAD nesnesi (aynı handle kökü) ise kendi kendine çakışmaz.
                    if (AyniNesne(a.Handle, b.Handle)) continue;

                    if (!Kesisim(a.Baslangic, a.Bitis, b.Baslangic, b.Bitis, out Point2D kn))
                        continue;

                    double kotB = b.KotDeger().Value;
                    double fark = Math.Abs(kotA - kotB);
                    if (fark > esikM) continue; // farklı kot = çakışma değil

                    sonuc.Add(new CakismaMaddesi
                    {
                        KalemA = a.Etiket,
                        KalemB = b.Etiket,
                        KotA = kotA,
                        KotB = kotB,
                        KotFark = fark,
                        KesimNoktasi = $"({kn.X:0.0}, {kn.Y:0.0})",
                        Onem = fark <= 0.02 ? "Kritik" : "Çakışma"
                    });
                }
            }

            return sonuc;
        }

        private static bool AyniNesne(string h1, string h2)
        {
            if (string.IsNullOrEmpty(h1) || string.IsNullOrEmpty(h2)) return false;
            // Segment handle'ları "123-1", "123-dn2" gibi olabilir; kök karşılaştır.
            int t1 = h1.IndexOf('-');
            int t2 = h2.IndexOf('-');
            string k1 = t1 > 0 ? h1.Substring(0, t1) : h1;
            string k2 = t2 > 0 ? h2.Substring(0, t2) : h2;
            return k1 == k2;
        }

        /// <summary>İki 2B segmentin kesişimi (dokunma/çakışma dahil).</summary>
        public static bool Kesisim(Point2D a1, Point2D a2, Point2D b1, Point2D b2, out Point2D nokta)
        {
            nokta = new Point2D();
            double d1 = Yon(b1, b2, a1);
            double d2 = Yon(b1, b2, a2);
            double d3 = Yon(a1, a2, b1);
            double d4 = Yon(a1, a2, b2);

            if (((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) &&
                ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0)))
            {
                double t = d1 / (d1 - d2);
                nokta = new Point2D(a1.X + (a2.X - a1.X) * t, a1.Y + (a2.Y - a1.Y) * t);
                return true;
            }

            // Eksenel/ucuca dokunma durumları.
            if (Math.Abs(d1) < 1e-9 && Ucda(a1, b1, b2)) { nokta = a1; return true; }
            if (Math.Abs(d2) < 1e-9 && Ucda(a2, b1, b2)) { nokta = a2; return true; }
            if (Math.Abs(d3) < 1e-9 && Ucda(b1, a1, a2)) { nokta = b1; return true; }
            if (Math.Abs(d4) < 1e-9 && Ucda(b2, a1, a2)) { nokta = b2; return true; }

            return false;
        }

        private static double Yon(Point2D a, Point2D b, Point2D c)
        {
            return (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        }

        private static bool Ucda(Point2D p, Point2D a, Point2D b)
        {
            return p.X >= Math.Min(a.X, b.X) - 1e-9 && p.X <= Math.Max(a.X, b.X) + 1e-9 &&
                   p.Y >= Math.Min(a.Y, b.Y) - 1e-9 && p.Y <= Math.Max(a.Y, b.Y) + 1e-9;
        }
    }
}