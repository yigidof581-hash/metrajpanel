// ocERP/yeni proje portu: motor/excel_cikti.py
// 5 sayfalı Excel çıktısı: Metraj / Keşif / İcmal / Hakediş / Bilgi
// PanelExcelAktarim.cs ile aynı Excel Interop deseni (Excel.Application + Finally + ReleaseComObject).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using MetrajPanel.Core.OcPort;
using Excel = Microsoft.Office.Interop.Excel;

namespace MetrajPanel.Core.Motor
{
    /// <summary>Katalog malzeme öğesi (JSON'dan yüklenen ham veri).</summary>
    public sealed class KatalogMalzeme
    {
        public string PozNo { get; set; } = "";
        public string Ad { get; set; } = "";
        public string Kategori { get; set; } = "";
        public string Birim { get; set; } = "";       // "m" | "adet" | "m2"
        public double BirimFiyat { get; set; }
        public int? Dn { get; set; }
        public string OlcumTipi { get; set; } = "";   // "lineer" | "nokta"
        public List<string> BlokDesenleri { get; set; } = new List<string>();
        public List<string> LayerDesenleri { get; set; } = new List<string>();
        /// <summary>Blok adı anlamsızsa (ör. anonim *U123) katman deseni yeterli sayılır.</summary>
        public bool KatmanYeterli { get; set; }
        /// <summary>"Katman yeterli" eşleşmesinde kullanılan desenler (profil desenlerinden bağımsız).</summary>
        public List<string> KatmanYeterliDesenleri { get; set; } = new List<string>();
    }

    /// <summary>Tek bir metraj kalemi — poz bazında gruplanmış (MetrajSatiri portu).</summary>
    public sealed class MetrajSatiri
    {
        public string PozNo { get; set; } = "";
        public string Tanim { get; set; } = "";
        public string Kategori { get; set; } = "";
        public string Birim { get; set; } = "";
        public double Miktar { get; set; }
        /// <summary>Ham miktar (çizim biriminde) — Metraj sayfası bunu yazar. 0 ise Miktar kullanılır.</summary>
        public double MiktarHam { get; set; }
        /// <summary>Metraj sayfasında gösterilecek birim (projenin kendi birimi). Boş ise Birim kullanılır.</summary>
        public string BirimEtiket { get; set; } = "";
        public int? Dn { get; set; }
        public string Bmk { get; set; } = "";
        public double BirimFiyat { get; set; }
        public string Kaynak { get; set; } = "";    // "boru" | "blok"
        public string Durum { get; set; } = "";     // "tam" | "zayif" | "yok"

        public double Tutar => Math.Round(Miktar * BirimFiyat, 2);
    }

    /// <summary>5 sayfalı Excel yazıcı: Metraj / Keşif / İcmal / Hakediş / Bilgi.</summary>
    public static class OcExcelCikti
    {
        private const string ESLESMEYEN = "EŞLEŞMEDİ";
        private const string CAP_BELIRSIZ = "(çap belirsiz)";
        private static readonly CultureInfo CI = CultureInfo.InvariantCulture;

        // --- Giriş noktası: Dosyaya yaz ---
        public static void ExcelYaz(OlcumSnapshot snapshot, List<KatalogMalzeme> katalog, string ciktiYolu,
            List<LejantSatiri> lejant = null, List<HakedisSatir> hakedis = null, HakedisAyar ayar = null)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (katalog == null) throw new ArgumentNullException(nameof(katalog));
            if (string.IsNullOrWhiteSpace(ciktiYolu)) throw new ArgumentException("Çıktı yolu boş.", nameof(ciktiYolu));

            var satirlar = MetrajSatirlariOlustur(snapshot, katalog);

            Excel.Application app = null;
            Excel.Workbook wb = null;
            Excel.Worksheet wsMetraj = null;
            Excel.Worksheet wsKesif = null;
            Excel.Worksheet wsIcmal = null;
            Excel.Worksheet wsHakedis = null;
            Excel.Worksheet wsBilgi = null;
            Excel.Worksheet wsLejant = null;

