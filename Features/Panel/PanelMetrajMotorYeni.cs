// Yeni zincir orkestratörü: AutoCAD aktif çizimi -> OlcumSnapshot -> geometri/düğüm/fitting/ek yeri -> gruplama.
// Python "yeni proje" motorunun (F0-F8) C# portunu panelde çalıştırır.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using MetrajPanel.Core;
using MetrajPanel.Core.Motor;
using MetrajPanel.Core.OcPort;

namespace MetrajPanel.Features.Panel
{
    /// <summary>Yeni motor zincirini AutoCAD çizimine bağlayan orkestratör.</summary>
    public static class PanelMetrajMotorYeni
    {
        private static readonly Regex DnDesen = new Regex(@"\bDN\s*[-_ ]?(\d{1,4})\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>Son çalıştırmanın snapshot'ı (Excel aktarımı için).</summary>
        public static OlcumSnapshot LastSnapshot { get; private set; }
        /// <summary>Kullanıcı çizim birimi seçimi ("mm","cm","m","in","ft"); null/boş = INSUNITS (otomatik).</summary>
        public static string BirimOverride { get; set; }
        /// <summary>"0" katmanındaki yardımcı çizgiler ölçülmesin (panel onay kutusu).</summary>
        public static bool SifirKatmanHaric { get; set; }
        /// <summary>Son çalıştırmanın katalogu (Excel aktarımı için).</summary>
        public static List<KatalogMalzeme> LastKatalog { get; private set; } = new List<KatalogMalzeme>();

        /// <summary>Teşhis: son analizde karşılaşılan eğri tipleri ve adetleri.</summary>
        public static Dictionary<string, int> SonEgriTipleri { get; private set; } = new Dictionary<string, int>();
        /// <summary>Teşhis: boru katmanı | segment | metre | katmandan okunan DN.</summary>
        public static List<string> SonKatmanDnOzeti { get; private set; } = new List<string>();
        /// <summary>Teşhis: ölçü gibi görünen ama DN çıkmayan yazılar.</summary>
        public static List<string> SonSupheliMetinler { get; private set; } = new List<string>();

        /// <summary>AutoCAD'den gelen secimin dokumu (filtre oncesi): handle | tip | katman.</summary>
        public static List<string> SonSecimDokumu { get; private set; } = new List<string>();

        /// <summary>Son "Lejant Oku" sonucu (Excel Lejant sayfası için).</summary>
        public static List<LejantSatiri> LastLejant { get; set; } = new List<LejantSatiri>();

        /// <summary>Son hakediş hesabı (Excel Hakediş sayfası için).</summary>
        public static List<HakedisSatir> LastHakedis { get; set; } = new List<HakedisSatir>();

        /// <summary>Son okunan hakediş ayarı (Excel Bilgi/Keşif sayfaları için).</summary>
        public static HakedisAyar LastHakedisAyar { get; set; } = new HakedisAyar();

        /// <summary>
        /// Son analizde görülen her benzersiz blok tanımının şekil imzası (blok adı -> imza).
        /// Öğrenilmiş sembol eşleştirmesinde aday olarak kullanılır.
        /// </summary>
        public static Dictionary<string, SembolVaryant> BlokImzalari { get; } =
            new Dictionary<string, SembolVaryant>(StringComparer.OrdinalIgnoreCase);

        private static SembolKutuphanesi _ogrenilenSemboller;

        /// <summary>Kullanıcının öğrettiği sembol varyantları (Data\Kutuphane\Semboller).</summary>
        public static SembolKutuphanesi OgrenilenSemboller =>
            _ogrenilenSemboller ?? (_ogrenilenSemboller = SembolKutuphanesi.Yukle(null));

        /// <summary>Yeni sembol öğretildikten sonra çağrılır; sonraki analizde yeniden yüklenir.</summary>
        public static void OgrenilenSembolleriYenile()
        {
            _ogrenilenSemboller = null;
        }

        /// <summary>
        /// Yüklenen fiyatları katalog kataloğuna işler: Excel Keşif/Hakediş tutarları dolar.
        /// PozNo eşleşmesi yapılır; eşleşmeyen kalem dokunulmaz (uydurma fiyat yok).
        /// </summary>
        public static int FiyatEnjekte(IEnumerable<PanelKalem> kalemler)
        {
            if (kalemler == null) return 0;

            var pozFiyat = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            var dnFiyat = new Dictionary<int, double>();
            foreach (var k in kalemler)
            {
                if (k == null || k.BirimFiyat <= 0) continue;
                if (!string.IsNullOrWhiteSpace(k.PozNo) && !pozFiyat.ContainsKey(k.PozNo))
                    pozFiyat[k.PozNo] = k.BirimFiyat;
                if (k.Dn.HasValue && k.Dn.Value > 0 && !dnFiyat.ContainsKey(k.Dn.Value))
                    dnFiyat[k.Dn.Value] = k.BirimFiyat;
            }

            int yazilan = 0;
            foreach (var m in LastKatalog)
            {
                if (m == null) continue;
                if (!string.IsNullOrWhiteSpace(m.PozNo) && pozFiyat.TryGetValue(m.PozNo, out var pf))
                {
                    m.BirimFiyat = pf;
                    yazilan++;
                }
                else if (m.Dn > 0 && dnFiyat.TryGetValue(m.Dn.Value, out var df))
                {
                    m.BirimFiyat = df;
                    yazilan++;
                }
            }

            return yazilan;
        }

        /// <summary>Katalog dosyasını yükler ve Excel tipine dönüştürür (yoksa boş).</summary>
        public static List<KatalogMalzeme> YukleKatalog(string katalogYolu)
        {
            var sonuc = new List<KatalogMalzeme>();
            if (string.IsNullOrEmpty(katalogYolu) || !System.IO.File.Exists(katalogYolu)) return sonuc;
            try
            {
                var ham = OcPozEslestir.KatalogYukle(katalogYolu);
                foreach (var m in ham)
                    sonuc.Add(new KatalogMalzeme
                    {
                        PozNo = m.PozNo, Ad = m.Ad, Kategori = m.Kategori, Birim = m.Birim,
                        BirimFiyat = m.BirimFiyat, Dn = m.Dn > 0 ? (int?)m.Dn : null,
                        OlcumTipi = m.OlcumTipi, BlokDesenleri = m.BlokDesenleri, LayerDesenleri = m.LayerDesenleri
                    });
            }
            catch { }
            return sonuc;
        }

        /// <summary>
        /// Panel kataloğu: seçili profilin elle yazılmış malzemeleri + dönüştürülmüş eski kütüphane.
        /// Profil önce gelir (desenleri elle yazılmış), kütüphane (Data\Kutuphane\kutuphane.json) tamamlar.
        /// </summary>
        public static List<MalzemeKatalog> KutuphaneKatalogu(TesisatTipi? tip)
        {
            var sonuc = new List<MalzemeKatalog>();

            if (tip.HasValue)
            {
                try
                {
                    var profil = Features.Oda.OdaPozKopru.TekProfilYukle(ProfilYolu(tip.Value));
                    if (profil != null && profil.Malzemeler != null)
                        foreach (var m in profil.Malzemeler)
                            sonuc.Add(PozMalzemesineCevir(m));
                }
                catch { }
            }

            try
            {
                string klasor = System.IO.Path.GetDirectoryName(KutuphaneYolu());
                if (System.IO.Directory.Exists(klasor))
                {
                    foreach (var dosya in System.IO.Directory.GetFiles(klasor, "*.json"))
                    {
                        sonuc.AddRange(OcPozEslestir.KatalogYukle(dosya));
                    }
                }
            }
            catch { }

            // Aynı poz/kod iki kez gelmesin (profil öncelikli).
            var gorulen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var tekil = new List<MalzemeKatalog>();
            foreach (var m in sonuc)
            {
                string anahtar = !string.IsNullOrWhiteSpace(m.PozNo)
                    ? m.PozNo
                    : (m.Ad ?? "") + "|" + m.Dn;
                if (gorulen.Add(anahtar)) tekil.Add(m);
            }
            return tekil;
        }

        /// <summary>Excel/tablo tipi katalog kalemi → poz eşleştirme malzemesi.</summary>
        private static MalzemeKatalog PozMalzemesineCevir(KatalogMalzeme m)
        {
            return new MalzemeKatalog
            {
                Kod = m.PozNo ?? "",
                Ad = m.Ad ?? "",
                Kategori = m.Kategori ?? "",
                OlcumTipi = m.OlcumTipi ?? "",
                Dn = m.Dn ?? 0,
                Birim = m.Birim ?? "",
                PozNo = m.PozNo ?? "",
                BirimFiyat = m.BirimFiyat,
                BlokDesenleri = m.BlokDesenleri ?? new List<string>(),
                LayerDesenleri = m.LayerDesenleri ?? new List<string>(),
                KatmanYeterli = m.KatmanYeterli,
                KatmanYeterliDesenleri = m.KatmanYeterliDesenleri ?? new List<string>()
            };
        }

        private static string KokKlasor =>
            System.IO.Path.GetDirectoryName(typeof(PanelMetrajMotorYeni).Assembly.Location);

        private static string ProfilYolu(TesisatTipi tip) =>
            System.IO.Path.Combine(KokKlasor, "Data", "Profiles", tip + ".json");

        private static string KutuphaneYolu() =>
            System.IO.Path.Combine(KokKlasor, "Data", "Kutuphane", "kutuphane.json");

        /// <summary>
        /// Kalem kategori/poz öneki: panelde seçilen disiplin (YANGIN, PPR, ISITMA...).
        /// Profil seçilmemişse "GEN" — hiçbir disiplin varsayılmaz.
        /// </summary>
        private static string DisiplinOnek
        {
            get
            {
                string onek = Features.Cad.CadKopru.AktifDisiplinOnek;
                return string.IsNullOrWhiteSpace(onek) ? "GEN" : onek;
            }
        }

        /// <summary>
        /// Ham kalemi panele çevirirken katalog varsa poz eşleştirmesi uygular.
        /// Eşleşme yoksa uydurma poz yazılmaz: Durum "yok" olur, kalemin kendi kodu korunur.
        /// </summary>
        private static PanelKalem PozEslesmeliKalem(MetrajKalemi k, List<MalzemeKatalog> katalog)
        {
            var pk = new PanelKalem
            {
                PozNo = k.PozNo ?? "", Tanim = k.Ad, Kategori = k.Kategori, Birim = k.Birim,
                Miktar = k.Miktar, Dn = k.Dn, Durum = "tam", Kaynak = k.OlcumTipi, Bmk = k.Bmk,
                // Blok adi/katman: sembol ogretme (sag tik) ve teshis icin tasinir.
                BlokAdi = k.Ad ?? "",
                Layer = k.Layer ?? "",
                // Ham deger + cizim birimi tasinir; tasinmazsa panel metre degerini "mm" etiketiyle gosteriyordu.
                MiktarHam = k.MiktarHam,
                BirimEtiket = string.IsNullOrEmpty(k.BirimEtiket) ? k.Birim : k.BirimEtiket
            };

            // Ogrenilmis sembol (kullanici ogrettiyse) katalogdan ONCE denenir: sekil imzasi
            // %85+ benziyorsa malzeme dogrudan uygulanir ve durum "tam (ogrenilmis)" olur.
            bool ogrenilmisUygulandi = false;
            try
            {
                string blokAdi = k.OlcumTipi == "nokta" || k.OlcumTipi == "fitting" ? (k.Ad ?? "") : "";
                if (!string.IsNullOrWhiteSpace(blokAdi) && BlokImzalari.TryGetValue(blokAdi, out SembolVaryant aday))
                {
                    var eslesen = OgrenilenSemboller.EnIyiEslesme(aday, out int benzerlik);
                    if (eslesen != null && benzerlik >= 85)
                    {
                        if (!string.IsNullOrWhiteSpace(eslesen.MalzemeKodu)) pk.PozNo = eslesen.MalzemeKodu;
                        if (!string.IsNullOrWhiteSpace(eslesen.MalzemeAdi)) pk.Tanim = eslesen.MalzemeAdi;
                        if (!string.IsNullOrWhiteSpace(eslesen.MalzemeBirim)) pk.Birim = eslesen.MalzemeBirim;
                        pk.Durum = "tam (öğrenilmiş " + benzerlik + "%)";
                        ogrenilmisUygulandi = true;
                    }
                }
            }
            catch { /* ogrenilmis eslesme hatasi analizi durdurmaz */ }

            if (katalog == null || katalog.Count == 0) return pk;

            if (ogrenilmisUygulandi)
            {
                // Fiyat icin katalogda ayni pozu ara; tanim/birim/durum ogrenilmis sembolden kalir.
                var fiyatli = katalog.FirstOrDefault(m =>
                    string.Equals(m.PozNo, pk.PozNo, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(m.Kod, pk.PozNo, StringComparison.OrdinalIgnoreCase));
                if (fiyatli != null) pk.BirimFiyat = fiyatli.BirimFiyat;
                return pk;
            }

            try
            {
                bool nokta = k.OlcumTipi == "nokta" || k.OlcumTipi == "fitting";
                var malzeme = OcPozEslestir.PozEslestirMalzeme(
                    nokta ? k.Ad : "", k.Layer, k.Dn, katalog, out EslesmeSonucu eslesme);

                if (malzeme != null && eslesme.Durum != "yok")
                {
                    if (!string.IsNullOrWhiteSpace(malzeme.PozNo)) pk.PozNo = malzeme.PozNo;
                    if (!string.IsNullOrWhiteSpace(malzeme.Ad)) pk.Tanim = malzeme.Ad;
                    if (!string.IsNullOrWhiteSpace(malzeme.Birim)) pk.Birim = malzeme.Birim;
                    pk.BirimFiyat = malzeme.BirimFiyat;
                    pk.Durum = eslesme.Durum;
                }
                else
                {
                    pk.Durum = "yok";
                }
            }
            catch { }

            return pk;
        }

        public static PanelMotorSonuc Calistir(Document belge, string katalogYolu)
        {
            var sonuc = new PanelMotorSonuc();
            if (belge == null) { sonuc.Hata = "Aktif AutoCAD belgesi yok."; return sonuc; }

            var sw = System.Diagnostics.Stopwatch.StartNew();
            double birim = BirimCarpani(belge);
            var snapshot = new OlcumSnapshot { KaynakDosya = belge.Name, CizimBirimi = BirimAdi(belge) };

            var segmentler = new List<Segment>();
            var dnListesi = new List<int>();
            var atlanan = new List<AtlananNesne>();

            try
            {
                using (DocumentLock kilit = belge.LockDocument())
                using (Transaction tr = belge.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    BlockTable bt = tr.GetObject(belge.Database.BlockTableId, OpenMode.ForRead) as BlockTable;
                    BlockTableRecord ms = tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead) as BlockTableRecord;

                    foreach (ObjectId id in ms)
                    {
                        Entity ent = tr.GetObject(id, OpenMode.ForRead, false) as Entity;
                        if (ent == null) continue;

                        if (ent is BlockReference br)
                        {
                            ObjectId blkId = br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord;
                            var rec = tr.GetObject(blkId, OpenMode.ForRead, false) as BlockTableRecord;
                            string ad = rec != null ? rec.Name : "";
                            snapshot.Nokta.Add(new BlokPoco
                            {
                                Handle = br.Handle.ToString(), Layer = ent.Layer, BlokAdi = ad,
                                Konum = new Point2D(br.Position.X, br.Position.Y)
                            });
                            sonuc.Okunan++;
                            continue;
                        }

                        Curve curve = ent as Curve;
                        if (curve != null)
                        {
                            var segs = SegmentlereBol(curve);
                            if (segs.Count == 0)
                            {
                                atlanan.Add(new AtlananNesne { Handle = ent.Handle.ToString(), EntityTipi = ent.GetType().Name, Layer = ent.Layer, Neden = "uzunluk okunamadı" });
                                sonuc.Atlanan++;
                                continue;
                            }
                            int dn = DnOku(ent.Layer);
                            foreach (var s in segs)
                            {
                                segmentler.Add(s);
                                dnListesi.Add(dn);
                                snapshot.Lineer.Add(new BoruPoco
                                {
                                    Handle = ent.Handle.ToString(), Layer = ent.Layer,
                                    Baslangic = s.Baslangic, Bitis = s.Bitis,
                                    UzunlukM = s.Uzunluk * birim, UzunlukHam = s.Uzunluk, Dn = dn > 0 ? (int?)dn : null
                                });
                            }
                            sonuc.Okunan++;
                            sonuc.ToplamUzunluk += segs.Sum(x => x.Uzunluk) * birim;
                            continue;
                        }

                        atlanan.Add(new AtlananNesne { Handle = ent.Handle.ToString(), EntityTipi = ent.GetType().Name, Layer = ent.Layer, Neden = "ölçülemez tür" });
                        sonuc.Atlanan++;
                    }
                    tr.Commit();
                }
                snapshot.Atlananlar = atlanan;
                snapshot.CikarmaSuresiMs = (int)sw.ElapsedMilliseconds;

                LastSnapshot = snapshot;
                return Zincir(snapshot, segmentler, dnListesi, katalogYolu, sw, sonuc);
            }
            catch (Exception ex)
            {
                sonuc.Hata = ex.Message;
                return sonuc;
            }
        }

        /// <summary>
        /// Hızlı temel analiz: eğri parçalama ve kesişim yapmadan doğrudan uzunluk/blok sayısı okur.
        /// Büyük çizimlerde UI donmasını önler.
        /// </summary>
        public static PanelMotorSonuc CalistirBasit(
            Document belge,
            string katalogYolu,
            IEnumerable<ObjectId> seciliIdler = null,
            string katmanFiltresi = null,
            bool katmanAktif = false,
            string blokFiltresi = null,
            bool blokAktif = false,
            List<MalzemeKatalog> katalog = null,
            TesisatTipi? profil = null)
        {
            var sonuc = new PanelMotorSonuc();
            if (belge == null) { sonuc.Hata = "Aktif AutoCAD belgesi yok."; return sonuc; }

            var sw = System.Diagnostics.Stopwatch.StartNew();
            double birim = BirimCarpani(belge);
            var snapshot = new OlcumSnapshot { KaynakDosya = belge.Name, CizimBirimi = BirimAdi(belge) };
            // Her analizde blok imza onbellegi tazelenir (blok tanimi degismis olabilir).
            BlokImzalari.Clear();
            var metinler = new List<MetinPoco>();
            // Blok tanımı sabit nitelikleri blok adına göre bir kez okunur.
            var sabitNitelikOnbellek = new Dictionary<string, List<(Point3d Konum, string Metin)>>();
            var atlanan = new List<AtlananNesne>();
            // Aynı blok adı + aynı konum = üst üste çizilmiş kopya → tek sayılır.
            var gorulenBlokKonumlari = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int blokTekrari = 0;
            // Profil filtresinin elediği bloklar + boru katmanı istatistiği (teşhis).
            var elenenKatmanlar = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var uymayanKatmanlar = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int profilElenen = 0, profilUymayan = 0, katmanElendi = 0, xrefSayisi = 0, blokSayisi = 0, egriSayisi = 0, egriOksuz = 0, etiketBlok = 0;
            var sonEgriTipleri = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            // --- Profil katman kuralı uygula ---
            string[] aktifKatmanDesenleri = null;
            string katmanEklemeUyarisi = "";
            if (profil.HasValue)
            {
                aktifKatmanDesenleri = ProfilKatmanKurali.Getir(profil.Value);
                if (aktifKatmanDesenleri != null && aktifKatmanDesenleri.Length > 0)
                {
                    // Kuralı katman filtresine uygula: sadece bu desenlere uyanlar kabul.
                    // Motorun içindeki KatmanFiltresiGecer bunu zaten yapıyor;
                    // burada önfiltre uygulayarak "elendi" raporu çikarabiliriz.
                    katmanEklemeUyarisi = $"Profil {profil.Value}: sadece şu katmanlar ölçülür: {string.Join(", ", aktifKatmanDesenleri)}";
                }
                else
                {
                    katmanEklemeUyarisi = $"Profil {profil.Value}: katman kuralı uygulanamadı.";
                }
            }
            // ------------------------------------------------

            try
            {
                using (DocumentLock kilit = belge.LockDocument())
                using (Transaction tr = belge.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    BlockTable bt = tr.GetObject(belge.Database.BlockTableId, OpenMode.ForRead) as BlockTable;
                    BlockTableRecord ms = tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead) as BlockTableRecord;

                    var idSet = seciliIdler != null ? new HashSet<ObjectId>(seciliIdler) : null;
                    IEnumerable<ObjectId> islenecekIdler = idSet != null && idSet.Count > 0 ? idSet : ms.Cast<ObjectId>();
                    if (idSet == null || idSet.Count == 0)
                    {
                        // Seçim yoksa tüm ModelSpace taranır — BOM/metraj ekranda görünenden fazla sayabilir.
                        string uyari = "UYARI: seçim boş — tüm çizim (ModelSpace) taranıyor; ekranda görünenden fazla blok sayılabilir.";
                        sonuc.Uyarilar.Add(uyari);
                        snapshot.Uyarilar.Add(uyari);
                    }

                    // DN / B.M.K yazıları SADECE SEÇİM alanından toplanır:
                    // kullanıcı DN/B.M.K yazılarını da seçer; tüm model taranmaz (hızlı).
                    MetinleriTopla(islenecekIdler, tr, belge.Database, metinler, sabitNitelikOnbellek);

                    // Teshis: AutoCAD'in verdigi secimi oldugu gibi kaydet (filtre oncesi).
                    SonSecimDokumu = new List<string>();
                    if (idSet != null && idSet.Count > 0)
                        sonuc.Uyarilar.Add($"Secim dokumu: AutoCAD'den {idSet.Count} nesne geldi.");

                    foreach (ObjectId id in islenecekIdler)
                    {
                        Entity ent = tr.GetObject(id, OpenMode.ForRead, false) as Entity;
                        if (ent == null) continue;
                        sonuc.Okunan++;
                        if (SonSecimDokumu.Count < 300)
                            SonSecimDokumu.Add(ent.Handle + " | " + ent.GetType().Name + " | " + (ent.Layer ?? "-"));

                        // 1) Panel katman filtresi (UI) — kullanıcı bilerek açtıysa kesin eleme.
                        bool katmanGecti = !katmanAktif || KatmanFiltresiGecer(ent.Layer, katmanFiltresi);

                        // 2) Profil kuralı YALNIZCA bloklara (ekipman) uygulanır.
                        //    Boru/kanal = eğri: kullanıcının seçtiği geometri profille veto edilmez,
                        //    yoksa "boru hiç çıkmıyor" durumu doğuyor (BORU/PIPE/0 katmanları eleniyordu).
                        bool profilGecti = !(profil.HasValue && aktifKatmanDesenleri != null
                                             && aktifKatmanDesenleri.Length > 0
                                             && !WildcardEslesListe(aktifKatmanDesenleri, ent.Layer));

                        bool egriMi = ent is Curve;

                        if (!egriMi)
                        {
                            if (!katmanGecti)
                            {
                                katmanElendi++;
                                sonuc.Atlanan++;
                                AtlananEkle(atlanan, ent, "panel katman filtresi eledi");
                                continue;
                            }
                            if (!profilGecti)
                            {
                                profilElenen++;
                                string elenenKatman = string.IsNullOrEmpty(ent.Layer) ? "(katmansiz)" : ent.Layer;
                                int elenenAdet;
                                elenenKatmanlar.TryGetValue(elenenKatman, out elenenAdet);
                                elenenKatmanlar[elenenKatman] = elenenAdet + 1;
                                sonuc.Atlanan++;
                                AtlananEkle(atlanan, ent, "profil katman kuralı eledi (ekipman bloğu)");
                                continue;
                            }
                        }
                        else
                        {
                            if (!katmanGecti)
                            {
                                katmanElendi++;
                                sonuc.Atlanan++;
                                AtlananEkle(atlanan, ent, "panel katman filtresi eledi (eğri)");
                                continue;
                            }
                            if (!profilGecti)
                            {
                                // Bilgi amaçlı: boru yine ölçülür.
                                profilUymayan++;
                                string uymayanKatman = string.IsNullOrEmpty(ent.Layer) ? "(katmansiz)" : ent.Layer;
                                int uymayanAdet;
                                uymayanKatmanlar.TryGetValue(uymayanKatman, out uymayanAdet);
                                uymayanKatmanlar[uymayanKatman] = uymayanAdet + 1;
                            }
                        }

                        if (ent is BlockReference br)
                        {
                            ObjectId blkId = br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord;
                            var rec = tr.GetObject(blkId, OpenMode.ForRead, false) as BlockTableRecord;
                            string ad = rec != null ? rec.Name : "";
                            if (blokAktif && !BlokFiltresiGecer(ad, blokFiltresi))
                                continue;

                            // Dış referans (xref): içeriği taranmıyor — ekipman sayılmaz, raporlanır.
                            if (rec != null && rec.IsFromExternalReference)
                            {
                                xrefSayisi++;
                                atlanan.Add(new AtlananNesne { Handle = ent.Handle.ToString(), EntityTipi = "Xref", Layer = ent.Layer, Neden = "dış referans (xref) içeriği ölçülmedi: " + ad });
                                sonuc.Atlanan++;
                                continue;
                            }

                            // Görünmeyen katman (kapalı/dondurulmuş): ekranda gözükmez, sayılmaz.
                            if (KatmanGorunurDegil(tr, belge.Database, ent.Layer))
                            {
                                atlanan.Add(new AtlananNesne { Handle = ent.Handle.ToString(), EntityTipi = "BlockReference", Layer = ent.Layer, Neden = "katman kapalı veya dondurulmuş — görünmüyor" });
                                sonuc.Atlanan++;
                                continue;
                            }

                            // Aynı ad + aynı konum: üst üste çizilmiş kopya — bir kez say.
                            // Etiket/olcu blogu (or. SPRKL100: CAP/BOY nitelikli cap-boy yazisi):
                            // malzeme degildir, sprink/vana sayilmaz. Nitelikleri DN kaynagi olarak kalir.
                            if (EtiketKatmani(ent.Layer))
                            {
                                etiketBlok++;
                                atlanan.Add(new AtlananNesne { Handle = ent.Handle.ToString(), EntityTipi = "BlockReference", Layer = ent.Layer, Neden = "etiket/olcu blogu - ekipman sayilmadi: " + ad, Onem = "bilgi" });
                                sonuc.Atlanan++;
                                continue;
                            }

                            string konumAnahtar = ad + "@" + Math.Round(br.Position.X, 3) + "," + Math.Round(br.Position.Y, 3);
                            if (!gorulenBlokKonumlari.Add(konumAnahtar))
                            {
                                blokTekrari++;
                                atlanan.Add(new AtlananNesne { Handle = ent.Handle.ToString(), EntityTipi = "BlockReference", Layer = ent.Layer, Neden = "aynı blok aynı konumda çok kez çizilmiş — tek sayıldı: " + ad });
                                sonuc.Atlanan++;
                                continue;
                            }

                            // (ATTRIB metinleri MetinleriTopla ile tüm modelden toplandı)

                            // (sabit nitelikler de MetinleriTopla ile toplandı)

                            // Sembol öğrenme: blok tanımının şekil imzasını bir kez çıkar.
                            // (Aynı blok adı birden çok referansta geçse de tanım tekildir.)
                            if (!string.IsNullOrWhiteSpace(ad) && !BlokImzalari.ContainsKey(ad))
                            {
                                try
                                {
                                    var imza = SembolYakalayici.ImzaOlustur(rec, tr, ent.Layer, belge.Name, out _);
                                    if (imza != null) BlokImzalari[ad] = imza;
                                }
                                catch { /* imza çıkarılamazsa analiz durmaz */ }
                            }

                            snapshot.Nokta.Add(new BlokPoco
                            {
                                Handle = br.Handle.ToString(), Layer = ent.Layer, BlokAdi = ad,
                                Konum = new Point2D(br.Position.X, br.Position.Y)
                            });
                            blokSayisi++;
                            continue;
                        }

                        if (ent is DBText)
                        {
                            sonuc.Atlanan++;
                            continue;
                        }

                        if (ent is MText)
                        {
                            sonuc.Atlanan++;
                            continue;
                        }

                        Curve curve = ent as Curve;
                        if (curve != null)
                        {
                            egriSayisi++;
                            string egriTipi = ent.GetType().Name;
                            int tipAdet;
                            sonEgriTipleri.TryGetValue(egriTipi, out tipAdet);
                            sonEgriTipleri[egriTipi] = tipAdet + 1;
                            var parcalar = EgriSegmentleri(curve, ent.Handle.ToString(), ent.Layer, birim, DnOku(ent.Layer));
                            if (parcalar.Count == 0)
                            {
                                // Ölçülemeyen eğri (desteklenmeyen tip / sıfır uzunluk) — sessizce yutma.
                                egriOksuz++;
                                sonuc.Atlanan++;
                                AtlananEkle(atlanan, ent, "eğri bölünemedi: " + ent.GetType().Name);
                            }
                            else
                            {
                                snapshot.Lineer.AddRange(parcalar);
                                sonuc.ToplamUzunluk += parcalar.Sum(x => x.UzunlukM);
                            }
                            continue;
                        }

                        sonuc.Atlanan++;
                        AtlananEkle(atlanan, ent, "desteklenmeyen nesne tipi");
                    }
                    tr.Commit();
                }

                // --- Teşhis: hangi filtre neyi eledi, borular neden yok ---
                if (profilUymayan > 0)
                {
                    string uymayanOzet = string.Join(", ", uymayanKatmanlar
                        .OrderByDescending(k => k.Value).Take(6)
                        .Select(k => k.Key + " (" + k.Value + ")"));
                    sonuc.Uyarilar.Add($"Profil ({profil}) desenine uymayan {profilUymayan} boru nesnesi yine de ölçüldü. " +
                                       $"Katmanlar: {uymayanOzet}. Profil kuralı artık sadece ekipman bloklarına uygulanıyor.");
                }
                if (profilElenen > 0)
                {
                    string elenenOzet = string.Join(", ", elenenKatmanlar
                        .OrderByDescending(k => k.Value).Take(6)
                        .Select(k => k.Key + " (" + k.Value + ")"));
                    sonuc.Uyarilar.Add($"Profil filtresi {profilElenen} ekipman bloğunu eledi. Katmanlar: {elenenOzet}");
                }
                if (katmanElendi > 0)
                    sonuc.Uyarilar.Add($"Panel katman filtresi {katmanElendi} nesneyi eledi.");
                if (xrefSayisi > 0)
                    sonuc.Uyarilar.Add($"{xrefSayisi} dış referans (xref) bulundu — içindeki çizim ölçülmedi; borular xref içindeyse 'Xref Bind' yapıp tekrar deneyin.");
                sonuc.Uyarilar.Add($"Teşhis: blok {blokSayisi} | xref {xrefSayisi} | eğri {egriSayisi} " +
                                   $"(ölçülen {egriSayisi - egriOksuz}, ölçülemeyen {egriOksuz}) | lineer bölüm {snapshot.Lineer.Count}");

                // DN / B.M.K yazıları SEÇİMLE geldiği için (kullanıcı yazıyı borunun
                // yanına seçer) atama sınırsız yarıçapla EN YAKIN boruya yapılır;
                // birim/tolerans bug'ı (cm->1) artık sonucu bozmaz.
                // mevcutDnEzersiz: katman adından gelen tek çap, yazıdaki gerçek çapları
                // ezmesin (ör. katman "...DN32" ama hat üstünde 1 1/2" / 1 1/4" / 1").
                double etiketTolerans = double.MaxValue;
                int dnAtanan = 0;
                try
                {
                    var dnSonuc = OcDnCikar.DnAta(snapshot.Lineer, metinler, etiketTolerans, true);
                    snapshot.Lineer = dnSonuc.Borular;
                    dnAtanan = dnSonuc.AtananSayisi;
                    if (dnSonuc.AtananSayisi > 0)
                        sonuc.Uyarilar.Add($"{dnSonuc.AtananSayisi} bölüme metinden DN atandı.");
                    else
                        sonuc.Uyarilar.Add("DN atandı: 0 (yazı var ama boruya düşmedi).");
                }
                catch (Exception ex)
                {
                    sonuc.Uyarilar.Add("DN atama atlandı: " + HataOzeti(ex));
                }

                try
                {
                    var supheli = OcDnCikar.SupheliMetinler(metinler);
                    if (supheli.Count > 0)
                        sonuc.Uyarilar.Add("Okunamayan ölçü yazıları: " + string.Join(" | ", supheli));
                }
                catch { /* teşhis amaçlı; metrajı engellemez */ }

                try
                {
                    var bmkSonuc = OcDnCikar.BmkAta(snapshot.Lineer, metinler, etiketTolerans);
                    snapshot.Lineer = bmkSonuc.Borular;
                    if (bmkSonuc.AtananSayisi > 0)
                        sonuc.Uyarilar.Add($"{bmkSonuc.AtananSayisi} bölüme B.M.K atandı.");
                }
                catch (Exception ex)
                {
                    sonuc.Uyarilar.Add("B.M.K atama atlandı: " + HataOzeti(ex));
                }

                // Teşhis: kaç yazı toplandı, kaçı DN / B.M.K adayı, kaç boru, kaçına atandı.
                try
                {
                    int dnAday = 0, bmkAday = 0;
                    foreach (var m in metinler)
                    {
                        if (OcDnCikar.MetindenDn(m.Metin).HasValue) dnAday++;
                        if (!string.IsNullOrEmpty(OcDnCikar.MetindenBmk(m.Metin))) bmkAday++;
                    }
                    int boruSayisi = snapshot.Lineer.Count(b => b.UzunlukM > 1e-9);
                    sonuc.Uyarilar.Add($"Metin: {metinler.Count} | DN adayı: {dnAday} | B.M.K adayı: {bmkAday} | boru: {boruSayisi} | DN atanan: {dnAtanan} | birim: {birim} | atama: en yakın boru");
                }
                catch { }

                try
                {
                    snapshot.Lineer = CiftBoruTemizle(snapshot.Lineer, aktifKatmanDesenleri);
                }
                catch (Exception ex)
                {
                    sonuc.Uyarilar.Add("Çift boru temizliği atlandı: " + HataOzeti(ex));
                }

                try
                {
                    var kalemler = new List<MetrajKalemi>();

                    foreach (var g in snapshot.Lineer.GroupBy(b => (IsKanalLayer(b.Layer), b.Dn ?? 0, b.Bmk ?? "", b.Layer)))
                    {
                        bool kanal = g.Key.Item1;
                        int dn = g.Key.Item2;
                        string bmk = g.Key.Item3;
                        double toplam = g.Sum(b => b.UzunlukM);
                        double toplamHam = g.Sum(b => b.UzunlukHam > 0 ? b.UzunlukHam : b.UzunlukM);
                        var kalem = new MetrajKalemi(
                            kanal ? DisiplinOnek + ".KANAL" : DisiplinOnek + ".BORU",
                            dn > 0 ? (kanal ? "Kanal DN" : "Boru DN") + dn : (kanal ? "Kanal (DN tanimsiz)" : "Boru (DN tanimsiz)"),
                            kanal ? "Kanal" : "Boru",
                            Math.Round(toplam, 2), "m", dn > 0 ? (int?)dn : null,
                            g.Key.Item4, "", null, "lineer");
                        kalem.Bmk = bmk;
                        // Ham deger (cizim biriminde) + proje birimi: panel/Excel bunu gosterir,
                        // maliyet yollari metre (Miktar) ile calismaya devam eder.
                        kalem.MiktarHam = Math.Round(toplamHam, 3);
                        kalem.BirimEtiket = string.IsNullOrWhiteSpace(snapshot.CizimBirimi) ? "m" : snapshot.CizimBirimi;
                        kalemler.Add(kalem);
                    }

                    foreach (var g in snapshot.Nokta.Where(b => IsVanaBlok(b.BlokAdi)).GroupBy(b => b.BlokAdi))
                    {
                        kalemler.Add(new MetrajKalemi(
                            DisiplinOnek + ".VANA", string.IsNullOrEmpty(g.Key) ? "Vana" : g.Key, "Vana",
                            g.Count(), "adet", null, g.First().Layer, "", null, "nokta"));
                    }

                    foreach (var g in snapshot.Nokta.Where(b => !IsVanaBlok(b.BlokAdi)).GroupBy(b => b.BlokAdi))
                    {
                        kalemler.Add(new MetrajKalemi(
                            DisiplinOnek + ".BLOK", string.IsNullOrEmpty(g.Key) ? "Blok" : g.Key, "Ekipman",
                            g.Count(), "adet", null, g.First().Layer, "", null, "nokta"));
                    }

                    sonuc.Kalemler = kalemler.Select(k => PozEslesmeliKalem(k, katalog)).ToList();

                    foreach (var g in sonuc.Kalemler.GroupBy(k => k.Kategori))
                        sonuc.Ozet.Add(new PanelOzet { Kategori = g.Key, ToplamMiktar = g.Sum(k => k.Miktar) });
                }
                catch (Exception ex)
                {
                    sonuc.Uyarilar.Add("Kalem üretimi hatası: " + HataOzeti(ex));
                }

                snapshot.Metinler = metinler;
                snapshot.Atlananlar = atlanan;

                // --- Teşhis verisi: buton "Teşhis Kopyala" bunu panoya yazar ---
                SonEgriTipleri = sonEgriTipleri;
                SonKatmanDnOzeti = snapshot.Lineer
                    .GroupBy(b => string.IsNullOrEmpty(b.Layer) ? "(katmansiz)" : b.Layer)
                    .Select(g =>
                    {
                        int dnKat = DnOku(g.Key);
                        return g.Key + " | segment " + g.Count() + " | "
                               + g.Sum(x => x.UzunlukM).ToString("0.###", CultureInfo.InvariantCulture) + " m | katman DN: "
                               + (dnKat > 0 ? dnKat.ToString(CultureInfo.InvariantCulture) : "-");
                    })
                    .ToList();
                try { SonSupheliMetinler = OcDnCikar.SupheliMetinler(metinler, 12); }
                catch { SonSupheliMetinler = new List<string>(); }
                if (blokTekrari > 0)
                    sonuc.Uyarilar.Add(blokTekrari + " blok aynı konumda birden çok kez çizilmiş — tek sayıldı (üst üste kopya).");
                snapshot.CikarmaSuresiMs = (int)sw.ElapsedMilliseconds;
                if (etiketBlok > 0)
                    sonuc.Uyarilar.Add(etiketBlok + " etiket/olcu blogu ekipman sayilmadi (or. SPRKL100 cap-boy yazisi).");
                LastSnapshot = snapshot;
                LastKatalog = katalog == null ? new List<KatalogMalzeme>() : katalog.Select(m => new KatalogMalzeme
                {
                    PozNo = m.PozNo, Ad = m.Ad, Kategori = m.Kategori, Birim = m.Birim,
                    BirimFiyat = m.BirimFiyat, Dn = m.Dn > 0 ? (int?)m.Dn : null,
                    OlcumTipi = m.OlcumTipi, BlokDesenleri = m.BlokDesenleri, LayerDesenleri = m.LayerDesenleri,
                    KatmanYeterli = m.KatmanYeterli, KatmanYeterliDesenleri = m.KatmanYeterliDesenleri
                }).ToList();
                sonuc.SureMs = sw.ElapsedMilliseconds;
                sonuc.Uyarilar.Add("Basit mod: kesişim/fitting hesaplanmadı.");
                return sonuc;
            }
            catch (Exception ex)
            {
                // Kesilen analiz sessiz kalmasın: kısa özet + tam yığın uyarı olarak saklanır.
                sonuc.Hata = HataOzeti(ex);
                sonuc.Uyarilar.Add("Analiz kesildi: " + ex);
                return sonuc;
            }
        }

