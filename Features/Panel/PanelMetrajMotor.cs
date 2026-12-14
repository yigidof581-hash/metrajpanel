// Panel metraj motoru — AutoCAD aktif cizimini okur, katman/blok filtresi uygular,
// uzunluk/adet hesaplar, ocERP birim motoruyla normalize eder.
// DataExtractor.cs'deki saglam desenleri kullanir (Transaction + ForRead + GetDistanceAtParameter + DN regex).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using MetrajPanel.Core.OcPort;

namespace MetrajPanel.Features.Panel
{
    /// <summary>Panel analiz motoru sonucu.</summary>
    public sealed class PanelMotorSonuc
    {
        public List<PanelKalem> Kalemler { get; set; } = new List<PanelKalem>();
        public List<PanelOzet> Ozet { get; set; } = new List<PanelOzet>();
        public int Okunan { get; set; }
        public int Atlanan { get; set; }
        public int Tekillestirilen { get; set; }
        public double ToplamUzunluk { get; set; }
        public long SureMs { get; set; }
        public string Hata { get; set; }
        public List<string> Uyarilar { get; set; } = new List<string>();
        public bool Basarili => string.IsNullOrEmpty(Hata);
    }

    /// <summary>Gercek metraj motoru.</summary>
    public static class PanelMetrajMotor
    {
        private static readonly Regex DnIfadesi =
            new Regex(@"\bDN\s*[-:]?\s*(\d{2,3})\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private sealed class DnEtiketi
        {
            public int Dn;
            public Point3d Konum;
        }

        /// <summary>Aktif belgeyi okur ve metraj kalemlerini uretir.</summary>
        public static PanelMotorSonuc Calistir(
            Document belge,
            IEnumerable<string> katmanFiltresi,
            IEnumerable<string> blokAnahtar,
            bool katmanAktif,
            bool blokAktif)
        {
            var sonuc = new PanelMotorSonuc();
            if (belge == null) { sonuc.Hata = "Aktif AutoCAD belgesi yok."; return sonuc; }

            var katmanlar = (katmanFiltresi ?? Enumerable.Empty<string>())
                .SelectMany(s => (s ?? "").Split(','))
                .Select(s => s.Trim())
                .Where(s => s.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var bloklar = (blokAnahtar ?? Enumerable.Empty<string>())
                .Select(s => (s ?? "").Trim())
                .Where(s => s.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var sw = System.Diagnostics.Stopwatch.StartNew();
            double birimCarpani = BirimCarpaniOku(belge); // çizim birimi → metre
            var boruSatirlari = new List<(double y, int dn, double uzunluk)>();
            var ekipmanSatirlari = new List<(double y, string ad, int dn)>();
            var dnEtiketleri = new List<DnEtiketi>();
            var tekilAnahtarlar = new HashSet<string>(StringComparer.Ordinal);
            int atlanan = 0;

            try
            {
                using (DocumentLock kilit = belge.LockDocument())
                using (Transaction tr = belge.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    BlockTable bt = tr.GetObject(belge.Database.BlockTableId, OpenMode.ForRead) as BlockTable;
                    BlockTableRecord modelSpace = tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead) as BlockTableRecord;

                    foreach (ObjectId id in modelSpace)
                    {
                        Entity entity = tr.GetObject(id, OpenMode.ForRead, false) as Entity;
                        if (entity == null) { atlanan++; continue; }

                        // Katman filtresi
                        if (katmanAktif && katmanlar.Count > 0 && !KatmanEslesir(entity.Layer, katmanlar))
                        { atlanan++; continue; }

                        // DN etiket topla (DBText/MText)
                        var etiket = DnEtiketiOlustur(entity);
                        if (etiket != null) dnEtiketleri.Add(etiket);

                        // Blok mu?
                        BlockReference blok = entity as BlockReference;
                        if (blok != null)
                        {
                            string blokAdi = BlokAdiniOku(blok, tr);
                            if (blokAktif && bloklar.Count > 0 && !BlokEslesir(blokAdi, bloklar))
                            { atlanan++; continue; }

                            var attrMetin = new System.Text.StringBuilder();
                            foreach (ObjectId aid in blok.AttributeCollection)
                            {
                                if (tr.GetObject(aid, OpenMode.ForRead, false) is AttributeReference ar && ar.TextString != null)
                                {
                                    attrMetin.Append(ar.TextString);
                                    attrMetin.Append(' ');
                                }
                            }
                            int dn = DnOku(blokAdi + " " + attrMetin.ToString());
                            double blokY = 0;
                            try { blokY = blok.Position.Y; } catch { }
                            ekipmanSatirlari.Add((blokY, blokAdi, dn));
                            sonuc.Okunan++;
                            continue;
                        }

                        // Curve mu? (boru)
                        Curve curve = entity as Curve;
                        if (curve != null)
                        {
                            double uzunluk = 0;
                            try
                            {
                                uzunluk = Math.Abs(curve.GetDistanceAtParameter(curve.EndParam) -
                                                   curve.GetDistanceAtParameter(curve.StartParam));
                            }
                            catch { }

                            // Uzunluk okunamadı/sıfır → metraja ekleme.
                            if (uzunluk <= 0) { atlanan++; continue; }

                            // Geometrik tekilleştirme: aynı uç nokta + uzunluk → bir kez say.
                            string anahtar = TekilAnahtar(curve, uzunluk);
                            if (anahtar != null && !tekilAnahtarlar.Add(anahtar))
                            {
                                sonuc.Tekillestirilen++;
                                sonuc.Okunan++;
                                continue;
                            }

                            int dn = BoruDnOku(curve, uzunluk, dnEtiketleri);
                            double uzunlukM = uzunluk * birimCarpani; // metreye çevir
                            double yMid = 0;
                            try { yMid = (curve.StartPoint.Y + curve.EndPoint.Y) / 2.0; } catch { }
                            boruSatirlari.Add((yMid, dn, uzunlukM));
                            sonuc.Okunan++;
                            sonuc.ToplamUzunluk += uzunlukM;
                            continue;
                        }

                        // DBText/MText zaten etiket olarak toplandi
                        if (entity is DBText || entity is MText) { sonuc.Okunan++; continue; }

                        atlanan++;
                    }

                    tr.Commit();
                }

                // Kat sınırları: tüm Y değerlerinden boşluk (>30 m) olan yerlerde böl.
                var tumY = boruSatirlari.Select(x => x.y).Concat(ekipmanSatirlari.Select(x => x.y)).ToList();
                var katSinirlari = KatSinirlariniBul(tumY, 3000.0);

                // Grupla + ocERP birim normalize (kat bazlı)
                foreach (var g in boruSatirlari.GroupBy(x => new { Kat = KatIndeksi(x.y, katSinirlari), x.dn }))
                {
                    var toplam = g.Sum(x => x.uzunluk);
                    var birim = OcBirim.NormaliseUnit("m") ?? "m";
                    sonuc.Kalemler.Add(new PanelKalem
                    {
                        PozNo = SonrakiPoz(sonuc.Kalemler),
                        Tanim = g.Key.dn > 0 ? "Boru DN" + g.Key.dn : "Boru (DN tanimsiz)",
                        Kategori = "Boru",
                        Birim = birim,
                        Miktar = Math.Round(toplam, 2),
                        Dn = g.Key.dn > 0 ? (int?)g.Key.dn : null,
                        Durum = g.Key.dn > 0 ? "tam" : "dn-tanimsiz",
                        Kaynak = "boru",
                        Kat = KatEtiketi(g.Key.Kat)
                    });
                }

                foreach (var g in ekipmanSatirlari.GroupBy(x => x.ad))
                {
                    var adet = g.Count();
                    var dn = g.First().dn;
                    sonuc.Kalemler.Add(new PanelKalem
                    {
                        PozNo = SonrakiPoz(sonuc.Kalemler),
                        Tanim = string.IsNullOrEmpty(g.Key) ? "Blok" : g.Key,
                        Kategori = "Ekipman",
                        Birim = "adet",
                        Miktar = adet,
                        Dn = dn > 0 ? (int?)dn : null,
                        Durum = "tam",
                        Kaynak = "blok",
                        Kat = ""
                    });
                }

                // Ozet: kategori bazlı + kat bazlı toplam
                foreach (var g in sonuc.Kalemler.GroupBy(k => k.Kategori))
                    sonuc.Ozet.Add(new PanelOzet { Kategori = g.Key, ToplamMiktar = g.Sum(k => k.Miktar) });
                foreach (var g in sonuc.Kalemler.GroupBy(k => k.Kat))
                    sonuc.Ozet.Add(new PanelOzet { Kategori = g.Key, ToplamMiktar = g.Sum(k => k.Miktar) });

                sw.Stop();
                sonuc.SureMs = sw.ElapsedMilliseconds;
                return sonuc;
            }
            catch (System.Exception ex)
            {
                sonuc.Hata = ex.Message;
                return sonuc;
            }
        }

        private static string SonrakiPoz(List<PanelKalem> liste)
        {
            return "P-" + (liste.Count + 1).ToString("000", CultureInfo.InvariantCulture);
        }

        /// <summary>Çizim birimini (INSUNITS) metreye çeviren çarpanı döner.</summary>
        private static double BirimCarpaniOku(Document belge)
        {
            try
            {
                object v = Autodesk.AutoCAD.ApplicationServices.Application.GetSystemVariable("INSUNITS");
                int ins = Convert.ToInt32(v, CultureInfo.InvariantCulture);
                switch (ins)
                {
                    case 1: return 0.0254;    // inch
                    case 2: return 0.3048;    // ft
                    case 3: return 1609.344;  // mil
                    case 4: return 0.001;     // mm
                    case 5: return 0.01;      // cm
                    case 6: return 1.0;       // m
                    case 7: return 1000.0;    // km
                    case 10: return 0.9144;   // yarda
                    default: return 1.0;      // bilinmiyorsa ham değer
                }
            }
            catch { return 1.0; }
        }

        /// <summary>Y değerlerini boşluğa göre kümeler; her küme bir kat.</summary>
        private static List<double> KatSinirlariniBul(List<double> yDegerleri, double esik)
        {
            var sirali = yDegerleri
                .Where(v => !double.IsNaN(v) && !double.IsInfinity(v) && v != 0.0)
                .OrderBy(v => v).ToList();
            var sinirlar = new List<double>();
            for (int i = 1; i < sirali.Count; i++)
            {
                if (sirali[i] - sirali[i - 1] > esik)
                    sinirlar.Add((sirali[i] + sirali[i - 1]) / 2.0);
            }
            return sinirlar;
        }

        private static int KatIndeksi(double y, List<double> sinirlar)
        {
            int kat = 0;
            foreach (var s in sinirlar)
            {
                if (y > s) kat++; else break;
            }
            return kat;
        }

        private static string KatEtiketi(int indeks)
        {
            return "Kat " + (indeks + 1).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Çizginin yön/çizim sırasından bağımsız tekil anahtarı (toleranslı ızgara yuvarlama).</summary>
        private static string TekilAnahtar(Curve curve, double uzunluk)
        {
            try
            {
                Point3d a = curve.StartPoint;
                Point3d b = curve.EndPoint;
                const double tol = 0.5; // cm (birim cm kabul)
                long ax = (long)Math.Round(a.X / tol), ay = (long)Math.Round(a.Y / tol), az = (long)Math.Round(a.Z / tol);
                long bx = (long)Math.Round(b.X / tol), by = (long)Math.Round(b.Y / tol), bz = (long)Math.Round(b.Z / tol);

                // Yön bağımsız: iki ucu sırala (Z dahil — farklı kotlar tekilleşmesin).
                string k1 = ax + "," + ay + "," + az;
                string k2 = bx + "," + by + "," + bz;
                string uc = string.CompareOrdinal(k1, k2) <= 0 ? (k1 + "|" + k2) : (k2 + "|" + k1);
                long len = (long)Math.Round(uzunluk * 10.0); // 0.1 cm hassasiyet
                return uc + "#" + len;
            }
            catch
            {
                return null;
            }
        }

        private static bool KatmanEslesir(string layer, List<string> filtreden)
        {
            if (string.IsNullOrEmpty(layer)) return false;
            foreach (var f in filtreden)
            {
                if (string.Equals(layer, f, StringComparison.OrdinalIgnoreCase)) return true;
                if (layer.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        private static bool BlokEslesir(string blokAdi, List<string> anahtarlar)
        {
            if (string.IsNullOrEmpty(blokAdi)) return false;
            foreach (var a in anahtarlar)
                if (blokAdi.IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static string BlokAdiniOku(BlockReference blok, Transaction tr)
        {
            ObjectId kayitId = blok.IsDynamicBlock ? blok.DynamicBlockTableRecord : blok.BlockTableRecord;
            BlockTableRecord kayit = tr.GetObject(kayitId, OpenMode.ForRead, false) as BlockTableRecord;
            return kayit == null ? "" : kayit.Name;
        }

        private static int DnOku(string metin)
        {
            Match m = DnIfadesi.Match(metin ?? "");
            if (!m.Success) return 0;
            return int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int dn) ? dn : 0;
        }

        private static DnEtiketi DnEtiketiOlustur(Entity entity)
        {
            DBText t = entity as DBText;
            if (t != null)
            {
                int dn = DnOku(t.TextString);
                return dn > 0 ? new DnEtiketi { Dn = dn, Konum = t.Position } : null;
            }
            MText mt = entity as MText;
            if (mt != null)
            {
                int dn = DnOku(mt.Contents);
                return dn > 0 ? new DnEtiketi { Dn = dn, Konum = mt.Location } : null;
            }
            return null;
        }

        private static int BoruDnOku(Curve curve, double uzunluk, List<DnEtiketi> etiketler)
        {
            int layerDn = DnOku(curve == null ? "" : curve.Layer);
            if (layerDn > 0 || curve == null) return layerDn;

            double dikLimit = Math.Max(20.0, Math.Min(45.0, Math.Max(uzunluk, 1.0) * 0.08));
            int enYakin = 0;
            double enKucukMesafe = double.MaxValue;
            foreach (var e in etiketler)
            {
                if (e == null || e.Dn <= 0) continue;
                double mesafe;
                try { mesafe = curve.GetClosestPointTo(e.Konum, false).DistanceTo(e.Konum); }
                catch { mesafe = double.MaxValue; }
                if (mesafe <= dikLimit && mesafe < enKucukMesafe) { enKucukMesafe = mesafe; enYakin = e.Dn; }
            }
            return enYakin;
        }
    }
}