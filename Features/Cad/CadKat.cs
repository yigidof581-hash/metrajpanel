// CadKat — kat (floor) işlemleri: kopyala, sil, kolonları kopyala.
// Gerçek model uzayı üzerinde çalışır; seçim → nokta → önek sırasıyla ilerler.
using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;

namespace MetrajPanel.Features.Cad
{
    public static class CadKat
    {
        /// <summary>KATKOPYALA — seçilen nesneleri taşıma vektörü kadar klonlar, istenirse katman öneki ekler.</summary>
        public static void KatKopyala(Transaction tr, Database db, Editor ed)
        {
            var secim = CadKopru.SecimAl(ed, "\nKopyalanacak nesneleri seçin:");
            if (secim.Status != PromptStatus.OK || secim.Value == null || secim.Value.Count == 0)
            {
                ed.WriteMessage("\nKATKOPYALA: seçim yok, iptal.");
                return;
            }

            var p1 = ed.GetPoint("\nKaynak nokta (taban): ");
            if (p1.Status != PromptStatus.OK) { ed.WriteMessage("\nİptal."); return; }

            var p2 = ed.GetPoint("\nHedef nokta (kaynak noktadan fark): ");
            if (p2.Status != PromptStatus.OK) { ed.WriteMessage("\nİptal."); return; }

            var onekSonuc = ed.GetString("\nYeni katman öneki (boş = katmanlar aynı kalsın): ");
            string onek = onekSonuc.Status == PromptStatus.OK ? (onekSonuc.StringResult ?? "").Trim() : "";
            if (onek.Length > 0) onek = CadKopru.KatmanAdiTemizle(onek) + "-";

            var ms = CadKopru.ModelUzay(tr, db);
            var vektor = p2.Value - p1.Value;
            var matris = Matrix3d.Displacement(vektor);

            int kopyalanan = 0, kilitli = 0;
            foreach (SelectedObject so in secim.Value)
            {
                if (so == null) continue;
                var ent = tr.GetObject(so.ObjectId, OpenMode.ForRead) as Entity;
                if (ent == null) continue;
                if (KatmanKilitliMi(tr, db, ent.Layer)) { kilitli++; continue; }

                var kopya = (Entity)ent.Clone();
                kopya.TransformBy(matris);

                if (onek.Length > 0 && !string.IsNullOrEmpty(ent.Layer) && ent.Layer != "0")
                {
                    var yeniKatman = onek + ent.Layer;
                    CadKopru.KatmanAl(tr, db, yeniKatman);
                    kopya.Layer = CadKopru.KatmanAdiTemizle(yeniKatman);
                }

                ms.AppendEntity(kopya);
                tr.AddNewlyCreatedDBObject(kopya, true);
                kopyalanan++;
            }

            ed.WriteMessage("\nKATKOPYALA: " + kopyalanan + " nesne kopyalandı"
                + (onek.Length > 0 ? " (önek: " + onek.TrimEnd('-') + ")" : "")
                + (kilitli > 0 ? ", " + kilitli + " kilitli katman atlandı" : "") + ".");
        }

        /// <summary>KATSIL — seçilen nesneleri onay aldıktan sonra siler. Geri alınamaz işlem, onay zorunlu.</summary>
        public static void KatSil(Transaction tr, Database db, Editor ed)
        {
            var secim = CadKopru.SecimAl(ed, "\nSilinecek nesneleri seçin:");
            if (secim.Status != PromptStatus.OK || secim.Value == null || secim.Value.Count == 0)
            {
                ed.WriteMessage("\nKATSIL: seçim yok, iptal.");
                return;
            }

            int adet = secim.Value.Count;
            if (!CadKopru.OnayAl(ed, adet + " nesne kalıcı olarak silinecek. Onaylıyor musunuz?"))
            {
                ed.WriteMessage("\nKATSIL: iptal edildi, hiçbir şey silinmedi.");
                return;
            }

            int silinen = 0, kilitli = 0;
            foreach (SelectedObject so in secim.Value)
            {
                if (so == null) continue;
                var ent = tr.GetObject(so.ObjectId, OpenMode.ForRead) as Entity;
                if (ent == null) continue;
                if (KatmanKilitliMi(tr, db, ent.Layer)) { kilitli++; continue; }

                ent.UpgradeOpen();
                ent.Erase();
                silinen++;
            }

            ed.WriteMessage("\nKATSIL: " + silinen + " nesne silindi"
                + (kilitli > 0 ? ", " + kilitli + " kilitli nesne atlandı" : "") + ".");
        }

