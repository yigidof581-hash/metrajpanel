// CadBoru — etkileşimli boru çizimi: MPBORLA (tek hat) ve MPCOKLUBORLA (tek polyline).
// Nokta sekmeli ilerler: her tıklama bir segment, Enter bitirir.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;

namespace MetrajPanel.Features.Cad
{
    public static class CadBoru
    {
        /// <summary>DN sor (Enter = 50).</summary>
        public static int DnSor(Editor ed, int varsayilan = 50)
        {
            var pio = new PromptIntegerOptions("\nBoru çapı DN")
            {
                DefaultValue = varsayilan,
                AllowNone = true,
                LowerLimit = 6,
                UpperLimit = 2000
            };
            var r = ed.GetInteger(pio);
            return r.Status == PromptStatus.OK ? r.Value : varsayilan;
        }

        /// <summary>Katman sor (Enter = verilen varsayılan).</summary>
        public static string KatmanSor(Editor ed, string varsayilan = "BORU")
        {
            var pso = new PromptStringOptions("\nBoru katmanı (Enter = " + varsayilan + "): ")
            {
                AllowSpaces = false,
                UseDefaultValue = true,
                DefaultValue = varsayilan
            };
            var r = ed.GetString(pso);
            if (r.Status != PromptStatus.OK || string.IsNullOrWhiteSpace(r.StringResult)) return varsayilan;
            return CadKopru.KatmanAdiTemizle(r.StringResult.Trim());
        }

        /// <summary>Katman adına DN ekler: "BORU" + 50 → "BORU-DN50"; zaten DN varsa değiştirir.</summary>
        public static string BoruKatmani(string taban, int dn)
        {
            if (string.IsNullOrWhiteSpace(taban)) taban = "BORU";
            taban = Regex.Replace(taban, @"-DN\d+$", "", RegexOptions.IgnoreCase);
            return CadKopru.KatmanAdiTemizle(taban + "-DN" + dn);
        }

        /// <summary>MPBORLA — nokta nokta LINE segmentleri çizer.</summary>
        public static void Borla(Transaction tr, Database db, Editor ed)
        {
            int dn = DnSor(ed);
            string katman = BoruKatmani(KatmanSor(ed), dn);

            var ilkPko = new PromptPointOptions("\nBaşlangıç noktası: ");
            var ilk = ed.GetPoint(ilkPko);
            if (ilk.Status != PromptStatus.OK) { ed.WriteMessage("\nBORLA: iptal."); return; }

            var ms = CadKopru.ModelUzay(tr, db);
            CadKopru.KatmanAl(tr, db, katman);

            var onceki = ilk.Value;
            int segment = 0;
            double toplam = 0;

            while (true)
            {
                var pko = new PromptPointOptions("\nSonraki nokta (Enter = bitir): ")
                {
                    AllowNone = true,
                    UseBasePoint = true,
                    BasePoint = onceki
                };
                var r = ed.GetPoint(pko);
                if (r.Status != PromptStatus.OK) break;

                var cizgi = new Line(onceki, r.Value) { Layer = katman };
                ms.AppendEntity(cizgi);
                tr.AddNewlyCreatedDBObject(cizgi, true);

                toplam += onceki.DistanceTo(r.Value);
                segment++;
                onceki = r.Value;
            }

            if (segment == 0)
                ed.WriteMessage("\nBORLA: hiç segment çizilmedi.");
            else
                ed.WriteMessage("\nBORLA: " + segment + " segment, toplam " + Math.Round(toplam, 2)
                    + " birim, katman " + katman + " (DN" + dn + ").");
        }

        /// <summary>MPCOKLUBORLA — tüm noktaları tek LWPOLYLINE olarak çizer.</summary>
        public static void CokluBorla(Transaction tr, Database db, Editor ed)
        {
            int dn = DnSor(ed);
            string katman = BoruKatmani(KatmanSor(ed), dn);

            var noktalar = new List<Point3d>();
            while (true)
            {
                string mesaj = noktalar.Count == 0
                    ? "\nBaşlangıç noktası: "
                    : "\nSonraki nokta (Enter = bitir): ";

                var pko = new PromptPointOptions(mesaj)
                {
                    AllowNone = noktalar.Count > 0
                };
                if (noktalar.Count > 0)
                {
                    pko.UseBasePoint = true;
                    pko.BasePoint = noktalar[noktalar.Count - 1];
                }

                var r = ed.GetPoint(pko);
                if (r.Status != PromptStatus.OK) break;
                noktalar.Add(r.Value);
            }

            if (noktalar.Count < 2)
            {
                ed.WriteMessage("\nCOKLUBORLA: en az 2 nokta gerekir, iptal.");
                return;
            }

            var ms = CadKopru.ModelUzay(tr, db);
            CadKopru.KatmanAl(tr, db, katman);

            var pl = new Polyline { Layer = katman };
            for (int i = 0; i < noktalar.Count; i++)
                pl.AddVertexAt(i, new Point2d(noktalar[i].X, noktalar[i].Y), 0, 0, 0);

            ms.AppendEntity(pl);
            tr.AddNewlyCreatedDBObject(pl, true);

            double uzunluk = 0;
            for (int i = 1; i < noktalar.Count; i++)
                uzunluk += noktalar[i - 1].DistanceTo(noktalar[i]);

            ed.WriteMessage("\nCOKLUBORLA: " + noktalar.Count + " nokta, "
                + (noktalar.Count - 1) + " segment, " + Math.Round(uzunluk, 2)
                + " birim, katman " + katman + " (DN" + dn + ").");
        }
    }
}
