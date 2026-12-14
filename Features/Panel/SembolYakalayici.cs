// SembolYakalayici — AutoCAD blok tanimindan sembol parmak izi + kucuk resim verisi cikarir.
// SALT OKUMA: hicbir nesne degistirilmez (OpenMode.ForRead).
using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using MetrajPanel.Core.Motor;

namespace MetrajPanel.Features.Panel
{
    /// <summary>Kucuk resim cizmek icin sade geometri (blok koordinatinda).</summary>
    public sealed class SembolOnizlemeVerisi
    {
        /// <summary>Dogrular: x1, y1, x2, y2</summary>
        public List<double[]> Cizgiler { get; } = new List<double[]>();
        /// <summary>Daireler: cx, cy, r</summary>
        public List<double[]> Daireler { get; } = new List<double[]>();

        public bool BosMu => Cizgiler.Count == 0 && Daireler.Count == 0;
    }

    /// <summary>Analizde bulunan, kutuphaneye ogretilebilecek blok adayi.</summary>
    public sealed class BlokAdayi
    {
        public string BlokAdi { get; set; } = "";
        public string Katman { get; set; } = "";
        public int Adet { get; set; }
        public SembolVaryant Imza { get; set; }
        public SembolOnizlemeVerisi Onizleme { get; set; }
    }

