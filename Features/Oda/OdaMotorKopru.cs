// OdaOku (headless) çıktısı -> metraj motoru köprüsü.
// CizimBelgesi'ni motorun format bağımsız ara modeli OlcumSnapshot'a çevirir.
// AutoCAD tipi KULLANMAZ: panel içinde de, AutoCAD dışı testlerde de çalışır.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using MetrajPanel.Core.Motor;
using MetrajPanel.Core.Oda;
using MetrajPanel.Features.Panel;

namespace MetrajPanel.Features.Oda
{
    /// <summary>Köprünün ürettiği sayılar (rapor / uyarı için).</summary>
    public sealed class KopruIstatistik
    {
        public int BoruParcaSayisi;
        public int BoruKayitSayisi;
        public int BlokSayisi;
        public int XrefSayisi;
        public int DnTanimsizKayit;
        public double DnTanimsizMetre;
        public int UcsuzEgriSayisi;
        public double UcsuzEgriMetre;
        public int BlokIciAtlanan;
        public double BlokIciMetre;
        public int OlcekliAtlanan;
    }

    /// <summary>
    /// CizimBelgesi -> OlcumSnapshot -> PanelMetrajMotorYeni.
    /// Geometri (uç noktalar) çizim biriminde bırakılır; uzunluklar metreye çevrilir.
    /// Bu, AutoCAD içi yolun (PanelMetrajMotorYeni.Calistir) davranışıyla aynıdır.
    /// </summary>
    public static class OdaMotorKopru
    {
        private static readonly Regex DnDesen =
            new Regex(@"\bDN\s*[-_ :]?\s*(\d{1,4})\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>Katman adından DN okur (bulunamazsa 0).</summary>
        public static int DnOku(string metin)
        {
            if (string.IsNullOrEmpty(metin)) return 0;
            Match m = DnDesen.Match(metin);
            if (!m.Success) return 0;
            int dn;
            return int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out dn) ? dn : 0;
        }

