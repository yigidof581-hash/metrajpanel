// Panel fiyat listesi yükleyici — CSV veya .xlsx dosyasından DN/poz → birim fiyat okur.
// Beklenen başlıklar (esnek, büyük/küçük harf duyarsız): "DN" veya "Poz" + "Birim Fiyat"/"Fiyat".
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Excel = Microsoft.Office.Interop.Excel;

namespace MetrajPanel.Features.Panel
{
    /// <summary>Fiyat listesi yükleme sonucu.</summary>
    public sealed class PanelFiyatVeri
    {
        public Dictionary<int, double> DnFiyatlari { get; } = new Dictionary<int, double>();
        public Dictionary<string, double> PozFiyatlari { get; } = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        public int OkunanSatir { get; set; }
        public string Hata { get; set; }
        public bool Basarili => string.IsNullOrEmpty(Hata);
    }

    public static class PanelFiyatListesi
    {
        /// <summary>Dosya uzantısına göre CSV veya XLSX okur.</summary>
        public static PanelFiyatVeri Yukle(string dosyaYolu)
        {
            var veri = new PanelFiyatVeri();
            if (string.IsNullOrWhiteSpace(dosyaYolu) || !File.Exists(dosyaYolu))
            {
                veri.Hata = "Dosya bulunamadı.";
                return veri;
            }

            try
            {
                string uzanti = (Path.GetExtension(dosyaYolu) ?? "").ToLowerInvariant();
                if (uzanti == ".xlsx" || uzanti == ".xls")
                    XlsxOku(dosyaYolu, veri);
                else
                    CsvOku(dosyaYolu, veri);
            }
            catch (Exception ex)
            {
                veri.Hata = ex.Message;
            }
            return veri;
        }

        private static void CsvOku(string yol, PanelFiyatVeri veri)
        {
            string[] satirlar = File.ReadAllLines(yol, System.Text.Encoding.UTF8);
            if (satirlar.Length == 0) { veri.Hata = "Dosya boş."; return; }

            // Başlık satırından kolonları bul.
            string[] baslik = Ayir(satirlar[0]);
            int dnKol = BaslikIndeksi(baslik, "DN", "ÇAP", "CAP");
            int pozKol = BaslikIndeksi(baslik, "POZ", "POZ NO");
            int fiyatKol = BaslikIndeksi(baslik, "BİRİM FİYAT", "BIRIM FIYAT", "FİYAT", "FIYAT", "TUTAR");
            if (fiyatKol < 0) { veri.Hata = "'Birim Fiyat' kolonu bulunamadı."; return; }

            for (int i = 1; i < satirlar.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(satirlar[i])) continue;
                string[] hucre = Ayir(satirlar[i]);
                double fiyat = SayiOku(hucre, fiyatKol);
                if (fiyat <= 0) continue;

                if (dnKol >= 0)
                {
                    int dn;
                    if (int.TryParse((hucre[dnKol] ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out dn) && dn > 0)
                        veri.DnFiyatlari[dn] = fiyat;
                }
                if (pozKol >= 0)
                {
                    string poz = (hucre[pozKol] ?? "").Trim();
                    if (poz.Length > 0) veri.PozFiyatlari[poz] = fiyat;
                }
                veri.OkunanSatir++;
            }
        }

        private static void XlsxOku(string yol, PanelFiyatVeri veri)
        {
            Excel.Application app = null;
            Excel.Workbook wb = null;
            try
            {
                app = new Excel.Application { Visible = false, DisplayAlerts = false };
                wb = app.Workbooks.Open(yol, Type.Missing, true);
                Excel.Worksheet ws = (Excel.Worksheet)wb.Sheets[1];

                int sonSatir = ws.UsedRange.Rows.Count;
                int sonKol = ws.UsedRange.Columns.Count;
                if (sonSatir < 1) { veri.Hata = "Sayfa boş."; return; }

                int dnKol = -1, pozKol = -1, fiyatKol = -1;
                for (int c = 1; c <= sonKol; c++)
                {
                    string h = (ws.Cells[1, c].Value?.ToString() ?? "").Trim().ToUpperInvariant();
                    if (dnKol < 0 && (h == "DN" || h == "ÇAP" || h == "CAP")) dnKol = c;
                    if (pozKol < 0 && (h == "POZ" || h == "POZ NO")) pozKol = c;
                    if (fiyatKol < 0 && (h.Contains("FİYAT") || h.Contains("FIYAT") || h.Contains("TUTAR"))) fiyatKol = c;
                }
                if (fiyatKol < 0) { veri.Hata = "'Birim Fiyat' kolonu bulunamadı."; return; }

                for (int r = 2; r <= sonSatir; r++)
                {
                    double fiyat = HucreSayisi(ws.Cells[r, fiyatKol]);
                    if (fiyat <= 0) continue;

                    if (dnKol >= 0)
                    {
                        int dn;
                        if (int.TryParse((ws.Cells[r, dnKol].Value?.ToString() ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out dn) && dn > 0)
                            veri.DnFiyatlari[dn] = fiyat;
                    }
                    if (pozKol >= 0)
                    {
                        string poz = (ws.Cells[r, pozKol].Value?.ToString() ?? "").Trim();
                        if (poz.Length > 0) veri.PozFiyatlari[poz] = fiyat;
                    }
                    veri.OkunanSatir++;
                }
            }
            finally
            {
                try { if (wb != null) wb.Close(false); } catch { }
                try { if (app != null) app.Quit(); } catch { }
                SerbestBirak(wb);
                SerbestBirak(app);
            }
        }

        private static string[] Ayir(string satir)
        {
            // Basit CSV: noktalı virgül veya sekme veya virgül ayırıcı.
            char[] ayirici = satir.IndexOf('\t') >= 0 ? new[] { '\t' } :
                             satir.IndexOf(';') >= 0 ? new[] { ';' } : new[] { ',' };
            return satir.Split(ayirici);
        }

        private static int BaslikIndeksi(string[] baslik, params string[] adlar)
        {
            for (int i = 0; i < baslik.Length; i++)
            {
                string h = (baslik[i] ?? "").Trim().ToUpperInvariant();
                foreach (var a in adlar)
                    if (h == a.ToUpperInvariant() || h.Contains(a.ToUpperInvariant())) return i;
            }
            return -1;
        }

        private static double SayiOku(string[] hucre, int idx)
        {
            if (idx < 0 || idx >= hucre.Length) return 0;
            double d;
            return double.TryParse((hucre[idx] ?? "").Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out d) ? d : 0;
        }

        private static double HucreSayisi(Excel.Range hucre)
        {
            double d;
            return double.TryParse((hucre.Value?.ToString() ?? "").Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out d) ? d : 0;
        }

        private static void SerbestBirak(object com)
        {
            try { if (com != null && Marshal.IsComObject(com)) Marshal.ReleaseComObject(com); }
            catch { }
        }
    }
}