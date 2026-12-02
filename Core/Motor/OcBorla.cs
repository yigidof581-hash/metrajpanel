// ocERP/yeni proje portu: borlama motoru (Çize → H çekme, boru hattı oluşturma)
// Sadece System, System.Collections.Generic, System.Linq. double.
// AutoCAD API çağrısı YOK — saf C# mantık.

using System;
using System.Collections.Generic;
using System.Linq;
using MetrajPanel.Core;

namespace MetrajPanel.Core.Motor
{
    /// <summary>Boru malzeme bilgisi (profil bazlı).</summary>
    public sealed class BoruMalzemeBilgisi
    {
        public TesisatTipi Profil { get; set; }
        public string MalzemeAdi { get; set; } = "";      // örn: "Çelik Boru (Sch40)", "PPR-C Boru", "PVC-U Boru"
        public string Standart { get; set; } = "";         // örn: "TS EN 10255", "DIN 8077/8078"
        public string Sinif { get; set; } = "";            // örn: "Sch40", "PN20", "SDR17"
        public bool IcKaplama { get; set; } = false;       // iç kaplama varsa
        public double KatsayiC { get; set; } = 140.0;      // Hazen-Williams C katsayısı
        public double MaksBasincBar { get; set; } = 16.0;  // maksimum çalışma basıncı (bar)
        public string Not { get; set; } = "";
    }