        /// <summary>
        /// Belgeyi snapshot'a çevirir.
        /// blokIciDahil=false (varsayılan): blok içindeki çizgiler boru sayılmaz
        /// (vana/pompa sembollerinin kendi çizgileri metraja girmemeli).
        /// </summary>
        public static OlcumSnapshot Snapshot(CizimBelgesi belge, bool blokIciDahil, out KopruIstatistik ist)
        {
            ist = new KopruIstatistik();

            var snap = new OlcumSnapshot
            {
                KaynakDosya = belge != null ? (belge.Dosya ?? "") : "",
                CizimBirimi = belge != null ? (belge.Birim ?? "") : "",
                Olusturma = DateTime.Now
            };

            if (belge == null) return snap;

            double metre = belge.MetreKatsayi;
            if (!(metre > 0.0) || double.IsNaN(metre) || double.IsInfinity(metre)) metre = 1.0;

            var entityler = belge.Entityler ?? new List<CizimEntity>();

            foreach (CizimEntity e in entityler)
            {
                if (e == null) continue;

                // --- INSERT (blok) ---
                if (e.Blok)
                {
                    if (string.Equals(e.Not, "xref", StringComparison.OrdinalIgnoreCase))
                    {
                        ist.XrefSayisi++;
                        snap.Atlananlar.Add(Atlanan(e, "xref (harici dosya okunmadı)", "bilgi"));
                        continue;
                    }

                    Point2D konum = KonumAl(e);
                    if (konum == null)
                    {
                        snap.Atlananlar.Add(Atlanan(e, "blok konumu okunamadı", "uyari"));
                        continue;
                    }

                    snap.Nokta.Add(new BlokPoco
                    {
                        Handle = e.Handle ?? "",
                        Layer = e.Katman ?? "",
                        BlokAdi = e.BlokAdi ?? "",
                        Konum = konum
                    });
                    ist.BlokSayisi++;
                    continue;
                }

                // --- Blok içi geometri ---
                if (e.BlokIci && !blokIciDahil)
                {
                    if (e.Uzunluk > 0.0)
                    {
                        ist.BlokIciAtlanan++;
                        ist.BlokIciMetre += e.Uzunluk * metre;
                    }
                    continue;
                }

                // --- Ölçekli varlık: uzunluk ölçeklendi ama uç noktalar ölçeklenmedi ---
                if (e.Olcek != 1.0 && e.GeometriVar)
                {
                    ist.OlcekliAtlanan++;
                    snap.Atlananlar.Add(Atlanan(e, "ölçekli varlık: uç noktalar güvenilmez", "uyari"));
                    continue;
                }

                // --- Uç noktalı geometri (Line / Polyline) ---
                if (e.GeometriVar)
                {
                    int dn = DnOku(e.Katman);
                    bool dnYok = dn <= 0;

                    foreach (CizimParca p in e.Parcalar)
                    {
                        if (p == null) continue;

                        double L = p.Uzunluk > 0.0 ? p.Uzunluk : Mesafe(p.X1, p.Y1, p.X2, p.Y2);
                        if (L <= 0.0) continue;

                        snap.Lineer.Add(new BoruPoco
                        {
                            Handle = e.Handle ?? "",
                            Layer = e.Katman ?? "",
                            Baslangic = new Point2D(p.X1, p.Y1),
                            Bitis = new Point2D(p.X2, p.Y2),
                            UzunlukM = L * metre,
                            UzunlukHam = L,
                            Dn = dn > 0 ? (int?)dn : null
                        });

                        ist.BoruParcaSayisi++;
                        if (dnYok)
                        {
                            ist.DnTanimsizKayit++;
                            ist.DnTanimsizMetre += L * metre;
                        }
                    }

                    ist.BoruKayitSayisi++;
                    continue;
                }

                // --- Uç noktası olmayan eğri (yay/daire/elips/spline): uzunluk var, geometri yok ---
                if (e.Uzunluk > 0.0)
                {
                    ist.UcsuzEgriSayisi++;
                    ist.UcsuzEgriMetre += e.Uzunluk * metre;
                    snap.Atlananlar.Add(Atlanan(e, "uç noktası yok (yay/daire/spline) — toplama eklenmedi", "uyari"));
                    continue;
                }

                // --- Alan / hacim / yazı: motor bu fazda kullanmıyor ---
                if (e.Alan > 0.0 || e.Hacim > 0.0)
                {
                    snap.Atlananlar.Add(Atlanan(e, "alan/hacim: motor bu fazda kullanmıyor", "bilgi"));
                    continue;
                }

                if (e.Yazi) continue; // yazılar sessizce sayılmaz, metraj dışı
            }

            // --- Uyarılar (sessiz kayıp yok) ---
            snap.Uyarilar.Add(string.Format(CultureInfo.InvariantCulture,
                "Köprü: {0} boru parçası ({1} kayıt), {2} blok, {3} atlanan",
                ist.BoruParcaSayisi, ist.BoruKayitSayisi, ist.BlokSayisi, snap.Atlananlar.Count));

            if (ist.DnTanimsizKayit > 0)
                snap.Uyarilar.Add(string.Format(CultureInfo.InvariantCulture,
                    "DN tanımsız: {0} parça, {1:0.##} m (katman adında DN yok)",
                    ist.DnTanimsizKayit, ist.DnTanimsizMetre));

            if (ist.UcsuzEgriSayisi > 0)
                snap.Uyarilar.Add(string.Format(CultureInfo.InvariantCulture,
                    "Uç noktası olmayan eğri: {0} adet, {1:0.##} m — toplama EKLENMEDİ (yay/daire/spline)",
                    ist.UcsuzEgriSayisi, ist.UcsuzEgriMetre));

            if (ist.BlokIciAtlanan > 0)
                snap.Uyarilar.Add(string.Format(CultureInfo.InvariantCulture,
                    "Blok içi geometri atlandı: {0} adet, {1:0.##} m (blok sembol çizgileri)",
                    ist.BlokIciAtlanan, ist.BlokIciMetre));

            if (ist.XrefSayisi > 0)
                snap.Uyarilar.Add("Xref atlandı: " + ist.XrefSayisi + " adet (içerik okunmadı)");

            if (ist.OlcekliAtlanan > 0)
                snap.Uyarilar.Add("Ölçekli varlık: " + ist.OlcekliAtlanan + " adet — uç noktalar güvenilmez, geometri kullanılmadı");

            return snap;
        }

        /// <summary>Varsayılan ayarla snapshot üretir.</summary>
        public static OlcumSnapshot Snapshot(CizimBelgesi belge)
        {
            KopruIstatistik ist;
            return Snapshot(belge, false, out ist);
        }

        /// <summary>Belgeden doğrudan metraj üretir (snapshot + motor zinciri).</summary>
        public static PanelMotorSonuc Metraj(CizimBelgesi belge, string katalogYolu = null, bool blokIciDahil = false)
        {
            if (belge == null) return new PanelMotorSonuc { Hata = "Çizim belgesi yok." };

            KopruIstatistik ist;
            OlcumSnapshot snap = Snapshot(belge, blokIciDahil, out ist);
            return PanelMetrajMotorYeni.CalistirSnapshot(snap, katalogYolu);
        }

        private static AtlananNesne Atlanan(CizimEntity e, string neden, string onem)
        {
            return new AtlananNesne
            {
                Handle = e.Handle ?? "",
                EntityTipi = e.Tip ?? "",
                Layer = e.Katman ?? "",
                Neden = neden,
                Onem = onem
            };
        }

        private static Point2D KonumAl(CizimEntity e)
        {
            if (e.Konum != null) return new Point2D(e.Konum.X, e.Konum.Y);
            if (e.Kutu != null) return new Point2D(e.Kutu.Merkez.X, e.Kutu.Merkez.Y);
            return null;
        }

        private static double Mesafe(double x1, double y1, double x2, double y2)
        {
            double dx = x2 - x1;
            double dy = y2 - y1;
            return Math.Sqrt(dx * dx + dy * dy);
        }
    }
}
