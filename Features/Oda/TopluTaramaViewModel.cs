// Toplu tarama görünüm modeli — AutoCAD kapalıyken klasördeki DWG/DXF'leri OdaOku.exe ile okur.
// Ağır iş (süreç başlatma + ODA) arka planda; arayüz ilerleme olayıyla güncellenir.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using MetrajPanel.Core.Motor;
using MetrajPanel.Core.Oda;
using MetrajPanel.Features.Panel;

namespace MetrajPanel.Features.Oda
{
    /// <summary>Dosya tablosunda bir satır.</summary>
    public sealed class TaramaDosyaSatiri
    {
        public string Ad { get; set; }
        public string KlasorAdi { get; set; }
        public string Birim { get; set; }
        public int Entity { get; set; }
        public double UzunlukMetre { get; set; }
        public int Blok { get; set; }
        public int Yazi { get; set; }
        public int KatmanSayisi { get; set; }
        public string DosyaYolu { get; set; }

        public static TaramaDosyaSatiri Olustur(CizimBelgesi b)
        {
            // Detay istenmediyse Entityler boş gelir; özet JSON'daki katman sayıları
            // varlık sayısını zaten taşıyor (her varlık bir katmana yazılır).
            int entity = b.EntitySayisi;
            if (entity == 0)
            {
                foreach (var v in b.Katmanlar.Values) entity += v;
            }

            return new TaramaDosyaSatiri
            {
                Ad = Path.GetFileName(b.Dosya ?? ""),
                KlasorAdi = KlasorAdiAl(b.Dosya),
                Birim = b.Birim,
                Entity = entity,
                UzunlukMetre = b.UzunlukMetre,
                Blok = b.BlokSayisi,
                Yazi = b.YaziSayisi,
                KatmanSayisi = b.UzunlukKatmanlar.Count,
                DosyaYolu = b.Dosya
            };
        }

        private static string KlasorAdiAl(string yol)
        {
            if (string.IsNullOrEmpty(yol)) return "";
            try
            {
                var d = new DirectoryInfo(Path.GetDirectoryName(yol) ?? "");
                return d.Name;
            }
            catch { return ""; }
        }
    }

    /// <summary>Katman toplamları tablosunda bir satır (metre).</summary>
    public sealed class KatmanSatiri
    {
        public string Katman { get; set; }
        public double UzunlukMetre { get; set; }
        public int DosyaSayisi { get; set; }
    }

    /// <summary>Metraj kalemleri tablosunda bir satır.</summary>
    public sealed class MetrajKalemSatiri
    {
        public string PozNo { get; set; }
        public string Tanim { get; set; }
        public string Kategori { get; set; }
        public int? Dn { get; set; }
        public double Miktar { get; set; }
        public string Birim { get; set; }
        public string Kaynak { get; set; }
        public string Dosya { get; set; }
        public string Durum { get; set; }
        public double BirimFiyat { get; set; }
        public double Tutar { get { return Math.Round(Miktar * BirimFiyat, 2); } }
    }

    /// <summary>Metraj özeti: kategori bazında toplam miktar.</summary>
    public sealed class MetrajOzetSatiri
    {
        public string Kategori { get; set; }
        public double ToplamMiktar { get; set; }
    }

    /// <summary>
    /// Toplu tarama görünüm modeli.
    /// AutoCAD'e hiç dokunmaz: yalnızca <see cref="OdaKaynakOkuyucu"/> + <see cref="KlasorTarayici"/>.
    /// </summary>
    public sealed class TopluTaramaViewModel : INotifyPropertyChanged
    {
        private readonly OdaKaynakOkuyucu _okuyucu;
        private readonly KlasorTarayici _tarayici;
        private readonly SynchronizationContext _baglam;
        private volatile bool _iptal;

        private string _klasor = "";
        private bool _altKlasorler;
        private bool _detay;
        private int _esZamanli = 2;
        private int _desenIndex;
        private bool _devamEdiyor;
        private double _ilerleme;
        private string _durum = "Hazır.";
        private string _ozet = "";

        public TopluTaramaViewModel()
            : this(null)
        {
        }

