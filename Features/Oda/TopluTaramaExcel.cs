// Toplu tarama sonucunu Excel'e aktarır — 3 sekme: Dosyalar, Katmanlar, Hatalar.
// Interop deseni PanelExcelAktarim.cs ile aynıdır (Excel.Application + Finally + ReleaseComObject).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using MetrajPanel.Core.Oda;
using Excel = Microsoft.Office.Interop.Excel;

namespace MetrajPanel.Features.Oda
{
    /// <summary>Tarama sonucunu .xlsx olarak yazan yardımcı sınıf.</summary>
    public static class TopluTaramaExcel
    {
        public static void Yaz(
            IEnumerable<TaramaDosyaSatiri> dosyalar,
            IEnumerable<KatmanSatiri> katmanlar,
            IEnumerable<TaramaHatasi> hatalar,
            string klasor,
            string dosyaYolu)
        {
            if (string.IsNullOrWhiteSpace(dosyaYolu))
                throw new ArgumentException("Dosya yolu boş.", "dosyaYolu");

            var dosyaListesi = (dosyalar ?? Enumerable.Empty<TaramaDosyaSatiri>()).ToList();
            var katmanListesi = (katmanlar ?? Enumerable.Empty<KatmanSatiri>()).ToList();
            var hataListesi = (hatalar ?? Enumerable.Empty<TaramaHatasi>()).ToList();

            Excel.Application app = null;
            Excel.Workbook wb = null;
            Excel.Worksheet wsDosya = null;
            Excel.Worksheet wsKatman = null;
            Excel.Worksheet wsHata = null;

            try
            {
                app = new Excel.Application { Visible = false, DisplayAlerts = false };
                wb = app.Workbooks.Add(Type.Missing);

                wsDosya = (Excel.Worksheet)wb.Sheets[1];
                wsDosya.Name = "Dosyalar";
                wsKatman = (Excel.Worksheet)wb.Sheets.Add(Type.Missing, wsDosya);
                wsKatman.Name = "Katmanlar";
                wsHata = (Excel.Worksheet)wb.Sheets.Add(Type.Missing, wsKatman);
                wsHata.Name = "Hatalar";

                DosyaSayfasiniYaz(wsDosya, dosyaListesi, klasor);
                KatmanSayfasiniYaz(wsKatman, katmanListesi, dosyaListesi.Count);
                HataSayfasiniYaz(wsHata, hataListesi);

                wsDosya.Activate();
                wb.SaveAs(
                    dosyaYolu,
                    Excel.XlFileFormat.xlOpenXMLWorkbook,
                    Type.Missing, Type.Missing, Type.Missing, false,
                    Excel.XlSaveAsAccessMode.xlNoChange,
                    Type.Missing, Type.Missing, Type.Missing, Type.Missing, Type.Missing);
            }
            finally
            {
                try { if (wb != null) wb.Close(false); } catch { }
                try { if (app != null) app.Quit(); } catch { }
                SerbestBirak(wsHata);
                SerbestBirak(wsKatman);
                SerbestBirak(wsDosya);
                SerbestBirak(wb);
                SerbestBirak(app);
            }
        }

        private static void DosyaSayfasiniYaz(Excel.Worksheet ws, List<TaramaDosyaSatiri> liste, string klasor)
        {
            string[] basliklar = { "Dosya", "Klasör", "Birim", "Varlık", "Uzunluk (m)", "Blok", "Yazı", "Katman" };
            BaslikYaz(ws, basliklar);

            int row = 2;
            foreach (var d in liste)
            {
                ws.Cells[row, 1] = d.Ad ?? "";
                ws.Cells[row, 2] = d.KlasorAdi ?? "";
                ws.Cells[row, 3] = d.Birim ?? "";
                ws.Cells[row, 4] = d.Entity.ToString(CultureInfo.InvariantCulture);
                ws.Cells[row, 5] = Math.Round(d.UzunlukMetre, 3).ToString("0.000", CultureInfo.InvariantCulture);
                ws.Cells[row, 6] = d.Blok.ToString(CultureInfo.InvariantCulture);
                ws.Cells[row, 7] = d.Yazi.ToString(CultureInfo.InvariantCulture);
                ws.Cells[row, 8] = d.KatmanSayisi.ToString(CultureInfo.InvariantCulture);
                row++;
            }

            // Toplam satırı
            if (liste.Count > 0)
            {
                ws.Cells[row, 1] = "TOPLAM";
                ws.Cells[row, 4] = liste.Sum(x => x.Entity).ToString(CultureInfo.InvariantCulture);
                ws.Cells[row, 5] = Math.Round(liste.Sum(x => x.UzunlukMetre), 3)
                    .ToString("0.000", CultureInfo.InvariantCulture);
                Excel.Range toplam = ws.Range["A" + row.ToString(CultureInfo.InvariantCulture),
                                            "H" + row.ToString(CultureInfo.InvariantCulture)];
                toplam.Font.Bold = true;
                toplam.Interior.Color = 0xE2F0D9;
            }

            Bicimlendir(ws, "H", liste.Count + 1, new[] { "E" });
            ws.Cells[liste.Count + 3, 1] = "Klasör: " + (klasor ?? "");
            ws.Cells[liste.Count + 4, 1] = "Tarih : " + DateTime.Now.ToString("dd.MM.yyyy HH:mm");
        }

