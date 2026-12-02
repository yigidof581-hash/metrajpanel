// CadKoridor — MPKORIDOR (segmentleri birleştir) ve MPKORUMA (koruma alanı = offset).
using System;
using System.Collections.Generic;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;

namespace MetrajPanel.Features.Cad
{
    public static class CadKoridor
    {
        /// <summary>
        /// MPKORIDOR — seçilen LINE'ları uç uca birleştirip LWPOLYLINE üretir.
        /// Tolerans içinde birleşen segmentler tek polyline olur; tek kalanlar olduğu gibi bırakılır.
        /// </summary>
        public static void KoridorBirlestir(Transaction tr, Database db, Editor ed)
        {
            var filtre = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "LINE") });
            var secim = CadKopru.SecimAl(ed, "\nBirleştirilecek çizgileri seçin (LINE):", filtre);
            if (secim.Status != PromptStatus.OK || secim.Value == null || secim.Value.Count == 0)
            {
                ed.WriteMessage("\nKORIDOR: çizgi seçilmedi, iptal.");
                return;
            }

            var pdo = new PromptDoubleOptions("\nBirleştirme toleransı (çizim birimi)")
            {
                DefaultValue = 1.0,
                AllowNone = true
            };
            var tolSonuc = ed.GetDouble(pdo);
            double tol = tolSonuc.Status == PromptStatus.OK ? tolSonuc.Value : 1.0;
            if (tol <= 0) tol = 1.0;

            var segmentler = new List<Tuple<ObjectId, Point3d, Point3d, string>>();
            foreach (SelectedObject so in secim.Value)
            {
                var ln = tr.GetObject(so.ObjectId, OpenMode.ForRead) as Line;
                if (ln == null) continue;
                segmentler.Add(Tuple.Create(so.ObjectId, ln.StartPoint, ln.EndPoint, ln.Layer ?? "0"));
            }

            var dugumSegment = new Dictionary<string, List<int>>();
            for (int i = 0; i < segmentler.Count; i++)
            {
                foreach (var p in new[] { segmentler[i].Item2, segmentler[i].Item3 })
                {
                    var k = Anahtar(p, tol);
                    if (!dugumSegment.ContainsKey(k)) dugumSegment[k] = new List<int>();
                    dugumSegment[k].Add(i);
                }
            }

            var kullanildi = new bool[segmentler.Count];
            var zincirler = new List<Tuple<List<Point3d>, string>>();

            for (int i = 0; i < segmentler.Count; i++)
            {
                if (kullanildi[i]) continue;

                var noktalar = new List<Point3d> { segmentler[i].Item2, segmentler[i].Item3 };
                string katman = segmentler[i].Item4;
                kullanildi[i] = true;

                // İleri yürü
                bool ilerledi = true;
                while (ilerledi)
                {
                    ilerledi = false;
                    var son = noktalar[noktalar.Count - 1];
                    var k = Anahtar(son, tol);
                    if (!dugumSegment.ContainsKey(k)) break;

                    foreach (var j in dugumSegment[k])
                    {
                        if (kullanildi[j]) continue;
                        var diger = AyniNokta(segmentler[j].Item2, son, tol)
                            ? segmentler[j].Item3 : segmentler[j].Item2;
                        noktalar.Add(diger);
                        kullanildi[j] = true;
                        ilerledi = true;
                        break;
                    }
                }

                // Geri yürü (başlangıç tarafından)
                ilerledi = true;
                while (ilerledi)
                {
                    ilerledi = false;
                    var ilk = noktalar[0];
                    var k = Anahtar(ilk, tol);
                    if (!dugumSegment.ContainsKey(k)) break;

                    foreach (var j in dugumSegment[k])
                    {
                        if (kullanildi[j]) continue;
                        var diger = AyniNokta(segmentler[j].Item2, ilk, tol)
                            ? segmentler[j].Item3 : segmentler[j].Item2;
                        noktalar.Insert(0, diger);
                        kullanildi[j] = true;
                        ilerledi = true;
                        break;
                    }
                }

                zincirler.Add(Tuple.Create(noktalar, katman));
            }

            var ms = CadKopru.ModelUzay(tr, db);
            var silinecek = new List<ObjectId>();
            int yeni = 0, tek = 0;

            foreach (var z in zincirler)
            {
                if (z.Item1.Count < 3) { tek++; continue; }   // 2 nokta = tek segment, dokunma

                var pl = new Polyline { Layer = z.Item2 };
                for (int i = 0; i < z.Item1.Count; i++)
                    pl.AddVertexAt(i, new Point2d(z.Item1[i].X, z.Item1[i].Y), 0, 0, 0);

                ms.AppendEntity(pl);
                tr.AddNewlyCreatedDBObject(pl, true);
                yeni++;
            }

            // Birleşen orijinal segmentleri sil (yalnızca polyline'a girenler)
            foreach (var z in zincirler)
            {
                if (z.Item1.Count < 3) continue;
                for (int i = 0; i < segmentler.Count; i++)
                {
                    if (segmentler[i].Item1.IsErased) continue;
                    bool icineGirdi = z.Item1.Exists(p => AyniNokta(p, segmentler[i].Item2, tol))
                                   && z.Item1.Exists(p => AyniNokta(p, segmentler[i].Item3, tol));
                    if (icineGirdi && !silinecek.Contains(segmentler[i].Item1))
                        silinecek.Add(segmentler[i].Item1);
                }
            }

            bool orijinalleriSil = silinecek.Count > 0 &&
                CadKopru.OnayAl(ed, silinecek.Count + " orijinal çizgi silinsin mi?");

            if (orijinalleriSil)
            {
                foreach (var id in silinecek)
                {
                    var ln = tr.GetObject(id, OpenMode.ForRead) as Line;
                    if (ln == null) continue;
                    ln.UpgradeOpen();
                    ln.Erase();
                }
            }

            ed.WriteMessage("\nKORIDOR: " + segmentler.Count + " çizgi → " + yeni + " polyline"
                + (tek > 0 ? ", " + tek + " tek segment dokunulmadı" : "")
                + (orijinalleriSil ? ", " + silinecek.Count + " orijinal silindi" : ", orijinaller korundu") + ".");
        }

        /// <summary>
        /// MPKORUMA — seçilen kapalı eğrilerden dışarı doğru offset ile koruma alanı üretir.
        /// </summary>
        public static void KorumaAlani(Transaction tr, Database db, Editor ed)
        {
            var secim = CadKopru.SecimAl(ed, "\nKoruma alanı hesaplanacak kapalı nesneleri seçin:");
            if (secim.Status != PromptStatus.OK || secim.Value == null || secim.Value.Count == 0)
            {
                ed.WriteMessage("\nKORUMA: seçim yok, iptal.");
                return;
            }

            var pdo = new PromptDoubleOptions("\nKoruma mesafesi (çizim birimi)")
            {
                DefaultValue = 100.0,
                AllowNone = true
            };
            var mesafeSonuc = ed.GetDouble(pdo);
            double mesafe = mesafeSonuc.Status == PromptStatus.OK ? mesafeSonuc.Value : 100.0;
            if (mesafe <= 0) mesafe = 100.0;

            var ms = CadKopru.ModelUzay(tr, db);
            const string katman = "MP-KORUMA";
            CadKopru.KatmanAl(tr, db, katman, 30);

            int uretilen = 0, atlanan = 0;
            double toplamAlan = 0;

            foreach (SelectedObject so in secim.Value)
            {
                var egri = tr.GetObject(so.ObjectId, OpenMode.ForRead) as Curve;
                if (egri == null || !egri.Closed) { atlanan++; continue; }

                DBObjectCollection offsetler;
                try { offsetler = egri.GetOffsetCurves(mesafe); }
                catch { atlanan++; continue; }

                foreach (DBObject o in offsetler)
                {
                    var yeniEgri = o as Curve;
                    if (yeniEgri == null) continue;
                    yeniEgri.Layer = katman;
                    ms.AppendEntity(yeniEgri);
                    tr.AddNewlyCreatedDBObject(yeniEgri, true);
                    uretilen++;

                    var pl = yeniEgri as Polyline;
                    if (pl != null && pl.Closed) toplamAlan += Math.Abs(pl.Area);
                }
            }

            ed.WriteMessage("\nKORUMA: " + uretilen + " offset eğrisi üretildi (katman " + katman
                + "), toplam alan " + Math.Round(toplamAlan, 2)
                + (atlanan > 0 ? ", " + atlanan + " kapalı olmayan/başarısız nesne atlandı" : "") + ".");
        }

        private static string Anahtar(Point3d p, double tol)
        {
            var sb = new StringBuilder();
            sb.Append(Math.Round(p.X / tol)).Append('|')
              .Append(Math.Round(p.Y / tol)).Append('|')
              .Append(Math.Round(p.Z / tol));
            return sb.ToString();
        }

        private static bool AyniNokta(Point3d a, Point3d b, double tol)
            => Math.Abs(a.X - b.X) <= tol && Math.Abs(a.Y - b.Y) <= tol && Math.Abs(a.Z - b.Z) <= tol;
    }
}
