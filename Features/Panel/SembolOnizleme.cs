// SembolOnizleme — ogrenilen sembolun kucuk resmini (PNG) uretir.
// Blok geometrisinden (cizgi/daire) 200x200 onizleme cizer; AutoCAD'e gerek yok.
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MetrajPanel.Features.Panel
{
    public static class SembolOnizleme
    {
        /// <summary>Onizleme verisinden PNG baytlari uretir. Veri bos ise null.</summary>
        public static byte[] PngUret(SembolOnizlemeVerisi veri, int boyut = 200)
        {
            if (veri == null || veri.BosMu) return null;

            try
            {
                double minX = double.MaxValue, minY = double.MaxValue;
                double maxX = double.MinValue, maxY = double.MinValue;

                void Nokta(double x, double y)
                {
                    if (double.IsNaN(x) || double.IsNaN(y) || double.IsInfinity(x) || double.IsInfinity(y)) return;
                    if (x < minX) minX = x;
                    if (y < minY) minY = y;
                    if (x > maxX) maxX = x;
                    if (y > maxY) maxY = y;
                }

                foreach (var c in veri.Cizgiler)
                {
                    Nokta(c[0], c[1]);
                    Nokta(c[2], c[3]);
                }
                foreach (var d in veri.Daireler)
                {
                    Nokta(d[0] - d[2], d[1] - d[2]);
                    Nokta(d[0] + d[2], d[1] + d[2]);
                }

                if (minX > maxX || minY > maxY) return null;

                double genislik = Math.Max(maxX - minX, 1e-6);
                double yukseklik = Math.Max(maxY - minY, 1e-6);
                const double kenar = 14.0;
                double kullanilabilir = boyut - 2 * kenar;
                if (kullanilabilir <= 1) return null;

                double olcek = Math.Min(kullanilabilir / genislik, kullanilabilir / yukseklik);
                double kayX = (boyut - genislik * olcek) / 2.0;
                double kayY = (boyut - yukseklik * olcek) / 2.0;

                // CAD y yukari, ekran y asagi: cevir.
                Point Cevir(double x, double y) =>
                    new Point(kayX + (x - minX) * olcek, boyut - (kayY + (y - minY) * olcek));

                var gorsel = new DrawingVisual();
                using (DrawingContext dc = gorsel.RenderOpen())
                {
                    dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, boyut, boyut));
                    var kalem = new Pen(new SolidColorBrush(Color.FromRgb(0x22, 0x33, 0x44)), 1.6);
                    kalem.Freeze();

                    foreach (var c in veri.Cizgiler)
                        dc.DrawLine(kalem, Cevir(c[0], c[1]), Cevir(c[2], c[3]));

                    foreach (var d in veri.Daireler)
                    {
                        Point merkez = Cevir(d[0], d[1]);
                        double r = Math.Abs(d[2] * olcek);
                        if (r > 0.2)
                            dc.DrawEllipse(null, kalem, merkez, r, r);
                    }
                }

                var hedef = new RenderTargetBitmap(boyut, boyut, 96, 96, PixelFormats.Pbgra32);
                hedef.Render(gorsel);

                var kodlayici = new PngBitmapEncoder();
                kodlayici.Frames.Add(BitmapFrame.Create(hedef));
                using (var akis = new MemoryStream())
                {
                    kodlayici.Save(akis);
                    return akis.ToArray();
                }
            }
            catch
            {
                return null;
            }
        }
    }
}
