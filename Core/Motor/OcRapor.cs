// ocERP/yeni proje portu: motor/rapor.cs
// Sonuç seçim tablosu + Şema raporu + Excel aktarım + CSV aktarım
// .NET Framework 4.8, AutoCAD 2021 uyumlu
// Sadece System, System.Collections.Generic, System.Linq, System.IO, System.Runtime.InteropServices, Excel Interop.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Excel = Microsoft.Office.Interop.Excel;

namespace MetrajPanel.Core.Motor
{
    #region Sonuç Seçim Tablosu (OcBom.cs'deki tanımları kullanır/genişletir)

    /// <summary>
    /// Şema raporu satırı — bir segment için özet.
    /// </summary>
    public sealed class SemaRaporSatiri
    {
        public string SegmentId { get; set; } = string.Empty;
        public string BaslangicDugum { get; set; } = string.Empty;
        public string BitisDugum { get; set; } = string.Empty;
        public double UzunlukM { get; set; }
        public string GazTuru { get; set; } = string.Empty;
        public double DebiLdk { get; set; }
        public int? DnMm { get; set; }
        public double BasincKaybiKpaPerMetre { get; set; }
        public string Durum { get; set; } = string.Empty; // "tam" | "uyari" | "hata"
        public string Aciklama { get; set; } = string.Empty;
    }

    /// <summary>
    /// Şema raporu özeti — proje genelinde toplamlar.
    /// </summary>
    public sealed class SemaRaporOzet
    {
        public int ToplamSegment { get; set; }
        public double ToplamUzunlukM { get; set; }
        public Dictionary<string, int> GazTuruSegmentAdedi { get; set; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, double> GazTuruToplamDebiLdk { get; set; } = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, double> GazTuruToplamUzunlukM { get; set; } = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        public List<string> Uyarilar { get; set; } = new List<string>();
    }

    /// <summary>
    /// Rapor motoru: seçim tablosu, şema raporu, Excel aktarım.
    /// </summary>
    public static class OcRapor
    {
        private static readonly CultureInfo CI = CultureInfo.InvariantCulture;

        // ---------------------------------------------------------------------------
        // 1) Sonuç Seçim Tablosu — OcBom.SonucSecimTablosu.Olustur'u kullanır/genişletir
        // ---------------------------------------------------------------------------

        /// <summary>
        /// Parametre listesi ve katalog ile seçim tablosu üretir.
        /// OcBom.SonucSecimTablosu.Olustur sarmalayıcısı.
        /// </summary>
        public static List<SonucSecimSatiri> SonucSecimTablosuOlustur(
            Dictionary<string, string> parametreler,
            List<BomMalzemeKatalog> katalog = null)
        {
            return SonucSecimTablosu.Olustur(parametreler, katalog);
        }