    /// <summary>Profil bazlı boru malzeme veritabanı (statik).</summary>
    public static class BoruMalzemeVeritabani
    {
        private static readonly Dictionary<TesisatTipi, BoruMalzemeBilgisi> _veri = new Dictionary<TesisatTipi, BoruMalzemeBilgisi>
        {
            [TesisatTipi.Yangin] = new BoruMalzemeBilgisi
            {
                Profil = TesisatTipi.Yangin,
                MalzemeAdi = "Çelik Boru (Sch40, Galvanizli)",
                Standart = "TS EN 10255 / NFPA 13",
                Sinif = "Sch40",
                IcKaplama = false,
                KatsayiC = 120.0,
                MaksBasincBar = 16.0,
                Not = "Yangın sprinkler sistemleri için galvanizli çelik boru (Sch40)."
            },
            [TesisatTipi.PPR] = new BoruMalzemeBilgisi
            {
                Profil = TesisatTipi.PPR,
                MalzemeAdi = "PPR-C Boru (Polipropilen Rastgele Kopolimer)",
                Standart = "DIN 8077/8078 / TS 9937",
                Sinif = "PN20 / PN25",
                IcKaplama = false,
                KatsayiC = 150.0,
                MaksBasincBar = 20.0,
                Not = "Sıcak/soğuk su tesisatında PPR-C boru (ısı kaynaklı birleştirme)."
            },
            [TesisatTipi.PVC] = new BoruMalzemeBilgisi
            {
                Profil = TesisatTipi.PVC,
                MalzemeAdi = "PVC-U Boru (Sert Polivinil Klorür)",
                Standart = "TS EN 1452 / TS 274",
                Sinif = "SDR17 / SDR21 (PN16 / PN10)",
                IcKaplama = false,
                KatsayiC = 150.0,
                MaksBasincBar = 16.0,
                Not = "Atık su, drenaj ve basınçsız su tesisatında PVC-U boru."
            },
            [TesisatTipi.Isitma] = new BoruMalzemeBilgisi
            {
                Profil = TesisatTipi.Isitma,
                MalzemeAdi = "Çelik Boru (Sch40, Siyah/Şehriye) veya PEX-AL-PEX",
                Standart = "TS EN 10255 / ISO 21003",
                Sinif = "Sch40 / PN20",
                IcKaplama = false,
                KatsayiC = 130.0,
                MaksBasincBar = 10.0,
                Not = "Merkezi ısıtma sistemlerinde çelik boru (Sch40) veya çok katman PEX boru."
            },
            [TesisatTipi.TemizSu] = new BoruMalzemeBilgisi
            {
                Profil = TesisatTipi.TemizSu,
                MalzemeAdi = "Paslanmaz Çelik Boru (316L) veya PPR-C",
                Standart = "TS EN 10312 / DIN 8077",
                Sinif = "Sch10S / PN20",
                IcKaplama = true,
                KatsayiC = 150.0,
                MaksBasincBar = 16.0,
                Not = "İçme suyu için hijyenik boru: paslanmaz çelik (316L) veya PPR-C."
            },
            [TesisatTipi.AtikSuDrenaj] = new BoruMalzemeBilgisi
            {
                Profil = TesisatTipi.AtikSuDrenaj,
                MalzemeAdi = "PVC-U Kanalizasyon Boru (SN4/SN8) veya PP Boru",
                Standart = "TS EN 13476 / TS EN 1451",
                Sinif = "SN4 / SN8",
                IcKaplama = false,
                KatsayiC = 150.0,
                MaksBasincBar = 1.0,
                Not = "Atık su ve drenaj için basınçsız PVC-U veya PP boru (SN sınıflı)."
            },
            [TesisatTipi.Dogalgaz] = new BoruMalzemeBilgisi
            {
                Profil = TesisatTipi.Dogalgaz,
                MalzemeAdi = "Çelik Boru (Sch40, Siyah) veya CSST (Kuvvetlendirilmiş Esnek)",
                Standart = "TS EN 10255 / TS 13655",
                Sinif = "Sch40 / CSST",
                IcKaplama = false,
                KatsayiC = 130.0,
                MaksBasincBar = 5.0,
                Not = "Doğalgaz iç tesisatında çelik boru (Sch40) veya CSST esnek boru."
            },
            [TesisatTipi.BasincliHava] = new BoruMalzemeBilgisi
            {
                Profil = TesisatTipi.BasincliHava,
                MalzemeAdi = "Alüminyum Boru (Talaslı) veya Paslanmaz Çelik Boru",
                Standart = "ISO 8573 / TS EN 10312",
                Sinif = "PN16 / PN25",
                IcKaplama = true,
                KatsayiC = 150.0,
                MaksBasincBar = 16.0,
                Not = "Basınçlı hava sistemlerinde alüminyum (talaslı montage) veya paslanmaz çelik."
            },
            [TesisatTipi.Havalandirma] = new BoruMalzemeBilgisi
            {
                Profil = TesisatTipi.Havalandirma,
                MalzemeAdi = "Galvanizli Çelik Kanal (Dikdörtgen/Yuvarlak) veya Esnek Alüminyum",
                Standart = "TS EN 1505 / TS EN 13180",
                Sinif = "Kalınlık 0.6-1.2 mm",
                IcKaplama = false,
                KatsayiC = 100.0,
                MaksBasincBar = 0.1,
                Not = "Havalandırma kanalları: galvanizli çelik (kanal) veya esnek alüminyum boru."
            },
            [TesisatTipi.Izolasyon] = new BoruMalzemeBilgisi
            {
                Profil = TesisatTipi.Izolasyon,
                MalzemeAdi = "İzolasyon Malzemesi (Kauçuk, Poliüretan, Cam Yünü)",
                Standart = "TS EN 14304 / TS 825",
                Sinif = "Sınıf 1 (Ateşe Dayanıklı)",
                IcKaplama = false,
                KatsayiC = 0.0,
                MaksBasincBar = 0.0,
                Not = "Boru izolasyon malzemeleri (boru profili DEĞİL, sadece bilgi)."
            }
        };

        /// <summary>Profil için boru malzeme bilgisini getir.</summary>
        public static BoruMalzemeBilgisi Getir(TesisatTipi profil)
        {
            if (_veri.TryGetValue(profil, out var bilgi))
                return bilgi;
            return new BoruMalzemeBilgisi { Profil = profil, MalzemeAdi = "Bilinmeyen Profil" };
        }

        /// <summary>Tüm profillerin malzeme listesini getir.</summary>
        public static List<BoruMalzemeBilgisi> TumunuGetir()
        {
            return new List<BoruMalzemeBilgisi>(_veri.Values);
        }

