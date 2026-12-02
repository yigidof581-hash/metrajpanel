// CadLayer — katman (layer) üretimi: POSLAYER ve OTOMATIKLAYER.
// Katman adları profil JSON'undaki desenlerden türetilir; joker karakterler temizlenir.
using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using MetrajPanel.Core;

namespace MetrajPanel.Features.Cad
{
    public static class CadLayer
    {
        // ACI renkleri (1 kırmızı, 2 sarı, 3 yeşil, 4 camgöbeği, 5 mavi, 6 eflatun, 30 turuncu, 8 gri, 9 açık gri, 140, 240)
        private static readonly short[] Palet = { 1, 2, 3, 4, 5, 6, 30, 8, 9, 140, 240 };

        public static TesisatProfili ProfilYukle(TesisatTipi tip)
        {
            var sonuc = new ProfileLoader().Getir(tip);
            return sonuc.Basarili ? sonuc.Deger : null;
        }

        /// <summary>Komut satırından profil seçimi (Enter = Yangin).</summary>
        public static TesisatTipi ProfilSec(Editor ed, TesisatTipi varsayilan = TesisatTipi.Yangin)
        {
            var pko = new PromptKeywordOptions("\nTesisat profili")
            {
                AllowNone = true
            };
            foreach (TesisatTipi t in Enum.GetValues(typeof(TesisatTipi)))
                pko.Keywords.Add(t.ToString());

            var r = ed.GetKeywords(pko);
            if (r.Status != PromptStatus.OK || string.IsNullOrEmpty(r.StringResult)) return varsayilan;

            TesisatTipi secilen;
            return Enum.TryParse(r.StringResult, true, out secilen) ? secilen : varsayilan;
        }

        /// <summary>
        /// POSLAYER — profildeki katman desenlerinden gerçek katman üretir.
        /// Döner: (oluşturulan, zaten vardı) adetleri.
        /// </summary>
        public static Tuple<int, int, List<string>> PosLayerOlustur(
            Transaction tr, Database db, TesisatTipi tip)
        {
            var profil = ProfilYukle(tip);
            var desenler = profil != null && profil.LayerDesenleri.Count > 0
                ? profil.LayerDesenleri
                : new List<string> { "*" + tip.ToString().ToUpperInvariant() + "*" };

            int olusan = 0, mevcut = 0;
            var adlar = new List<string>();

            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            int i = 0;
            foreach (var desen in desenler)
            {
                var ad = CadKopru.DesendenKatmanAdi(desen);
                if (string.IsNullOrEmpty(ad)) continue;
                if (adlar.Contains(ad)) continue;
                adlar.Add(ad);

                if (lt.Has(ad)) { mevcut++; continue; }
                CadKopru.KatmanAl(tr, db, ad, Palet[i % Palet.Length]);
                olusan++;
                i++;
            }

            return Tuple.Create(olusan, mevcut, adlar);
        }

        /// <summary>
        /// OTOMATIKLAYER — disiplin önekiyle standart mekanik katman seti üretir.
        /// Örn. YANGIN-BORU, YANGIN-VANA, YANGIN-FITTING, YANGIN-ASKI + ortak MP-* katmanları.
        /// </summary>
        public static Tuple<int, int, List<string>> OtomatikLayerlarOlustur(
            Transaction tr, Database db, TesisatTipi tip)
        {
            var profil = ProfilYukle(tip);
            string onek = "MP";

            if (profil != null && profil.LayerDesenleri.Count > 0)
            {
                var aday = CadKopru.DesendenKatmanAdi(profil.LayerDesenleri[0]);
                if (!string.IsNullOrEmpty(aday)) onek = aday;
            }
            else
            {
                onek = tip.ToString().ToUpperInvariant();
            }

            var set = new List<Tuple<string, short>>
            {
                Tuple.Create(onek + "-BORU",    (short)3),
                Tuple.Create(onek + "-VANA",    (short)1),
                Tuple.Create(onek + "-FITTING", (short)4),
                Tuple.Create(onek + "-ASKI",    (short)2),
                Tuple.Create(onek + "-IZO",     (short)140),
                Tuple.Create("MP-YAZI",         (short)7),
                Tuple.Create("MP-OLCU",         (short)8),
                Tuple.Create("MP-KOLON",        (short)6)
            };

            int olusan = 0, mevcut = 0;
            var adlar = new List<string>();
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);

            foreach (var s in set)
            {
                adlar.Add(s.Item1);
                if (lt.Has(s.Item1)) { mevcut++; continue; }
                CadKopru.KatmanAl(tr, db, s.Item1, s.Item2);
                olusan++;
            }

            return Tuple.Create(olusan, mevcut, adlar);
        }
    }
}
