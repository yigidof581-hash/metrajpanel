// ocERP/yeni proje portu: faz2-devam — çizim motoru (AutoCAD entity çizimi YOK, sadece topoloji + etiket)
// Sadece System, System.Collections.Generic, System.Linq. double.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.Motor
{
    /// <summary>Çizim noktası (bağlantı noktası).</summary>
    public sealed class CizimNokta
    {
        public string Id { get; set; } = "";
        public Point2D Konum { get; set; }
        public string Tip { get; set; } = ""; // "sprinkler", "kollektor", "depo", "vanabolge"
        public string Etiket { get; set; } = "";
        public List<string> BagliHatlar { get; } = new List<string>();
    }

    /// <summary>Çizim hattı (boru/kanal).</summary>
    public sealed class CizimHatti
    {
        public string Id { get; set; } = "";
        public CizimNokta Baslangic { get; set; }
        public CizimNokta Bitis { get; set; }
        public double UzunlukM { get; set; }
        public int? Dn { get; set; }
        public string Kat { get; set; } = "";
    }

    /// <summary>Çizim topolojisi sonucu.</summary>
    public sealed class CizimTopolojisi
    {
        public List<CizimNokta> Noktalar { get; set; } = new List<CizimNokta>();
        public List<CizimHatti> Hatlar { get; set; } = new List<CizimHatti>();
        public List<string> Uyarilar { get; set; } = new List<string>();
    }

    /// <summary>Çizim motoru — saf topoloji, AutoCAD çizimi YOK.</summary>
    public static class OcCizim
    {
        private static int _sayac = 0;

        /// <summary>
        /// Sprinkler listesini ızgaraya yerleştirir ve komşu bağlantıları kurar.
        /// </summary>
        public static CizimTopolojisi SprinklerTopolojisi(
            List<Point2D> sprinklerler, Point2D depo = null, Point2D kollektor = null)
        {
            var topo = new CizimTopolojisi();
            _sayac = 0;

            // Depo ve kollektörü ekle
            if (depo != null)
            {
                topo.Noktalar.Add(new CizimNokta
                {
                    Id = "N" + (++_sayac),
                    Konum = depo,
                    Tip = "depo",
                    Etiket = "SU DEPOSU"
                });
            }
            if (kollektor != null)
            {
                topo.Noktalar.Add(new CizimNokta
                {
                    Id = "N" + (++_sayac),
                    Konum = kollektor,
                    Tip = "kollektor",
                    Etiket = "KOLLEKTÖR"
                });
            }

            // Sprinkleri ekle
            foreach (var s in sprinklerler)
            {
                topo.Noktalar.Add(new CizimNokta
                {
                    Id = "N" + (++_sayac),
                    Konum = s,
                    Tip = "sprinkler",
                    Etiket = "SPR-" + (_sayac - 1).ToString("D2")
                });
            }

            // Komşu bağlantılar (kafes mesh: yatay + dikey en yakın komşu)
            if (sprinklerler.Count > 1)
            {
                var sorted = sprinklerler.OrderBy(p => p.Y).ThenBy(p => p.X).ToList();
                for (int i = 0; i < sorted.Count; i++)
                {
                    var mevcut = sorted[i];
                    var mevcutNode = topo.Noktalar.First(n => n.Konum.X == mevcut.X && n.Konum.Y == mevcut.Y);

                    // Sağ komşu (en yakın X, aynı Y tolere)
                    var sag = sorted.Where(p => p.Y == mevcut.Y && p.X > mevcut.X).OrderBy(p => p.X).FirstOrDefault();
                    if (sag != null)
                    {
                        var sagNode = topo.Noktalar.First(n => n.Konum.X == sag.X && n.Konum.Y == sag.Y);
                        double uzunluk = mevcut.Distance(sag);
                        topo.Hatlar.Add(new CizimHatti
                        {
                            Id = "H" + (topo.Hatlar.Count + 1),
                            Baslangic = mevcutNode,
                            Bitis = sagNode,
                            UzunlukM = uzunluk,
                            Dn = 25,
                            Kat = ""
                        });
                        mevcutNode.BagliHatlar.Add(topo.Hatlar.Last().Id);
                        sagNode.BagliHatlar.Add(topo.Hatlar.Last().Id);
                    }

                    // Üst komşu (en yakın Y, aynı X)
                    var ust = sorted.Where(p => p.X == mevcut.X && p.Y > mevcut.Y).OrderBy(p => p.Y).FirstOrDefault();
                    if (ust != null)
                    {
                        var ustNode = topo.Noktalar.First(n => n.Konum.X == ust.X && n.Konum.Y == ust.Y);
                        double uzunluk = mevcut.Distance(ust);
                        topo.Hatlar.Add(new CizimHatti
                        {
                            Id = "H" + (topo.Hatlar.Count + 1),
                            Baslangic = mevcutNode,
                            Bitis = ustNode,
                            UzunlukM = uzunluk,
                            Dn = 25,
                            Kat = ""
                        });
                        mevcutNode.BagliHatlar.Add(topo.Hatlar.Last().Id);
                        ustNode.BagliHatlar.Add(topo.Hatlar.Last().Id);
                    }
                }
            }

            // Depo → kollektör bağlantısı
            if (depo != null && kollektor != null)
            {
                var depoNode = topo.Noktalar.First(n => n.Tip == "depo");
                var kolNode = topo.Noktalar.First(n => n.Tip == "kollektor");
                topo.Hatlar.Add(new CizimHatti
                {
                    Id = "H" + (topo.Hatlar.Count + 1),
                    Baslangic = depoNode,
                    Bitis = kolNode,
                    UzunlukM = depo.Distance(kollektor),
                    Dn = 50,
                    Kat = ""
                });
                depoNode.BagliHatlar.Add(topo.Hatlar.Last().Id);
                kolNode.BagliHatlar.Add(topo.Hatlar.Last().Id);
            }

            // Uyarılar
            if (topo.Hatlar.Count == 0 && sprinklerler.Count > 1)
                topo.Uyarilar.Add("Hiç hat bağlantısı kurulamadı.");

            return topo;
        }

        /// <summary>
        /// DN etiketlerini noktalara yazar (her hat sonrası artır).
        /// </summary>
        public static void DnEtiketle(CizimTopolojisi topo)
        {
            // Basit kurallar: depo=DN80, kollektör=DN50, sprinkler bağlantıları=DN25
            foreach (var n in topo.Noktalar)
            {
                if (n.Tip == "depo") n.Etiket = "SU DEPOSU DN80";
                else if (n.Tip == "kollektor") n.Etiket = "KOLLEKTÖR DN50";
                else if (n.Tip == "sprinkler")
                {
                    int bagli = n.BagliHatlar.Count;
                    if (bagli > 0) n.Etiket = "SPR DN25";
                }
            }
        }

        /// <summary>
        /// Hatları DN ve uzunluk listesine çevir.
        /// </summary>
        public static List<MetrajKalemi> HatlardanMetraj(CizimTopolojisi topo)
        {
            var liste = new List<MetrajKalemi>();
            foreach (var h in topo.Hatlar)
            {
                liste.Add(new MetrajKalemi(
                    "GEN.BORU",
                    "Boru DN" + (h.Dn ?? 0),
                    "Boru",
                    Math.Round(h.UzunlukM, 2),
                    "m",
                    h.Dn,
                    h.Kat,
                    "",
                    null,
                    "lineer"));
            }
            return liste;
        }

        /// <summary>
        /// Otomatik bağlantı çizimi (kafes mesh: en yakın komşu bağlantılar).
        /// </summary>
        public static List<CizimHatti> OtomatikBaglantiCiz(List<Point2D> noktalar, int? dn = null)
        {
            var hatlar = new List<CizimHatti>();
            if (noktalar == null || noktalar.Count < 2) return hatlar;

            var sorted = noktalar.OrderBy(p => p.Y).ThenBy(p => p.X).ToList();
            for (int i = 0; i < sorted.Count; i++)
            {
                var mevcut = sorted[i];
                // Sağ komşu
                var sag = sorted.Where(p => p.Y == mevcut.Y && p.X > mevcut.X).OrderBy(p => p.X).FirstOrDefault();
                if (sag != null)
                {
                    hatlar.Add(new CizimHatti
                    {
                        Id = "H" + (hatlar.Count + 1),
                        Baslangic = new CizimNokta { Konum = mevcut },
                        Bitis = new CizimNokta { Konum = sag },
                        UzunlukM = mevcut.Distance(sag),
                        Dn = dn,
                        Kat = ""
                    });
                }
                // Üst komşu
                var ust = sorted.Where(p => p.X == mevcut.X && p.Y > mevcut.Y).OrderBy(p => p.Y).FirstOrDefault();
                if (ust != null)
                {
                    hatlar.Add(new CizimHatti
                    {
                        Id = "H" + (hatlar.Count + 1),
                        Baslangic = new CizimNokta { Konum = mevcut },
                        Bitis = new CizimNokta { Konum = ust },
                        UzunlukM = mevcut.Distance(ust),
                        Dn = dn,
                        Kat = ""
                    });
                }
            }
            return hatlar;
        }

        /// <summary>
        /// DN etiketlerini noktalara yazar.
        /// </summary>
        public static void DnLabelYaz(List<CizimNokta> noktalar, int? dn = null)
        {
            foreach (var n in noktalar)
            {
                if (string.IsNullOrEmpty(n.Etiket))
                    n.Etiket = "DN" + (dn ?? 0);
            }
        }
    }
}
