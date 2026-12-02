using System;
using System.Reflection;
using Oda.DatabaseServices;
using OdaOku.Model;

namespace OdaOku.Okuyucu
{
    /// <summary>Diğer varlıklar: Hatch, Region, Solid3d, DBPoint, Face ve genel yedek.</summary>
    internal static class Diger
    {
        public static EntityKaydi Hatch(Hatch h, string ebeveyn, int derinlik)
        {
            EntityKaydi k = Ortak.Baslangic(h, ebeveyn, derinlik);

            try { k.Alan = h.Area; }
            catch { }

            try
            {
                if (h.NumberOfLoops > 1) k.Not = h.NumberOfLoops + " dongu";
            }
            catch { }

            Ortak.Kutu(h, k);
            return k;
        }

        public static EntityKaydi Region(Region r, string ebeveyn, int derinlik)
        {
            EntityKaydi k = Ortak.Baslangic(r, ebeveyn, derinlik);

            try { k.Alan = r.Area; }
            catch { }

            try { k.Uzunluk = r.Perimeter; }
            catch { }

            Ortak.Kutu(r, k);
            return k;
        }

        public static EntityKaydi Solid(Solid3d s, string ebeveyn, int derinlik)
        {
            EntityKaydi k = Ortak.Baslangic(s, ebeveyn, derinlik);

            try { k.Alan = s.Area; }
            catch { }

            k.Hacim = HacimOku(s);
            if (k.Hacim <= 0.0) k.Not = "hacim okunamadi";

            Ortak.Kutu(s, k);
            return k;
        }

        public static EntityKaydi Nokta(DBPoint p, string ebeveyn, int derinlik)
        {
            EntityKaydi k = Ortak.Baslangic(p, ebeveyn, derinlik);

            try { k.KonumAta(p.Position.X, p.Position.Y, p.Position.Z); }
            catch { }

            Ortak.Kutu(p, k);
            return k;
        }

        public static EntityKaydi Yuz(Face f, string ebeveyn, int derinlik)
        {
            EntityKaydi k = Ortak.Baslangic(f, ebeveyn, derinlik);
            k.Not = "geometri cikarilmadi";
            Ortak.Kutu(f, k);
            return k;
        }

        /// <summary>Tanınmayan varlık: sınır kutusu + eğriyse uzunluk.</summary>
        public static EntityKaydi Genel(Entity ent, string ebeveyn, int derinlik)
        {
            EntityKaydi k = Ortak.Baslangic(ent, ebeveyn, derinlik);

            Curve c = ent as Curve;
            if (c != null) k.Uzunluk = Ortak.Uzunluk(c);

            Ortak.Kutu(ent, k);
            return k;
        }

        /// <summary>
        /// Solid3d hacmi: MassProperties.Volume. Üye adı sürümden sürüme değişebildiği için
        /// derleme zamanında bağlanmaz, yansıma ile okunur; bulunamazsa 0 döner.
        /// </summary>
        private static double HacimOku(Solid3d s)
        {
            try
            {
                object mp = s.MassProperties;
                if (mp == null) return 0.0;

                PropertyInfo pi = mp.GetType().GetProperty("Volume");
                if (pi == null) return 0.0;

                object v = pi.GetValue(mp, null);
                if (v == null) return 0.0;

                double d = Convert.ToDouble(v);
                if (double.IsNaN(d) || double.IsInfinity(d) || d < 0.0) return 0.0;
                return d;
            }
            catch { return 0.0; }
        }
    }
}
