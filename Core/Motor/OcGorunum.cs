// ocERP/yeni proje portu: motor/gorunum.py (saf kısım)
// 2D/3D görünüm yönetimi + UCSI modülü — AutoCAD bağımsız.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.Motor
{
    /// <summary>Görünüm yönü seçenekleri.</summary>
    public enum GorunumYonu
    {
        Ustten,      // Plan (XY düzlemi, +Z bakan)
        Karsidan,    // Cephe (XZ düzlemi, -Y bakan)
        Soldan,      // Yan cephe (YZ düzlemi, -X bakan)
        Izometrik    // İzometrik (3 eksen eşit açılı)
    }

    /// <summary>UCS (Kullanıcı Koordinat Sistemi) değerleri.</summary>
    public sealed class UCSIDegerleri
    {
        /// <summary>Açısal değerler (derece): X, Y, Z eksenleri etrafında döndürme.</summary>
        public Point3D Acisal { get; set; } = new Point3D(0, 0, 0);

        /// <summary>Ölçek faktörleri: X, Y, Z eksenleri için ölçek.</summary>
        public Point3D Olcek { get; set; } = new Point3D(1, 1, 1);

        /// <summary>Yön vektörü (normalize): görünümün baktığı yön.</summary>
        public Point3D YonVektoru { get; set; } = new Point3D(0, 0, 1);

        /// <summary>Orjin noktası (3D).</summary>
        public Point3D Orjin { get; set; } = new Point3D(0, 0, 0);

        /// <summary>X ekseni vektörü (normalize).</summary>
        public Point3D XEksen { get; set; } = new Point3D(1, 0, 0);

        /// <summary>Y ekseni vektörü (normalize).</summary>
        public Point3D YEksen { get; set; } = new Point3D(0, 1, 0);

        /// <summary>Z ekseni vektörü (normalize).</summary>
        public Point3D ZEksen { get; set; } = new Point3D(0, 0, 1);

        /// <summary>Varsayılan UCS (Dünya koordinat sistemi).</summary>
        public static UCSIDegerleri Varsayilan => new UCSIDegerleri();

        /// <summary>Görünüm yönüne göre UCS hesaplar.</summary>
        public static UCSIDegerleri Olustur(GorunumYonu yon, Point3D orjin = null, Point3D acisal = null, Point3D olcek = null)
        {
            var ucs = new UCSIDegerleri();
            ucs.Orjin = orjin ?? new Point3D(0, 0, 0);
            ucs.Acisal = acisal ?? new Point3D(0, 0, 0);
            ucs.Olcek = olcek ?? new Point3D(1, 1, 1);

            switch (yon)
            {
                case GorunumYonu.Ustten:
                    ucs.YonVektoru = new Point3D(0, 0, 1);
                    ucs.XEksen = new Point3D(1, 0, 0);
                    ucs.YEksen = new Point3D(0, 1, 0);
                    ucs.ZEksen = new Point3D(0, 0, 1);
                    break;
                case GorunumYonu.Karsidan:
                    ucs.YonVektoru = new Point3D(0, -1, 0);
                    ucs.XEksen = new Point3D(1, 0, 0);
                    ucs.YEksen = new Point3D(0, 0, 1);
                    ucs.ZEksen = new Point3D(0, -1, 0);
                    break;
                case GorunumYonu.Soldan:
                    ucs.YonVektoru = new Point3D(-1, 0, 0);
                    ucs.XEksen = new Point3D(0, 1, 0);
                    ucs.YEksen = new Point3D(0, 0, 1);
                    ucs.ZEksen = new Point3D(-1, 0, 0);
                    break;
                case GorunumYonu.Izometrik:
                    // İzometrik: 3 eksen 120° açıyla, normalize edilmiş
                    double iso = 1.0 / Math.Sqrt(3.0);
                    ucs.YonVektoru = new Point3D(iso, iso, iso);
                    ucs.XEksen = new Point3D(1.0 / Math.Sqrt(2.0), -1.0 / Math.Sqrt(2.0), 0);
                    ucs.YEksen = new Point3D(1.0 / Math.Sqrt(6.0), 1.0 / Math.Sqrt(6.0), -2.0 / Math.Sqrt(6.0));
                    ucs.ZEksen = new Point3D(iso, iso, iso);
                    break;
            }

            // Açısal döndürme uygula (varsa)
            if (ucs.Acisal.X != 0 || ucs.Acisal.Y != 0 || ucs.Acisal.Z != 0)
            {
                ucs = UygulaDondurme(ucs);
            }

            // Ölçek uygula
            ucs.XEksen = new Point3D(ucs.XEksen.X * ucs.Olcek.X, ucs.XEksen.Y * ucs.Olcek.X, ucs.XEksen.Z * ucs.Olcek.X);
            ucs.YEksen = new Point3D(ucs.YEksen.X * ucs.Olcek.Y, ucs.YEksen.Y * ucs.Olcek.Y, ucs.YEksen.Z * ucs.Olcek.Y);
            ucs.ZEksen = new Point3D(ucs.ZEksen.X * ucs.Olcek.Z, ucs.ZEksen.Y * ucs.Olcek.Z, ucs.ZEksen.Z * ucs.Olcek.Z);

            return ucs;
        }

        private static UCSIDegerleri UygulaDondurme(UCSIDegerleri ucs)
        {
            // Basit Euler döndürme (X, sonra Y, sonra Z)
            var xEksen = ucs.XEksen;
            var yEksen = ucs.YEksen;
            var zEksen = ucs.ZEksen;

            // X etrafında döndür
            if (ucs.Acisal.X != 0)
            {
                double rad = ucs.Acisal.X * Math.PI / 180.0;
                double cos = Math.Cos(rad);
                double sin = Math.Sin(rad);
                yEksen = new Point3D(yEksen.X, yEksen.Y * cos - yEksen.Z * sin, yEksen.Y * sin + yEksen.Z * cos);
                zEksen = new Point3D(zEksen.X, zEksen.Y * cos - zEksen.Z * sin, zEksen.Y * sin + zEksen.Z * cos);
            }

            // Y etrafında döndür
            if (ucs.Acisal.Y != 0)
            {
                double rad = ucs.Acisal.Y * Math.PI / 180.0;
                double cos = Math.Cos(rad);
                double sin = Math.Sin(rad);
                xEksen = new Point3D(xEksen.X * cos + xEksen.Z * sin, xEksen.Y, -xEksen.X * sin + xEksen.Z * cos);
                zEksen = new Point3D(zEksen.X * cos + zEksen.Z * sin, zEksen.Y, -zEksen.X * sin + zEksen.Z * cos);
            }

            // Z etrafında döndür
            if (ucs.Acisal.Z != 0)
            {
                double rad = ucs.Acisal.Z * Math.PI / 180.0;
                double cos = Math.Cos(rad);
                double sin = Math.Sin(rad);
                xEksen = new Point3D(xEksen.X * cos - xEksen.Y * sin, xEksen.X * sin + xEksen.Y * cos, xEksen.Z);
                yEksen = new Point3D(yEksen.X * cos - yEksen.Y * sin, yEksen.X * sin + yEksen.Y * cos, yEksen.Z);
            }

            // Normalize et
            ucs.XEksen = Normalize(xEksen);
            ucs.YEksen = Normalize(yEksen);
            ucs.ZEksen = Normalize(zEksen);
            ucs.YonVektoru = Normalize(ucs.ZEksen); // Yön vektörü Z eksenine paralel

            return ucs;
        }

        private static Point3D Normalize(Point3D v)
        {
            double len = Math.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);
            if (len == 0) return new Point3D(0, 0, 0);
            return new Point3D(v.X / len, v.Y / len, v.Z / len);
        }

        /// <summary>3D noktayı UCS'e göre 2D'ye projekte eder (görünüm düzlemine).</summary>
        public Point2D ProjeKta2D(Point3D nokta)
        {
            // Noktayı orjine göre kaydır
            double dx = nokta.X - Orjin.X;
            double dy = nokta.Y - Orjin.Y;
            double dz = nokta.Z - Orjin.Z;

            // UCS eksenlerine projeksiyon (dot product)
            double u = dx * XEksen.X + dy * XEksen.Y + dz * XEksen.Z;
            double v = dx * YEksen.X + dy * YEksen.Y + dz * YEksen.Z;
            // w = dx * ZEksen.X + dy * ZEksen.Y + dz * ZEksen.Z; // derinlik, 2D'de kullanmaz

            return new Point2D(u, v);
        }

        /// <summary>2D noktayı UCS'e göre 3D'ye ters projeksiyon (yaklaşık).</summary>
        public Point3D TersProjeKta3D(Point2D nokta2d, double derinlik = 0)
        {
            double x = Orjin.X + nokta2d.X * XEksen.X + nokta2d.Y * YEksen.X + derinlik * ZEksen.X;
            double y = Orjin.Y + nokta2d.X * XEksen.Y + nokta2d.Y * YEksen.Y + derinlik * ZEksen.Y;
            double z = Orjin.Z + nokta2d.X * XEksen.Z + nokta2d.Y * YEksen.Z + derinlik * ZEksen.Z;
            return new Point3D(x, y, z);
        }
    }

    /// <summary>3D nokta (double).</summary>
    public sealed class Point3D
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }

        public Point3D() { }
        public Point3D(double x, double y, double z) { X = x; Y = y; Z = z; }

        public double Distance(Point3D other) =>
            Math.Sqrt((X - other.X) * (X - other.X) + (Y - other.Y) * (Y - other.Y) + (Z - other.Z) * (Z - other.Z));

        public override string ToString() => $"({X:F3}, {Y:F3}, {Z:F3})";
    }

    /// <summary>Görünüm ayarları.</summary>
    public sealed class GorunumAyarlari
    {
        public GorunumYonu Yon { get; set; } = GorunumYonu.Ustten;
        public UCSIDegerleri UCSI { get; set; } = UCSIDegerleri.Varsayilan;
        public double Olcek { get; set; } = 1.0;
        public bool IzgaraGoster { get; set; } = true;
        public bool EksenGoster { get; set; } = true;

        public static GorunumAyarlari Varsayilan => new GorunumAyarlari();
    }

    /// <summary>Görünüm üreten sonucu.</summary>
    public sealed class GorunumSonucu
    {
        public List<Point2D> Noktalar2D { get; set; } = new List<Point2D>();
        public List<Segment3D> Hatlar3D { get; set; } = new List<Segment3D>();
        public UCSIDegerleri KullanilanUCS { get; set; }
        public GorunumYonu Yon { get; set; }
        public double Olcek { get; set; }
        public Dictionary<string, object> Metadata { get; set; } = new Dictionary<string, object>();
    }

    /// <summary>3D segment (hat).</summary>
    public sealed class Segment3D
    {
        public Point3D Baslangic { get; set; } = new Point3D();
        public Point3D Bitis { get; set; } = new Point3D();
        public string Id { get; set; } = "";
        public string Tip { get; set; } = ""; // "boru", "destek", "ekipman"
        public int? Dn { get; set; }
    }

    /// <summary>Görünüm motoru — saf hesaplama, AutoCAD erişimi YOK.</summary>
    public static class OcGorunum
    {
        /// <summary>
        /// 3D nokta listesinden görünüm üretir (2D projeksiyon + UCS).
        /// </summary>
        public static GorunumSonucu GorunumUret(List<Point3D> noktalar3D, GorunumAyarlari ayarlar = null)
        {
            if (noktalar3D == null || noktalar3D.Count == 0)
                return new GorunumSonucu { Noktalar2D = new List<Point2D>(), Hatlar3D = new List<Segment3D>() };

            var a = ayarlar ?? GorunumAyarlari.Varsayilan;
            var ucs = UCSIDegerleri.Olustur(a.Yon);
            
            // Ayarlar üzerinden UCS özelleştirme
            if (a.UCSI != null)
            {
                ucs.Orjin = a.UCSI.Orjin;
                ucs.Acisal = a.UCSI.Acisal;
                ucs.Olcek = a.UCSI.Olcek;
                // Yeniden hesapla
                ucs = UCSIDegerleri.Olustur(a.Yon, ucs.Orjin, ucs.Acisal, ucs.Olcek);
            }

            var sonuc = new GorunumSonucu
            {
                Yon = a.Yon,
                Olcek = a.Olcek,
                KullanilanUCS = ucs
            };

            // 3D noktaları 2D'ye projekte et
            foreach (var p3d in noktalar3D)
            {
                var p2d = ucs.ProjeKta2D(p3d);
                // Ölçek uygula
                p2d.X *= a.Olcek;
                p2d.Y *= a.Olcek;
                sonuc.Noktalar2D.Add(p2d);
            }

            // Metadata
            sonuc.Metadata["NoktaSayisi"] = noktalar3D.Count;
            sonuc.Metadata["UCS_Orjin"] = ucs.Orjin.ToString();
            sonuc.Metadata["UCS_YonVektoru"] = ucs.YonVektoru.ToString();

            return sonuc;
        }

        /// <summary>
        /// 3D segment (hat) listesinden görünüm üretir.
        /// </summary>
        public static GorunumSonucu GorunumUret(List<Segment3D> hatlar3D, GorunumAyarlari ayarlar = null)
        {
            if (hatlar3D == null || hatlar3D.Count == 0)
                return new GorunumSonucu { Noktalar2D = new List<Point2D>(), Hatlar3D = new List<Segment3D>() };

            var a = ayarlar ?? GorunumAyarlari.Varsayilan;
            var ucs = UCSIDegerleri.Olustur(a.Yon);

            if (a.UCSI != null)
            {
                ucs.Orjin = a.UCSI.Orjin;
                ucs.Acisal = a.UCSI.Acisal;
                ucs.Olcek = a.UCSI.Olcek;
                ucs = UCSIDegerleri.Olustur(a.Yon, ucs.Orjin, ucs.Acisal, ucs.Olcek);
            }

            var sonuc = new GorunumSonucu
            {
                Yon = a.Yon,
                Olcek = a.Olcek,
                KullanilanUCS = ucs,
                Hatlar3D = new List<Segment3D>(hatlar3D)
            };

            // Segment uç noktalarını topla ve projekte et
            var tumNoktalar = new List<Point3D>();
            foreach (var seg in hatlar3D)
            {
                tumNoktalar.Add(seg.Baslangic);
                tumNoktalar.Add(seg.Bitis);
            }

            foreach (var p3d in tumNoktalar)
            {
                var p2d = ucs.ProjeKta2D(p3d);
                p2d.X *= a.Olcek;
                p2d.Y *= a.Olcek;
                sonuc.Noktalar2D.Add(p2d);
            }

            sonuc.Metadata["SegmentSayisi"] = hatlar3D.Count;
            sonuc.Metadata["UCS_Orjin"] = ucs.Orjin.ToString();

            return sonuc;
        }

        /// <summary>
        /// Point2D listesinden 3D'ye yükseltip görünüm üretir (Z=0 varsayılan).
        /// </summary>
        public static GorunumSonucu GorunumUret2D(List<Point2D> noktalar2D, GorunumAyarlari ayarlar = null)
        {
            var noktalar3D = noktalar2D.Select(p => new Point3D(p.X, p.Y, 0)).ToList();
            return GorunumUret(noktalar3D, ayarlar);
        }

        /// <summary>
        /// Belirli bir UCS ile nokta dönüşümü (tek nokta).
        /// </summary>
        public static Point2D NoktaDonustur(Point3D nokta3D, UCSIDegerleri ucs, double olcek = 1.0)
        {
            var p2d = ucs.ProjeKta2D(nokta3D);
            p2d.X *= olcek;
            p2d.Y *= olcek;
            return p2d;
        }

        /// <summary>
        /// UCS matrisini (4x4) hesaplar — AutoCAD/UCS entegrasyonu için.
        /// </summary>
        public static double[,] UCSMatrisHesapla(UCSIDegerleri ucs)
        {
            // Sütun-major: [Xeksen, Yeksen, Zeksen, Orjin]
            var m = new double[4, 4];
            m[0, 0] = ucs.XEksen.X; m[1, 0] = ucs.XEksen.Y; m[2, 0] = ucs.XEksen.Z; m[3, 0] = 0;
            m[0, 1] = ucs.YEksen.X; m[1, 1] = ucs.YEksen.Y; m[2, 1] = ucs.YEksen.Z; m[3, 1] = 0;
            m[0, 2] = ucs.ZEksen.X; m[1, 2] = ucs.ZEksen.Y; m[2, 2] = ucs.ZEksen.Z; m[3, 2] = 0;
            m[0, 3] = ucs.Orjin.X;  m[1, 3] = ucs.Orjin.Y;  m[2, 3] = ucs.Orjin.Z;  m[3, 3] = 1;
            return m;
        }
    }
}