        /// <summary>
        /// OdaOku (headless) snapshot'ından metraj üretir.
        /// Parça geometrisi (BoruPoco.Baslangic/Bitis) yoksa yalnızca uzunluk toplamı çıkar;
        /// kesişim/düğüm/fitting/ek yeri anlamsız olur ve bunu uyarı olarak bildirir.
        /// </summary>
        public static PanelMotorSonuc CalistirSnapshot(OlcumSnapshot snapshot, string katalogYolu = null)        {
            if (snapshot == null) return new PanelMotorSonuc { Hata = "snapshot yok." };

            var segmentler = new List<Segment>(snapshot.Lineer.Count);
            var dnListesi = new List<int>(snapshot.Lineer.Count);

            foreach (var b in snapshot.Lineer)
            {
                segmentler.Add(new Segment(b.Baslangic, b.Bitis));
                dnListesi.Add(b.Dn.HasValue ? b.Dn.Value : 0);
            }

            LastSnapshot = snapshot;
            var sonuc = Zincir(snapshot, segmentler, dnListesi, katalogYolu,
                System.Diagnostics.Stopwatch.StartNew(), null);

            sonuc.Okunan = snapshot.Lineer.Count + snapshot.Nokta.Count;
            sonuc.Atlanan = snapshot.Atlananlar.Count;
            sonuc.ToplamUzunluk = snapshot.Lineer.Sum(x => x.UzunlukM);

            // Köprü uyarıları (DN tanımsız, uçsuz eğri, xref ...) zincir uyarılarının önüne gelir.
            if (snapshot.Uyarilar != null && snapshot.Uyarilar.Count > 0)
                sonuc.Uyarilar.InsertRange(0, snapshot.Uyarilar);

            if (snapshot.Lineer.Count > 0 && segmentler.All(s => s.Uzunluk <= 1e-9))
                sonuc.Uyarilar.Add("Geometri yok: tüm segmentler sıfır uzunlukta (uç nokta verisi eksik).");

            return sonuc;
        }

