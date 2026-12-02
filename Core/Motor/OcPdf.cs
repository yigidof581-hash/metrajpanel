// ocERP/yeni proje portu: faz5-devam — PDF cikti (Excel Interop ile)
// AutoCAD/ezdxf/UI YOK.
using System;
using System.IO;
using Excel = Microsoft.Office.Interop.Excel;

namespace MetrajPanel.Core.Motor
{
    /// <summary>PDF cikti motoru (Excel Interop ile).</summary>
    public static class OcPdf
    {
        /// <summary>
        /// xlsx dosyasini PDF'ye cevirir.
        /// </summary>
        public static void XlsxToPdf(string xlsxYolu, string pdfYolu)
        {
            if (!File.Exists(xlsxYolu))
                throw new FileNotFoundException("xlsx bulunamadi: " + xlsxYolu);

            Excel.Application app = null;
            Excel.Workbook wb = null;
            try
            {
                app = new Excel.Application { Visible = false, DisplayAlerts = false };
                wb = app.Workbooks.Open(xlsxYolu, Type.Missing, true);
                wb.ExportAsFixedFormat(Excel.XlFixedFormatType.xlTypePDF, pdfYolu);
            }
            finally
            {
                try { if (wb != null) wb.Close(false); } catch { }
                try { if (app != null) app.Quit(); } catch { }
            }
        }
    }
}