        private static void KatmanSayfasiniYaz(Excel.Worksheet ws, List<KatmanSatiri> liste, int dosyaSayisi)
        {
            string[] basliklar = { "Katman", "Uzunluk (m)", "Dosya Sayısı" };
            BaslikYaz(ws, basliklar);

            int row = 2;
            foreach (var k in liste)
            {
                ws.Cells[row, 1] = k.Katman ?? "";
                ws.Cells[row, 2] = Math.Round(k.UzunlukMetre, 3).ToString("0.000", CultureInfo.InvariantCulture);
                ws.Cells[row, 3] = k.DosyaSayisi.ToString(CultureInfo.InvariantCulture);
                row++;
            }

            if (liste.Count > 0)
            {
                ws.Cells[row, 1] = "TOPLAM";
                ws.Cells[row, 2] = Math.Round(liste.Sum(x => x.UzunlukMetre), 3)
                    .ToString("0.000", CultureInfo.InvariantCulture);
                Excel.Range toplam = ws.Range["A" + row.ToString(CultureInfo.InvariantCulture),
                                            "C" + row.ToString(CultureInfo.InvariantCulture)];
                toplam.Font.Bold = true;
                toplam.Interior.Color = 0xE2F0D9;
            }

            Bicimlendir(ws, "C", liste.Count + 1, new[] { "B" });
            ws.Cells[liste.Count + 3, 1] = "Taranan dosya: " + dosyaSayisi.ToString(CultureInfo.InvariantCulture);
        }

        private static void HataSayfasiniYaz(Excel.Worksheet ws, List<TaramaHatasi> liste)
        {
            string[] basliklar = { "Dosya", "Mesaj", "Çıkış Kodu" };
            BaslikYaz(ws, basliklar);

            int row = 2;
            foreach (var h in liste)
            {
                ws.Cells[row, 1] = System.IO.Path.GetFileName(h.Dosya ?? "");
                ws.Cells[row, 2] = h.Mesaj ?? "";
                ws.Cells[row, 3] = h.CikisKodu.ToString(CultureInfo.InvariantCulture);
                row++;
            }

            if (liste.Count == 0)
                ws.Cells[2, 1] = "Hata yok.";

            Bicimlendir(ws, "C", liste.Count + 1, new string[0]);
        }

        private static void BaslikYaz(Excel.Worksheet ws, string[] basliklar)
        {
            for (int i = 0; i < basliklar.Length; i++)
                ws.Cells[1, i + 1] = basliklar[i];

            Excel.Range baslik = ws.Range[ws.Cells[1, 1], ws.Cells[1, basliklar.Length]];
            baslik.Font.Bold = true;
            baslik.Interior.Color = 0xD9E2F3;
            baslik.Borders.LineStyle = 1;
        }

        private static void Bicimlendir(Excel.Worksheet ws, string sonKolon, int sonSatir, string[] sayiKolonlari)
        {
            if (sonSatir < 1) return;

            Excel.Range alan = ws.Range["A1", sonKolon + sonSatir.ToString(CultureInfo.InvariantCulture)];
            alan.Borders.LineStyle = 1;

            foreach (var kolon in sayiKolonlari)
            {
                if (sonSatir < 2) break;
                ws.Range[kolon + "2", kolon + sonSatir.ToString(CultureInfo.InvariantCulture)]
                    .NumberFormat = "#,##0.000";
            }

            ws.Columns.AutoFit();
        }

        private static void SerbestBirak(object com)
        {
            try { if (com != null && Marshal.IsComObject(com)) Marshal.ReleaseComObject(com); }
            catch { }
        }
    }
}