        /// <summary>
        /// Snapshot tabanlı zincir: kesişim -> düğüm -> fitting -> ek yeri -> metraj kalemleri.
        /// AutoCAD'den bağımsızdır; hem AutoCAD içi hem OdaOku (headless) yolu buradan geçer.
        /// </summary>
        public static PanelMotorSonuc Zincir(
            OlcumSnapshot snapshot,
            List<Segment> segmentler,
            List<int> dnListesi,
            string katalogYolu,
            System.Diagnostics.Stopwatch sw,
            PanelMotorSonuc sonuc = null)
        {
            if (snapshot == null) return new PanelMotorSonuc { Hata = "snapshot yok." };
            if (sonuc == null) sonuc = new PanelMotorSonuc();
            if (segmentler == null) segmentler = new List<Segment>();
            if (dnListesi == null) dnListesi = new List<int>();

            try
            {
                LastKatalog = YukleKatalog(katalogYolu);

                // Python _dn_hatlari: ayni koordinatli cift segmentleri DN ile birlikte tekleştir.
                var ciftler = new List<(Segment Seg, int Dn)>();
                for (int i = 0; i < segmentler.Count; i++)
                    ciftler.Add((segmentler[i], i < dnListesi.Count ? dnListesi[i] : 0));

                var benzersizCiftler = new List<(Segment Seg, int Dn)>();
                foreach (var cift in ciftler)
                {
                    bool mevcut = false;
                    foreach (var b in benzersizCiftler)
                    {
                        if ((cift.Seg.Baslangic.Distance(b.Seg.Baslangic) < 0.001 &&
                             cift.Seg.Bitis.Distance(b.Seg.Bitis) < 0.001) ||
                            (cift.Seg.Baslangic.Distance(b.Seg.Bitis) < 0.001 &&
                             cift.Seg.Bitis.Distance(b.Seg.Baslangic) < 0.001))
                        {
                            mevcut = true;
                            break;
                        }
                    }
                    if (!mevcut) benzersizCiftler.Add(cift);
                }
                segmentler = benzersizCiftler.Select(x => x.Seg).ToList();
                dnListesi = benzersizCiftler.Select(x => x.Dn).ToList();
                snapshot.Lineer = CiftBoruTemizle(snapshot.Lineer);

                // --- Zincir: kesişim -> bölme/düğümleme -> düğüm açıları ---
                List<Segment> islenen = segmentler;
                try
                {
                    double hucre = HucreBoyutu(snapshot, segmentler);
                    var kesisimler = OcGeometri.UniformGridKesisim(segmentler, hucre);
                    var bolunmus = OcGeometri.DugumKur(segmentler, kesisimler);
                    if (bolunmus != null && bolunmus.Count > 0) islenen = bolunmus;
                }
                catch { islenen = segmentler; }

                // --- Fitting dağılımı (bilgi amaçlı) ---
                int dirsek = 0, te = 0, duz = 0;
                try
                {
                    var dugumler = DugumKurma.DugumKur(islenen);
                    var kurallar = new Dictionary<string, object>();
                    foreach (var d in dugumler)
                    {
                        foreach (var k in FittingMotoru.FittingKarari(d, kurallar))
                        {
                            if (k.Tur == "DIRSEK") dirsek++;
                            else if (k.Tur == "TE" || k.Tur == "MEKANIK_TE") te++;
                            else if (k.Tur == "DUZ_HAT") duz++;
                        }
                    }
                    sonuc.Uyarilar.Add("Fitting: DIRSEK=" + dirsek + " TE=" + te + " DUZ_HAT=" + duz);
                }
                catch (Exception fx) { sonuc.Uyarilar.Add("Fitting atlandı: " + fx.Message); }

                // --- Ek yeri + manşon (bilgi amaçlı) ---
                int toplamManSon = 0;
                try
                {
                    var hatlar = EkYeriMotoru.HatlaraGrupla(segmentler, dnListesi);
                    var ek = EkYeriMotoru.EkYeriHesapla(hatlar);
                    toplamManSon = ek.ToplamManSon;
                    sonuc.Uyarilar.Add("Ek yeri: " + ek.ToplamEkYeri + " adet, manşon: " + ek.ToplamManSon + " adet (" + ek.HatSayisi + " hat)");
                }
                catch (Exception ex) { sonuc.Uyarilar.Add("Ek yeri atlandı: " + ex.Message); }

                // --- Metraj kalemleri: kanal/boru (DN bazlı) + vana (çap eşleme) + ekipman + manşon ---
                var kalemler = new List<MetrajKalemi>();

                // Boru vs Kanal ayrımı (katman adına göre)
                foreach (var g in snapshot.Lineer.GroupBy(l => IsKanalLayer(l.Layer) ? "Kanal" : "Boru"))
                {
                    bool kanal = g.Key == "Kanal";
                    foreach (var byDn in g.GroupBy(l => l.Dn ?? 0))
                    {
                        double toplam = byDn.Sum(l => l.UzunlukM);
                        double toplamHam = byDn.Sum(l => l.UzunlukHam > 0 ? l.UzunlukHam : l.UzunlukM);
                        int dn = byDn.Key;
                        var kalem = new MetrajKalemi(
                            kanal ? DisiplinOnek + ".KANAL" : DisiplinOnek + ".BORU",
                            dn > 0 ? (kanal ? "Kanal DN" : "Boru DN") + dn : (kanal ? "Kanal (DN tanimsiz)" : "Boru (DN tanimsiz)"),
                            g.Key, Math.Round(toplam, 2), "m", dn > 0 ? (int?)dn : null,
                            kanal ? "kanal" : "boru", "", null, "lineer");
                        kalem.MiktarHam = Math.Round(toplamHam, 3);
                        kalem.BirimEtiket = string.IsNullOrWhiteSpace(snapshot.CizimBirimi) ? "m" : snapshot.CizimBirimi;
                        kalemler.Add(kalem);
                    }
                }

                // Vana blokları: en yakın borudan DN ata
                foreach (var g in snapshot.Nokta.Where(b => IsVanaBlok(b.BlokAdi)).GroupBy(b => b.BlokAdi))
                {
                    int dn = VanaDnAta(g.First(), snapshot.Lineer);
                    kalemler.Add(new MetrajKalemi(
                        DisiplinOnek + ".VANA", string.IsNullOrEmpty(g.Key) ? "Vana" : g.Key, "Vana",
                        g.Count(), "adet", dn > 0 ? (int?)dn : null, g.First().Layer, "", null, "nokta"));
                }

                // Diğer ekipman blokları (vana dışı)
                foreach (var g in snapshot.Nokta.Where(b => !IsVanaBlok(b.BlokAdi)).GroupBy(b => b.BlokAdi))
                {
                    kalemler.Add(new MetrajKalemi(
                        DisiplinOnek + ".BLOK", string.IsNullOrEmpty(g.Key) ? "Blok" : g.Key, "Ekipman",
                        g.Count(), "adet", null, g.First().Layer, "", null, "nokta"));
                }

                // Manşon (toplu)
                if (toplamManSon > 0)
                    kalemler.Add(new MetrajKalemi(
                        DisiplinOnek + ".MANSON", "Manşon", "Bağlantı", toplamManSon, "adet", null, "fitting", "", null, "fitting"));

                sonuc.Kalemler = kalemler.Select(k => new PanelKalem
                {
                    PozNo = k.PozNo ?? "", Tanim = k.Ad, Kategori = k.Kategori, Birim = k.Birim,
                    Miktar = k.Miktar, Dn = k.Dn, Durum = "tam", Kaynak = k.OlcumTipi, Bmk = k.Bmk,
                    BlokAdi = k.Ad ?? "", Layer = k.Layer ?? "",
                    MiktarHam = k.MiktarHam > 0 ? k.MiktarHam : k.Miktar,
                    BirimEtiket = string.IsNullOrEmpty(k.BirimEtiket) ? k.Birim : k.BirimEtiket
                }).ToList();

                foreach (var g in sonuc.Kalemler.GroupBy(k => k.Kategori))
                    sonuc.Ozet.Add(new PanelOzet { Kategori = g.Key, ToplamMiktar = g.Sum(k => k.Miktar) });

                sonuc.SureMs = sw.ElapsedMilliseconds;
                return sonuc;
            }
            catch (Exception ex)
            {
                sonuc.Hata = ex.Message;
                return sonuc;
            }
        }

