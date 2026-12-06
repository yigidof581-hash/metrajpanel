// Panel metraj Excel aktarımı — PanelMotorSonuc'u Interop Excel ile .xlsx yazar.
// İki sekme: "Metraj" (kalem detayı) + "Özet" (kategori toplamları).
// ExcelKutuphanesi.cs ile aynı Interop deseni (Excel.Application + Finally + ReleaseComObject).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using Excel = Microsoft.Office.Interop.Excel;

namespace MetrajPanel.Features.Panel
{
    /// <summary>Panel motoru sonucunu Excel'e aktaran yardımcı sınıf.</summary>
    public static class PanelExcelAktarim
    {
        /// <summary>Metraj ve özet sekmelerini içeren bir .xlsx dosyası yazar.</summary>
        public static void Yaz(PanelMotorSonuc sonuc, string dosyaYolu)
        {
            if (sonuc == null) throw new ArgumentNullException(nameof(sonuc));
            if (string.IsNullOrWhiteSpace(dosyaYolu)) throw new ArgumentException("Dosya yolu boş.", nameof(dosyaYolu));

            Excel.Application app = null;
            Excel.Workbook wb = null;
            Excel.Worksheet wsMetraj = null;
            Excel.Worksheet wsOzet = null;
            try
            {
                app = new Excel.Application { Visible = false, DisplayAlerts = false };
                wb = app.Workbooks.Add(Type.Missing);

                // Varsayılan sayfayı "Metraj" olarak kullan, sonra "Özet" ekle.
                wsMetraj = (Excel.Worksheet)wb.Sheets[1];
                wsMetraj.Name = "Metraj";
                wsOzet = (Excel.Worksheet)wb.Sheets.Add(Type.Missing, wsMetraj);
                wsOzet.Name = "Özet";

                MetrajSayfasiniYaz(wsMetraj, sonuc);
                OzetSayfasiniYaz(wsOzet, sonuc);

                wsMetraj.Activate();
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
                SerbestBirak(wsOzet);
                SerbestBirak(wsMetraj);
                SerbestBirak(wb);
                SerbestBirak(app);
            }
        }