        /// <summary>
        /// Medikal gaz segmentlerinden seçim tablosu üretir (gaz türü bazlı).
        /// </summary>
        public static List<SonucSecimSatiri> SonucSecimTablosuOlusturMedikalgaz(
            List<MedikalgazBoruSegmenti> segmentler,
            List<BomMalzemeKatalog> katalog = null)
        {
            var tablo = new List<SonucSecimSatiri>();
            if (segmentler == null || segmentler.Count == 0) return tablo;

            var gazTurleri = MedikalgazCizimMotoru.GazTurleri;

            foreach (var seg in segmentler)
            {
                foreach (var gaz in gazTurleri)
                {
                    double debi = seg.DebiOku(gaz);
                    if (debi <= 0) continue;

                    int? dn = seg.DnOku(gaz);
                    string parametre = $"{seg.Id} | {MedikalgazCizimMotoru.GazBasligi(gaz)}";
                    string deger = $"Q={debi:F1} L/dk, L={seg.UzunlukM:F2} m";

                    string malzemeKodu = "";
                    string malzemeAdi = "";
                    string birim = "m";
                    int? adet = 1;
                    double? fiyat = null;

                    if (katalog != null && katalog.Count > 0 && dn.HasValue)
                    {
                        var kayit = katalog.FirstOrDefault(k =>
                            k.DnMm.HasValue && k.DnMm.Value == dn.Value &&
                            (k.MalzemeAdi.IndexOf("boru", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             k.MalzemeAdi.IndexOf("pipe", StringComparison.OrdinalIgnoreCase) >= 0));
                        if (kayit != null)
                        {
                            malzemeKodu = kayit.MalzemeKodu;
                            malzemeAdi = kayit.MalzemeAdi;
                            birim = kayit.Birim;
                            fiyat = kayit.BirimFiyat;
                        }
                    }

                    tablo.Add(new SonucSecimSatiri
                    {
                        Parametre = parametre,
                        Deger = deger,
                        OnerilenMalzemeKodu = malzemeKodu,
                        OnerilenMalzemeAdi = malzemeAdi,
                        Birim = birim,
                        Adet = adet,
                        BirimFiyat = fiyat
                    });
                }
            }

            return tablo;
        }

        // ---------------------------------------------------------------------------
        // 2) Şema Raporu — Segment listesi + BoruCozumSonuc listesi → Şema raporu
        // ---------------------------------------------------------------------------

        /// <summary>
        /// Medikal gaz şema raporu üretir.
        /// </summary>
        /// <param name="segmentler">Hesaplanmış segmentler (DN atanmış).</param>
        /// <param name="cozumSonuclari">Boru çözümleme sonuçları (Offset + Bağla).</param>
        /// <returns>Şema raporu satırları ve özet.</returns>
        public static (List<SemaRaporSatiri> Satirlar, SemaRaporOzet Ozet) SemaRaporuOlustur(
            List<MedikalgazBoruSegmenti> segmentler,
            List<BoruCozumSonuc> cozumSonuclari = null)
        {
            var satirlar = new List<SemaRaporSatiri>();
            var ozet = new SemaRaporOzet();

            if (segmentler == null || segmentler.Count == 0)
                return (satirlar, ozet);

            var gazTurleri = MedikalgazCizimMotoru.GazTurleri;
            var cozumLookup = cozumSonuclari?.ToDictionary(c => c.SegmentId, c => c) ?? new Dictionary<string, BoruCozumSonuc>();

            foreach (var seg in segmentler)
            {
                foreach (var gaz in gazTurleri)
                {
                    double debi = seg.DebiOku(gaz);
                    if (debi <= 0) continue;

                    int? dn = seg.DnOku(gaz);
                    double basincKaybi = 0.0;
                    string durum = "tam";
                    string aciklama = "";

                    if (dn.HasValue && debi > 0)
                    {
                        basincKaybi = HesaplaBasincKaybi(gaz, debi, dn.Value, seg.C);
                        if (basincKaybi > 50.0)
                        {
                            durum = "uyari";
                            aciklama = $"Basınç kaybı yüksek: {basincKaybi:F2} kPa/m (>50)";
                        }
                    }
                    else if (!dn.HasValue)
                    {
                        durum = "hata";
                        aciklama = "DN atanmamış";
                    }

                    var satir = new SemaRaporSatiri
                    {
                        SegmentId = seg.Id,
                        BaslangicDugum = seg.BaslangicDugum,
                        BitisDugum = seg.BitisDugum,
                        UzunlukM = seg.UzunlukM,
                        GazTuru = gaz,
                        DebiLdk = debi,
                        DnMm = dn,
                        BasincKaybiKpaPerMetre = Math.Round(basincKaybi, 2),
                        Durum = durum,
                        Aciklama = aciklama
                    };
                    satirlar.Add(satir);

                    // Özet güncelle
                    ozet.ToplamSegment++;
                    ozet.ToplamUzunlukM += seg.UzunlukM;

                    if (!ozet.GazTuruSegmentAdedi.ContainsKey(gaz)) ozet.GazTuruSegmentAdedi[gaz] = 0;
                    ozet.GazTuruSegmentAdedi[gaz]++;

                    if (!ozet.GazTuruToplamDebiLdk.ContainsKey(gaz)) ozet.GazTuruToplamDebiLdk[gaz] = 0;
                    ozet.GazTuruToplamDebiLdk[gaz] += debi;

                    if (!ozet.GazTuruToplamUzunlukM.ContainsKey(gaz)) ozet.GazTuruToplamUzunlukM[gaz] = 0;
                    ozet.GazTuruToplamUzunlukM[gaz] += seg.UzunlukM;

                    if (!string.IsNullOrEmpty(aciklama))
                        ozet.Uyarilar.Add($"{seg.Id} | {gaz}: {aciklama}");
                }
            }

            // Çözümleme uyarılarını ekle
            if (cozumSonuclari != null)
            {
                foreach (var c in cozumSonuclari)
                {
                    if (c.Uyarilar != null && c.Uyarilar.Count > 0)
                    {
                        foreach (var u in c.Uyarilar)
                            ozet.Uyarilar.Add($"{c.SegmentId} | Çözümleme: {u}");
                    }
                }
            }

            ozet.ToplamUzunlukM = Math.Round(ozet.ToplamUzunlukM, 2);
            foreach (var k in ozet.GazTuruToplamDebiLdk.Keys.ToList())
                ozet.GazTuruToplamDebiLdk[k] = Math.Round(ozet.GazTuruToplamDebiLdk[k], 1);
            foreach (var k in ozet.GazTuruToplamUzunlukM.Keys.ToList())
                ozet.GazTuruToplamUzunlukM[k] = Math.Round(ozet.GazTuruToplamUzunlukM[k], 2);

            return (satirlar, ozet);
        }

        private static double HesaplaBasincKaybi(string gazTuru, double debiLdk, int dnMm, double C)
        {
            if (debiLdk <= 0 || dnMm <= 0) return 0.0;
            double Q_m3dk = debiLdk / 1000.0;
            double d_m = dnMm / 1000.0;
            double pay = 10.67 * Math.Pow(Q_m3dk, 1.852);
            double payda = Math.Pow(C, 1.852) * Math.Pow(d_m, 4.87);
            return pay / payda;
        }

        // ---------------------------------------------------------------------------
        // 3) Excel Aktarım — Seçim tablosu / Şema raporu / BOM → Excel
        // ---------------------------------------------------------------------------

        /// <summary>
        /// Sonuç seçim tablosunu Excel'e aktarır (tek sayfa).
        /// </summary>
        public static void ExcelAktar_SonucSecimTablosu(
            List<SonucSecimSatiri> tablo,
            string ciktiYolu,
            string baslik = "Sonuç Seçim Tablosu")
        {
            if (tablo == null || tablo.Count == 0)
                throw new ArgumentException("Aktarılacak veri yok.", nameof(tablo));
            if (string.IsNullOrWhiteSpace(ciktiYolu))
                throw new ArgumentException("Çıktı yolu boş.", nameof(ciktiYolu));

            Excel.Application app = null;
            Excel.Workbook wb = null;
            Excel.Worksheet ws = null;

            try
            {
                app = new Excel.Application { Visible = false, DisplayAlerts = false };
                wb = app.Workbooks.Add(Type.Missing);
                ws = (Excel.Worksheet)wb.Sheets[1];
                ws.Name = "Seçim Tablosu";

                // Başlık
                ws.Cells[1, 1] = baslik;
                ws.Cells[1, 1].Font.Bold = true;
                ws.Cells[1, 1].Font.Size = 14;

                // Kolon başlıkları
                string[] basliklar = { "Parametre", "Değer", "Önerilen Malzeme Kodu", "Önerilen Malzeme Adı", "Birim", "Adet", "Birim Fiyat", "Toplam Fiyat" };
                for (int i = 0; i < basliklar.Length; i++)
                {
                    ws.Cells[3, i + 1] = basliklar[i];
                }
                Excel.Range baslikAraligi = ws.Range[ws.Cells[3, 1], ws.Cells[3, basliklar.Length]];
                baslikAraligi.Font.Bold = true;
                baslikAraligi.Interior.Color = 0x1F3864;
                baslikAraligi.Font.Color = 0xFFFFFF;
                baslikAraligi.Borders.LineStyle = 1;
                baslikAraligi.HorizontalAlignment = Excel.XlHAlign.xlHAlignCenter;
                baslikAraligi.VerticalAlignment = Excel.XlVAlign.xlVAlignCenter;
                ws.Rows[3].RowHeight = 28;
                ws.Application.ActiveWindow.SplitRow = 3;

                // Veri
                for (int r = 0; r < tablo.Count; r++)
                {
                    var s = tablo[r];
                    int row = r + 4;

                    ws.Cells[row, 1] = s.Parametre;
                    ws.Cells[row, 2] = s.Deger;
                    ws.Cells[row, 3] = s.OnerilenMalzemeKodu;
                    ws.Cells[row, 4] = s.OnerilenMalzemeAdi;
                    ws.Cells[row, 5] = s.Birim;
                    ws.Cells[row, 6] = s.Adet.HasValue ? s.Adet.Value.ToString(CI) : "";
                    ws.Cells[row, 7] = s.BirimFiyat.HasValue ? s.BirimFiyat.Value.ToString("0.00", CI) : "";
                    ws.Cells[row, 8] = s.ToplamFiyat.HasValue ? s.ToplamFiyat.Value.ToString("0.00", CI) : "";
                }

                int sonVeri = Math.Max(3, tablo.Count + 3);
                BiçimlendirVeriAraligi(ws, "A3", "H" + sonVeri.ToString(CI), new[] { 6, 7, 8 }, "#,##0.00");
                ws.Columns.AutoFit();

                KaydetVeKapat(wb, app, ciktiYolu);
            }
            finally
            {
                SerbestBirak(ws);
                SerbestBirak(wb);
                SerbestBirak(app);
            }
        }

        /// <summary>
        /// Şema raporunu Excel'e aktarır (Şema + Özet sayfaları).
        /// </summary>
        public static void ExcelAktar_SemaRaporu(
            List<SemaRaporSatiri> satirlar,
            SemaRaporOzet ozet,
            string ciktiYolu,
            string baslik = "Medikal Gaz Şema Raporu")
        {
            if (satirlar == null || satirlar.Count == 0)
                throw new ArgumentException("Aktarılacak şema verisi yok.", nameof(satirlar));
            if (string.IsNullOrWhiteSpace(ciktiYolu))
                throw new ArgumentException("Çıktı yolu boş.", nameof(ciktiYolu));

            Excel.Application app = null;
            Excel.Workbook wb = null;
            Excel.Worksheet wsSema = null;
            Excel.Worksheet wsOzet = null;

            try
            {
                app = new Excel.Application { Visible = false, DisplayAlerts = false };
                wb = app.Workbooks.Add(Type.Missing);

                // Sayfa 1: Şema Detayı
                wsSema = (Excel.Worksheet)wb.Sheets[1];
                wsSema.Name = "Şema Detayı";

                wsSema.Cells[1, 1] = baslik;
                wsSema.Cells[1, 1].Font.Bold = true;
                wsSema.Cells[1, 1].Font.Size = 14;

                string[] basliklarSema = { "Segment ID", "Başlangıç", "Bitiş", "Uzunluk (m)", "Gaz Türü", "Debi (L/dk)", "DN (mm)", "Basınç Kaybı (kPa/m)", "Durum", "Açıklama" };
                for (int i = 0; i < basliklarSema.Length; i++)
                {
                    wsSema.Cells[3, i + 1] = basliklarSema[i];
                }
                Excel.Range baslikSema = wsSema.Range[wsSema.Cells[3, 1], wsSema.Cells[3, basliklarSema.Length]];
                BaslikBiçimlendir(baslikSema);
                wsSema.Rows[3].RowHeight = 28;
                wsSema.Application.ActiveWindow.SplitRow = 3;

                for (int r = 0; r < satirlar.Count; r++)
                {
                    var s = satirlar[r];
                    int row = r + 4;

                    wsSema.Cells[row, 1] = s.SegmentId;
                    wsSema.Cells[row, 2] = s.BaslangicDugum;
                    wsSema.Cells[row, 3] = s.BitisDugum;
                    wsSema.Cells[row, 4] = s.UzunlukM.ToString("0.00", CI);
                    wsSema.Cells[row, 5] = s.GazTuru;
                    wsSema.Cells[row, 6] = s.DebiLdk.ToString("0.0", CI);
                    wsSema.Cells[row, 7] = s.DnMm.HasValue ? s.DnMm.Value.ToString(CI) : "";
                    wsSema.Cells[row, 8] = s.BasincKaybiKpaPerMetre.ToString("0.00", CI);
                    wsSema.Cells[row, 9] = s.Durum;
                    wsSema.Cells[row, 10] = s.Aciklama;

                    // Durum renklendirme
                    Excel.Range durumHucre = wsSema.Cells[row, 9];
                    if (s.Durum == "uyari") durumHucre.Interior.Color = 0x00FFFF; // Sarı
                    else if (s.Durum == "hata") durumHucre.Interior.Color = 0x0000FF; // Kırmızı
                    else durumHucre.Interior.Color = 0x00FF00; // Yeşil
                }

                int sonSema = Math.Max(3, satirlar.Count + 3);
                BiçimlendirVeriAraligi(wsSema, "A3", "J" + sonSema.ToString(CI), new[] { 4, 6, 7, 8 }, "#,##0.00");
                wsSema.Columns.AutoFit();

                // Sayfa 2: Özet
                wsOzet = (Excel.Worksheet)wb.Sheets.Add(Type.Missing, wsSema);
                wsOzet.Name = "Özet";

                wsOzet.Cells[1, 1] = "Şema Raporu Özeti";
                wsOzet.Cells[1, 1].Font.Bold = true;
                wsOzet.Cells[1, 1].Font.Size = 14;

                int rowOzet = 3;
                void Yaz(string etiket, string deger)
                {
                    wsOzet.Cells[rowOzet, 1] = etiket;
                    wsOzet.Cells[rowOzet, 1].Font.Bold = true;
                    wsOzet.Cells[rowOzet, 2] = deger;
                    rowOzet++;
                }

                Yaz("Toplam Segment", ozet.ToplamSegment.ToString(CI));
                Yaz("Toplam Uzunluk (m)", ozet.ToplamUzunlukM.ToString("0.00", CI));

                rowOzet++;
                Yaz("Gaz Türü", "Segment Adedi | Toplam Debi (L/dk) | Toplam Uzunluk (m)");
                foreach (var gaz in MedikalgazCizimMotoru.GazTurleri)
                {
                    int adet = ozet.GazTuruSegmentAdedi.ContainsKey(gaz) ? ozet.GazTuruSegmentAdedi[gaz] : 0;
                    double debi = ozet.GazTuruToplamDebiLdk.ContainsKey(gaz) ? ozet.GazTuruToplamDebiLdk[gaz] : 0;
                    double uzunluk = ozet.GazTuruToplamUzunlukM.ContainsKey(gaz) ? ozet.GazTuruToplamUzunlukM[gaz] : 0;
                    if (adet > 0)
                    {
                        Yaz($"  {MedikalgazCizimMotoru.GazBasligi(gaz)}", $"{adet} | {debi:F1} | {uzunluk:F2}");
                    }
                }

                if (ozet.Uyarilar.Count > 0)
                {
                    rowOzet++;
                    Yaz("Uyarılar (" + ozet.Uyarilar.Count + ")", "");
                    foreach (var u in ozet.Uyarilar.Take(50))
                    {
                        wsOzet.Cells[rowOzet, 1] = "• " + u;
                        rowOzet++;
                    }
                }

                wsOzet.Columns.AutoFit();

                KaydetVeKapat(wb, app, ciktiYolu);
            }
            finally
            {
                SerbestBirak(wsOzet);
                SerbestBirak(wsSema);
                SerbestBirak(wb);
                SerbestBirak(app);
            }
        }

        /// <summary>
        /// BOM listesini Excel'e aktarır (tek sayfa).
        /// </summary>
        public static void ExcelAktar_Bom(
            List<BomSatiri> bomSatirlari,
            string ciktiYolu,
            string baslik = "Malzeme Listesi (BOM)")
        {
            if (bomSatirlari == null || bomSatirlari.Count == 0)
                throw new ArgumentException("Aktarılacak BOM verisi yok.", nameof(bomSatirlari));
            if (string.IsNullOrWhiteSpace(ciktiYolu))
                throw new ArgumentException("Çıktı yolu boş.", nameof(ciktiYolu));

            Excel.Application app = null;
            Excel.Workbook wb = null;
            Excel.Worksheet ws = null;

            try
            {
                app = new Excel.Application { Visible = false, DisplayAlerts = false };
                wb = app.Workbooks.Add(Type.Missing);
                ws = (Excel.Worksheet)wb.Sheets[1];
                ws.Name = "BOM";

                ws.Cells[1, 1] = baslik;
                ws.Cells[1, 1].Font.Bold = true;
                ws.Cells[1, 1].Font.Size = 14;

                string[] basliklar = { "Blok Adı", "DN (mm)", "Malzeme Kodu", "Malzeme Adı", "Birim", "Adet", "Birim Fiyat", "Toplam Fiyat" };
                for (int i = 0; i < basliklar.Length; i++)
                {
                    ws.Cells[3, i + 1] = basliklar[i];
                }
                Excel.Range baslikAraligi = ws.Range[ws.Cells[3, 1], ws.Cells[3, basliklar.Length]];
                BaslikBiçimlendir(baslikAraligi);
                ws.Rows[3].RowHeight = 28;
                ws.Application.ActiveWindow.SplitRow = 3;

                for (int r = 0; r < bomSatirlari.Count; r++)
                {
                    var s = bomSatirlari[r];
                    int row = r + 4;

                    ws.Cells[row, 1] = s.BlokAdi;
                    ws.Cells[row, 2] = s.DnMm.HasValue ? s.DnMm.Value.ToString(CI) : "";
                    ws.Cells[row, 3] = s.MalzemeKodu;
                    ws.Cells[row, 4] = s.MalzemeAdi;
                    ws.Cells[row, 5] = s.Birim;
                    ws.Cells[row, 6] = s.Adet.ToString(CI);
                    ws.Cells[row, 7] = s.BirimFiyat > 0 ? s.BirimFiyat.ToString("0.00", CI) : "";
                    ws.Cells[row, 8] = s.ToplamFiyat > 0 ? s.ToplamFiyat.ToString("0.00", CI) : "";
                }

                int sonVeri = Math.Max(3, bomSatirlari.Count + 3);
                BiçimlendirVeriAraligi(ws, "A3", "H" + sonVeri.ToString(CI), new[] { 6, 7, 8 }, "#,##0.00");

                // Toplam satırı
                int toplamRow = sonVeri + 1;
                ws.Cells[toplamRow, 1] = "GENEL TOPLAM";
                ws.Cells[toplamRow, 1].Font.Bold = true;
                ws.Cells[toplamRow, 6] = bomSatirlari.Sum(x => x.Adet).ToString(CI);
                ws.Cells[toplamRow, 6].Font.Bold = true;
                ws.Cells[toplamRow, 8] = bomSatirlari.Sum(x => x.ToplamFiyat).ToString("0.00", CI);
                ws.Cells[toplamRow, 8].Font.Bold = true;
                ws.Cells[toplamRow, 8].NumberFormat = "#,##0.00 \"TL\"";

                ws.Columns.AutoFit();

                KaydetVeKapat(wb, app, ciktiYolu);
            }
            finally
            {
                SerbestBirak(ws);
                SerbestBirak(wb);
                SerbestBirak(app);
            }
        }

        // ---------------------------------------------------------------------------
        // Yardımcı: Excel biçimlendirme ve kaydetme
        // ---------------------------------------------------------------------------

        private static void BaslikBiçimlendir(Excel.Range baslik)
        {
            baslik.Font.Bold = true;
            baslik.Interior.Color = 0x1F3864;
            baslik.Font.Color = 0xFFFFFF;
            baslik.Borders.LineStyle = 1;
            baslik.HorizontalAlignment = Excel.XlHAlign.xlHAlignCenter;
            baslik.VerticalAlignment = Excel.XlVAlign.xlVAlignCenter;
            baslik.WrapText = true;
        }

        private static void BiçimlendirVeriAraligi(Excel.Worksheet ws, string baslangic, string bitis, int[] sayiKolonlar, string format)
        {
            int sonVeri = ws.Range[bitis].Row;
            if (sonVeri < 4) return;

            Excel.Range veri = ws.Range[baslangic, bitis];
            veri.Borders.LineStyle = 1;

            foreach (int kol in sayiKolonlar)
            {
                Excel.Range kolAralik = ws.Range[ws.Cells[4, kol], ws.Cells[sonVeri, kol]];
                kolAralik.NumberFormat = format;
                kolAralik.HorizontalAlignment = Excel.XlHAlign.xlHAlignRight;
            }
        }

        private static void KaydetVeKapat(Excel.Workbook wb, Excel.Application app, string yol)
        {
            string klasor = Path.GetDirectoryName(Path.GetFullPath(yol));
            if (!string.IsNullOrEmpty(klasor) && !Directory.Exists(klasor))
                Directory.CreateDirectory(klasor);

            wb.SaveAs(
                yol,
                Excel.XlFileFormat.xlOpenXMLWorkbook,
                Type.Missing, Type.Missing, Type.Missing, false,
                Excel.XlSaveAsAccessMode.xlNoChange,
                Type.Missing, Type.Missing, Type.Missing, Type.Missing, Type.Missing);
        }

        private static void SerbestBirak(object com)
        {
            try
            {
                if (com != null && Marshal.IsComObject(com))
                    Marshal.ReleaseComObject(com);
            }
            catch { }
        }

        // ---------------------------------------------------------------------------
        // 4) CSV Aktarım — Excel Interop olmadan UTF-8 CSV
        // ---------------------------------------------------------------------------

        /// <summary>
        /// Sonuç seçim tablosunu CSV'ye aktarır (UTF-8, Excel Interop gerektirmez).
        /// </summary>
        public static void CsvAktar_SonucSecimTablosu(
            List<SonucSecimSatiri> tablo,
            string ciktiYolu,
            string baslik = "Sonuç Seçim Tablosu")
        {
            if (tablo == null || tablo.Count == 0)
                throw new ArgumentException("Aktarılacak veri yok.", nameof(tablo));
            if (string.IsNullOrWhiteSpace(ciktiYolu))
                throw new ArgumentException("Çıktı yolu boş.", nameof(ciktiYolu));

            string klasor = Path.GetDirectoryName(Path.GetFullPath(ciktiYolu));
            if (!string.IsNullOrEmpty(klasor) && !Directory.Exists(klasor))
                Directory.CreateDirectory(klasor);

            var sb = new StringBuilder();
            sb.AppendLine(baslik);
            sb.AppendLine();

            // Kolon başlıkları
            string[] basliklar = { "Parametre", "Değer", "Önerilen Malzeme Kodu", "Önerilen Malzeme Adı", "Birim", "Adet", "Birim Fiyat", "Toplam Fiyat" };
            sb.AppendLine(string.Join(",", basliklar.Select(HucreKacir)));

            // Veri
            foreach (var s in tablo)
            {
                var hucreler = new[]
                {
                    s.Parametre,
                    s.Deger,
                    s.OnerilenMalzemeKodu,
                    s.OnerilenMalzemeAdi,
                    s.Birim,
                    s.Adet.HasValue ? s.Adet.Value.ToString(CI) : "",
                    s.BirimFiyat.HasValue ? s.BirimFiyat.Value.ToString("0.00", CI) : "",
                    s.ToplamFiyat.HasValue ? s.ToplamFiyat.Value.ToString("0.00", CI) : ""
                };
                sb.AppendLine(string.Join(",", hucreler.Select(HucreKacir)));
            }

            File.WriteAllText(ciktiYolu, sb.ToString(), Encoding.UTF8);
        }

        /// <summary>
        /// Şema raporunu CSV'ye aktarır (Şema + Özet, UTF-8, Excel Interop gerektirmez).
        /// </summary>
        public static void CsvAktar_SemaRaporu(
            List<SemaRaporSatiri> satirlar,
            SemaRaporOzet ozet,
            string ciktiYolu,
            string baslik = "Medikal Gaz Şema Raporu")
        {
            if (satirlar == null || satirlar.Count == 0)
                throw new ArgumentException("Aktarılacak şema verisi yok.", nameof(satirlar));
            if (string.IsNullOrWhiteSpace(ciktiYolu))
                throw new ArgumentException("Çıktı yolu boş.", nameof(ciktiYolu));

            string klasor = Path.GetDirectoryName(Path.GetFullPath(ciktiYolu));
            if (!string.IsNullOrEmpty(klasor) && !Directory.Exists(klasor))
                Directory.CreateDirectory(klasor);

            var sb = new StringBuilder();

            // Sayfa 1: Şema Detayı
            sb.AppendLine(baslik);
            sb.AppendLine();

            string[] basliklarSema = { "Segment ID", "Başlangıç", "Bitiş", "Uzunluk (m)", "Gaz Türü", "Debi (L/dk)", "DN (mm)", "Basınç Kaybı (kPa/m)", "Durum", "Açıklama" };
            sb.AppendLine(string.Join(",", basliklarSema.Select(HucreKacir)));

            foreach (var s in satirlar)
            {
                var hucreler = new[]
                {
                    s.SegmentId,
                    s.BaslangicDugum,
                    s.BitisDugum,
                    s.UzunlukM.ToString("0.00", CI),
                    s.GazTuru,
                    s.DebiLdk.ToString("0.0", CI),
                    s.DnMm.HasValue ? s.DnMm.Value.ToString(CI) : "",
                    s.BasincKaybiKpaPerMetre.ToString("0.00", CI),
                    s.Durum,
                    s.Aciklama
                };
                sb.AppendLine(string.Join(",", hucreler.Select(HucreKacir)));
            }

            sb.AppendLine();
            sb.AppendLine();

            // Sayfa 2: Özet
            sb.AppendLine("Şema Raporu Özeti");
            sb.AppendLine();

            sb.AppendLine($"Toplam Segment,{ozet.ToplamSegment.ToString(CI)}");
            sb.AppendLine($"Toplam Uzunluk (m),{ozet.ToplamUzunlukM.ToString("0.00", CI)}");
            sb.AppendLine();

            sb.AppendLine("Gaz Türü,Segment Adedi,Toplam Debi (L/dk),Toplam Uzunluk (m)");
            foreach (var gaz in MedikalgazCizimMotoru.GazTurleri)
            {
                int adet = ozet.GazTuruSegmentAdedi.ContainsKey(gaz) ? ozet.GazTuruSegmentAdedi[gaz] : 0;
                double debi = ozet.GazTuruToplamDebiLdk.ContainsKey(gaz) ? ozet.GazTuruToplamDebiLdk[gaz] : 0;
                double uzunluk = ozet.GazTuruToplamUzunlukM.ContainsKey(gaz) ? ozet.GazTuruToplamUzunlukM[gaz] : 0;
                if (adet > 0)
                {
                    sb.AppendLine(string.Join(",", new[]
                    {
                        MedikalgazCizimMotoru.GazBasligi(gaz),
                        adet.ToString(CI),
                        debi.ToString("0.0", CI),
                        uzunluk.ToString("0.00", CI)
                    }.Select(HucreKacir)));
                }
            }

            if (ozet.Uyarilar.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine($"Uyarılar ({ozet.Uyarilar.Count}),");
                foreach (var u in ozet.Uyarilar.Take(50))
                {
                    sb.AppendLine($"• {HucreKacir(u)}");
                }
            }

            File.WriteAllText(ciktiYolu, sb.ToString(), Encoding.UTF8);
        }

        private static string HucreKacir(string deger)
        {
            if (string.IsNullOrEmpty(deger))
                return string.Empty;

            bool icerirOzel = deger.Contains(",") || deger.Contains("\"") || deger.Contains("\n") || deger.Contains("\r");
            if (icerirOzel)
            {
                string kacirilmis = deger.Replace("\"", "\"\"");
                return "\"" + kacirilmis + "\"";
            }
            return deger;
        }
    }
    #endregion
}