        /// <summary>
        /// Curve'ü Python DxfAdapter kurallarına sadık olarak segmentlere böler.
        /// LINE: 1 segment; POLYLINE: her köşe arası 1 segment;
        /// ARC: 4-32 kiriş; CIRCLE: 16 kiriş; diğerleri: uç noktalar arası 1 segment.
        /// </summary>
        private static List<Segment> SegmentlereBol(Curve curve)
        {
            var segs = new List<Segment>();
            try
            {
                if (curve is Line line)
                {
                    segs.Add(new Segment(
                        new Point2D(line.StartPoint.X, line.StartPoint.Y),
                        new Point2D(line.EndPoint.X, line.EndPoint.Y)));
                    return segs;
                }

                if (curve is Polyline poly)
                {
                    for (int i = 0; i < poly.NumberOfVertices - 1; i++)
                    {
                        Point3d p1 = poly.GetPoint3dAt(i);
                        Point3d p2 = poly.GetPoint3dAt(i + 1);
                        segs.Add(new Segment(new Point2D(p1.X, p1.Y), new Point2D(p2.X, p2.Y)));
                    }
                    if (poly.Closed && poly.NumberOfVertices > 2)
                    {
                        Point3d p1 = poly.GetPoint3dAt(poly.NumberOfVertices - 1);
                        Point3d p2 = poly.GetPoint3dAt(0);
                        segs.Add(new Segment(new Point2D(p1.X, p1.Y), new Point2D(p2.X, p2.Y)));
                    }
                    return segs;
                }

                // 3B / eski tip polilyenler (POLYLINE2D, POLYLINE3D) — eskiden sessizce atlanıyordu.
                if (curve is Polyline2d p2d)
                {
                    var pts = new List<Point3d>();
                    foreach (ObjectId vid in p2d)
                    {
                        var v = vid.GetObject(OpenMode.ForRead) as Vertex2d;
                        if (v != null) pts.Add(v.Position);
                    }
                    NoktalardanSegment(segs, pts, p2d.Closed);
                    return segs;
                }

                if (curve is Polyline3d p3d)
                {
                    var pts = new List<Point3d>();
                    foreach (ObjectId vid in p3d)
                    {
                        var v = vid.GetObject(OpenMode.ForRead) as PolylineVertex3d;
                        if (v != null) pts.Add(v.Position);
                    }
                    NoktalardanSegment(segs, pts, p3d.Closed);
                    return segs;
                }

                if (curve is Arc arc)
                {
                    double span = (arc.EndAngle - arc.StartAngle) % (2.0 * Math.PI);
                    if (span <= 1e-9) span = 2.0 * Math.PI;
                    double yayUzunluk = arc.Radius * span;
                    int n = Math.Max(4, Math.Min(32, (int)Math.Round(yayUzunluk / 0.3)));
                    if (n <= 0) n = 8;
                    for (int i = 0; i < n; i++)
                    {
                        double t1 = arc.StartAngle + span * i / n;
                        double t2 = arc.StartAngle + span * (i + 1) / n;
                        Point3d p1 = arc.Center + new Vector3d(Math.Cos(t1) * arc.Radius, Math.Sin(t1) * arc.Radius, 0);
                        Point3d p2 = arc.Center + new Vector3d(Math.Cos(t2) * arc.Radius, Math.Sin(t2) * arc.Radius, 0);
                        segs.Add(new Segment(new Point2D(p1.X, p1.Y), new Point2D(p2.X, p2.Y)));
                    }
                    return segs;
                }

                if (curve is Circle circle)
                {
                    const int n = 16;
                    for (int i = 0; i < n; i++)
                    {
                        double t1 = 2.0 * Math.PI * i / n;                        double t2 = 2.0 * Math.PI * (i + 1) / n;
                        Point3d p1 = circle.Center + new Vector3d(Math.Cos(t1) * circle.Radius, Math.Sin(t1) * circle.Radius, 0);
                        Point3d p2 = circle.Center + new Vector3d(Math.Cos(t2) * circle.Radius, Math.Sin(t2) * circle.Radius, 0);
                        segs.Add(new Segment(new Point2D(p1.X, p1.Y), new Point2D(p2.X, p2.Y)));
                    }
                    return segs;
                }

                // SPLINE: eğri boyunca örnekleme (uç noktalar arası tek kiriş yerine gerçek uzunluk).
                if (curve is Spline spline)
                {
                    double egriUzunluk = 0.0;
                    try { egriUzunluk = spline.GetDistanceAtParameter(spline.EndParam); } catch { egriUzunluk = 0.0; }
                    if (egriUzunluk > 1e-9)
                    {
                        int n = Math.Max(2, Math.Min(48, (int)Math.Round(egriUzunluk / 500.0)));
                        Point3d onceki = spline.StartPoint;
                        double p0 = spline.StartParam, p1 = spline.EndParam;
                        for (int i = 1; i <= n; i++)
                        {
                            Point3d p = spline.GetPointAtParameter(p0 + (p1 - p0) * i / n);
                            segs.Add(new Segment(new Point2D(onceki.X, onceki.Y), new Point2D(p.X, p.Y)));
                            onceki = p;
                        }
                        return segs;
                    }
                }

                Point3d start = curve.StartPoint;
                Point3d end = curve.EndPoint;
                segs.Add(new Segment(new Point2D(start.X, start.Y), new Point2D(end.X, end.Y)));
            }
            catch
            {
                // Ölçülemez eğri/curve — atla.
            }
            return segs;
        }