        /// <summary>Profil için varsayılan DN aralığını getir (min, max).</summary>
        public static (int min, int max) DnAraligi(TesisatTipi profil)
        {
            switch (profil)
            {
                case TesisatTipi.Yangin: return (25, 200);
                case TesisatTipi.PPR: return (20, 160);
                case TesisatTipi.PVC: return (32, 400);
                case TesisatTipi.Isitma: return (15, 100);
                case TesisatTipi.TemizSu: return (15, 100);
                case TesisatTipi.AtikSuDrenaj: return (50, 400);
                case TesisatTipi.Dogalgaz: return (15, 100);
                case TesisatTipi.BasincliHava: return (15, 100);
                case TesisatTipi.Havalandirma: return (80, 1000);
                case TesisatTipi.Izolasyon: return (0, 0);
                default: return (15, 200);
            }
        }
    }

    /// <summary>Boru hattı: birleşik segmentlerden oluşan yönlü hat.</summary>
    public sealed class BoruHatti
    {
        public string Id { get; set; } = "";
        public List<Point2D> Noktalar { get; set; } = new List<Point2D>();
        public int Dn { get; set; }
        public string Kat { get; set; } = "";
        public string GazTuru { get; set; } = "";
        public double DebiLdk { get; set; }
        public TesisatTipi Profil { get; set; } = TesisatTipi.GEN;

        /// <summary>Toplam uzunluk (metre) — noktalar arası mesafelerin toplamı.</summary>
        public double Uzunluk
        {
            get
            {
                double t = 0;
                for (int i = 1; i < Noktalar.Count; i++)
                    t += Noktalar[i - 1].Distance(Noktalar[i]);
                return t;
            }
        }

        /// <summary>Segment sayısı (nokta sayısı - 1).</summary>
        public int SegmentSayisi => Math.Max(0, Noktalar.Count - 1);

        /// <summary>Başlangıç noktası.</summary>
        public Point2D Baslangic => Noktalar.Count > 0 ? Noktalar[0] : new Point2D();

        /// <summary>Bitiş noktası.</summary>
        public Point2D Bitis => Noktalar.Count > 0 ? Noktalar[Noktalar.Count - 1] : new Point2D();

        /// <summary>Profil için boru malzeme bilgisini getir.</summary>
        public BoruMalzemeBilgisi MalzemeBilgisi => BoruMalzemeVeritabani.Getir(Profil);

        /// <summary>Profil için DN aralığı kontrolü.</summary>
        public bool DnGecerliMi
        {
            get
            {
                var (min, max) = BoruMalzemeVeritabani.DnAraligi(Profil);
                return Dn >= min && Dn <= max;
            }
        }
    }

    /// <summary>Borlama sonucu: hat listesi + uyarılar.</summary>
    public sealed class BorlamaSonuc
    {
        public List<BoruHatti> Hatlar { get; set; } = new List<BoruHatti>();
        public List<string> Uyarilar { get; set; } = new List<string>();
        public bool Basarili => Uyarilar.Count == 0;
    }

    /// <summary>Borlama motoru — H çekme, çoklu hattı birleştirme/kesme.</summary>
    public static class BorlamaMotoru
    {
        private static int _hatSayac = 0;