    public static class SembolYakalayici
    {
        /// <summary>
        /// Blok tanimindan imza uretir. Hata durumunda null doner (analiz durmaz).
        /// </summary>
        public static SembolVaryant ImzaOlustur(
            BlockTableRecord rec, Transaction tr, string katman, string proje,
            out SembolOnizlemeVerisi onizleme)
        {
            var cizim = new SembolOnizlemeVerisi();
            onizleme = cizim;
            if (rec == null) return null;

            try
            {
                var turler = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                var etiketler = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var katmanlar = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                double minX = double.MaxValue, minY = double.MaxValue;
                double maxX = double.MinValue, maxY = double.MinValue;
                bool noktaVar = false;

                void Nokta(double x, double y)
                {
                    if (double.IsNaN(x) || double.IsNaN(y) || double.IsInfinity(x) || double.IsInfinity(y)) return;
                    if (x < minX) minX = x;
                    if (y < minY) minY = y;
                    if (x > maxX) maxX = x;
                    if (y > maxY) maxY = y;
                    noktaVar = true;
                }

                void Gez(BlockTableRecord kayit, int derinlik, HashSet<string> gezilen, bool ine)
                {
                    if (kayit == null || derinlik > 2) return;

                    foreach (ObjectId id in kayit)
                    {
                        Entity e = null;
                        try { e = tr.GetObject(id, OpenMode.ForRead, false) as Entity; } catch { }
                        if (e == null) continue;

                        string tip = e.GetType().Name;
                        if (turler.TryGetValue(tip, out int adet)) turler[tip] = adet + 1;
                        else turler[tip] = 1;

                        if (!string.IsNullOrWhiteSpace(e.Layer) && e.Layer != "0")
                            katmanlar.Add(e.Layer);

                        if (e is AttributeDefinition ad)
                        {
                            if (!string.IsNullOrWhiteSpace(ad.Tag)) etiketler.Add(ad.Tag.Trim());
                            // Nitelik tanimi cizimde gorunmez; onizlemeye eklenmez.
                            continue;
                        }

                        if (e is Line ln)
                        {
                            Nokta(ln.StartPoint.X, ln.StartPoint.Y);
                            Nokta(ln.EndPoint.X, ln.EndPoint.Y);
                            cizim.Cizgiler.Add(new[] { ln.StartPoint.X, ln.StartPoint.Y, ln.EndPoint.X, ln.EndPoint.Y });
                        }
                        else if (e is Circle c)
                        {
                            Nokta(c.Center.X - c.Radius, c.Center.Y - c.Radius);
                            Nokta(c.Center.X + c.Radius, c.Center.Y + c.Radius);
                            cizim.Daireler.Add(new[] { c.Center.X, c.Center.Y, c.Radius });
                        }
                        else if (e is Arc a)
                        {
                            double span = a.EndAngle - a.StartAngle;
                            if (span <= 0) span += 2 * Math.PI;
                            const int n = 8;
                            Point3d onceki = a.StartPoint;
                            for (int i = 1; i <= n; i++)
                            {
                                double t = a.StartAngle + span * i / n;
                                var p = new Point3d(a.Center.X + Math.Cos(t) * a.Radius, a.Center.Y + Math.Sin(t) * a.Radius, 0);
                                cizim.Cizgiler.Add(new[] { onceki.X, onceki.Y, p.X, p.Y });
                                Nokta(p.X, p.Y);
                                onceki = p;
                            }
                        }
                        else if (e is Polyline pl)
                        {
                            Point3d onceki = Point3d.Origin;
                            for (int i = 0; i < pl.NumberOfVertices; i++)
                            {
                                Point3d p = pl.GetPoint3dAt(i);
                                Nokta(p.X, p.Y);
                                if (i > 0) cizim.Cizgiler.Add(new[] { onceki.X, onceki.Y, p.X, p.Y });
                                onceki = p;
                            }
                            if (pl.Closed && pl.NumberOfVertices > 2)
                            {
                                Point3d ilk = pl.GetPoint3dAt(0);
                                cizim.Cizgiler.Add(new[] { onceki.X, onceki.Y, ilk.X, ilk.Y });
                            }
                        }
                        else if (e is Polyline2d p2)
                        {
                            var noktalar = new List<Point3d>();
                            foreach (ObjectId vid in p2)
                            {
                                var v = tr.GetObject(vid, OpenMode.ForRead, false) as Vertex2d;
                                if (v != null) noktalar.Add(v.Position);
                            }
                            for (int i = 0; i < noktalar.Count; i++)
                            {
                                Nokta(noktalar[i].X, noktalar[i].Y);
                                if (i > 0) cizim.Cizgiler.Add(new[] { noktalar[i - 1].X, noktalar[i - 1].Y, noktalar[i].X, noktalar[i].Y });
                            }
                        }
                        else if (e is Polyline3d p3)
                        {
                            var noktalar = new List<Point3d>();
                            foreach (ObjectId vid in p3)
                            {
                                var v = tr.GetObject(vid, OpenMode.ForRead, false) as PolylineVertex3d;
                                if (v != null) noktalar.Add(v.Position);
                            }
                            for (int i = 0; i < noktalar.Count; i++)
                            {
                                Nokta(noktalar[i].X, noktalar[i].Y);
                                if (i > 0) cizim.Cizgiler.Add(new[] { noktalar[i - 1].X, noktalar[i - 1].Y, noktalar[i].X, noktalar[i].Y });
                            }
                        }
                        else if (e is DBText dt)
                        {
                            Nokta(dt.Position.X, dt.Position.Y);
                        }
                        else if (e is MText mt)
                        {
                            Nokta(mt.Location.X, mt.Location.Y);
                        }
                        else if (e is BlockReference icBr)
                        {
                            if (!ine) continue;
                            ObjectId bid = icBr.IsDynamicBlock ? icBr.DynamicBlockTableRecord : icBr.BlockTableRecord;
                            if (gezilen.Add(bid.ToString()))
                            {
                                var icRec = tr.GetObject(bid, OpenMode.ForRead, false) as BlockTableRecord;
                                Gez(icRec, derinlik + 1, gezilen, ine);
                            }
                        }
                        else if (e is Curve egr)
                        {
                            try
                            {
                                Point3d s = egr.StartPoint, t = egr.EndPoint;
                                Nokta(s.X, s.Y); Nokta(t.X, t.Y);
                                cizim.Cizgiler.Add(new[] { s.X, s.Y, t.X, t.Y });
                            }
                            catch { }
                        }
                    }
                }

                Gez(rec, 0, new HashSet<string>(StringComparer.OrdinalIgnoreCase), true);

                // Cok yogun geometri (ic ice lejant kabi vb.): onizlemeyi yalnizca
                // blogun kendi (ust seviye) cizimleriyle yeniden kur — sembol net gorunsun.
                if (cizim.Cizgiler.Count + cizim.Daireler.Count > 200)
                {
                    var turlerYedek = new Dictionary<string, int>(turler, StringComparer.OrdinalIgnoreCase);
                    var cizgiYedek = new List<double[]>(cizim.Cizgiler);
                    var daireYedek = new List<double[]>(cizim.Daireler);
                    double minXyedek = minX, minYyedek = minY, maxXyedek = maxX, maxYyedek = maxY;
                    bool noktaYedek = noktaVar;

                    cizim.Cizgiler.Clear();
                    cizim.Daireler.Clear();
                    minX = minY = double.MaxValue;
                    maxX = maxY = double.MinValue;
                    noktaVar = false;

                    Gez(rec, 0, new HashSet<string>(StringComparer.OrdinalIgnoreCase), false);

                    if (cizim.Cizgiler.Count + cizim.Daireler.Count >= 3)
                    {
                        // Imza da ust seviye geometriye gore kalsin (ic ice lejant
                        // turleri karistirmasin); bu yuzden turler yedegi geri yuklenmez.
                    }
                    else
                    {
                        // Ust seviyede ise yaramaz geometri yoksa eski sonuca don.
                        cizim.Cizgiler.Clear();
                        cizim.Cizgiler.AddRange(cizgiYedek);
                        cizim.Daireler.Clear();
                        cizim.Daireler.AddRange(daireYedek);
                        minX = minXyedek; minY = minYyedek; maxX = maxXyedek; maxY = maxYyedek;
                        noktaVar = noktaYedek;

                        turler.Clear();
                        foreach (var kv in turlerYedek) turler[kv.Key] = kv.Value;
                    }
                }

                double oran = 1.0;
                if (noktaVar)
                {
                    double w = maxX - minX;
                    double h = maxY - minY;
                    if (h > 1e-9 && w > 1e-9) oran = w / h;
                }

                return new SembolVaryant
                {
                    BlokAdi = rec.Name ?? "",
                    Katman = katman ?? "",
                    KaynakProje = proje ?? "",
                    EntityTurleri = turler,
                    NitelikEtiketleri = etiketler.OrderBy(x => x).ToList(),
                    IcKatmanlar = katmanlar.OrderBy(x => x).ToList(),
                    EnBoyOran = Math.Round(oran, 4)
                };
            }
            catch
            {
                return null;
            }
        }
    }
}