        /// <summary>
        /// Nokta listesinden ardışık segmentler üretir (POLYLINE2D/3D için).
        /// </summary>
        private static void NoktalardanSegment(List<Segment> segs, List<Point3d> pts, bool kapali)
        {
            if (pts == null || pts.Count < 2) return;
            for (int i = 0; i < pts.Count - 1; i++)
                segs.Add(new Segment(new Point2D(pts[i].X, pts[i].Y), new Point2D(pts[i + 1].X, pts[i + 1].Y)));
            if (kapali && pts.Count > 2)
                segs.Add(new Segment(new Point2D(pts[pts.Count - 1].X, pts[pts.Count - 1].Y), new Point2D(pts[0].X, pts[0].Y)));
        }

        /// <summary>Atlanan nesne listesine yazar; liste şişmesin diye 300 kayıtla sınırlı.</summary>
        private static void AtlananEkle(List<AtlananNesne> liste, Entity ent, string neden)
        {
            if (liste == null || liste.Count >= 300) return;
            liste.Add(new AtlananNesne
            {
                Handle = ent != null ? ent.Handle.ToString() : "",
                EntityTipi = ent != null ? ent.GetType().Name : "",
                Layer = ent != null ? ent.Layer : "",
                Neden = neden
            });
        }

        /// <summary>
        /// Bir eğriyi segmentlere bölüp BoruPoco listesi döndürür.
        /// Boş liste → eğri ölçülemedi (desteklenmeyen tip / sıfır uzunluk).
        /// </summary>
        private static List<BoruPoco> EgriSegmentleri(Curve curve, string handle, string layer, double birim, int dn)
        {
            var sonuc = new List<BoruPoco>();
            if (curve == null) return sonuc;
            try
            {
                var segs = SegmentlereBol(curve);
                if (segs == null || segs.Count == 0) return sonuc;
                for (int i = 0; i < segs.Count; i++)
                {
                    var s = segs[i];
                    double L = s.Uzunluk * birim;
                    if (L <= 1e-9) continue;
                    sonuc.Add(new BoruPoco
                    {
                        Handle = segs.Count == 1 ? handle : handle + "-" + (i + 1),
                        Layer = layer,
                        Baslangic = s.Baslangic,
                        Bitis = s.Bitis,
                        UzunlukM = L,
                        UzunlukHam = s.Uzunluk,
                        Dn = dn > 0 ? (int?)dn : null
                    });
                }
                return sonuc;
            }
            catch
            {
                return sonuc;
            }
        }