        public TopluTaramaViewModel(string exeYolu)
        {
            _okuyucu = new OdaKaynakOkuyucu(exeYolu);

            // OdaOku'nun kendi araması AutoCAD'in çalışma klasöründen başlar ve
            // panel DLL'inin yanındaki OdaKaynak\OdaOku\bin'i görmez. Bu yüzden
            // bulunamazsa kendi derleme konumumuzdan yukarı doğru aranır.
            if (string.IsNullOrEmpty(exeYolu) && !_okuyucu.Kullanilabilir)
            {
                string bulunan = KendiKlasorundenBul();
                if (bulunan != null) _okuyucu = new OdaKaynakOkuyucu(bulunan);
            }

            // Tek örnek: dosya değişmediyse ikinci tarama önbellekten döner.
            _tarayici = new KlasorTarayici(_okuyucu);
            _baglam = SynchronizationContext.Current;
        }

        /// <summary>Panel derlemesinin bulunduğu klasörden yukarı doğru OdaOku.exe arar.</summary>
        private static string KendiKlasorundenBul()
        {
            try
            {
                string dir = Path.GetDirectoryName(typeof(TopluTaramaViewModel).Assembly.Location);

                for (int i = 0; i < 6 && !string.IsNullOrEmpty(dir); i++)
                {
                    string aday = Path.Combine(dir, "OdaOku.exe");
                    if (File.Exists(aday)) return aday;

                    aday = Path.Combine(dir, "OdaKaynak", "OdaOku", "bin", "OdaOku.exe");
                    if (File.Exists(aday)) return aday;

                    aday = Path.Combine(dir, "OdaOku", "bin", "OdaOku.exe");
                    if (File.Exists(aday)) return aday;

                    var ust = Directory.GetParent(dir);
                    dir = ust == null ? null : ust.FullName;
                }
            }
            catch { }

            return null;
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public ObservableCollection<TaramaDosyaSatiri> Dosyalar { get; } =
            new ObservableCollection<TaramaDosyaSatiri>();

        public ObservableCollection<KatmanSatiri> Katmanlar { get; } =
            new ObservableCollection<KatmanSatiri>();

        public ObservableCollection<TaramaHatasi> Hatalar { get; } =
            new ObservableCollection<TaramaHatasi>();

        public ObservableCollection<string> Log { get; } = new ObservableCollection<string>();

        /// <summary>Metraj kalemleri tablosu (hemen üstteki tarama sonucu üzerinden üretilir).</summary>
        public ObservableCollection<MetrajKalemSatiri> MetrajKalemler { get; } =
            new ObservableCollection<MetrajKalemSatiri>();

        /// <summary>Kategori bazında metraj özeti.</summary>
        public ObservableCollection<MetrajOzetSatiri> MetrajOzet { get; } =
            new ObservableCollection<MetrajOzetSatiri>();

        /// <summary>Poz eşleşme uyarıları (kullanıcıya gösterilir).</summary>
        public ObservableCollection<string> MetrajUyarilar { get; } =
            new ObservableCollection<string>();

        /// <summary>Kullanılabilir tesisat profilleri (Data\Profiles\*.json).</summary>
        public ObservableCollection<string> Profiller { get; } =
            new ObservableCollection<string>();

        /// <summary>Seçili profil adı (ComboBox ile).</summary>
        public string SeciliProfil { get; set; }

        /// <summary>Son metraj hatası (boşsa hata yok).</summary>
        public string MetrajHata { get; private set; }

        /// <summary>Metraj henüz hesaplandı mı?</summary>
        public bool MetrajHesaplandi { get; private set; }

        /// <summary>
        /// Tarama sırasında okunan CizimBelgesi önbelleği (dosya yolu -> belge).
        /// Metraj hesaplamasında aynı dosyayı iki kez okumamak için.
        /// </summary>
        private readonly Dictionary<string, CizimBelgesi> _belgeCache =
            new Dictionary<string, CizimBelgesi>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Profil kök klasörü. Öncelik: proje kökü (AppDomain.BaseDirectory) / Data\Profiles,
        /// sonra DLL konumundan yukarı doğru arama, sonra OdaOku.exe'nin yanındaki OdaKaynak.
        /// </summary>
        private static string ProfilKlasoru()
        {
            var adaylar = new List<string>();

            // 1) Proje kökü (AutoCAD NETLOAD sonrası genelde proje klasörü)
            string taban = AppDomain.CurrentDomain.BaseDirectory;
            if (!string.IsNullOrEmpty(taban)) adaylar.Add(Path.Combine(taban, "Data", "Profiles"));

            // 1b) AppContext.BaseDirectory (test harness / modern .NET)
            try
            {
                string b = AppContext.BaseDirectory;
                if (!string.IsNullOrEmpty(b)) adaylar.Add(Path.Combine(b, "Data", "Profiles"));
            }
            catch { }

            // 1c) OdaKaynak\OdaOku\bin klasörü (exe'nin kalıcı yeri)
            try
            {
                string exe0 = OdaKaynakOkuyucu.Bul();
                if (!string.IsNullOrEmpty(exe0))
                {
                    string e0 = Path.GetDirectoryName(exe0);
                    for (int i = 0; i < 5 && !string.IsNullOrEmpty(e0); i++)
                    {
                        adaylar.Add(Path.Combine(e0, "Data", "Profiles"));
                        var u0 = Directory.GetParent(e0);
                        e0 = u0 == null ? null : u0.FullName;
                    }
                }
            }
            catch { }

            // 2) DLL konumundan yukarı doğru 5 seviye
            string d = Path.GetDirectoryName(typeof(TopluTaramaViewModel).Assembly.Location);
            for (int i = 0; i < 5 && !string.IsNullOrEmpty(d); i++)
            {
                adaylar.Add(Path.Combine(d, "Data", "Profiles"));
                var u = Directory.GetParent(d);
                d = u == null ? null : u.FullName;
            }

            // 3) OdaOku.exe'nin bulunduğu yerden 3-4 seviye yukarı
            try
            {
                string exe = OdaKaynakOkuyucu.Bul();
                if (!string.IsNullOrEmpty(exe))
                {
                    string e = Path.GetDirectoryName(exe);
                    for (int i = 0; i < 4 && !string.IsNullOrEmpty(e); i++)
                    {
                        adaylar.Add(Path.Combine(e, "Data", "Profiles"));
                        var u = Directory.GetParent(e);
                        e = u == null ? null : u.FullName;
                    }
                }
            }
            catch { }

            foreach (var a in adaylar)
                if (!string.IsNullOrEmpty(a) && Directory.Exists(a)) return a;

            return adaylar.Count > 0 ? adaylar[0] : Path.Combine("Data", "Profiles");
        }

        /// <summary>OdaOku.exe bulundu mu? Bulunamadıysa tarama çalışmaz, sebebi gösterilir.</summary>
        public bool OdaOkuVar { get { return _okuyucu.Kullanilabilir; } }

        public string OdaOkuYolu { get { return _okuyucu.ExeYolu ?? "(bulunamadi)"; } }

        /// <summary>0 = DWG, 1 = DXF, 2 = DWG + DXF.</summary>
        public string[] Desenler { get; } = { "DWG (*.dwg)", "DXF (*.dxf)", "DWG + DXF" };

        public int DesenIndex
        {
            get { return _desenIndex; }
            set { if (Ata(ref _desenIndex, value)) Notify("DesenIndex"); }
        }

        public string Klasor
        {
            get { return _klasor; }
            set { if (Ata(ref _klasor, value)) Notify("Klasor"); }
        }

        public bool AltKlasorler
        {
            get { return _altKlasorler; }
            set { if (Ata(ref _altKlasorler, value)) Notify("AltKlasorler"); }
        }

        public bool Detay
        {
            get { return _detay; }
            set { if (Ata(ref _detay, value)) Notify("Detay"); }
        }

        public int EsZamanli
        {
            get { return _esZamanli; }
            set
            {
                int v = value < 1 ? 1 : (value > 8 ? 8 : value);
                if (Ata(ref _esZamanli, v)) Notify("EsZamanli");
            }
        }

        public bool DevamEdiyor
        {
            get { return _devamEdiyor; }
            private set { if (Ata(ref _devamEdiyor, value)) Notify("DevamEdiyor"); }
        }

        /// <summary>0..100 arası ilerleme.</summary>
        public double Ilerleme
        {
            get { return _ilerleme; }
            private set { if (Ata(ref _ilerleme, value)) Notify("Ilerleme"); }
        }

        public string Durum
        {
            get { return _durum; }
            private set { if (Ata(ref _durum, value)) Notify("Durum"); }
        }

        public string Ozet
        {
            get { return _ozet; }
            private set { if (Ata(ref _ozet, value)) Notify("Ozet"); }
        }

        public bool Bos { get { return Dosyalar.Count == 0 && Hatalar.Count == 0; } }

        /// <summary>Tarama sürüyorken yeni tarama başlatılmaz.</summary>
        public async Task<bool> TaraAsync()
        {
            if (DevamEdiyor) return false;

            if (!OdaOkuVar)
            {
                Durum = "OdaOku.exe bulunamadi.";
                GuncelLog("HATA: OdaOku.exe bulunamadi. ODAOKU_EXE ayarlanmali.");
                return false;
            }

            if (string.IsNullOrWhiteSpace(Klasor) || !Directory.Exists(Klasor))
            {
                Durum = "Klasor gecersiz.";
                GuncelLog("HATA: klasor bulunamadi -> " + Klasor);
                return false;
            }

            TemizleIcerik();

            _iptal = false;
            DevamEdiyor = true;
            Ilerleme = 0;
            Durum = "Taranıyor...";
            GuncelLog("Tarama basladi: " + Klasor);

            var desenler = DesenListesi();
            var secenekler = new TaramaSecenekleri
            {
                AltKlasorler = AltKlasorler,
                Detay = Detay,
                EsZamanli = EsZamanli
            };

            var toplamDosya = 0;
            try
            {
                toplamDosya = desenler.Sum(d =>
                {
                    secenekler.Duzensizlik = d;
                    return KlasorTarayici.DosyalariBul(Klasor, secenekler).Count;
                });
            }
            catch (Exception ex)
            {
                DevamEdiyor = false;
                Durum = "Klasor okunamadi.";
                GuncelLog("HATA: " + ex.Message);
                return false;
            }

            if (toplamDosya == 0)
            {
                DevamEdiyor = false;
                Durum = "Klasorde cizim bulunamadi.";
                GuncelLog("UYARI: " + string.Join(", ", desenler) + " ile dosya yok.");
                return false;
            }

            GuncelLog(toplamDosya + " dosya bulundu.");

            var tarayici = _tarayici;
            int islenen = 0;

            tarayici.Ilerleme += p =>
            {
                int n = Interlocked.Increment(ref islenen);
                double yuzde = Math.Min(100.0, (double)n / toplamDosya * 100.0);

                Yayinla(() =>
                {
                    Ilerleme = yuzde;
                    Durum = n + " / " + toplamDosya + "  " + Path.GetFileName(p.Dosya ?? "");
                });
            };

            TaramaSonucu birlesik = null;

            try
            {
                birlesik = await Task.Run(() =>
                {
                    var toplam = new TaramaSonucu();
                    var saat = System.Diagnostics.Stopwatch.StartNew();

                    foreach (var desen in desenler)
                    {
                        if (_iptal) break;

                        var s = secenekler.Kopyala();
                        s.Duzensizlik = desen;
                        var r = tarayici.Tara(Klasor, s);

                        toplam.Belgeler.AddRange(r.Belgeler);
                        toplam.Hatalar.AddRange(r.Hatalar);
                        toplam.Atlanan += r.Atlanan;
                    }

                    saat.Stop();
                    toplam.Klasor = Klasor;
                    toplam.Sure = saat.Elapsed;
                    toplam.Baslangic = DateTime.Now;
                    return toplam;
                }).ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                DevamEdiyor = false;
                Ilerleme = 0;
                Durum = "Tarama basarisiz.";
                GuncelLog("HATA: " + ex.GetType().Name + ": " + ex.Message);
                return false;
            }

            DevamEdiyor = false;

            if (_iptal)
            {
                Durum = "Tarama iptal edildi (sonuclar yok sayildi).";
                GuncelLog("IPTAL: tarama sonucu kullanilmadi.");
                Ilerleme = 0;
                return false;
            }

            // ODA alt süreçleri eşzamanlı açılırken tek tük okuma hatası görülebiliyor.
            // Hatalı dosyalar bir kez daha (sırayla) denenir; yine olmazsa hata olarak kalır.
            int kurtarilan = TekrarDene(birlesik, secenekler);
            if (kurtarilan > 0)
                GuncelLog("Yeniden deneme: " + kurtarilan + " dosya kurtarildi.");

            Doldur(birlesik);

            // Belgeleri metraj hesaplamasında tekrar okumamak için önbelleğe al.
            _belgeCache.Clear();
            foreach (var b in birlesik.Belgeler)
            {
                if (!string.IsNullOrEmpty(b.Dosya) && !_belgeCache.ContainsKey(b.Dosya))
                    _belgeCache[b.Dosya] = b;
            }

            Ilerleme = 100;
            Ozet = birlesik.Ozet();
            Durum = "Bitti: " + Ozet;

            GuncelLog("TAMAM: " + Ozet + " | onbellekten: " + birlesik.Atlanan);
            foreach (var h in birlesik.Hatalar)
                GuncelLog("HATA: " + Path.GetFileName(h.Dosya ?? "") + " -> " + h.Mesaj);

            return true;
        }

        /// <summary>
        /// İptal isteği. OdaOku alt süreçlerini zorla öldürmez (KlasorTarayici token almaz);
        /// tarama bitince sonuç yok sayılır. Arayüz hemen serbest kalır.
        /// </summary>
        public void Iptal()
        {
            if (!DevamEdiyor) return;
            _iptal = true;
            Durum = "Iptal istendi, bekleniyor...";
            GuncelLog("IPTAL istendi.");
        }

        public void ExcelAktar(string dosyaYolu)
        {
            TopluTaramaExcel.Yaz(Dosyalar, Katmanlar, Hatalar, Klasor, dosyaYolu);
            GuncelLog("Excel yazildi: " + dosyaYolu);
        }

        /// <summary>
        /// Taranan dosyaların her birini köprüye geçirip metraj kalemleri üretir.
        /// CizimBelgesi -> OlcumSnapshot -> motor zinciri. AutoCAD gerekmez.
        /// </summary>
        public async Task<bool> MetrajHesaplaAsync()
        {
            if (Dosyalar.Count == 0)
            {
                MetrajHata = "Taranmış dosya yok.";
                return false;
            }
            if (!_okuyucu.Kullanilabilir)
            {
                MetrajHata = "OdaOku.exe bulunamadı.";
                return false;
            }

            MetrajKalemler.Clear();
            MetrajOzet.Clear();
            MetrajUyarilar.Clear();
            MetrajHata = null;

            // Seçili profil -> katalog
            List<KatalogMalzeme> katalog = null;
            string profilYolu = null;
            if (!string.IsNullOrEmpty(SeciliProfil))
            {
                profilYolu = Path.Combine(_profilKlasoru ?? ProfilKlasoru(), SeciliProfil + ".json");
                var p = OdaPozKopru.TekProfilYukle(profilYolu);
                if (p != null && p.Malzemeler.Count > 0) katalog = p.Malzemeler;
                GuncelLog("Profil: " + SeciliProfil + " -> " + (katalog == null ? "BULUNAMADI" : katalog.Count + " malzeme"));
            }

            int okunan = 0, atlanan = 0;

            foreach (var satir in Dosyalar)
            {
                if (string.IsNullOrEmpty(satir.DosyaYolu) || !File.Exists(satir.DosyaYolu))
                {
                    atlanan++;
                    continue;
                }

                CizimBelgesi belge;
                if (!_belgeCache.TryGetValue(satir.DosyaYolu, out belge))
                {
                    try { belge = _okuyucu.Oku(satir.DosyaYolu, true, 0); }
                    catch { atlanan++; continue; }
                    _belgeCache[satir.DosyaYolu] = belge;
                }

                try
                {
                    // Tarama detayı kapalıysa önbellekteki belgede Entityler boştur;
                    // metraj için uç nokta (parcalar) gerektiğinden yeniden okunur.
                    CizimBelgesi metrajBelgesi = belge;
                    if (belge.Entityler.Count == 0)
                    {
                        metrajBelgesi = _okuyucu.Oku(satir.DosyaYolu, true, 0);
                        _belgeCache[satir.DosyaYolu] = metrajBelgesi;
                    }

                    // Snapshot + poz eşleştirme
                    KopruIstatistik ist;
                    var snap = OdaMotorKopru.Snapshot(metrajBelgesi, false, out ist);
                    var satirlar = katalog != null
                        ? OdaPozKopru.MetrajSatirlari(snap, katalog)
                        : new List<MetrajSatiri>();

                    if (satirlar.Count == 0)
                        GuncelLog("BOS: " + Path.GetFileName(satir.DosyaYolu)
                            + " | lineer=" + snap.Lineer.Count + " nokta=" + snap.Nokta.Count
                            + " katalog=" + (katalog == null ? "yok" : katalog.Count.ToString()));

                    foreach (var s in satirlar)
                    {
                        MetrajKalemler.Add(new MetrajKalemSatiri
                        {
                            PozNo = s.PozNo ?? "",
                            Tanim = s.Tanim ?? "",
                            Kategori = s.Kategori ?? "",
                            Dn = s.Dn,
                            Miktar = s.Miktar,
                            Birim = s.Birim ?? "",
                            Kaynak = s.Kaynak ?? "",
                            Dosya = Path.GetFileName(satir.DosyaYolu),
                            Durum = s.Durum ?? "",
                            BirimFiyat = s.BirimFiyat
                        });
                        okunan++;
                    }
                }
                catch
                {
                    atlanan++;
                }
            }

            // Kategori bazlı özet.
            foreach (var g in MetrajKalemler.GroupBy(x => x.Kategori)
                         .OrderByDescending(g => g.Sum(x => x.Miktar)))
            {
                MetrajOzet.Add(new MetrajOzetSatiri
                {
                    Kategori = g.Key,
                    ToplamMiktar = g.Sum(x => x.Miktar)
                });
            }

            MetrajHesaplandi = true;
            Notify(nameof(MetrajHesaplandi));
            Notify(nameof(MetrajKalemler));
            Notify(nameof(MetrajOzet));

            int eslesen = MetrajKalemler.Count(k => k.PozNo != "EŞLEŞMEDİ");
            int eslesmeyen = MetrajKalemler.Count - eslesen;

            MetrajUyarilar.Add(string.Format(CultureInfo.InvariantCulture,
                "Profil: {0} | {1} kalem | eşleşen: {2} | eşleşmeyen: {3}",
                SeciliProfil ?? "(yok)", MetrajKalemler.Count, eslesen, eslesmeyen));

            if (katalog == null)
                MetrajUyarilar.Add("Katalog bulunamadı — poz eşleştirmesi yapılmadı (tüm kalemler EŞLEŞMEDİ). Profil yolu: " + (profilYolu ?? "(seçilmedi)"));

            GuncelLog(string.Format(CultureInfo.InvariantCulture,
                "Metraj hesaplandi: {0} kalem, {1} atlanan, {2} eşleşmeyen",
                okunan, atlanan, eslesmeyen));
            return okunan > 0;
        }

        public void TemizleIcerik()
        {
            Dosyalar.Clear();
            Katmanlar.Clear();
            Hatalar.Clear();
            Log.Clear();
            MetrajKalemler.Clear();
            MetrajOzet.Clear();
            MetrajUyarilar.Clear();
            _belgeCache.Clear();
            Ozet = "";
            MetrajHata = null;
            MetrajHesaplandi = false;
            Ilerleme = 0;
        }

        // --- iç yardımcılar ---------------------------------------------------

        private string[] DesenListesi()
        {
            switch (_desenIndex)
            {
                case 1: return new[] { "*.dxf" };
                case 2: return new[] { "*.dwg", "*.dxf" };
                default: return new[] { "*.dwg" };
            }
        }

        /// <summary>
        /// Başarısız dosyaları bir kez daha okur. Kurtarılanları Belgelere taşır.
        /// Dönen değer: kurtarılan dosya sayısı.
        /// </summary>
        private int TekrarDene(TaramaSonucu toplam, TaramaSecenekleri sec)
        {
            if (toplam == null || toplam.Hatalar.Count == 0) return 0;

            int kurtarilan = 0;
            var kalanlar = new List<TaramaHatasi>();

            foreach (var h in toplam.Hatalar)
            {
                if (_iptal || string.IsNullOrEmpty(h.Dosya) || !File.Exists(h.Dosya))
                {
                    kalanlar.Add(h);
                    continue;
                }

                try
                {
                    var belge = _okuyucu.Oku(h.Dosya, sec.Detay, sec.EnFazlaKayit);
                    toplam.Belgeler.Add(belge);
                    kurtarilan++;
                }
                catch
                {
                    kalanlar.Add(h);
                }
            }

            if (kurtarilan > 0)
            {
                toplam.Hatalar.Clear();
                toplam.Hatalar.AddRange(kalanlar);
            }

            return kurtarilan;
        }

        private void Doldur(TaramaSonucu sonuc)
        {
            foreach (var b in sonuc.Belgeler)
                Dosyalar.Add(TaramaDosyaSatiri.Olustur(b));

            foreach (var h in sonuc.Hatalar)
                Hatalar.Add(h);

            // Katman toplamları: her dosyanın kendi birim katsayısıyla metreye çevrilir.
            var hesap = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            var sayac = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            foreach (var b in sonuc.Belgeler)
            {
                foreach (var kv in b.UzunlukKatmanlar)
                {
                    double m = kv.Value * b.MetreKatsayi;
                    if (m == 0.0) continue;

                    double var;
                    hesap.TryGetValue(kv.Key, out var);
                    hesap[kv.Key] = var + m;

                    int s;
                    sayac.TryGetValue(kv.Key, out s);
                    sayac[kv.Key] = s + 1;
                }
            }

            foreach (var kv in hesap.OrderByDescending(x => x.Value))
            {
                int s;
                sayac.TryGetValue(kv.Key, out s);

                Katmanlar.Add(new KatmanSatiri
                {
                    Katman = kv.Key,
                    UzunlukMetre = kv.Value,
                    DosyaSayisi = s
                });
            }
        }

        public void GuncelLog(string mesaj)
        {
            string satir = DateTime.Now.ToString("HH:mm:ss") + " | " + mesaj;
            Yayinla(() => Log.Add(satir));
        }

        private string _profilKlasoru;

        /// <summary>Profilleri yükler (Data\Profiles\*.json).</summary>
        public void ProfilleriYukle(string klasor)
        {
            _profilKlasoru = klasor;
            Profiller.Clear();
            foreach (var p in OdaPozKopru.ProfilleriYukle(klasor))
                Profiller.Add(p.TesisatTipi);

            if (Profiller.Count > 0 && string.IsNullOrEmpty(SeciliProfil))
                SeciliProfil = Profiller[0];

            Notify(nameof(Profiller));
            Notify(nameof(SeciliProfil));
        }

        private void Yayinla(Action islem)
        {
            if (_baglam != null)
                _baglam.Post(_ => islem(), null);
            else
                islem();
        }

        private bool Ata<T>(ref T alan, T deger, [CallerMemberName] string ad = null)
        {
            if (EqualityComparer<T>.Default.Equals(alan, deger)) return false;
            alan = deger;
            Notify(ad);
            return true;
        }

        private void Notify(string ad)
        {
            var h = PropertyChanged;
            if (h != null) h(this, new PropertyChangedEventArgs(ad));
        }
    }
}