        /// <summary>KOLONKOPYALA — kolon katmanındaki nesneleri taşıma vektörü kadar kopyalar.</summary>
        public static void KolonlariKopyala(Transaction tr, Database db, Editor ed)
        {
            var secim = CadKopru.SecimAl(ed, "\nKolonları (veya tüm katı) seçin:");
            if (secim.Status != PromptStatus.OK || secim.Value == null || secim.Value.Count == 0)
            {
                ed.WriteMessage("\nKOLONKOPYALA: seçim yok, iptal.");
                return;
            }

            var p1 = ed.GetPoint("\nKaynak nokta (taban): ");
            if (p1.Status != PromptStatus.OK) { ed.WriteMessage("\nİptal."); return; }

            var p2 = ed.GetPoint("\nHedef nokta: ");
            if (p2.Status != PromptStatus.OK) { ed.WriteMessage("\nİptal."); return; }

            // Önce kolon katmanlarına göre daralt; hiç eşleşme yoksa tüm seçim kullanılır.
            var idler = new List<ObjectId>();
            foreach (SelectedObject so in secim.Value)
            {
                if (so == null) continue;
                var ent = tr.GetObject(so.ObjectId, OpenMode.ForRead) as Entity;
                if (ent == null) continue;
                if (DesenEslesir(ent.Layer, "*KOLON*") || DesenEslesir(ent.Layer, "*COL*")
                    || DesenEslesir(ent.Layer, "*KOL*"))
                    idler.Add(so.ObjectId);
            }
            if (idler.Count == 0)
            {
                idler = secim.Value.GetObjectIds().ToList();
                ed.WriteMessage("\nKolon katmanı bulunamadı; tüm seçim kopyalanıyor.");
            }

            var ms = CadKopru.ModelUzay(tr, db);
            var matris = Matrix3d.Displacement(p2.Value - p1.Value);

            int kopyalanan = 0, kilitli = 0;
            foreach (var id in idler)
            {
                var ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (ent == null) continue;
                if (KatmanKilitliMi(tr, db, ent.Layer)) { kilitli++; continue; }

                var kopya = (Entity)ent.Clone();
                kopya.TransformBy(matris);
                ms.AppendEntity(kopya);
                tr.AddNewlyCreatedDBObject(kopya, true);
                kopyalanan++;
            }

            ed.WriteMessage("\nKOLONKOPYALA: " + kopyalanan + " kolon kopyalandı"
                + (kilitli > 0 ? ", " + kilitli + " kilitli atlandı" : "") + ".");
        }

        public static bool KatmanKilitliMi(Transaction tr, Database db, string katmanAdi)
        {
            try
            {
                if (string.IsNullOrEmpty(katmanAdi)) return false;
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                if (!lt.Has(katmanAdi)) return false;
                var ltr = (LayerTableRecord)tr.GetObject(lt[katmanAdi], OpenMode.ForRead);
                return ltr.IsLocked;
            }
            catch { return false; }
        }

        /// <summary>Basit joker eşleme: * (her şey) ve ? (tek karakter), büyük/küçük harf duyarsız.</summary>
        public static bool DesenEslesir(string metin, string desen)
        {
            if (string.IsNullOrEmpty(desen)) return false;
            if (string.IsNullOrEmpty(metin)) metin = "";

            string regex = "^" + System.Text.RegularExpressions.Regex.Escape(desen)
                .Replace("\\*", ".*").Replace("\\?", ".") + "$";
            return System.Text.RegularExpressions.Regex.IsMatch(
                metin, regex, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }
    }
}