        /// <summary>
        /// Bir eğriyi segmentlere bölüp BoruPoco olarak hedef listeye ekler.
        /// Dönen değer eklenen toplam uzunluk (m); 0 → eğri ölçülemedi.
        /// </summary>
        private static double EgriParcalariEkle(Curve curve, string handle, string layer, double birim, int dn, List<BoruPoco> hedef)
        {
            if (hedef == null) return 0.0;
            var parcalar = EgriSegmentleri(curve, handle, layer, birim, dn);
            if (parcalar.Count == 0) return 0.0;
            hedef.AddRange(parcalar);
            double toplam = 0.0;
            for (int i = 0; i < parcalar.Count; i++) toplam += parcalar[i].UzunlukM;
            return toplam;
        }

        private static double HucreBoyutu(OlcumSnapshot snapshot, List<Segment> segler)
        {
            // Python main.py: uniform_grid_kesişim(..., hücre_boyutu=2.0) — metre cinsinden.
            double birim = 0.01;
            switch (snapshot?.CizimBirimi)
            {
                case "mm": birim = 0.001; break;
                case "cm": birim = 0.01; break;
                case "m": birim = 1.0; break;
                case "in": birim = 0.0254; break;
                case "ft": birim = 0.3048; break;
                case "km": birim = 1000.0; break;
            }
            return 2.0 / birim;
        }