        /// <summary>
        /// Tek bir boru hattı çizer (Çize → H çekme).
        /// Başlangıç ve bitiş noktası verilir; arada köşeler (noktalar) eklenebilir.
        /// DN, kat ve profil atanır.
        /// </summary>
        /// <param name="baslangic">Başlangıç noktası (metre cinsinden).</param>
        /// <param name="bitis">Bitiş noktası.</param>
        /// <param name="dn">Nominal çap (DN).</param>
        /// <param name="profil">Tesisat profili (Yangin, PPR, PVC, Isitma, TemizSu, AtikSuDrenaj, Dogalgaz, BasincliHava, Havalandirma, Izolasyon).</param>
        /// <param name="kat">Kat etiketi (örn: "Zemin", "Kat1").</param>
        /// <param name="aralikNoktalari">Aradaki köşe/noktalar (opsiyonel, L/Z şekilli hatlar için).</param>
        /// <param name="gazTuru">Gaz türü (opsiyonel: O2, N2O, Q1, Q2, V, M4, SAT, N2D, AQSS5).</param>
        /// <param name="debiLdk">Debi (L/dk).</param>
        /// <returns>Oluşturulan BoruHatti.</returns>
        public static BoruHatti HattCiz(
            Point2D baslangic,
            Point2D bitis,
            int dn,
            TesisatTipi profil = TesisatTipi.GEN,
            string kat = "",
            IEnumerable<Point2D> aralikNoktalari = null,
            string gazTuru = "",
            double debiLdk = 0)
        {
            if (baslangic == null) throw new ArgumentNullException(nameof(baslangic));
            if (bitis == null) throw new ArgumentNullException(nameof(bitis));
            if (dn <= 0) throw new ArgumentException("DN pozitif olmalıdır.", nameof(dn));

            var noktalar = new List<Point2D> { baslangic };
            if (aralikNoktalari != null)
                noktalar.AddRange(aralikNoktalari);
            noktalar.Add(bitis);

            // Aynı konumda ardışık nokta varsa temizle (tolerans 0.001)
            var temiz = new List<Point2D>();
            foreach (var n in noktalar)
            {
                if (temiz.Count == 0 || n.Distance(temiz[temiz.Count - 1]) > 0.001)
                    temiz.Add(n);
            }

            if (temiz.Count < 2)
                throw new ArgumentException("En az 2 farklı nokta (başlangıç/bitiş) gerekli.");

            return new BoruHatti
            {
                Id = "H" + (++_hatSayac),
                Noktalar = temiz,
                Dn = dn,
                Profil = profil,
                Kat = kat ?? "",
                GazTuru = gazTuru ?? "",
                DebiLdk = debiLdk
            };
        }

        /// <summary>
        /// Birden fazla boru hattı tek seferde çizer.
        /// Her girdi: (baslangic, bitis, dn, profil, kat, aralikNoktalari?, gazTuru?, debiLdk?)
        /// </summary>
        public static List<BoruHatti> CokluHattCiz(IEnumerable<HattGirdisi> girdiler)
        {
            var sonuc = new List<BoruHatti>();
            if (girdiler == null) return sonuc;

            foreach (var g in girdiler)
            {
                if (g == null) continue;
                try
                {
                    var h = HattCiz(g.Baslangic, g.Bitis, g.Dn, g.Profil, g.Kat, g.AralikNoktalari, g.GazTuru, g.DebiLdk);
                    sonuc.Add(h);
                }
                catch (Exception ex)
                {
                    // Hatalı girdiyi atla, uyarı loglanabilir
                }
            }
            return sonuc;
        }

        /// <summary>
        /// CokluHattCiz için girdi tipi.
        /// </summary>
        public sealed class HattGirdisi
        {
            public Point2D Baslangic { get; set; }
            public Point2D Bitis { get; set; }
            public int Dn { get; set; }
            public TesisatTipi Profil { get; set; } = TesisatTipi.GEN;
            public string Kat { get; set; } = "";
            public IEnumerable<Point2D> AralikNoktalari { get; set; }
            public string GazTuru { get; set; } = "";
            public double DebiLdk { get; set; }
        }