            try
            {
                app = new Excel.Application { Visible = false, DisplayAlerts = false };
                wb = app.Workbooks.Add(Type.Missing);

                // Sayfa 1: Metraj (varsayılan sayfa)
                wsMetraj = (Excel.Worksheet)wb.Sheets[1];
                wsMetraj.Name = "Metraj";

                // Sayfa 2: Keşif
                wsKesif = (Excel.Worksheet)wb.Sheets.Add(Type.Missing, wsMetraj);
                wsKesif.Name = "Keşif";

                // Sayfa 3: İcmal
                wsIcmal = (Excel.Worksheet)wb.Sheets.Add(Type.Missing, wsKesif);
                wsIcmal.Name = "İcmal";

                // Sayfa 4: Hakediş
                wsHakedis = (Excel.Worksheet)wb.Sheets.Add(Type.Missing, wsIcmal);
                wsHakedis.Name = "Hakediş";

                // Sayfa 5: Bilgi
                wsBilgi = (Excel.Worksheet)wb.Sheets.Add(Type.Missing, wsHakedis);
                wsBilgi.Name = "Bilgi";

                // Sayfa 6: Lejant (sembol listesi)
                wsLejant = (Excel.Worksheet)wb.Sheets.Add(Type.Missing, wsBilgi);
                wsLejant.Name = "Lejant";

                SayfaMetrajYaz(wsMetraj, satirlar);
                SayfaKesifYaz(wsKesif, satirlar);
                SayfaIcmalYaz(wsIcmal, satirlar);
                SayfaHakedisYaz(wsHakedis, satirlar, hakedis);
                SayfaBilgiYaz(wsBilgi, snapshot, satirlar, ayar);
                SayfaLejantYaz(wsLejant, snapshot, lejant);

                wsMetraj.Activate();

                string klasor = Path.GetDirectoryName(Path.GetFullPath(ciktiYolu));
                if (!string.IsNullOrEmpty(klasor) && !Directory.Exists(klasor))
                    Directory.CreateDirectory(klasor);

                wb.SaveAs(
                    ciktiYolu,
                    Excel.XlFileFormat.xlOpenXMLWorkbook,
                    Type.Missing, Type.Missing, Type.Missing, false,
                    Excel.XlSaveAsAccessMode.xlNoChange,
                    Type.Missing, Type.Missing, Type.Missing, Type.Missing, Type.Missing);
            }
            finally
            {
                try { if (wb != null) wb.Close(false); } catch { }
                try { if (app != null) app.Quit(); } catch { }
                SerbestBirak(wsLejant);
                SerbestBirak(wsBilgi);
                SerbestBirak(wsHakedis);
                SerbestBirak(wsIcmal);
                SerbestBirak(wsKesif);
                SerbestBirak(wsMetraj);
                SerbestBirak(wb);
                SerbestBirak(app);
            }
        }

        // --- Giriş noktası: Stream'e yaz (test için) ---
        public static void ExcelOlustur(OlcumSnapshot snapshot, List<KatalogMalzeme> katalog, Stream akis,
            List<LejantSatiri> lejant = null, List<HakedisSatir> hakedis = null, HakedisAyar ayar = null)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (katalog == null) throw new ArgumentNullException(nameof(katalog));
            if (akis == null) throw new ArgumentNullException(nameof(akis));

            var satirlar = MetrajSatirlariOlustur(snapshot, katalog);

            Excel.Application app = null;
            Excel.Workbook wb = null;
            Excel.Worksheet wsMetraj = null;
            Excel.Worksheet wsKesif = null;
            Excel.Worksheet wsIcmal = null;
            Excel.Worksheet wsHakedis = null;
            Excel.Worksheet wsBilgi = null;
            Excel.Worksheet wsLejant = null;