        /// <summary>
        /// Kısa hata özeti: tip + mesaj + dosya:satır (Debug derlemesinde).
        /// Kullanıcıya gösterilecek metin; tam yığın İşlem Geçmişi'ne yazılır.
        /// </summary>
        private static string HataOzeti(Exception ex)
        {
            if (ex == null) return "";
            string yer = "";
            try
            {
                var cerceve = new System.Diagnostics.StackTrace(ex, true).GetFrame(0);
                if (cerceve != null && !string.IsNullOrEmpty(cerceve.GetFileName()))
                    yer = " (" + System.IO.Path.GetFileName(cerceve.GetFileName()) + ":" + cerceve.GetFileLineNumber() + ")";
            }
            catch { }
            return ex.GetType().Name + ": " + ex.Message + yer;
        }

        /// <summary>
        /// Üst üste binen / aynı doğruda örtüşen boru segmentlerini tek sayar.
        /// Çakışma varsa öncelik: proje katmanı > DN'li > daha uzun > handle sırası.
        /// projeKatmanDesenleri null isekatman farkı gözetilmez (eski davranış).
        /// </summary>
        private static List<BoruPoco> CiftBoruTemizle(List<BoruPoco> borular, string[] projeKatmanDesenleri = null)
        {
            if (borular == null || borular.Count == 0)
                return new List<BoruPoco>();

            bool projeKatmaninda(string layer)
            {
                if (projeKatmanDesenleri == null || projeKatmanDesenleri.Length == 0) return true;
                return projeKatmanDesenleri.Any(d => WildcardEsles(d, layer));
            }

            int oncelik(BoruPoco b)
            {
                int p = 0;
                if (projeKatmaninda(b.Layer)) p += 1000;
                if (b.Dn.HasValue && b.Dn.Value > 0) p += 100;
                p += (int)(b.UzunlukM * 1000.0); // mm hassasiyetinde uzunluk
                return p;
            }

            var sonuc = new List<BoruPoco>();
            var atilan = new HashSet<int>();

            for (int i = 0; i < borular.Count; i++)
            {
                if (atilan.Contains(i)) continue;
                var bi = borular[i];
                atilan.Add(i);

                int enIyiOncelik = oncelik(bi);
                BoruPoco kazanan = bi;

                for (int j = i + 1; j < borular.Count; j++)
                {
                    if (atilan.Contains(j)) continue;
                    var bj = borular[j];

                    if (!Cakisiyor(bi, bj)) continue;

                    int pj = oncelik(bj);
                    if (pj > enIyiOncelik)
                    {
                        enIyiOncelik = pj;
                        kazanan = bj;
                        atilan.Add(j);
                    }
                    else
                    {
                        atilan.Add(j);
                    }
                }

                sonuc.Add(kazanan);
            }

            return sonuc;
        }

        private static bool Cakisiyor(BoruPoco a, BoruPoco b)
        {
            const double tol = 0.001; // 1 mm
            if (!NoktaDogruUzerinde(b.Baslangic, a.Baslangic, a.Bitis, tol)) return false;
            if (!NoktaDogruUzerinde(b.Bitis, a.Baslangic, a.Bitis, tol)) return false;

            double ta1 = Parametre(a.Baslangic, a.Baslangic, a.Bitis);
            double ta2 = Parametre(a.Bitis, a.Baslangic, a.Bitis);
            double tb1 = Parametre(b.Baslangic, a.Baslangic, a.Bitis);
            double tb2 = Parametre(b.Bitis, a.Baslangic, a.Bitis);

            double min1 = Math.Min(ta1, ta2), max1 = Math.Max(ta1, ta2);
            double min2 = Math.Min(tb1, tb2), max2 = Math.Max(tb1, tb2);

            return Math.Max(min1, min2) <= Math.Min(max1, max2) + tol;
        }

        private static bool NoktaDogruUzerinde(Point2D p, Point2D bas, Point2D bit, double tol)
        {
            double dx = bit.X - bas.X;
            double dy = bit.Y - bas.Y;
            double len2 = dx * dx + dy * dy;
            if (len2 < 1e-12) return p.Distance(bas) < tol;
            double t = ((p.X - bas.X) * dx + (p.Y - bas.Y) * dy) / len2;
            double px = bas.X + t * dx;
            double py = bas.Y + t * dy;
            return p.Distance(new Point2D(px, py)) < tol;
        }

        private static double Parametre(Point2D p, Point2D bas, Point2D bit)
        {
            double dx = bit.X - bas.X;
            double dy = bit.Y - bas.Y;
            double len2 = dx * dx + dy * dy;
            if (len2 < 1e-12) return 0;
            return ((p.X - bas.X) * dx + (p.Y - bas.Y) * dy) / len2;
        }

        private static bool KatmanFiltresiGecer(string layer, string filtre)
        {
            // "0" katmanındaki yardımcı çizgiler (ayar açıksa) ölçülmez — yanlış metrajı engeller.
            if (SifirKatmanHaric && string.Equals((layer ?? "").Trim(), "0", StringComparison.OrdinalIgnoreCase))
                return false;
            if (string.IsNullOrWhiteSpace(filtre)) return true;
            var desenler = filtre.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
            if (desenler.Length == 0) return true;
            return desenler.Any(d => WildcardEsles(d, layer));
        }

        /// <summary>Katman görünmüyorsa (kapalı/donmuş) true — aynı katman için sonuç önbelleklenir.</summary>
        private static bool KatmanGizli(Transaction tr, Database db, string layer, Dictionary<string, bool> onbellek)
        {
            if (string.IsNullOrWhiteSpace(layer)) return false;
            bool gizli;
            if (!onbellek.TryGetValue(layer, out gizli))
            {
                gizli = KatmanGorunurDegil(tr, db, layer);
                onbellek[layer] = gizli;
            }
            return gizli;
        }

