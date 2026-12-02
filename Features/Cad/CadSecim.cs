// CadSecim — gerçek AutoCAD seçimi: entity özeti ve "benzerini seç" (SelectSimile).
using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;

namespace MetrajPanel.Features.Cad
{
    public static class CadSecim
    {
        /// <summary>Seçim sonucunun kısa özeti (panel/komut satırı için).</summary>
        public sealed class SecimOzeti
        {
            public int Toplam { get; set; }
            public double ToplamUzunluk { get; set; }
            public Dictionary<string, int> Tipler { get; } = new Dictionary<string, int>();
            public Dictionary<string, int> Katmanlar { get; } = new Dictionary<string, int>();
            public Extents3d? Sinirlar { get; set; }

            public string Metin()
            {
                var tipler = string.Join(", ", Tipler.OrderByDescending(k => k.Value)
                    .Select(k => k.Key + "=" + k.Value).Take(8));
                var katmanlar = string.Join(", ", Katmanlar.OrderByDescending(k => k.Value)
                    .Select(k => k.Key + "=" + k.Value).Take(10));
                return "Toplam " + Toplam + " nesne, uzunluk " + Math.Round(ToplamUzunluk, 2) + " m"
                    + "\n  Tipler: " + tipler
                    + "\n  Katmanlar: " + katmanlar;
            }
        }

        /// <summary>ENTITYSEC — seçilen nesneleri tipleri/katmanları/uzunluklarıyla özetler.</summary>
        public static SecimOzeti EntitySec(Transaction tr, Database db, Editor ed)
        {
            var secim = CadKopru.SecimAl(ed, "\nÖzetlenecek nesneleri seçin:");
            if (secim.Status != PromptStatus.OK || secim.Value == null || secim.Value.Count == 0)
            {
                ed.WriteMessage("\nENTITYSEC: seçim yok.");
                return new SecimOzeti();
            }

            var ozet = new SecimOzeti();
            double minX = double.MaxValue, minY = double.MaxValue, minZ = double.MaxValue;
            double maxX = double.MinValue, maxY = double.MinValue, maxZ = double.MinValue;

            foreach (SelectedObject so in secim.Value)
            {
                if (so == null) continue;
                var ent = tr.GetObject(so.ObjectId, OpenMode.ForRead) as Entity;
                if (ent == null) continue;

                ozet.Toplam++;

                string tip = "?";
                try { tip = ent.GetRXClass().DxfName; } catch { }
                if (!ozet.Tipler.ContainsKey(tip)) ozet.Tipler[tip] = 0;
                ozet.Tipler[tip]++;

                string katman = ent.Layer ?? "0";
                if (!ozet.Katmanlar.ContainsKey(katman)) ozet.Katmanlar[katman] = 0;
                ozet.Katmanlar[katman]++;

                if (ent is Curve egri)
                {
                    try { ozet.ToplamUzunluk += egri.GetDistanceAtParameter(egri.EndParam); }
                    catch { }
                }

                var sinir = CadKopru.Sinirlar(ent);
                if (sinir.HasValue)
                {
                    minX = Math.Min(minX, sinir.Value.MinPoint.X);
                    minY = Math.Min(minY, sinir.Value.MinPoint.Y);
                    minZ = Math.Min(minZ, sinir.Value.MinPoint.Z);
                    maxX = Math.Max(maxX, sinir.Value.MaxPoint.X);
                    maxY = Math.Max(maxY, sinir.Value.MaxPoint.Y);
                    maxZ = Math.Max(maxZ, sinir.Value.MaxPoint.Z);
                }
            }

            if (ozet.Toplam > 0 && minX <= maxX)
                ozet.Sinirlar = new Extents3d(new Point3d(minX, minY, minZ), new Point3d(maxX, maxY, maxZ));

            ed.WriteMessage("\nENTITYSEC özeti:\n  " + ozet.Metin());
            return ozet;
        }

        /// <summary>
        /// SELECTSIMILE — seçilen örnek nesneyle aynı tip + katmandaki tüm nesneleri seçer.
        /// Döner: seçilen adet (0 = eşleşme yok).
        /// </summary>
        public static int SelectSimile(Transaction tr, Database db, Editor ed)
        {
            var peo = new PromptEntityOptions("\nÖrnek nesne seçin (aynı tip + katman seçilecek): ");
            var pe = ed.GetEntity(peo);
            if (pe.Status != PromptStatus.OK)
            {
                ed.WriteMessage("\nSELECTSIMILE: iptal.");
                return 0;
            }

            var ornek = tr.GetObject(pe.ObjectId, OpenMode.ForRead) as Entity;
            if (ornek == null)
            {
                ed.WriteMessage("\nSELECTSIMILE: örnek nesne okunamadı.");
                return 0;
            }

            string tip = "?";
            try { tip = ornek.GetRXClass().DxfName; } catch { }
            string katman = ornek.Layer ?? "0";

            var filtre = new SelectionFilter(new[]
            {
                new TypedValue((int)DxfCode.Start, tip),
                new TypedValue((int)DxfCode.LayerName, katman)
            });

            var hepsi = ed.SelectAll(filtre);
            if (hepsi.Status != PromptStatus.OK || hepsi.Value == null)
            {
                ed.WriteMessage("\nSELECTSIMILE: eşleşen nesne yok (" + tip + " / " + katman + ").");
                return 0;
            }

            var idler = hepsi.Value.GetObjectIds();
            ed.SetImpliedSelection(idler);
            ed.WriteMessage("\nSELECTSIMILE: " + idler.Length + " nesne seçildi (" + tip + " / " + katman + ").");
            return idler.Length;
        }
    }
}
