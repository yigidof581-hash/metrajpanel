// CadKomutlar — AutoCAD komut girişleri (MP öneki: çakışma olmasın).
// Panel butonları bu komutları SendStringToExecute ile çağırır.
using System;
using Autodesk.AutoCAD.Runtime;

namespace MetrajPanel.Features.Cad
{
    public sealed class CadKomutlar
    {
        [CommandMethod("MPPOSLAYER")]
        public void PosLayer()
        {
            var doc = CadKopru.Belge;
            if (doc == null) return;
            var ed = doc.Editor;
            var tip = CadLayer.ProfilSec(ed);

            CadKopru.Calistir(doc, (tr, db, e) =>
            {
                var r = CadLayer.PosLayerOlustur(tr, db, tip);
                e.WriteMessage("\nPOSLAYER (" + tip + "): " + r.Item1 + " yeni katman, "
                    + r.Item2 + " zaten vardı.");
                e.WriteMessage("\n  " + string.Join(", ", r.Item3.ToArray()));
            }, "MPPOSLAYER");
        }

        [CommandMethod("MPOTOLAYER")]
        public void OtomatikLayerlar()
        {
            var doc = CadKopru.Belge;
            if (doc == null) return;
            var ed = doc.Editor;
            var tip = CadLayer.ProfilSec(ed);

            CadKopru.Calistir(doc, (tr, db, e) =>
            {
                var r = CadLayer.OtomatikLayerlarOlustur(tr, db, tip);
                e.WriteMessage("\nOTOMATIKLAYER (" + tip + "): " + r.Item1 + " yeni, "
                    + r.Item2 + " mevcut.");
                e.WriteMessage("\n  " + string.Join(", ", r.Item3.ToArray()));
            }, "MPOTOLAYER");
        }

        [CommandMethod("MPKATKOPYALA")]
        public void KatKopyala()
        {
            var doc = CadKopru.Belge;
            if (doc == null) return;
            CadKopru.Calistir(doc, (tr, db, ed) => CadKat.KatKopyala(tr, db, ed), "MPKATKOPYALA");
        }

        [CommandMethod("MPKATSIL")]
        public void KatSil()
        {
            var doc = CadKopru.Belge;
            if (doc == null) return;
            CadKopru.Calistir(doc, (tr, db, ed) => CadKat.KatSil(tr, db, ed), "MPKATSIL");
        }

        [CommandMethod("MPKOLONKOPYALA")]
        public void KolonlariKopyala()
        {
            var doc = CadKopru.Belge;
            if (doc == null) return;
            CadKopru.Calistir(doc, (tr, db, ed) => CadKat.KolonlariKopyala(tr, db, ed), "MPKOLONKOPYALA");
        }

        [CommandMethod("MPYAZIGUNCELLE")]
        public void YaziyiGuncelle()
        {
            var doc = CadKopru.Belge;
            if (doc == null) return;
            CadKopru.Calistir(doc, (tr, db, ed) => CadYazi.YaziyiGuncelle(tr, db, ed), "MPYAZIGUNCELLE");
        }

        [CommandMethod("MPGORUNUM")]
        public void GorunumYonu()
        {
            var doc = CadKopru.Belge;
            if (doc == null) return;
            CadKopru.Calistir(doc, (tr, db, ed) => CadGorunum.GorunumYonu(tr, db, ed), "MPGORUNUM");
        }

        [CommandMethod("MPENTITYSEC")]
        public void EntitySec()
        {
            var doc = CadKopru.Belge;
            if (doc == null) return;
            CadKopru.Calistir(doc, (tr, db, ed) => CadSecim.EntitySec(tr, db, ed), "MPENTITYSEC");
        }

        [CommandMethod("MPSELECTSIMILE")]
        public void SelectSimile()
        {
            var doc = CadKopru.Belge;
            if (doc == null) return;
            CadKopru.Calistir(doc, (tr, db, ed) => CadSecim.SelectSimile(tr, db, ed), "MPSELECTSIMILE");
        }

        // --- B partisi: etkileşimli çizim komutları ---

        [CommandMethod("MPBORLA")]
        public void Borla()
        {
            var doc = CadKopru.Belge;
            if (doc == null) return;
            CadKopru.Calistir(doc, (tr, db, ed) => CadBoru.Borla(tr, db, ed), "MPBORLA");
        }

        [CommandMethod("MPCOKLUBORLA")]
        public void CokluBorla()
        {
            var doc = CadKopru.Belge;
            if (doc == null) return;
            CadKopru.Calistir(doc, (tr, db, ed) => CadBoru.CokluBorla(tr, db, ed), "MPCOKLUBORLA");
        }

        [CommandMethod("MPVANA")]
        public void VanaEkle()
        {
            var doc = CadKopru.Belge;
            if (doc == null) return;
            CadKopru.Calistir(doc, (tr, db, ed) => CadEkipman.Ekle(tr, db, ed, CadEkipman.EkipmanTuru.Vana), "MPVANA");
        }

        [CommandMethod("MPKELEPCE")]
        public void KelepceEkle()
        {
            var doc = CadKopru.Belge;
            if (doc == null) return;
            CadKopru.Calistir(doc, (tr, db, ed) => CadEkipman.Ekle(tr, db, ed, CadEkipman.EkipmanTuru.Kelepce), "MPKELEPCE");
        }

        [CommandMethod("MPJANT")]
        public void JantEkle()
        {
            var doc = CadKopru.Belge;
            if (doc == null) return;
            CadKopru.Calistir(doc, (tr, db, ed) => CadEkipman.Ekle(tr, db, ed, CadEkipman.EkipmanTuru.Jant), "MPJANT");
        }

        [CommandMethod("MPKORIDOR")]
        public void Koridor()
        {
            var doc = CadKopru.Belge;
            if (doc == null) return;
            CadKopru.Calistir(doc, (tr, db, ed) => CadKoridor.KoridorBirlestir(tr, db, ed), "MPKORIDOR");
        }

        [CommandMethod("MPKORUMA")]
        public void KorumaAlani()
        {
            var doc = CadKopru.Belge;
            if (doc == null) return;
            CadKopru.Calistir(doc, (tr, db, ed) => CadKoridor.KorumaAlani(tr, db, ed), "MPKORUMA");
        }

        // --- B Faz 1: kütüphaneden seçilen kalemi yerleştirme ---

        [CommandMethod("MPLIBYERLESTIR")]
        public void Yerlestir()
        {
            var doc = CadKopru.Belge;
            if (doc == null) return;
            CadKopru.Calistir(doc, (tr, db, ed) => CadKatalogYerlestir.Yerlestir(tr, db, ed), "MPLIBYERLESTIR");
        }
    }
}