        /// <summary>Katman kapalı (off) veya dondurulmuş (frozen) ise true — ekranda görünmez, blok sayılmaz. Kilitli katman görünür sayılır.</summary>
        private static bool KatmanGorunurDegil(Transaction tr, Database db, string layer)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(layer)) return false;
                var lt = tr.GetObject(db.LayerTableId, OpenMode.ForRead) as LayerTable;
                if (lt == null || !lt.Has(layer)) return false;
                var ltr = tr.GetObject(lt[layer], OpenMode.ForRead) as LayerTableRecord;
                return ltr != null && (ltr.IsOff || ltr.IsFrozen);
            }
            catch { return false; }
        }

        /// <summary>
        /// Blok/ekipman degil, olcu/yazi etiketi katmani mi? (or. "-M-YNGN-ZON1-CAP-" = cap etiketleri,
        /// "-M-YNGN-SPR-YUK" = yuk etiketleri). Bu katmanlardaki bloklar sprink/vana sayilmaz.
        /// </summary>
        private static bool EtiketKatmani(string layer)
        {
            if (string.IsNullOrWhiteSpace(layer)) return false;
            string l = layer.ToUpperInvariant();
            bool parca(string p) => l.EndsWith("-" + p) || l.Contains("-" + p + "-");
            return parca("CAP") || parca("YUK") || parca("BOY")
                || parca("ETIKET") || parca("OLCU") || parca("TAG") || parca("ANNO") || parca("YAZI") || parca("TXT");
        }

        /// <summary>Uzunluk/boy niteligi mi? (or. BOY, UZUNLUK, LENGTH) — DN/B.M.K kaynagi olamaz.</summary>
        private static bool UzunlukEtiketi(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return false;
            string t = tag.Trim().ToUpperInvariant();
            return t == "BOY" || t == "BOYUT" || t == "UZUNLUK" || t == "UZUNLUK_MM"
                || t == "BOY_MM" || t == "LENGTH" || t == "LEN" || t == "MESAFE" || t == "UZUNLUK_M";
        }

        private static bool BlokFiltresiGecer(string blokAdi, string filtre)
        {
            if (string.IsNullOrWhiteSpace(filtre)) return true;
            var desenler = filtre.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
            if (desenler.Length == 0) return true;
            return desenler.Any(d => WildcardEsles(d, blokAdi));
        }

        private static bool WildcardEsles(string desen, string deger)
        {
            if (string.IsNullOrEmpty(desen)) return false;
            string ifade = Regex.Escape(desen).Replace("\\*", ".*").Replace("\\?", ".");
            return Regex.IsMatch(deger ?? "", ifade, RegexOptions.IgnoreCase);
        }

        /// <summary>
        /// Belirtilen desen listesi içinde en az birine eşleşen bir katman var mı?
        /// </summary>
        private static bool WildcardEslesListe(IEnumerable<string> desenler, string deger)
        {
            if (desenler == null || !desenler.Any()) return false;
            foreach (var d in desenler)
            {
                if (WildcardEsles(d, deger)) return true;
            }
            return false;
        }

        /// <summary>
        /// Blok tanımı içindeki DBText/MText ve iç içe blokları (memoizasyonlu, derinlik sınırlı) toplar.
        /// Konumlar blok koordinatındadır; çağıran BlockTransform ile çevirir.
        /// </summary>
        private static void BlockIciMetinleriTopla(
            BlockTableRecord rec,
            Transaction tr,
            Database db,
            List<(Point3d Konum, string Metin)> cikti,
            HashSet<string> gezilen,
            int derinlik,
            Dictionary<string, bool> katmanGorunurluk)
        {
            if (rec == null || derinlik > 4) return;

            foreach (ObjectId subId in rec)
            {
                Entity e = tr.GetObject(subId, OpenMode.ForRead, false) as Entity;
                if (e == null) continue;
                // Donmuş/kapalı katmandaki yazı DN kaynağı olmaz (görünmeyen etiket ölçüyü bozmasın).
                if (KatmanGizli(tr, db, e.Layer, katmanGorunurluk)) continue;

                if (e is DBText t)
                {
                    Point3d tp = t.Position;
                    try
                    {
                        if (t.Justify != AttachmentPoint.BaseLeft)
                            tp = t.AlignmentPoint;
                    }
                    catch { }
                    if (!string.IsNullOrWhiteSpace(t.TextString))
                        cikti.Add((tp, t.TextString));
                }
                else if (e is MText mt)
                {
                    if (!string.IsNullOrWhiteSpace(mt.Contents))
                        cikti.Add((new Point3d(mt.Location.X, mt.Location.Y, 0), mt.Contents));
                }
                else if (e is BlockReference icbr)
                {
                    ObjectId bid = icbr.IsDynamicBlock ? icbr.DynamicBlockTableRecord : icbr.BlockTableRecord;
                    if (!gezilen.Add(bid.ToString())) continue;
                    var brec = tr.GetObject(bid, OpenMode.ForRead, false) as BlockTableRecord;
                    if (brec == null) continue;

                    var alt = new List<(Point3d, string)>();
                    BlockIciMetinleriTopla(brec, tr, db, alt, gezilen, derinlik + 1, katmanGorunurluk);
                    foreach (var a in alt)
                        cikti.Add((a.Item1.TransformBy(icbr.BlockTransform), a.Item2));
                }
            }
        }

        /// <summary>
        /// Seçimden ve katman filtresinden BAĞIMSIZ olarak tüm model uzayındaki yazıları toplar.
        /// DN / B.M.K etiketleri çoğu zaman borularla birlikte seçilmez; bu yüzden ayrı tur.
        /// </summary>
        private static void MetinleriTopla(
            IEnumerable<ObjectId> islenecekIdler,
            Transaction tr,
            Database db,
            List<MetinPoco> metinler,
            Dictionary<string, List<(Point3d Konum, string Metin)>> sabitNitelikOnbellek)
        {
            var gezilen = new HashSet<string>();
            var katmanGorunurluk = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (ObjectId id in islenecekIdler)
            {
                Entity ent = tr.GetObject(id, OpenMode.ForRead, false) as Entity;
                if (ent == null) continue;
                // Donmuş/kapalı katmandaki yazı DN kaynağı olmaz.
                if (KatmanGizli(tr, db, ent.Layer, katmanGorunurluk)) continue;

                if (ent is BlockReference br)
                {
                    try
                    {
                        foreach (ObjectId attId in br.AttributeCollection)
                        {
                            var att = tr.GetObject(attId, OpenMode.ForRead, false) as AttributeReference;
                            if (att == null || string.IsNullOrWhiteSpace(att.TextString)) continue;
                            // Uzunluk/boy niteligi (or. SPRKL100 blogunda BOY=300) DN kaynagi DEGILDIR.
                            if (UzunlukEtiketi(att.Tag)) continue;
                            if (KatmanGizli(tr, db, att.Layer, katmanGorunurluk)) continue;
                            Point3d ap = att.Position;
                            try
                            {
                                if (att.Justify != AttachmentPoint.BaseLeft)
                                    ap = att.AlignmentPoint;
                            }
                            catch { }
                            metinler.Add(new MetinPoco
                            {
                                Konum = new Point2D(ap.X, ap.Y),
                                Metin = att.TextString,
                                Layer = att.Layer ?? ent.Layer ?? ""
                            });
                        }
                    }
                    catch { }

                    try
                    {
                        ObjectId blkId = br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord;
                        var rec = tr.GetObject(blkId, OpenMode.ForRead, false) as BlockTableRecord;
                        string ad = rec != null ? rec.Name : "";
                        List<(Point3d Konum, string Metin)> sabitler;
                        if (!sabitNitelikOnbellek.TryGetValue(ad, out sabitler))
                        {
                            sabitler = new List<(Point3d, string)>();
                            if (rec != null)
                            {
                                foreach (ObjectId subId in rec)
                                {
                                    var tanim = tr.GetObject(subId, OpenMode.ForRead, false) as AttributeDefinition;
                                    if (tanim == null || !tanim.Constant) continue;
                                    if (UzunlukEtiketi(tanim.Tag)) continue;
                                    if (KatmanGizli(tr, db, tanim.Layer, katmanGorunurluk)) continue;
                                    if (string.IsNullOrWhiteSpace(tanim.TextString)) continue;
                                    sabitler.Add((tanim.Position, tanim.TextString));
                                }
                            }
                            sabitNitelikOnbellek[ad] = sabitler;
                        }

                        foreach (var s2 in sabitler)
                        {
                            Point3d p2 = s2.Konum.TransformBy(br.BlockTransform);
                            metinler.Add(new MetinPoco
                            {
                                Konum = new Point2D(p2.X, p2.Y),
                                Metin = s2.Metin,
                                Layer = ent.Layer ?? ""
                            });
                        }
                    }
                    catch { }

                    // Blok İÇİNDEKİ serbest yazılar (DBText/MText) — DN etiketleri
                    // çoğunlukla blok tanımının içindedir. Blok adı bazında bir kez gezilir.
                    try
                    {
                        ObjectId blkId2 = br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord;
                        string ad2 = blkId2.ToString();
                        if (gezilen.Add(ad2))
                        {
                            var rec2 = tr.GetObject(blkId2, OpenMode.ForRead, false) as BlockTableRecord;
                            if (rec2 != null)
                            {
                                var ic = new List<(Point3d Konum, string Metin)>();
                                BlockIciMetinleriTopla(rec2, tr, db, ic, new HashSet<string>(), 0, katmanGorunurluk);
                                foreach (var t in ic)
                                {
                                    Point3d p2 = t.Konum.TransformBy(br.BlockTransform);
                                    metinler.Add(new MetinPoco
                                    {
                                        Konum = new Point2D(p2.X, p2.Y),
                                        Metin = t.Metin,
                                        Layer = ent.Layer ?? ""
                                    });
                                }
                            }
                        }
                    }
                    catch { }
                    continue;
                }

                if (ent is DBText text)
                {
                    // Hizalama sola dayalı değilse görünen konum AlignmentPoint'tedir.
                    Point3d tp = text.Position;
                    try
                    {
                        if (text.Justify != AttachmentPoint.BaseLeft)
                            tp = text.AlignmentPoint;
                    }
                    catch { }
                    metinler.Add(new MetinPoco
                    {
                        Konum = new Point2D(tp.X, tp.Y),
                        Metin = text.TextString ?? "",
                        Layer = ent.Layer ?? ""
                    });
                    continue;
                }

                if (ent is MText mtext)
                {
                    metinler.Add(new MetinPoco
                    {
                        Konum = new Point2D(mtext.Location.X, mtext.Location.Y),
                        Metin = mtext.Contents ?? "",
                        Layer = ent.Layer ?? ""
                    });
                }
            }
        }

        private static int DnOku(string metin)
        {
            return OcDnCikar.MetindenDn(metin) ?? 0;
        }

        private static readonly string[] KanalAnahtar = { "KANA", "KANAL", "GALV", "HAV", "DUCT", "HAVAND", "HAVALAND" };
        private static readonly string[] VanaAnahtar = { "VANA", "VALVE", "GATE", "BUTTERFLY", "KURESEL", "PISTON", "SURGULU", "CEKVALF", "CHECK", "BALL", "VAN" };

        private static bool IsKanalLayer(string layer)
        {
            if (string.IsNullOrEmpty(layer)) return false;
            foreach (var k in KanalAnahtar)
                if (layer.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static bool IsVanaBlok(string blokAdi)
        {
            if (string.IsNullOrEmpty(blokAdi)) return false;
            foreach (var v in VanaAnahtar)
                if (blokAdi.IndexOf(v, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>Vana bloğuna en yakın borudan DN atar (eşleşme yoksa 0).</summary>
        private static int VanaDnAta(BlokPoco vana, List<BoruPoco> borular)
        {
            int enYakinDn = 0;
            double enKucuk = double.MaxValue;
            foreach (var b in borular)
            {
                if (!b.Dn.HasValue || b.Dn.Value <= 0) continue;
                double midX = (b.Baslangic.X + b.Bitis.X) / 2.0;
                double midY = (b.Baslangic.Y + b.Bitis.Y) / 2.0;
                double d = Math.Sqrt((vana.Konum.X - midX) * (vana.Konum.X - midX) + (vana.Konum.Y - midY) * (vana.Konum.Y - midY));
                if (d < enKucuk) { enKucuk = d; enYakinDn = b.Dn.Value; }
            }
            return enYakinDn;
        }

        private static double BirimCarpani(Document belge)
        {
            // Kullanıcı seçimi INSUNITS'ten önce gelir: INSUNITS yanlış ayarlı olabiliyor
            // (ör. metre diyor ama geometri mm çizilmiş). Panelden "mm" seçilince 1267.175 -> 1.267 m.
            switch (BirimOverride)
            {
                case "mm": return 0.001;
                case "cm": return 0.01;
                case "m": return 1.0;
                case "in": return 0.0254;
                case "ft": return 0.3048;
                case "km": return 1000.0;
            }
            try
            {
                int ins = Convert.ToInt32(Autodesk.AutoCAD.ApplicationServices.Application.GetSystemVariable("INSUNITS"), CultureInfo.InvariantCulture);
                // AutoCAD INSUNITS kodları (gerçek): 1=in, 2=ft, 3=mil, 4=mm, 5=cm, 6=m, 7=km.
                switch (ins)
                {
                    case 0: return 1.0;       // unitless (ham değer)
                    case 1: return 0.0254;    // inç
                    case 2: return 0.3048;    // fit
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

        private static string BirimAdi(Document belge)
        {
            // Kullanıcı seçimi varsa INSUNITS'e bakmadan onu kullan (teşhis ve HucreBoyutu tutarlı olsun).
            if (!string.IsNullOrEmpty(BirimOverride)) return BirimOverride;
            try
            {
                int ins = Convert.ToInt32(Autodesk.AutoCAD.ApplicationServices.Application.GetSystemVariable("INSUNITS"), CultureInfo.InvariantCulture);
                switch (ins)
                {
                    case 0: return "unitless";
                    case 1: return "in";
                    case 2: return "ft";
                    case 3: return "mil";
                    case 4: return "mm";
                    case 5: return "cm";
                    case 6: return "m";
                    case 7: return "km";
                    default: return "unitless";
                }
            }
            catch { return "unitless"; }
        }
    }
}