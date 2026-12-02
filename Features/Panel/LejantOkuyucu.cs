// LejantOkuyucu — lejant bloklarını AutoCAD çiziminden toplar (saf kısım: OcLejant).
// Kural: modeless panelden çizim DEĞİŞTİRİLMEZ; yalnızca okuma (OpenMode.ForRead).
using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using MetrajPanel.Core.Motor;

namespace MetrajPanel.Features.Panel
{
    /// <summary>Lejant bloklarını (ad + attribute + iç metinler) çizimden toplar.</summary>
    public static class LejantOkuyucu
    {
        /// <summary>
        /// Model uzayındaki lejant bloklarını toplar. Aynı blok adı tek satırda birleşir
        /// (Adet = referans sayısı), metinler birleştirilir.
        /// </summary>
        public static List<LejantBlok> Topla(Document belge)
        {
            var sonuc = new List<LejantBlok>();
            if (belge == null || belge.Database == null) return sonuc;

            var indeks = new Dictionary<string, LejantBlok>(StringComparer.OrdinalIgnoreCase);

            using (DocumentLock kilit = belge.LockDocument())
            using (Transaction tr = belge.Database.TransactionManager.StartOpenCloseTransaction())
            {
                var bt = (BlockTable)tr.GetObject(belge.Database.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);

                foreach (ObjectId id in ms)
                {
                    var br = tr.GetObject(id, OpenMode.ForRead, false) as BlockReference;
                    if (br == null) continue;

                    ObjectId blokId = br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord;
                    var rec = tr.GetObject(blokId, OpenMode.ForRead, false) as BlockTableRecord;
                    string ad = rec?.Name ?? "";
                    if (!OcLejant.LejantBlokMu(ad)) continue;

                    if (!indeks.TryGetValue(ad, out var kayit))
                    {
                        kayit = new LejantBlok { BlokAdi = ad, Katman = br.Layer };
                        indeks[ad] = kayit;
                        sonuc.Add(kayit);
                    }
                    kayit.Adet++;

                    foreach (ObjectId okuId in br.AttributeCollection)
                    {
                        if (tr.GetObject(okuId, OpenMode.ForRead, false) is AttributeReference attr
                            && !string.IsNullOrWhiteSpace(attr.TextString))
                            kayit.Metinler.Add(attr.TextString);
                    }

                    if (rec != null && kayit.Metinler.Count < 200)
                    {
                        foreach (ObjectId icId in rec)
                        {
                            var ic = tr.GetObject(icId, OpenMode.ForRead, false);
                            string metin = ic is DBText t ? t.TextString
                                : ic is MText mt ? mt.Contents
                                : null;
                            if (!string.IsNullOrWhiteSpace(metin)) kayit.Metinler.Add(metin);
                        }
                    }
                }

                tr.Commit();
            }

            return sonuc;
        }
    }
}