        private static void MetrajSayfasiniYaz(Excel.Worksheet ws, PanelMotorSonuc sonuc)
        {
            string[] basliklar =
            {
                "Poz No", "Tanım", "Kategori", "Birim", "Miktar", "Çap (DN)", "B.M.K", "Durum", "Kaynak",
                "Birim Fiyat", "Tutar", "Kat"
            };

            for (int i = 0; i < basliklar.Length; i++)
                ws.Cells[1, i + 1] = basliklar[i];

            int row = 2;
            var kalemler = sonuc.Kalemler ?? new List<PanelKalem>();
            foreach (var k in kalemler)
            {
                ws.Cells[row, 1] = k.PozNo;
                ws.Cells[row, 2] = k.Tanim;
                ws.Cells[row, 3] = k.Kategori;
                ws.Cells[row, 4] = k.Birim;
                ws.Cells[row, 5] = Math.Round(k.Miktar, 2).ToString("0.00", CultureInfo.InvariantCulture);
                ws.Cells[row, 6] = k.Dn.HasValue ? k.Dn.Value.ToString(CultureInfo.InvariantCulture) : "";
                ws.Cells[row, 7] = k.Bmk ?? "";
                ws.Cells[row, 8] = k.Durum;
                ws.Cells[row, 9] = k.Kaynak;
                // Birim Fiyat (J) — fiyat listesi yüklendiyse dolar, yoksa boş.
                ws.Cells[row, 10] = k.BirimFiyat > 0
                    ? k.BirimFiyat.ToString("0.00", CultureInfo.InvariantCulture)
                    : "";
                // Tutar (K) = Miktar * Birim Fiyat (formül).
                string r = row.ToString(CultureInfo.InvariantCulture);
                ws.Cells[row, 11] = "=IF(ISNUMBER(J" + r + "),E" + r + "*J" + r + ",0)";
                ws.Cells[row, 12] = k.Kat ?? "";
                row++;
            }

            int sonVeri = Math.Max(1, row - 1);

            // TOPLAM satırı (fikir 2): miktar ve tutar toplamı.
            int toplamSatir = sonVeri + 1;
            ws.Cells[toplamSatir, 1] = "TOPLAM";
            ws.Cells[toplamSatir, 4] = "";
            ws.Cells[toplamSatir, 5] = "=SUM(E2:E" + sonVeri.ToString(CultureInfo.InvariantCulture) + ")";
            ws.Cells[toplamSatir, 11] = "=SUM(K2:K" + sonVeri.ToString(CultureInfo.InvariantCulture) + ")";
            var toplamHucre = ws.Range["A" + toplamSatir.ToString(CultureInfo.InvariantCulture), "L" + toplamSatir.ToString(CultureInfo.InvariantCulture)];
            toplamHucre.Font.Bold = true;
            toplamHucre.Interior.Color = 0xFFF2CC;

            // Başlık biçimi
            Excel.Range baslik = ws.Range["A1", "L1"];
            baslik.Font.Bold = true;
            baslik.Interior.Color = 0xD9E2F3;
            baslik.Borders.LineStyle = 1;

            if (sonVeri >= 2)
            {
                Excel.Range veri = ws.Range["A1", "L" + sonVeri.ToString(CultureInfo.InvariantCulture)];
                veri.Borders.LineStyle = 1;
                ws.Range["E2", "E" + sonVeri.ToString(CultureInfo.InvariantCulture)].NumberFormat = "#,##0.00";
                ws.Range["J2", "K" + sonVeri.ToString(CultureInfo.InvariantCulture)].NumberFormat = "#,##0.00";
                ws.Range["E" + toplamSatir.ToString(CultureInfo.InvariantCulture), "E" + toplamSatir.ToString(CultureInfo.InvariantCulture)].NumberFormat = "#,##0.00";
                ws.Range["K" + toplamSatir.ToString(CultureInfo.InvariantCulture), "K" + toplamSatir.ToString(CultureInfo.InvariantCulture)].NumberFormat = "#,##0.00";
                ws.Columns.AutoFit();
            }
        }

        private static void OzetSayfasiniYaz(Excel.Worksheet ws, PanelMotorSonuc sonuc)
        {
            ws.Cells[1, 1] = "Kategori";
            ws.Cells[1, 2] = "Toplam Miktar";
            ws.Cells[1, 3] = "Kalem Sayısı";

            int row = 2;
            var ozet = sonuc.Ozet ?? new List<PanelOzet>();
            foreach (var o in ozet)
            {
                int kalemSayisi = (sonuc.Kalemler ?? new List<PanelKalem>())
                    .Count(k => string.Equals(k.Kategori, o.Kategori, StringComparison.OrdinalIgnoreCase));

                ws.Cells[row, 1] = o.Kategori;
                ws.Cells[row, 2] = Math.Round(o.ToplamMiktar, 2).ToString("0.00", CultureInfo.InvariantCulture);
                ws.Cells[row, 3] = kalemSayisi.ToString(CultureInfo.InvariantCulture);
                row++;
            }

            int sonVeri = Math.Max(1, row - 1);

            Excel.Range baslik = ws.Range["A1", "C1"];
            baslik.Font.Bold = true;
            baslik.Interior.Color = 0xE2F0D9;
            baslik.Borders.LineStyle = 1;

            if (sonVeri >= 2)
            {
                Excel.Range veri = ws.Range["A1", "C" + sonVeri.ToString(CultureInfo.InvariantCulture)];
                veri.Borders.LineStyle = 1;
                ws.Range["B2", "B" + sonVeri.ToString(CultureInfo.InvariantCulture)].NumberFormat = "#,##0.00";
                ws.Columns.AutoFit();
            }
        }

        private static void SerbestBirak(object com)
        {
            try { if (com != null && Marshal.IsComObject(com)) Marshal.ReleaseComObject(com); }
            catch { }
        }
    }
}