        /// <summary>
        /// Uç uca temas eden hatları birleştirir (DN, profil ve kat aynıysa).
        /// Tolerans içinde uç noktalar birleşir; aradaki noktalar korunur.
        /// </summary>
        /// <param name="hatlar">Birleştirilecek hat listesi.</param>
        /// <param name="tolerans">Uç nokta birleştirme toleransı (metre). Varsayılan 0.01.</param>
        /// <returns>Birleştirilmiş hat listesi.</returns>
        public static List<BoruHatti> HattBirlestir(IEnumerable<BoruHatti> hatlar, double tolerans = 0.01)
        {
            var liste = hatlar?.Where(h => h != null && h.Noktalar.Count >= 2).ToList() ?? new List<BoruHatti>();
            if (liste.Count <= 1) return new List<BoruHatti>(liste);

            var sonuc = new List<BoruHatti>();
            var kullanildi = new bool[liste.Count];

            for (int i = 0; i < liste.Count; i++)
            {
                if (kullanildi[i]) continue;

                var aktif = new List<Point2D>(liste[i].Noktalar);
                int aktifDn = liste[i].Dn;
                TesisatTipi aktifProfil = liste[i].Profil;
                string aktifKat = liste[i].Kat ?? "";
                string aktifGaz = liste[i].GazTuru ?? "";
                double aktifDebi = liste[i].DebiLdk;
                kullanildi[i] = true;

                bool birlesmeOldu;
                do
                {
                    birlesmeOldu = false;
                    var aktifBas = aktif[0];
                    var aktifSon = aktif[aktif.Count - 1];

                    for (int j = 0; j < liste.Count; j++)
                    {
                        if (kullanildi[j]) continue;
                        var diger = liste[j];
                        if (diger.Dn != aktifDn || diger.Profil != aktifProfil || (diger.Kat ?? "") != aktifKat) continue;

                        var digerBas = diger.Noktalar[0];
                        var digerSon = diger.Noktalar[diger.Noktalar.Count - 1];

                        // Aktif son - Diger bas
                        if (aktifSon.Distance(digerBas) <= tolerans)
                        {
                            for (int k = 1; k < diger.Noktalar.Count; k++)
                                aktif.Add(diger.Noktalar[k]);
                            kullanildi[j] = true;
                            birlesmeOldu = true;
                        }
                        // Diger son - Aktif bas
                        else if (digerSon.Distance(aktifBas) <= tolerans)
                        {
                            var onceki = new List<Point2D>(aktif);
                            aktif.Clear();
                            for (int k = 0; k < diger.Noktalar.Count - 1; k++)
                                aktif.Add(diger.Noktalar[k]);
                            aktif.AddRange(onceki);
                            kullanildi[j] = true;
                            birlesmeOldu = true;
                        }
                    }
                } while (birlesmeOldu);

                sonuc.Add(new BoruHatti
                {
                    Id = "H" + (sonuc.Count + 1),
                    Noktalar = aktif,
                    Dn = aktifDn,
                    Profil = aktifProfil,
                    Kat = aktifKat,
                    GazTuru = aktifGaz,
                    DebiLdk = aktifDebi
                });
            }

            return sonuc;
        }

