using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;

namespace MetrajPanel
{
    /// <summary>
    /// Panel servisleri — AutoCAD ve dosya erişimi.
    /// </summary>
    public static class PanelServices
    {
        public static Document AktifDocument => Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument;

        public static Database AktifVeritabani => AktifDocument?.Database;

        public static Editor AktifEditor => AktifDocument?.Editor;

        public static bool DosyaVarmi(string yol)
        {
            return !string.IsNullOrWhiteSpace(yol) && File.Exists(yol);
        }

        public static bool CizimVarmi()
        {
            return AktifDocument != null && AktifVeritabani != null;
        }

        public static string DosyaSec()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "DXF/DWG|*.dxf;*.dwg|Tümü|*.*"
            };

            return dlg.ShowDialog() == true ? dlg.FileName : null;
        }

        public static void LogEkle(System.Collections.ObjectModel.ObservableCollection<string> logListesi, string mesaj)
        {
            if (logListesi == null) return;
            logListesi.Add(DateTime.Now.ToString("HH:mm:ss") + " | " + mesaj);
        }

        public static void BilgiGoster(string baslik, string mesaj)
        {
            MessageBox.Show(mesaj, baslik, MessageBoxButton.OK, MessageBoxImage.Information);
        }

        public static void UyariGoster(string baslik, string mesaj)
        {
            MessageBox.Show(mesaj, baslik, MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        public static void HataGoster(string baslik, string mesaj)
        {
            MessageBox.Show(mesaj, baslik, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
