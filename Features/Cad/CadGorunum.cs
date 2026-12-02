// CadGorunum — görünüm yönü tespiti ve görünümü çizime sığdırma (MPGORUNUM).
using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;

namespace MetrajPanel.Features.Cad
{
    public static class CadGorunum
    {
        public sealed class GorunumSonucu
        {
            public string Yon { get; set; }
            public double Genislik { get; set; }
            public double Yukseklik { get; set; }
            public int Nesne { get; set; }
            public bool GorunumAyarlandi { get; set; }
        }

        /// <summary>
        /// GORUNUMYONU — çizimin sınır kutusundan baskın yönü bulur ve görünümü sığdırır.
        /// </summary>
        public static GorunumSonucu GorunumYonu(Transaction tr, Database db, Editor ed)
        {
            var sonuc = new GorunumSonucu();
            var secim = CadKopru.SecimAl(ed, "\nGörünümü hesaplanacak nesneleri seçin (Enter = tüm çizim):");

            List<ObjectId> idler;
            if (secim.Status == PromptStatus.OK && secim.Value != null && secim.Value.Count > 0)
                idler = secim.Value.GetObjectIds().ToList();
            else
                idler = CadKopru.ModelUzayIdleri(tr, db).ToList();

            double minX = double.MaxValue, minY = double.MaxValue;
            double maxX = double.MinValue, maxY = double.MinValue;

            foreach (var id in idler)
            {
                var ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (ent == null) continue;
                var sinir = CadKopru.Sinirlar(ent);
                if (!sinir.HasValue) continue;

                minX = Math.Min(minX, sinir.Value.MinPoint.X);
                minY = Math.Min(minY, sinir.Value.MinPoint.Y);
                maxX = Math.Max(maxX, sinir.Value.MaxPoint.X);
                maxY = Math.Max(maxY, sinir.Value.MaxPoint.Y);
                sonuc.Nesne++;
            }

            if (sonuc.Nesne == 0 || minX > maxX)
            {
                ed.WriteMessage("\nGORUNUM: sınır kutusu hesaplanamadı (nesne yok).");
                sonuc.Yon = "Bilinmiyor";
                return sonuc;
            }

            sonuc.Genislik = maxX - minX;
            sonuc.Yukseklik = maxY - minY;

            if (sonuc.Genislik > sonuc.Yukseklik * 1.2) sonuc.Yon = "Yatay (X ağırlıklı)";
            else if (sonuc.Yukseklik > sonuc.Genislik * 1.2) sonuc.Yon = "Dikey (Y ağırlıklı)";
            else sonuc.Yon = "Kare / serbest";

            try
            {
                double cx = (minX + maxX) / 2.0;
                double cy = (minY + maxY) / 2.0;

                var vtr = new ViewTableRecord
                {
                    CenterPoint = new Point2d(cx, cy),
                    Width = Math.Max(sonuc.Genislik * 1.05, 1.0),
                    Height = Math.Max(sonuc.Yukseklik * 1.05, 1.0),
                    PerspectiveEnabled = false
                };
                ed.SetCurrentView(vtr);
                sonuc.GorunumAyarlandi = true;
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage("\nGORUNUM: görünüm ayarlanamadı (" + ex.Message + "), yalnızca ölçüm yapıldı.");
            }

            ed.WriteMessage("\nGORUNUM: " + sonuc.Nesne + " nesne, "
                + Math.Round(sonuc.Genislik, 1) + " x " + Math.Round(sonuc.Yukseklik, 1)
                + " birim, yön: " + sonuc.Yon
                + (sonuc.GorunumAyarlandi ? ", görünüm sığdırıldı." : "."));

            return sonuc;
        }
    }
}