        /// <summary>
        /// Bir hattı belirtilen noktadan ikiye böler (HattKes).
        /// Kesme noktası hat üzerindeki bir nokta olmalı (tolerans ile).
        /// </summary>
        /// <param name="hatt">Bölünecek hat.</param>
        /// <param name="kesmeNoktasi">Kesme noktası (hat üzerinde).</param>
        /// <param name="tolerans">Nokta-hat mesafesi toleransı. Varsayılan 0.01.</param>
        /// <returns>İki hat (önceki, sonraki). Null dönerse kesme yapılamadı.</returns>
        public static (BoruHatti onceki, BoruHatti sonraki) HattKes(
            BoruHatti hatt,
            Point2D kesmeNoktasi,
            double tolerans = 0.01)
        {
            if (hatt == null || hatt.Noktalar.Count < 2 || kesmeNoktasi == null)
                return (null, null);

            // Kesme noktasının hangi segment üzerinde olduğunu bul
            int segmentIndex = -1;
            Point2D projeksiyon = null;

            for (int i = 0; i < hatt.Noktalar.Count - 1; i++)
            {
                var a = hatt.Noktalar[i];
                var b = hatt.Noktalar[i + 1];
                var p = NoktaSegmentProjeksiyon(kesmeNoktasi, a, b);
                double uzaklik = kesmeNoktasi.Distance(p);
                if (uzaklik <= tolerans && NoktaAradaMi(a, b, p, tolerans))
                {
                    segmentIndex = i;
                    projeksiyon = p;
                    break;
                }
            }

            if (segmentIndex == -1)
                return (null, null);

            // Noktaları iki gruba ayır
            var oncekiNoktalar = new List<Point2D>();
            var sonrakiNoktalar = new List<Point2D>();

            for (int i = 0; i <= segmentIndex; i++)
                oncekiNoktalar.Add(hatt.Noktalar[i]);
            oncekiNoktalar.Add(projeksiyon);

            sonrakiNoktalar.Add(projeksiyon);
            for (int i = segmentIndex + 1; i < hatt.Noktalar.Count; i++)
                sonrakiNoktalar.Add(hatt.Noktalar[i]);

            oncekiNoktalar = NoktaListesiTemizle(oncekiNoktalar, 0.001);
            sonrakiNoktalar = NoktaListesiTemizle(sonrakiNoktalar, 0.001);

            if (oncekiNoktalar.Count < 2 || sonrakiNoktalar.Count < 2)
                return (null, null);

            var onceki = new BoruHatti
            {
                Id = hatt.Id + "a",
                Noktalar = oncekiNoktalar,
                Dn = hatt.Dn,
                Profil = hatt.Profil,
                Kat = hatt.Kat,
                GazTuru = hatt.GazTuru,
                DebiLdk = hatt.DebiLdk
            };

            var sonraki = new BoruHatti
            {
                Id = hatt.Id + "b",
                Noktalar = sonrakiNoktalar,
                Dn = hatt.Dn,
                Profil = hatt.Profil,
                Kat = hatt.Kat,
                GazTuru = hatt.GazTuru,
                DebiLdk = hatt.DebiLdk
            };

            return (onceki, sonraki);
        }

        /// <summary>
        /// Hat listesini metraj kalemlerine çevirir (Excel/rapor için).
        /// </summary>
        public static List<MetrajKalemi> HatlardanMetraj(IEnumerable<BoruHatti> hatlar)
        {
            var liste = new List<MetrajKalemi>();
            if (hatlar == null) return liste;

            foreach (var h in hatlar)
            {
                if (h == null || h.Noktalar.Count < 2) continue;
                liste.Add(new MetrajKalemi(
                    TesisatAdlari.Onek(h.Profil) + ".BORU",
                    "Boru DN" + h.Dn + " (" + h.Profil + ")",
                    "Boru",
                    Math.Round(h.Uzunluk, 2),
                    "m",
                    h.Dn,
                    h.Kat,
                    "",
                    null,
                    "lineer"));
            }
            return liste;
        }

        // ===== Yardımcı fonksiyonlar =====

        private static Point2D NoktaSegmentProjeksiyon(Point2D p, Point2D a, Point2D b)
        {
            double dx = b.X - a.X;
            double dy = b.Y - a.Y;
            double len2 = dx * dx + dy * dy;
            if (len2 < 1e-12) return new Point2D(a.X, a.Y);

            double t = ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / len2;
            t = Math.Max(0, Math.Min(1, t));
            return new Point2D(a.X + t * dx, a.Y + t * dy);
        }

        private static bool NoktaAradaMi(Point2D a, Point2D b, Point2D p, double tolerans)
        {
            return (Math.Min(a.X, b.X) - tolerans <= p.X && p.X <= Math.Max(a.X, b.X) + tolerans &&
                    Math.Min(a.Y, b.Y) - tolerans <= p.Y && p.Y <= Math.Max(a.Y, b.Y) + tolerans);
        }

        private static List<Point2D> NoktaListesiTemizle(List<Point2D> noktalar, double tolerans)
        {
            var temiz = new List<Point2D>();
            foreach (var n in noktalar)
            {
                if (temiz.Count == 0 || n.Distance(temiz[temiz.Count - 1]) > tolerans)
                    temiz.Add(n);
            }
            return temiz;
        }
    }
}