            try
            {
                app = new Excel.Application { Visible = false, DisplayAlerts = false };
                wb = app.Workbooks.Add(Type.Missing);

                wsMetraj = (Excel.Worksheet)wb.Sheets[1];
                wsMetraj.Name = "Metraj";
                wsKesif = (Excel.Worksheet)wb.Sheets.Add(Type.Missing, wsMetraj);
                wsKesif.Name = "Keşif";
                wsIcmal = (Excel.Worksheet)wb.Sheets.Add(Type.Missing, wsKesif);
                wsIcmal.Name = "İcmal";
                wsHakedis = (Excel.Worksheet)wb.Sheets.Add(Type.Missing, wsIcmal);
                wsHakedis.Name = "Hakediş";
                wsBilgi = (Excel.Worksheet)wb.Sheets.Add(Type.Missing, wsHakedis);
                wsBilgi.Name = "Bilgi";
                wsLejant = (Excel.Worksheet)wb.Sheets.Add(Type.Missing, wsBilgi);
                wsLejant.Name = "Lejant";

                SayfaMetrajYaz(wsMetraj, satirlar);
                SayfaKesifYaz(wsKesif, satirlar);
                SayfaIcmalYaz(wsIcmal, satirlar);
                SayfaHakedisYaz(wsHakedis, satirlar, hakedis);
                SayfaBilgiYaz(wsBilgi, snapshot, satirlar, ayar);
                SayfaLejantYaz(wsLejant, snapshot, lejant);

                wsMetraj.Activate();

                // Geçici dosyaya kaydet, sonra stream'e kopyala
                string gecici = Path.Combine(Path.GetTempPath(), "Metraj_" + Guid.NewGuid().ToString("N") + ".xlsx");
                wb.SaveAs(
                    gecici,
                    Excel.XlFileFormat.xlOpenXMLWorkbook,
                    Type.Missing, Type.Missing, Type.Missing, false,
                    Excel.XlSaveAsAccessMode.xlNoChange,
                    Type.Missing, Type.Missing, Type.Missing, Type.Missing, Type.Missing);

                wb.Close(false);
                wb = null;
                app.Quit();
                app = null;

                byte[] bytes = File.ReadAllBytes(gecici);
                akis.Write(bytes, 0, bytes.Length);
                try { File.Delete(gecici); } catch { }
            }
            finally
            {
                try { if (wb != null) wb.Close(false); } catch { }
                try { if (app != null) app.Quit(); } catch { }
                SerbestBirak(wsLejant);
                SerbestBirak(wsBilgi);
                SerbestBirak(wsHakedis);
                SerbestBirak(wsIcmal);
                SerbestBirak(wsKesif);
                SerbestBirak(wsMetraj);
                SerbestBirak(wb);
                SerbestBirak(app);
            }
        }

        // ---------------------------------------------------------------------------
        // Satır üretimi (metraj_satirlari portu)
        // ---------------------------------------------------------------------------
        private static List<MetrajSatiri> MetrajSatirlariOlustur(OlcumSnapshot snapshot, List<KatalogMalzeme> katalog)
        {
            var indeks = katalog.Where(m => !string.IsNullOrEmpty(m.PozNo))
                                .ToDictionary(m => m.PozNo, m => m, StringComparer.OrdinalIgnoreCase);

            var satirlar = new List<MetrajSatiri>();

            // --- Lineer (boru): poz + DN + B.M.K bazında uzunluk toplamı ---
            var toplamlar = new Dictionary<(string PozNo, int? Dn, string Bmk), (double Miktar, double Ham, string Durum, int Puan)>();

            foreach (var boru in snapshot.Lineer)
            {
                var eslesme = PozEslestir("", boru.Layer ?? "", boru.Dn, katalog);
                var anahtar = (eslesme.PozNo ?? ESLESMEYEN, boru.Dn, boru.Bmk ?? "");

                if (!toplamlar.TryGetValue(anahtar, out var kayit))
                {
                    kayit = (0.0, 0.0, eslesme.Durum, eslesme.Puan);
                }
                kayit.Miktar += boru.UzunlukM;
                kayit.Ham += boru.UzunlukHam > 0 ? boru.UzunlukHam : boru.UzunlukM;
                if (eslesme.Puan > kayit.Puan)
                {
                    kayit.Durum = eslesme.Durum;
                    kayit.Puan = eslesme.Puan;
                }
                toplamlar[anahtar] = kayit;
            }

            foreach (var kvp in toplamlar)
            {
                var (poz, dn, bmk) = kvp.Key;
                var kayit = kvp.Value;

                indeks.TryGetValue(poz, out var malzeme);
                string ad = malzeme?.Ad ?? $"{poz} (katalogda yok)";
                string temizAd = Regex.Replace(ad, @"\s*DN\s*\d+", "", RegexOptions.IgnoreCase).Trim();

                string tanim;
                string durum;
                if (dn.HasValue)
                {
                    tanim = $"{temizAd} DN{dn.Value}";
                    durum = kayit.Durum;
                }
                else
                {
                    // Çap bilinmiyorsa katalogdaki DN'yi uydurma; eşleşmeyi de zayıflat.
                    tanim = $"{temizAd} {CAP_BELIRSIZ}";
                    durum = kayit.Durum == "tam" ? "zayif" : kayit.Durum;
                }

                satirlar.Add(new MetrajSatiri
                {
                    PozNo = poz,
                    Tanim = tanim,
                    Kategori = malzeme?.Kategori ?? "Bilinmeyen",
                    Birim = "m",
                    Miktar = Math.Round(kayit.Miktar, 2),
                    MiktarHam = Math.Round(kayit.Ham, 3),
                    BirimEtiket = string.IsNullOrWhiteSpace(snapshot.CizimBirimi) ? "m" : snapshot.CizimBirimi,
                    Dn = dn,
                    Bmk = bmk,
                    BirimFiyat = malzeme?.BirimFiyat ?? 0.0,
                    Kaynak = "boru",
                    Durum = durum
                });
            }

            // --- Nokta (blok): poz + blok adı bazında adet ---
            var adetler = new Dictionary<(string PozNo, string BlokAdi), (int Adet, string Durum, int Puan)>();

            foreach (var blok in snapshot.Nokta)
            {
                var eslesme = PozEslestir(blok.BlokAdi ?? "", blok.Layer ?? "", null, katalog);
                var anahtar = (eslesme.PozNo ?? ESLESMEYEN, blok.BlokAdi ?? "");

                if (!adetler.TryGetValue(anahtar, out var kayit))
                {
                    kayit = (0, eslesme.Durum, eslesme.Puan);
                }
                kayit.Adet += 1;
                if (eslesme.Puan > kayit.Puan)
                {
                    kayit.Durum = eslesme.Durum;
                    kayit.Puan = eslesme.Puan;
                }
                adetler[anahtar] = kayit;
            }

            foreach (var kvp in adetler)
            {
                var (poz, blokAdi) = kvp.Key;
                var kayit = kvp.Value;

                indeks.TryGetValue(poz, out var malzeme);

                satirlar.Add(new MetrajSatiri
                {
                    PozNo = poz,
                    Tanim = malzeme?.Ad ?? $"{blokAdi} (katalogda yok)",
                    Kategori = malzeme?.Kategori ?? "Bilinmeyen",
                    Birim = "adet",
                    Miktar = kayit.Adet,
                    MiktarHam = kayit.Adet,
                    BirimEtiket = "adet",
                    Dn = malzeme?.Dn,
                    BirimFiyat = malzeme?.BirimFiyat ?? 0.0,
                    Kaynak = "blok",
                    Durum = kayit.Durum
                });
            }

            satirlar.Sort((a, b) =>
            {
                int cmp = string.Compare(a.PozNo, b.PozNo, StringComparison.Ordinal);
                if (cmp != 0) return cmp;
                return (a.Dn ?? 0).CompareTo(b.Dn ?? 0);
            });

            return satirlar;
        }

        // ---------------------------------------------------------------------------
        // Poz eşleştirme (poz_eslestirme.py portu)
        // ---------------------------------------------------------------------------
        private static EslesmeSonucu PozEslestir(string blokAdi, string layer, int? dn, List<KatalogMalzeme> katalog)
        {
            int enIyiPuan = 0;
            KatalogMalzeme enIyiMalzeme = null;
            string enIyiAciklama = "";

            bool blokVar = !string.IsNullOrWhiteSpace(blokAdi);
            string beklenenTip = blokVar ? "nokta" : "lineer";

            foreach (var m in katalog)
            {
                if (!string.IsNullOrEmpty(m.OlcumTipi) && m.OlcumTipi != beklenenTip)
                    continue;

                int puan = 0;
                var aciklamalar = new List<string>();

                // 1. Blok adı desen eşleşmesi
                bool blokEslesmis = false;
                if (blokVar)
                {
                    blokEslesmis = m.BlokDesenleri.Any(d => DesenEsles(d, blokAdi));
                    if (blokEslesmis)
                    {
                        puan += 40;
                        aciklamalar.Add("blok adı eşleşti");
                    }
                    else
                    {
                        // Blok, blok deseni tutmayan bir malzemeyi alamaz — katman tek başına yetmez.
                        continue;
                    }
                }

                // 2. Layer desen eşleşmesi
                bool layerEslesmis = m.LayerDesenleri.Any(d => DesenEsles(d, layer));
                if (layerEslesmis)
                {
                    puan += 40;
                    aciklamalar.Add("layer eşleşti");
                }

                // 3. DN eşleşmesi
                int katalogDn = m.Dn ?? 0;
                if (dn.HasValue && katalogDn != 0)
                {
                    if (dn.Value == katalogDn)
                    {
                        puan += 25;
                        aciklamalar.Add($"DN eşleşti (DN{dn.Value})");
                    }
                    else
                    {
                        puan -= 40;
                        aciklamalar.Add($"DN farklı (DN{dn.Value} vs DN{katalogDn})");
                    }
                }

                // 4. Poz No tam eşleşme
                if (!string.IsNullOrEmpty(m.PozNo) &&
                    (blokAdi.IndexOf(m.PozNo, StringComparison.OrdinalIgnoreCase) >= 0 ||
                     layer.IndexOf(m.PozNo, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    puan += 1000;
                    aciklamalar.Add("poz no tam eşleşme");
                }

                // 5. Birim eşit
                if (m.Birim == "m" || m.Birim == "adet" || m.Birim == "m2")
                {
                    puan += 5;
                    aciklamalar.Add("birim eşleşti");
                }

                if (puan > enIyiPuan)
                {
                    enIyiPuan = puan;
                    enIyiMalzeme = m;
                    enIyiAciklama = string.Join("; ", aciklamalar);
                }
            }

            string durum;
            if (enIyiPuan >= 45) durum = "tam";
            else if (enIyiPuan >= 35) durum = "zayif";
            else durum = "yok";

            return new EslesmeSonucu(
                enIyiMalzeme?.PozNo,
                enIyiPuan,
                durum,
                enIyiAciklama
            );
        }

        private static bool DesenEsles(string desen, string deger)
        {
            if (string.IsNullOrEmpty(desen) || string.IsNullOrEmpty(deger))
                return false;

            string ifade = Regex.Escape(desen)
                .Replace(@"\*", ".*")
                .Replace(@"\?", ".");
            return Regex.IsMatch(deger, ifade, RegexOptions.IgnoreCase);
        }

        // ---------------------------------------------------------------------------
        // Sayfa yazıcıları
        // ---------------------------------------------------------------------------
        private static void SayfaMetrajYaz(Excel.Worksheet ws, List<MetrajSatiri> satirlar)
        {
            string[] basliklar = { "Poz No", "Tanım", "Kategori", "Birim", "Miktar", "DN", "B.M.K", "Eşleşme", "Kaynak" };
            BaslikYaz(ws, basliklar);

            for (int r = 0; r < satirlar.Count; r++)
            {
                var s = satirlar[r];
                int row = r + 2; // 1-based

                ws.Cells[row, 1] = s.PozNo;
                ws.Cells[row, 2] = s.Tanim;
                ws.Cells[row, 3] = s.Kategori;
                ws.Cells[row, 4] = string.IsNullOrEmpty(s.BirimEtiket) ? s.Birim : s.BirimEtiket;
                ws.Cells[row, 5] = (s.MiktarHam > 0 ? s.MiktarHam : s.Miktar).ToString("0.###", CI);
                ws.Cells[row, 6] = s.Dn.HasValue ? s.Dn.Value.ToString(CI) : "";
                ws.Cells[row, 7] = s.Bmk ?? "";
                ws.Cells[row, 8] = s.Durum;
                ws.Cells[row, 9] = s.Kaynak;
            }

            int sonVeri = Math.Max(1, satirlar.Count + 1);
            BiçimlendirVeriAraligi(ws, "A1", "I" + sonVeri.ToString(CI), new[] { 5 }, "#,##0.###");

            // TOPLAM satırı: miktar sütununun altında (kullanıcı elle toplamasın).
            int toplamRow = satirlar.Count + 2;
            ws.Cells[toplamRow, 2] = "TOPLAM";
            ws.Cells[toplamRow, 2].Font.Bold = true;
            ws.Cells[toplamRow, 5] = satirlar.Sum(s => s.MiktarHam > 0 ? s.MiktarHam : s.Miktar).ToString("0.###", CI);
            ws.Cells[toplamRow, 5].Font.Bold = true;
            ws.Cells[toplamRow, 5].NumberFormat = "#,##0.###";

            ws.Columns.AutoFit();
        }

        private static void SayfaKesifYaz(Excel.Worksheet ws, List<MetrajSatiri> satirlar)
        {
            string[] basliklar = { "Poz No", "Tanım", "Birim", "Miktar", "Birim Fiyat", "Tutar" };
            BaslikYaz(ws, basliklar);

            for (int r = 0; r < satirlar.Count; r++)
            {
                var s = satirlar[r];
                int row = r + 2;

                ws.Cells[row, 1] = s.PozNo;
                ws.Cells[row, 2] = s.Tanim;
                ws.Cells[row, 3] = s.Birim;
                ws.Cells[row, 4] = s.Miktar.ToString("0.00", CI);
                ws.Cells[row, 5] = s.BirimFiyat > 0 ? s.BirimFiyat.ToString("0.00", CI) : "";
                ws.Cells[row, 6] = s.Tutar.ToString("0.00", CI);
            }

            int sonVeri = Math.Max(1, satirlar.Count + 1);
            double toplam = satirlar.Sum(s => s.Tutar);

            // Toplam satırı
            int toplamRow = satirlar.Count + 3;
            ws.Cells[toplamRow, 1] = "TOPLAM";
            ws.Cells[toplamRow, 1].Font.Bold = true;
            ws.Cells[toplamRow, 6] = toplam.ToString("0.00", CI);
            ws.Cells[toplamRow, 6].Font.Bold = true;
            ws.Cells[toplamRow, 6].NumberFormat = "#,##0.00 \"TL\"";

            BiçimlendirVeriAraligi(ws, "A1", "F" + sonVeri.ToString(CI), new[] { 4, 5, 6 }, "#,##0.00");
            // Para formatı için 5-6 kolon
            Excel.Range paraAraligi = ws.Range["E2", "F" + sonVeri.ToString(CI)];
            paraAraligi.NumberFormat = "#,##0.00 \"TL\"";

            // --- Bölüm (kategori) özeti: OcBoq.Ozetle ---
            var boqKalemler = satirlar.Select(s => new BoqKalem
            {
                PozNo = s.PozNo,
                Tanim = s.Tanim,
                Kategori = s.Kategori,
                Miktar = (decimal)s.Miktar,
                Birim = s.Birim,
                BirimFiyat = (decimal)s.BirimFiyat
            }).ToList();
            var ozet = OcBoq.Ozetle(boqKalemler);

            if (ozet.Bolumler.Count > 0)
            {
                int b = toplamRow + 2;
                ws.Cells[b, 1] = "Bölüm Özeti";
                ws.Cells[b, 1].Font.Bold = true;
                b++;

                string[] bBaslik = { "Bölüm", "Kalem Sayısı", "Ara Toplam", "KDV", "Genel Toplam" };
                for (int i = 0; i < bBaslik.Length; i++)
                {
                    ws.Cells[b, i + 1] = bBaslik[i];
                    ws.Cells[b, i + 1].Font.Bold = true;
                }
                b++;

                foreach (var bolum in ozet.Bolumler)
                {
                    ws.Cells[b, 1] = bolum.Kategori;
                    ws.Cells[b, 2] = bolum.KalemSayisi.ToString(CI);
                    ws.Cells[b, 3] = bolum.AraToplam.ToString("0.00", CI);
                    ws.Cells[b, 4] = bolum.Kdv.ToString("0.00", CI);
                    ws.Cells[b, 5] = bolum.GenelToplam.ToString("0.00", CI);
                    b++;
                }

                ws.Cells[b, 1] = "GENEL TOPLAM";
                ws.Cells[b, 1].Font.Bold = true;
                ws.Cells[b, 3] = ozet.AraToplam.ToString("0.00", CI);
                ws.Cells[b, 4] = ozet.Kdv.ToString("0.00", CI);
                ws.Cells[b, 5] = ozet.GenelToplam.ToString("0.00", CI);
                for (int i = 3; i <= 5; i++) ws.Cells[b, i].Font.Bold = true;

                Excel.Range bolumPara = ws.Range[ws.Cells[toplamRow + 4, 3], ws.Cells[b, 5]];
                bolumPara.NumberFormat = "#,##0.00 \"TL\"";
            }

            ws.Columns.AutoFit();
        }

        private static void SayfaIcmalYaz(Excel.Worksheet ws, List<MetrajSatiri> satirlar)
        {
            string[] basliklar = { "Kategori", "Kalem Sayısı", "Tutar" };
            BaslikYaz(ws, basliklar);

            var gruplar = satirlar
                .GroupBy(s => s.Kategori)
                .Select(g => new { Kategori = g.Key, Adet = g.Count(), Tutar = g.Sum(x => x.Tutar) })
                .OrderBy(g => g.Kategori)
                .ToList();

            for (int r = 0; r < gruplar.Count; r++)
            {
                var g = gruplar[r];
                int row = r + 2;

                ws.Cells[row, 1] = g.Kategori;
                ws.Cells[row, 2] = g.Adet.ToString(CI);
                ws.Cells[row, 3] = g.Tutar.ToString("0.00", CI);
                ws.Cells[row, 3].NumberFormat = "#,##0.00 \"TL\"";
            }

            int sonVeri = Math.Max(1, gruplar.Count + 1);
            double genelToplam = gruplar.Sum(g => g.Tutar);

            int toplamRow = gruplar.Count + 3;
            ws.Cells[toplamRow, 1] = "GENEL TOPLAM";
            ws.Cells[toplamRow, 1].Font.Bold = true;
            ws.Cells[toplamRow, 3] = genelToplam.ToString("0.00", CI);
            ws.Cells[toplamRow, 3].Font.Bold = true;
            ws.Cells[toplamRow, 3].NumberFormat = "#,##0.00 \"TL\"";

            BiçimlendirVeriAraligi(ws, "A1", "C" + sonVeri.ToString(CI), new[] { 2 }, "0");
            Excel.Range para = ws.Range["C2", "C" + sonVeri.ToString(CI)];
            para.NumberFormat = "#,##0.00 \"TL\"";

            ws.Columns.AutoFit();
        }

        private static void SayfaHakedisYaz(Excel.Worksheet ws, List<MetrajSatiri> satirlar, List<HakedisSatir> hakedis = null)
        {
            // Hakediş Hesapla çalıştıysa: dönem + mahsup + stopaj + net kolonları.
            if (hakedis != null && hakedis.Count > 0)
            {
                string[] basliklarHk = { "Dönem", "Poz No", "Tanım", "Birim", "Miktar", "Birim Fiyat", "Tutar",
                    "Önceki Kümülatif", "Bu Dönem", "Avans Mahsubu", "Stopaj", "Net Ödenebilir", "Kümülatif", "Durum" };
                BaslikYaz(ws, basliklarHk);

                int r = 2;
                foreach (var s in hakedis)
                {
                    ws.Cells[r, 1] = s.Donem.ToString(CI);
                    ws.Cells[r, 2] = s.PozNo;
                    ws.Cells[r, 3] = s.Tanim;
                    ws.Cells[r, 4] = s.Birim;
                    ws.Cells[r, 5] = s.Miktar.ToString("0.00", CI);
                    ws.Cells[r, 6] = s.BirimFiyat > 0 ? s.BirimFiyat.ToString("0.00", CI) : "";
                    ws.Cells[r, 7] = s.Tutar.ToString("0.00", CI);
                    ws.Cells[r, 8] = s.OncekiKumulatif.ToString("0.00", CI);
                    ws.Cells[r, 9] = s.BuDonem.ToString("0.00", CI);
                    ws.Cells[r, 10] = s.AvansMahsup.ToString("0.00", CI);
                    ws.Cells[r, 11] = s.Stopaj.ToString("0.00", CI);
                    ws.Cells[r, 12] = s.NetOdenebilir.ToString("0.00", CI);
                    ws.Cells[r, 13] = s.Kumulatif.ToString("0.00", CI);
                    ws.Cells[r, 14] = s.Durum == "yok" ? ESLESMEYEN : s.Durum;
                    r++;
                }

                int son = Math.Max(1, r);
                Excel.Range paraHk = ws.Range["F2", "M" + son.ToString(CI)];
                paraHk.NumberFormat = "#,##0.00 \"TL\"";
                ws.Columns.AutoFit();
                return;
            }

            string[] basliklar = { "Dönem", "Poz No", "Tanım", "Birim", "Miktar", "Birim Fiyat", "Tutar", "Kümülatif" };
            BaslikYaz(ws, basliklar);

            double kumulatif = 0.0;

            for (int r = 0; r < satirlar.Count; r++)
            {
                var s = satirlar[r];
                int row = r + 2;
                kumulatif += s.Tutar;

                ws.Cells[row, 1] = "1. Dönem";
                ws.Cells[row, 2] = s.PozNo;
                ws.Cells[row, 3] = s.Tanim;
                ws.Cells[row, 4] = s.Birim;
                ws.Cells[row, 5] = s.Miktar.ToString("0.00", CI);
                ws.Cells[row, 6] = s.BirimFiyat > 0 ? s.BirimFiyat.ToString("0.00", CI) : "";
                ws.Cells[row, 7] = s.Tutar.ToString("0.00", CI);
                ws.Cells[row, 8] = kumulatif.ToString("0.00", CI);
            }

            int sonVeri = Math.Max(1, satirlar.Count + 1);
            int toplamRow = satirlar.Count + 3;
            ws.Cells[toplamRow, 1] = "DÖNEM TOPLAMI";
            ws.Cells[toplamRow, 1].Font.Bold = true;
            ws.Cells[toplamRow, 7] = kumulatif.ToString("0.00", CI);
            ws.Cells[toplamRow, 7].Font.Bold = true;
            ws.Cells[toplamRow, 7].NumberFormat = "#,##0.00 \"TL\"";
            ws.Cells[toplamRow, 8] = kumulatif.ToString("0.00", CI);
            ws.Cells[toplamRow, 8].NumberFormat = "#,##0.00 \"TL\"";

            BiçimlendirVeriAraligi(ws, "A1", "H" + sonVeri.ToString(CI), new[] { 5 }, "#,##0.00");
            Excel.Range para = ws.Range["F2", "H" + sonVeri.ToString(CI)];
            para.NumberFormat = "#,##0.00 \"TL\"";

            ws.Columns.AutoFit();
        }

        private static void SayfaBilgiYaz(Excel.Worksheet ws, OlcumSnapshot snapshot, List<MetrajSatiri> satirlar,
            HakedisAyar ayar = null)
        {
            ws.Cells[1, 1] = "Metraj Raporu";
            ws.Cells[1, 1].Font.Bold = true;
            ws.Cells[1, 1].Font.Size = 14;

            var satirlarBilgi = new List<(string Etiket, string Deger)>
            {
                ("Kaynak dosya", Path.GetFileName(snapshot.KaynakDosya)),
                ("Kaynak hash", snapshot.KaynakHash),
                ("Çizim birimi", snapshot.CizimBirimi),
                ("Rapor tarihi", DateTime.Today.ToString("dd.MM.yyyy", CI)),
                ("Okunan nesne", snapshot.IslenenNesneSayisi.ToString(CI)),
                ("Ölçülemeyen nesne", snapshot.AtlananNesneSayisi.ToString(CI)),
                ("Metraj kalemi", satirlar.Count.ToString(CI)),
                ("Toplam tutar", satirlar.Sum(s => s.Tutar).ToString("0.00", CI) + " TL"),
                ("Çıkarma süresi", snapshot.CikarmaSuresiMs + " ms")
            };

            // m² başına maliyet (GFA tanımlıysa) — OcElemental.SürücüBasiMaliyet
            if (ayar != null && ayar.GfaM2 > 0m)
            {
                decimal araToplam = (decimal)satirlar.Sum(s => s.Tutar);
                decimal m2 = OcElemental.SürücüBasiMaliyet(araToplam, (decimal)ayar.GfaM2, "m2");
                satirlarBilgi.Add(("GFA (m²)", ayar.GfaM2.ToString("0.00", CI)));
                satirlarBilgi.Add(("m² başına maliyet", m2.ToString("0.00", CI) + " TL/m²"));
            }

            for (int i = 0; i < satirlarBilgi.Count; i++)
            {
                int row = i + 3;
                ws.Cells[row, 1] = satirlarBilgi[i].Etiket;
                ws.Cells[row, 1].Font.Bold = true;
                ws.Cells[row, 2] = satirlarBilgi[i].Deger;
            }

            int sonSatir = satirlarBilgi.Count + 2;

            if (snapshot.Atlananlar.Count > 0)
            {
                int baslangic = sonSatir + 3;
                ws.Cells[baslangic, 1] = "Ölçülemeyen nesneler";
                ws.Cells[baslangic, 1].Font.Bold = true;

                string[] basliklar = { "Handle", "Tip", "Katman", "Neden" };
                BaslikYaz(ws, basliklar, baslangic + 1);

                for (int r = 0; r < snapshot.Atlananlar.Count; r++)
                {
                    var a = snapshot.Atlananlar[r];
                    int row = baslangic + 2 + r;
                    ws.Cells[row, 1] = a.Handle;
                    ws.Cells[row, 2] = a.EntityTipi;
                    ws.Cells[row, 3] = a.Layer;
                    ws.Cells[row, 4] = a.Neden;
                }

                sonSatir = baslangic + 1 + snapshot.Atlananlar.Count;
            }

            // Disiplin standardı denetimi — sadece bilgilendirme, metrajı değiştirmez.
            var denetim = snapshot.Denetim;
            if (denetim != null && denetim.Maddeler.Count > 0)
            {
                int baslangic = sonSatir + 3;
                ws.Cells[baslangic, 1] = "Standart Denetimi — " + denetim.Standart;
                ws.Cells[baslangic, 1].Font.Bold = true;

                int alt = baslangic + 1;
                ws.Cells[alt, 1] = "Profil: " + denetim.Profil +
                                   "   |   " + denetim.UyariSayisi + " uyarı, " +
                                   denetim.BilgiSayisi + " bilgi";
                ws.Cells[alt, 1].Font.Italic = true;

                BaslikYaz(ws, new[] { "Önem", "Kural", "Mesaj", "Adet", "İlgili" }, baslangic + 2);

                for (int r = 0; r < denetim.Maddeler.Count; r++)
                {
                    var m = denetim.Maddeler[r];
                    int row = baslangic + 3 + r;
                    ws.Cells[row, 1] = m.Onem;
                    ws.Cells[row, 2] = m.Kural;
                    ws.Cells[row, 3] = m.Mesaj;
                    ws.Cells[row, 4] = m.Adet;
                    ws.Cells[row, 5] = m.Ilgili;

                    if (m.Onem == "Kritik" || m.Onem == "Uyarı")
                        ws.Cells[row, 1].Font.Color = 7223854; // OLE: RGB(0xB0,0x3A,0x2E)
                }

                int notSatir = baslangic + 3 + denetim.Maddeler.Count + 1;
                ws.Cells[notSatir, 1] =
                    "Bilgilendirme amaçlıdır; proje şartnamesi ve yerel yönetmelik esastır.";
                ws.Cells[notSatir, 1].Font.Italic = true;
            }

            ws.Columns.AutoFit();
        }

        // ---------------------------------------------------------------------------
        // Yardımcı biçimlendirme
        // ---------------------------------------------------------------------------
        private static void SayfaLejantYaz(Excel.Worksheet ws, OlcumSnapshot snapshot, List<LejantSatiri> lejant = null)
        {
            ws.Cells[1, 1] = "Lejant (Sembol Listesi)";
            ws.Cells[1, 1].Font.Bold = true;
            ws.Cells[1, 1].Font.Size = 14;

            // Lejant Oku çalıştıysa: sembol + katalog eşleşmesi (malzeme kodu/ad/birim/durum).
            if (lejant != null && lejant.Count > 0)
            {
                BaslikYaz(ws, new[] { "Sembol / Blok", "Katman", "Adet", "DN", "Metin", "Malzeme Kodu", "Malzeme Adı", "Birim", "Durum" }, 3);

                int lr = 4;
                foreach (var s in lejant.OrderByDescending(x => x.Adet))
                {
                    ws.Cells[lr, 1] = string.IsNullOrEmpty(s.BlokAdi) ? "(isimsiz blok)" : s.BlokAdi;
                    ws.Cells[lr, 2] = s.Katman;
                    ws.Cells[lr, 3] = s.Adet;
                    ws.Cells[lr, 4] = s.Dn.HasValue ? s.Dn.Value : null;
                    ws.Cells[lr, 5] = s.OzetMetin;
                    ws.Cells[lr, 6] = s.MalzemeKodu;
                    ws.Cells[lr, 7] = s.MalzemeAdi;
                    ws.Cells[lr, 8] = s.Birim;
                    ws.Cells[lr, 9] = s.Durum == "yok" ? ESLESMEYEN : s.Durum;
                    lr++;
                }

                ws.Columns.AutoFit();
                return;
            }

            BaslikYaz(ws, new[] { "Sembol / Blok", "Katman", "Adet" }, 3);

            var gruplar = snapshot.Nokta
                .GroupBy(b => b.BlokAdi ?? "")
                .OrderByDescending(g => g.Count())
                .ToList();

            int r = 4;
            foreach (var g in gruplar)
            {
                ws.Cells[r, 1] = string.IsNullOrEmpty(g.Key) ? "(isimsiz blok)" : g.Key;
                ws.Cells[r, 2] = g.First().Layer;
                ws.Cells[r, 3] = g.Count();
                r++;
            }
            if (gruplar.Count == 0)
                ws.Cells[4, 1] = "Lejant verisi yok (blok bulunamadı)";

            ws.Columns.AutoFit();
        }

        private static void BaslikYaz(Excel.Worksheet ws, string[] basliklar, int satir = 1)
        {
            for (int i = 0; i < basliklar.Length; i++)
            {
                ws.Cells[satir, i + 1] = basliklar[i];
            }

            Excel.Range baslik = ws.Range[ws.Cells[satir, 1], ws.Cells[satir, basliklar.Length]];
            baslik.Font.Bold = true;
            baslik.Interior.Color = 0x1F3864;       // Koyu mavi
            baslik.Font.Color = 0xFFFFFF;            // Beyaz yazı
            baslik.Borders.LineStyle = 1;
            baslik.HorizontalAlignment = Excel.XlHAlign.xlHAlignCenter;
            baslik.VerticalAlignment = Excel.XlVAlign.xlVAlignCenter;
            baslik.WrapText = true;
            ws.Rows[satir].RowHeight = 28;
            ws.Application.ActiveWindow.SplitRow = satir; // Freeze panes
        }

        private static void BiçimlendirVeriAraligi(Excel.Worksheet ws, string baslangic, string bitis, int[] sayiKolonlar, string format)
        {
            int sonVeri = ws.Range[bitis].Row;
            if (sonVeri < 2) return;

            Excel.Range veri = ws.Range[baslangic, bitis];
            veri.Borders.LineStyle = 1;

            foreach (int kol in sayiKolonlar)
            {
                Excel.Range kolAralik = ws.Range[ws.Cells[2, kol], ws.Cells[sonVeri, kol]];
                kolAralik.NumberFormat = format;
                kolAralik.HorizontalAlignment = Excel.XlHAlign.xlHAlignRight;
            }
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
    }
}