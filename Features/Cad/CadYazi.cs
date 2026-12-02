// CadYazi — metin güncelleme: DBText, MText ve blok özniteliklerinde bul-değiştir.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;

namespace MetrajPanel.Features.Cad
{
    public static class CadYazi
    {
        /// <summary>
        /// YAZIGUNCELLE — seçili nesnelerde (veya tüm çizimde) metin bul-değiştir.
        /// Döner: (değişen nesne, değişen metin adedi).
        /// </summary>
        public static Tuple<int, int> YaziyiGuncelle(Transaction tr, Database db, Editor ed)
        {
            var bulSonuc = ed.GetString("\nAranacak metin: ");
            if (bulSonuc.Status != PromptStatus.OK || string.IsNullOrWhiteSpace(bulSonuc.StringResult))
            {
                ed.WriteMessage("\nYAZIGUNCELLE: aranacak metin boş, iptal.");
                return Tuple.Create(0, 0);
            }

            var yeniSonuc = ed.GetString("\nYeni metin (boş = sil): ");
            if (yeniSonuc.Status != PromptStatus.OK)
            {
                ed.WriteMessage("\nYAZIGUNCELLE: iptal.");
                return Tuple.Create(0, 0);
            }

            string aranan = bulSonuc.StringResult;
            string yeni = yeniSonuc.StringResult ?? "";

            List<ObjectId> idler;
            if (CadKopru.OnayAl(ed, "Tüm çizimde mi değiştirilsin?"))
            {
                idler = CadKopru.ModelUzayIdleri(tr, db).ToList();
            }
            else
            {
                var secim = CadKopru.SecimAl(ed, "\nMetin aranacak nesneleri seçin:");
                if (secim.Status != PromptStatus.OK || secim.Value == null || secim.Value.Count == 0)
                {
                    ed.WriteMessage("\nYAZIGUNCELLE: seçim yok, iptal.");
                    return Tuple.Create(0, 0);
                }
                idler = secim.Value.GetObjectIds().ToList();
            }

            int nesne = 0, metin = 0;
            foreach (var id in idler)
            {
                var ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (ent == null) continue;
                if (CadKat.KatmanKilitliMi(tr, db, ent.Layer)) continue;

                if (ent is DBText dt)
                {
                    string eski = dt.TextString ?? "";
                    string yeniMetin = Degistir(eski, aranan, yeni);
                    if (yeniMetin != eski)
                    {
                        ent.UpgradeOpen();
                        dt.TextString = yeniMetin;
                        nesne++; metin++;
                    }
                }
                else if (ent is MText mt)
                {
                    string eski = mt.Contents ?? "";
                    string yeniMetin = Degistir(eski, aranan, yeni);
                    if (yeniMetin != eski)
                    {
                        ent.UpgradeOpen();
                        mt.Contents = yeniMetin;
                        nesne++; metin++;
                    }
                }
                else if (ent is BlockReference br && br.AttributeCollection.Count > 0)
                {
                    bool blokDegisti = false;
                    foreach (ObjectId attId in br.AttributeCollection)
                    {
                        var att = tr.GetObject(attId, OpenMode.ForRead) as AttributeReference;
                        if (att == null) continue;
                        string eski = att.TextString ?? "";
                        string yeniMetin = Degistir(eski, aranan, yeni);
                        if (yeniMetin == eski) continue;
                        att.UpgradeOpen();
                        att.TextString = yeniMetin;
                        metin++;
                        blokDegisti = true;
                    }
                    if (blokDegisti) nesne++;
                }
            }

            ed.WriteMessage("\nYAZIGUNCELLE: " + nesne + " nesnede " + metin
                + " metin değişti (\"" + aranan + "\" → \"" + yeni + "\").");
            return Tuple.Create(nesne, metin);
        }

        /// <summary>Büyük/küçük harf duyarsız, tam düz metin değişimi (regex değil).</summary>
        public static string Degistir(string kaynak, string aranan, string yeni)
        {
            if (string.IsNullOrEmpty(kaynak) || string.IsNullOrEmpty(aranan)) return kaynak;
            return Regex.Replace(kaynak, Regex.Escape(aranan), yeni ?? "",
                RegexOptions.IgnoreCase);
        }
    }
}
