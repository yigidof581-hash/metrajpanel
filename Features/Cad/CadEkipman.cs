// CadEkipman — noktaya ekipman koyma: MPVANA, MPKELEPCE, MPJANT.
// Çizimde uygun blok varsa blok olarak ekler; yoksa daire işareti koyar ve komut satırında söyler.
using System;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;

namespace MetrajPanel.Features.Cad
{
    public static class CadEkipman
    {
        public enum EkipmanTuru { Vana, Kelepce, Jant }

        private static readonly System.Collections.Generic.Dictionary<EkipmanTuru, string[]> Desenler
            = new System.Collections.Generic.Dictionary<EkipmanTuru, string[]>
            {
                { EkipmanTuru.Vana,    new[] { "*VANA*", "*VALVE*", "*GATE*", "*BALL*" } },
                { EkipmanTuru.Kelepce, new[] { "*KELEPCE*", "*ASKI*", "*HANGER*", "*CLAMP*" } },
                { EkipmanTuru.Jant,    new[] { "*JANT*", "*FLANS*", "*FLANGE*" } }
            };

        private static readonly System.Collections.Generic.Dictionary<EkipmanTuru, string> KatmanEkleri
            = new System.Collections.Generic.Dictionary<EkipmanTuru, string>
            {
                { EkipmanTuru.Vana, "VANA" },
                { EkipmanTuru.Kelepce, "KELEPCE" },
                { EkipmanTuru.Jant, "JANT" }
            };

        /// <summary>Disiplin önekiyle ekipman katmanı: "YANGIN-VANA", "PPR-KELEPCE" gibi.</summary>
        public static string EkipmanKatmani(EkipmanTuru tur)
        {
            var onek = string.IsNullOrWhiteSpace(CadKopru.AktifDisiplinOnek)
                ? "YANGIN" : CadKopru.AktifDisiplinOnek;
            return CadKopru.KatmanAdiTemizle(onek + "-" + KatmanEkleri[tur]);
        }

        /// <summary>Çizimdeki blok tablosunda desene uyan ilk bloğun adı (yoksa null).</summary>
        public static string BlokBul(Transaction tr, Database db, params string[] desenler)
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            foreach (var desen in desenler)
            {
                foreach (ObjectId id in bt)
                {
                    var btr = tr.GetObject(id, OpenMode.ForRead) as BlockTableRecord;
                    if (btr == null || btr.IsLayout) continue;
                    if (CadKat.DesenEslesir(btr.Name, desen)) return btr.Name;
                }
            }
            return null;
        }

        /// <summary>MPVANA / MPKELEPCE / MPJANT — tek komut gövdesi.</summary>
        public static void Ekle(Transaction tr, Database db, Editor ed, EkipmanTuru tur)
        {
            string katman = EkipmanKatmani(tur);
            string blok = BlokBul(tr, db, Desenler[tur]);
            int dn = 0;

            if (tur == EkipmanTuru.Vana)
            {
                dn = CadBoru.DnSor(ed, 50);
            }

            var ms = CadKopru.ModelUzay(tr, db);
            CadKopru.KatmanAl(tr, db, katman, 7);

            if (blok != null)
                ed.WriteMessage("\n" + tur + ": blok kullanılıyor → " + blok);
            else
                ed.WriteMessage("\n" + tur + ": uygun blok yok, daire işareti konulacak (katman " + katman + ").");

            int adet = 0;
            while (true)
            {
                var pko = new PromptPointOptions("\n" + tur + " konumu (Enter = bitir): ") { AllowNone = true };
                var r = ed.GetPoint(pko);
                if (r.Status != PromptStatus.OK) break;

                if (blok != null)
                {
                    var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    var br = new BlockReference(r.Value, bt[blok]) { Layer = katman };
                    ms.AppendEntity(br);
                    tr.AddNewlyCreatedDBObject(br, true);
                }
                else
                {
                    // Ölçek bilinmediği için çizim biriminde küçük bir daire + çapraz çizgi
                    double yariCap = dn > 0 ? Math.Max(dn * 0.5, 1.0) : 1.0;
                    var daire = new Circle(r.Value, Vector3d.ZAxis, yariCap) { Layer = katman };
                    ms.AppendEntity(daire);
                    tr.AddNewlyCreatedDBObject(daire, true);

                    if (tur == EkipmanTuru.Jant)
                    {
                        var c1 = new Line(new Point3d(r.Value.X - yariCap, r.Value.Y, r.Value.Z),
                                          new Point3d(r.Value.X + yariCap, r.Value.Y, r.Value.Z)) { Layer = katman };
                        var c2 = new Line(new Point3d(r.Value.X, r.Value.Y - yariCap, r.Value.Z),
                                          new Point3d(r.Value.X, r.Value.Y + yariCap, r.Value.Z)) { Layer = katman };
                        ms.AppendEntity(c1); tr.AddNewlyCreatedDBObject(c1, true);
                        ms.AppendEntity(c2); tr.AddNewlyCreatedDBObject(c2, true);
                    }
                }

                adet++;
            }

            ed.WriteMessage("\n" + tur + ": " + adet + " adet eklendi"
                + (blok != null ? " (blok: " + blok + ")" : " (daire işareti)")
                + (dn > 0 ? ", DN" + dn : "") + ".");
        }
    }
}
