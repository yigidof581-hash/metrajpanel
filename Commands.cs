// AutoCAD komutları — "PANEL" komutu paneli açar.
using System.Linq;
using System.Windows;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;

namespace MetrajPanel
{
    /// <summary>
    /// Panel ile AutoCAD arasında seçim köprüsü.
    /// Modeless WPF penceresinden doğrudan Editor.GetSelection() çağırmak
    /// eInvalidInput verebildiği için seçim, komut bağlamında (PANELSEC) yapılır.
    /// </summary>
    public static class PanelSecim
    {
        /// <summary>PANELSEC tamamlanınca dolar. null = henüz seçim yapılmadı.</summary>
        public static System.Collections.Generic.List<Autodesk.AutoCAD.DatabaseServices.ObjectId> SonSecim;
    }

    public sealed class Commands
    {
        // Aynı anda tek panel penceresi açık kalsın.
        private static Window _panelPencere;

        [CommandMethod("PANEL")]
        public void Panel()
        {
            var doc = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            if (_panelPencere != null)
            {
                _panelPencere.Activate();
                return;
            }

            _panelPencere = new Window
            {
                Title = "Metraj Panel",
                Width = 900,
                Height = 600,
                Content = new PanelWindow()
            };
            _panelPencere.Closed += (s, e) => _panelPencere = null;
            _panelPencere.Show();
        }

        /// <summary>
        /// PANELSEC — panelin "Nesne/Alan Seç" butonundan SendStringToExecute ile çağrılır.
        /// Komut bağlamında seçim yapıldığı için modeless pencereden kaynaklanan eInvalidInput oluşmaz.
        /// </summary>
        [CommandMethod("PANELSEC")]
        public void PanelSec()
        {
            var doc = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument;
            if (doc == null)
            {
                PanelSecim.SonSecim = new System.Collections.Generic.List<Autodesk.AutoCAD.DatabaseServices.ObjectId>();
                return;
            }

            var ed = doc.Editor;
            PanelSecim.SonSecim = null;
            ed.WriteMessage("\nÖlçülecek nesneleri seçin (W: Window, C: Crossing ile alan seçimi) ve Enter'a basın:");

            var sonuc = ed.GetSelection();
            if (sonuc.Status != PromptStatus.OK)
            {
                PanelSecim.SonSecim = new System.Collections.Generic.List<Autodesk.AutoCAD.DatabaseServices.ObjectId>();
                ed.WriteMessage("\nSeçim iptal edildi.");
                return;
            }

            PanelSecim.SonSecim = sonuc.Value.GetObjectIds().ToList();
            ed.WriteMessage("\n" + PanelSecim.SonSecim.Count + " nesne seçildi. Panelde 'Analiz Et' butonuna basın.");
        }

        [CommandMethod("TESTPANEL")]
        public void TestPanel()
        {
            var doc = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument;
            if (doc == null)
            {
                System.Windows.MessageBox.Show("Aktif belge yok.");
                return;
            }

            try
            {
                using (var tr = doc.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    var bt = tr.GetObject(doc.Database.BlockTableId, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead) as Autodesk.AutoCAD.DatabaseServices.BlockTable;
                    var ms = tr.GetObject(bt[Autodesk.AutoCAD.DatabaseServices.BlockTableRecord.ModelSpace], Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead) as Autodesk.AutoCAD.DatabaseServices.BlockTableRecord;

                    int toplam = 0;
                    foreach (Autodesk.AutoCAD.DatabaseServices.ObjectId id in ms)
                    {
                        var ent = tr.GetObject(id, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead, false) as Autodesk.AutoCAD.DatabaseServices.Entity;
                        if (ent == null) continue;
                        toplam++;
                    }

                    tr.Commit();
                    Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument.Editor.WriteMessage($"\nTEST: {toplam} entity okundu.");
                }
            }
            catch (System.Exception ex)
            {
                Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument.Editor.WriteMessage($"\nTEST HATA: {ex.Message}");
            }
        }

        // Aynı anda tek toplu tarama penceresi açık kalsın.
        private static Features.Oda.TopluTaramaPenceresi _taramaPencere;

        /// <summary>
        /// METRAJTARA — AutoCAD'den bağımsız (OdaOku.exe) toplu DWG/DXF tarama.
        /// Panelin/OcMotor'un yerini almaz; yalnızca okuma + tablo + Excel.
        /// </summary>
        [CommandMethod("METRAJTARA")]
        public void TopluTarama()
        {
            if (_taramaPencere != null)
            {
                _taramaPencere.Activate();
                return;
            }

            _taramaPencere = new Features.Oda.TopluTaramaPenceresi();
            _taramaPencere.Closed += (s, e) => _taramaPencere = null;
            _taramaPencere.Show();
        }
    }
}