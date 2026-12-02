using System;
using Oda.DatabaseServices;
using OdaOku.Model;

namespace OdaOku.Okuyucu
{
    /// <summary>
    /// Okuyucuların ortak yardımcıları: güvenli ölçüm, sınır kutusu, konum.
    /// ODA çağrılarının hepsi try/catch içinde — tek bir bozuk entity tüm okumayı düşürmesin.
    /// </summary>
    internal static class Ortak
    {
        /// <summary>Eğri uzunluğu. Parametre aralığından bağımsız çalışır.</summary>
        public static double Uzunluk(Curve egri)
        {
            if (egri == null) return 0.0;

            try
            {
                double bas = egri.StartParam;
                double son = egri.EndParam;
                double d = egri.GetDistanceAtParameter(son) - egri.GetDistanceAtParameter(bas);
                if (d > 0.0 && !double.IsNaN(d) && !double.IsInfinity(d)) return d;
            }
            catch { }

            // Bazı eğrilerde parametre API'si çalışmaz: tip bazlı yedek
            try
            {
                Line ln = egri as Line;
                if (ln != null) return ln.StartPoint.DistanceTo(ln.EndPoint);
            }
            catch { }

            try
            {
                Arc arc = egri as Arc;
                if (arc != null) return Math.Abs(arc.Radius * arc.TotalAngle);
            }
            catch { }

            try
            {
                Circle c = egri as Circle;
                if (c != null) return c.Circumference;
            }
            catch { }

            try
            {
                Polyline pl = egri as Polyline;
                if (pl != null) return pl.Length;
            }
            catch { }

            return 0.0;
        }

        /// <summary>Entity tipi: "AcDbLine".</summary>
        public static string Tip(Entity ent)
        {
            try { return ent.GetRXClass().Name; }
            catch { return "Bilinmeyen"; }
        }

        public static string Katman(Entity ent)
        {
            try { return ent.Layer ?? ""; }
            catch { return ""; }
        }

        public static string Handle(DBObject obj)
        {
            try { return obj.Handle.ToString(); }
            catch { return ""; }
        }

        /// <summary>Sınır kutusunu kayda yazar (başarısız olursa sessizce geçer).</summary>
        public static void Kutu(Entity ent, EntityKaydi k)
        {
            try
            {
                Extents3d e = ent.GeometricExtents;
                if (e.MinPoint == null || e.MaxPoint == null) return;
                k.KutuAta(e.MinPoint.X, e.MinPoint.Y, e.MinPoint.Z, e.MaxPoint.X, e.MaxPoint.Y, e.MaxPoint.Z);
            }
            catch { }
        }

        /// <summary>Kaydın standart alanlarını doldurur.</summary>
        public static EntityKaydi Baslangic(Entity ent, string ebeveyn, int derinlik)
        {
            var k = new EntityKaydi();
            k.Tip = Tip(ent);
            k.Katman = Katman(ent);
            k.Handle = Handle(ent);
            k.Ebeveyn = ebeveyn;
            k.Derinlik = derinlik;
            return k;
        }

        /// <summary>Yazı içeriğini tek satıra indirger (JSON'da taşmasın).</summary>
        public static string TekSatir(string s, int enFazla)
        {
            if (string.IsNullOrEmpty(s)) return s;
            string t = s.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
            while (t.Contains("  ")) t = t.Replace("  ", " ");
            t = t.Trim();
            if (enFazla > 0 && t.Length > enFazla) t = t.Substring(0, enFazla) + "...";
            return t;
        }
    }
}
