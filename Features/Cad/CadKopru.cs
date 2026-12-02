// CadKopru — panel ile AutoCAD arasındaki tek köprü.
// Kural: modeless WPF penceresinden çizim DEĞİŞTİRİLMEZ; panel yalnızca komut gönderir,
// işi komut bağlamında (MPxxx) çalışan bu katman yapar.
using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;

namespace MetrajPanel.Features.Cad
{
    public static class CadKopru
    {
        /// <summary>
        /// Panelde seçilen disiplinin katman öneki (ör. "YANGIN", "PPR"). Profil seçilince panel bunu günceller;
        /// ekipman komutları (vana/kelepçe/jant) katmanlarını bu önekle üretir.
        /// Profil seçilmemişse "GEN" — hiçbir disiplin varsayılmaz (eski "her şey YANGIN" davranışı kaldırıldı).
        /// </summary>
        public static string AktifDisiplinOnek { get; set; } = "GEN";

        public static Document Belge
        {
            get
            {
                try { return Application.DocumentManager.MdiActiveDocument; }
                catch { return null; }
            }
        }

        public static bool Hazir => Belge != null && Belge.Database != null;

        /// <summary>
        /// Panelden AutoCAD komutu gönderir. AutoCAD yoksa (tasarım/test) false döner,
        /// çağıran taraf demo yoluna düşer.
        /// </summary>
        public static bool KomutGonder(string komut)
        {
            var doc = Belge;
            if (doc == null) return false;
            if (string.IsNullOrWhiteSpace(komut)) return false;

            doc.SendStringToExecute(komut.Trim().ToUpperInvariant() + "\n", true, false, false);
            return true;
        }

        /// <summary>Model uzayını yazma için açar.</summary>
        public static BlockTableRecord ModelUzay(Transaction tr, Database db, OpenMode mod = OpenMode.ForWrite)
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            return (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], mod);
        }

        /// <summary>Katmanı bulur; yoksa oluşturur. Rengi verilmişse ayarlar.</summary>
        public static ObjectId KatmanAl(Transaction tr, Database db, string ad, short renk = 7, bool olustur = true)
        {
            if (string.IsNullOrWhiteSpace(ad)) ad = "0";
            ad = KatmanAdiTemizle(ad);

            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            if (lt.Has(ad)) return lt[ad];
            if (!olustur) return ObjectId.Null;

            lt.UpgradeOpen();
            var ltr = new LayerTableRecord
            {
                Name = ad,
                Color = Color.FromColorIndex(ColorMethod.ByAci, renk)
            };
            var id = lt.Add(ltr);
            tr.AddNewlyCreatedDBObject(ltr, true);
            return id;
        }

        /// <summary>AutoCAD katman adı kuralları: &lt;&gt;/\":;?*|= ve boşluk temizlenir.</summary>
        public static string KatmanAdiTemizle(string ad)
        {
            if (string.IsNullOrEmpty(ad)) return "0";
            var yasak = new[] { '<', '>', '/', '\\', '"', ':', ';', '?', '*', '|', '=', ',', '\'', '.', ' ' };
            foreach (var c in yasak) ad = ad.Replace(c, '-');
            while (ad.Contains("--")) ad = ad.Replace("--", "-");
            ad = ad.Trim('-');
            return string.IsNullOrEmpty(ad) ? "0" : ad;
        }

        /// <summary>Joker desenini katman adına çevirir: "*YANGIN*" → "YANGIN".</summary>
        public static string DesendenKatmanAdi(string desen)
        {
            if (string.IsNullOrWhiteSpace(desen)) return string.Empty;
            return KatmanAdiTemizle(desen.Replace("*", string.Empty).Trim());
        }

        public static IEnumerable<ObjectId> ModelUzayIdleri(Transaction tr, Database db)
        {
            var ms = ModelUzay(tr, db, OpenMode.ForRead);
            foreach (ObjectId id in ms) yield return id;
        }

        /// <summary>Seçim: kullanıcı seçimi, yoksa önceki "implied" seçim.</summary>
        public static PromptSelectionResult SecimAl(Editor ed, string mesaj, SelectionFilter filtre = null)
        {
            var implied = ed.SelectImplied();
            if (implied != null && implied.Status == PromptStatus.OK && implied.Value != null
                && implied.Value.Count > 0)
            {
                ed.WriteMessage("\n" + implied.Value.Count + " nesne (önceden seçili) kullanılıyor.");
                return implied;
            }

            var pso = new PromptSelectionOptions { MessageForAdding = mesaj };
            return filtre == null ? ed.GetSelection(pso) : ed.GetSelection(pso, filtre);
        }

        /// <summary>Onay: "Evet" seçilirse true.</summary>
        public static bool OnayAl(Editor ed, string soru, string evet = "Evet", string hayir = "Hayir")
        {
            var pko = new PromptKeywordOptions("\n" + soru + " [" + evet + "/" + hayir + "]")
            {
                AllowNone = false
            };
            pko.Keywords.Add(evet);
            pko.Keywords.Add(hayir);
            var r = ed.GetKeywords(pko);
            return r.Status == PromptStatus.OK && r.StringResult == evet;
        }

        /// <summary>Nesne sınır kutusu (WCS); hesaplanamazsa null.</summary>
        public static Extents3d? Sinirlar(Entity ent)
        {
            try
            {
                if (ent == null || !ent.Bounds.HasValue) return null;
                return ent.GeometricExtents;
            }
            catch { return null; }
        }

        /// <summary>Yazma işlemini tek yerde toplayan yardımcı.</summary>
        public static void Calistir(Document doc, Action<Transaction, Database, Editor> islem, string komutAdi)
        {
            var ed = doc.Editor;
            try
            {
                using (var tr = doc.TransactionManager.StartTransaction())
                {
                    islem(tr, doc.Database, ed);
                    tr.Commit();
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                ed.WriteMessage("\n" + komutAdi + " HATA (" + ex.ErrorStatus + "): " + ex.Message);
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage("\n" + komutAdi + " HATA: " + ex.Message);
            }
        }
    }
}
