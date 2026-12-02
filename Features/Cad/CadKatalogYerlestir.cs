// CadKatalogYerlestir — kütüphaneden seçilen bir kalemi AutoCAD'e yerleştirir.
// Modeless pencereden çizim DEĞİŞTİRİLMEZ: panel yalnızca MPLIBYERLESTIR komutunu gönderir,
// işi komut bağlamında çalışan bu katman yapar (CadKopru ilkesi).
using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;

namespace MetrajPanel.Features.Cad
{
    /// <summary>Panelde seçilen katalog kalemi (picker -> yerleştirme köprüsü).</summary>
    public sealed class SeciliKalem
    {
        public string Kod;
        public string Ad;
        public string Kategori;
        public string Disiplin;
        public int Dn;
        public string Birim;
        public List<string> BlokDesenleri = new List<string>();
        public List<string> LayerDesenleri = new List<string>();
    }

    public static class CadKatalogYerlestir
    {
        /// <summary>Seçili kalem (KatalogSecPenceresi doldurur, MPLIBYERLESTIR okur).</summary>
        public static SeciliKalem Secili { get; set; }

        /// <summary>MPLIBYERLESTIR — seçili kalemi fareyle seçilen noktalara koyar.</summary>
        public static void Yerlestir(Transaction tr, Database db, Editor ed)
        {
            var kalem = Secili;
            if (kalem == null)
            {
                ed.WriteMessage("\nYERLESTIR: önce panelden bir kalem seçin (Kalem Seç).");
                return;
            }

            // Disiplin öneki + kategori -> katman adı.
            string onek = string.IsNullOrWhiteSpace(CadKopru.AktifDisiplinOnek)
                ? (string.IsNullOrWhiteSpace(kalem.Disiplin) ? "GEN" : kalem.Disiplin)
                : CadKopru.AktifDisiplinOnek;
            string katman = CadKopru.KatmanAdiTemizle(onek + "-" + (kalem.Kategori.Length > 0 ? kalem.Kategori : "KALEM"));

            // Blok ara (blok desenlerinden).
            string blok = CadEkipman.BlokBul(tr, db, kalem.BlokDesenleri.ToArray());

            var ms = CadKopru.ModelUzay(tr, db);
            CadKopru.KatmanAl(tr, db, katman, 7);

            ed.WriteMessage("\nYERLESTIR: " + kalem.Ad + (kalem.Dn > 0 ? " DN" + kalem.Dn : "")
                + " | katman " + katman
                + (blok != null ? " | blok: " + blok : " | blok yok, daire işareti"));

            // Standart kuralı (disiplin bazlı): NFPA/SMACNA/TS... varsa göster + uyar.
            var kural = Core.Motor.StandartMotoru.Kural(kalem.Disiplin);
            if (kural != null)
            {
                double aski = Core.Motor.StandartMotoru.OnerilenAskiM(kalem.Disiplin, kalem.Dn);
                ed.WriteMessage("\n  Standart: " + kural.Standart
                    + " | max boru boyu " + kural.MaxBoruBoyuM + "m"
                    + (aski > 0 ? " | DN" + kalem.Dn + " askı aralığı " + aski + "m" : "")
                    + " (kurala göre yerleştir)");
            }
            else
            {
                // Fikir 11: standart dışı kalem uyarısı.
                ed.WriteMessage("\n  UYARI: '" + kalem.Disiplin + "' için standart kural seti yok — bu kalem standart dışı olabilir.");
            }

            // Fikir 8: aynı disiplinde fitting (blok) varsa otomatik öner.
            if (kalem.BlokDesenleri.Count > 0 && blok == null)
                ed.WriteMessage("\n  İpucu: bu kalem için blok bulunamadı; aynı disiplinde fitting kütüphaneden seçilebilir (Kalem Seç).");

            // Fikir 4: izolasyon kalemi ise askı oversize (izolasyon dışı) göster.
            if ((kalem.Kategori ?? "").IndexOf("izol", StringComparison.OrdinalIgnoreCase) >= 0 && kalem.Dn > 0)
            {
                var iz = Core.Motor.FabrikasyonMotoru.IzolasyonOversize(kalem.Dn, 25.0);
                ed.WriteMessage("\n  İzolasyon: DN" + kalem.Dn + " boru dış " + iz.BoruDisCapMm + "mm"
                    + " → askı iç çap " + iz.AskıIcCapMm + "mm (oversize +" + iz.OversizeArtışMm + "mm).");
            }

            int adet = 0;
            while (true)
            {
                var pko = new PromptPointOptions("\n" + kalem.Ad + " konumu (Enter = bitir): ") { AllowNone = true };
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
                    double yariCap = kalem.Dn > 0 ? Math.Max(kalem.Dn * 0.5, 1.0) : 1.0;
                    var daire = new Circle(r.Value, Vector3d.ZAxis, yariCap) { Layer = katman };
                    ms.AppendEntity(daire);
                    tr.AddNewlyCreatedDBObject(daire, true);

                    var c1 = new Line(new Point3d(r.Value.X - yariCap, r.Value.Y, r.Value.Z),
                                      new Point3d(r.Value.X + yariCap, r.Value.Y, r.Value.Z)) { Layer = katman };
                    var c2 = new Line(new Point3d(r.Value.X, r.Value.Y - yariCap, r.Value.Z),
                                      new Point3d(r.Value.X, r.Value.Y + yariCap, r.Value.Z)) { Layer = katman };
                    ms.AppendEntity(c1); tr.AddNewlyCreatedDBObject(c1, true);
                    ms.AppendEntity(c2); tr.AddNewlyCreatedDBObject(c2, true);
                }
                adet++;
            }

            ed.WriteMessage("\nYERLESTIR: " + adet + " adet eklendi (" + kalem.Ad + ").");
        }
    }
}