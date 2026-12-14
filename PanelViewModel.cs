using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using MetrajPanel.Features.Panel;
using MetrajPanel.Core;
using MetrajPanel.Core.Motor;
using MetrajPanel.Core.OcPort;

namespace MetrajPanel
{
    /// <summary>
    /// PanelViewModel — tüm iş mantığı burada.
    /// </summary>
    public class PanelViewModel : INotifyPropertyChanged
    {
        private string _dosyaYolu = string.Empty;
        private string _durumMetni = "Hazır";
        private string _aramaMetni = string.Empty;
        private string _katmanFiltresi =
            "*YANGIN*,*YNGN*,*SPRINK*,*HIDRANT*,*FIRE*," +
            "*PPR*,*PVC*,*ISITMA*,*RADYATOR*,*PET*,*KOLLEKTOR*," +
            "*TEMIZ*,*ATIK*,*PISSU*,*DRENAJ*,*KANALIZASYON*," +
            "*DOGALGAZ*,*GAZ*,*BASINCLI*,*KOMPRESOR*,*HAVA*,*KANAL*,*HAVAND*," +
            "*IZOLASYON*,*IZOLE*,*BORU*,*PIPE*,*DUCT*";
        private string _blokFiltresi = "*";
        private bool _katmanAktif = false;
        private bool _blokAktif = false;

        // Panelde seçilen disiplin; analizde kalem öneki ve katalog seçimi için kullanılır.
        private TesisatTipi? _seciliProfil;

        /// <summary>Panelde seçili disiplin profili (katalog seçici için).</summary>
        public TesisatTipi? SeciliProfil => _seciliProfil;

        public ObservableCollection<PanelKalem> MetrajListesi { get; } = new ObservableCollection<PanelKalem>();
        public ObservableCollection<PanelOzet> OzetListesi { get; } = new ObservableCollection<PanelOzet>();
        public ObservableCollection<string> LogListesi { get; } = new ObservableCollection<string>();

        /// <summary>Disiplin standardı denetim bulguları (v1: sadece uyarı/bilgi).</summary>
        public ObservableCollection<DenetimMaddesi> DenetimListesi { get; } = new ObservableCollection<DenetimMaddesi>();

        /// <summary>Panelde seçilen standart parametreleri.</summary>
        public DenetimParametreleri DenetimAyar { get; } = new DenetimParametreleri();

        /// <summary>Son denetim sonucu (yoksa null).</summary>
        public DenetimSonucu SonDenetim { get; private set; }
        public ObservableCollection<EkipmanKalem> EkipmanListesi { get; } = new ObservableCollection<EkipmanKalem>();
        public ObservableCollection<MahalBilgisi> MahalListesi { get; } = new ObservableCollection<MahalBilgisi>();

        /// <summary>AutoCAD'deki gerçek katmanlar (her biri işaretli; tik kaldırılınca elenir).</summary>
        public ObservableCollection<KatmanSecim> KatmanSecimler { get; } = new ObservableCollection<KatmanSecim>();

        /// <summary>Çizimdeki bloklar (her biri işaretli; tik kaldırılınca o blok ölçülmez).</summary>
        public ObservableCollection<KatmanSecim> BlokSecimler { get; } = new ObservableCollection<KatmanSecim>();

        /// <summary>
        /// Panelde seçilebilir tesisat profilleri (disiplin).
        /// GEN seçilebilir değil: "profil seçilmedi" durumu, kullanıcıya sunulmaz.
        /// </summary>
        public ObservableCollection<TesisatTipi> TesisatTipleri { get; }
            = new ObservableCollection<TesisatTipi>(
                ((TesisatTipi[])Enum.GetValues(typeof(TesisatTipi))).Where(t => t != TesisatTipi.GEN));

        // Filtreleme için filtrelenmemiş tam liste.
        private readonly List<PanelKalem> _tumKalemler = new List<PanelKalem>();
        private readonly List<EkipmanKalem> _tumEkipmanlar = new List<EkipmanKalem>();
        private readonly List<MahalBilgisi> _tumMahal = new List<MahalBilgisi>();
        private readonly Dictionary<string, KatBilgisi> _katlar = new Dictionary<string, KatBilgisi>();
        private readonly HashSet<ObjectId> _secilenIdler = new HashSet<ObjectId>();
        private static LejantSecimPenceresi _lejantPencere;

        public string DosyaYolu
        {
            get => _dosyaYolu;
            set { _dosyaYolu = value; OnPropertyChanged(nameof(DosyaYolu)); }
        }

        public string DurumMetni
        {
            get => _durumMetni;
            set { _durumMetni = value; OnPropertyChanged(nameof(DurumMetni)); }
        }

        public string AramaMetni
        {
            get => _aramaMetni;
            set { _aramaMetni = value; OnPropertyChanged(nameof(AramaMetni)); }
        }

        public string KatmanFiltresi
        {
            get => _katmanFiltresi;
            set { _katmanFiltresi = value; OnPropertyChanged(nameof(KatmanFiltresi)); }
        }

        public string BlokFiltresi
        {
            get => _blokFiltresi;
            set { _blokFiltresi = value; OnPropertyChanged(nameof(BlokFiltresi)); }
        }

        public bool KatmanAktif
        {
            get => _katmanAktif;
            set { _katmanAktif = value; OnPropertyChanged(nameof(KatmanAktif)); }
        }

        public bool BlokAktif
        {
            get => _blokAktif;
            set { _blokAktif = value; OnPropertyChanged(nameof(BlokAktif)); }
        }

        private string _katmanOzeti = "Katman listesi henüz yüklenmedi";

        /// <summary>Filtre kartında gösterilen kısa durum: "48 katmandan 12 tanesi seçili".</summary>
        public string KatmanOzeti
        {
            get => _katmanOzeti;
            private set { _katmanOzeti = value; OnPropertyChanged(nameof(KatmanOzeti)); }
        }

        private string _blokOzeti = "Blok listesi henüz yüklenmedi";

        /// <summary>Blok filtresi durumu: "Tüm bloklar (12)" / "12 bloktan 3 tanesi seçili".</summary>
        public string BlokOzeti
        {
            get => _blokOzeti;
            private set { _blokOzeti = value; OnPropertyChanged(nameof(BlokOzeti)); }
        }

        public ICommand AnalizEtCommand { get; }
        public ICommand FiltreUygulaCommand { get; }
        public ICommand LejantOkuCommand { get; }
        public ICommand ExcelAktarCommand { get; }
        public ICommand PdfAktarCommand { get; }
        public ICommand FiyatYukleCommand { get; }
        public ICommand HakedisHesaplaCommand { get; }
        public ICommand TemizleCommand { get; }
        public ICommand StokTakipExcelCommand { get; }
        public ICommand EkipmanListesiYukleCommand { get; }
        public ICommand RadyatorDonanimiEkleCommand { get; }
        public ICommand MahalKontrolEtCommand { get; }
        public ICommand KDegerKaydetCommand { get; }
        public ICommand KatKopyalaCommand { get; }
        public ICommand KatSilCommand { get; }
        public ICommand KolonlariKopyalaCommand { get; }
        public ICommand PosLayerAcKapaCommand { get; }
        public ICommand OtomatikLayerlarCommand { get; }
        public ICommand GorunumYonuTespitCommand { get; }
        public ICommand NumaralandirCommand { get; }
        public ICommand BoruNumaralandirCommand { get; }
        public ICommand SelectSimileCommand { get; }
        public ICommand EntitySecCommand { get; }
        public ICommand KoridorBirlestirCommand { get; }
        public ICommand KorumaAlaniTasarlaCommand { get; }
        public ICommand YaziyiGuncelleCommand { get; }
        public ICommand MedikalgazBoruCozCommand { get; }
        public ICommand MedikalgazCaplandirCommand { get; }
        public ICommand MekanikCaplandirCommand { get; }
        public ICommand ProjeKaydetCommand { get; }
        public ICommand ProjeAcCommand { get; }
        public ICommand ProjeListeleCommand { get; }
        public ICommand SonucSecimTablosuCommand { get; }
        public ICommand SemaRaporuCommand { get; }
        public ICommand RaporExcelAktarCommand { get; }
        public ICommand RaporCsvAktarCommand { get; }
        public ICommand GorunumDegistirCommand { get; }
        public ICommand UCSIAyarlaCommand { get; }
        public ICommand BorlaCommand { get; }
        public ICommand CokluBorlaCommand { get; }
        public ICommand JantEkleCommand { get; }
        public ICommand VanaEkleCommand { get; }
        public ICommand KelepceEkleCommand { get; }

        public PanelViewModel()
        {
            Log("Panel hazır. Profil seç → Nesne/Alan Seç → Analiz Et.");
            AnalizEtCommand = new RelayCommand(_ => AnalizEt());
            FiltreUygulaCommand = new RelayCommand(_ => FiltreleriUygula());
            LejantOkuCommand = new RelayCommand(_ => LejantOku());
            ExcelAktarCommand = new RelayCommand(_ => ExcelAktar());
            PdfAktarCommand = new RelayCommand(_ => PdfAktar());
            FiyatYukleCommand = new RelayCommand(_ => FiyatListesiYukle());
            HakedisHesaplaCommand = new RelayCommand(_ => HakedisHesapla());
            TemizleCommand = new RelayCommand(_ => Temizle());
            StokTakipExcelCommand = new RelayCommand(_ => StokTakipExcel());
            EkipmanListesiYukleCommand = new RelayCommand(_ => EkipmanListesiYukle());
            RadyatorDonanimiEkleCommand = new RelayCommand(_ => RadyatorDonanimiEkle());
            MahalKontrolEtCommand = new RelayCommand(_ => MahalKontrolEt());
            KDegerKaydetCommand = new RelayCommand(_ => KDegerKaydet());
            KatKopyalaCommand = new RelayCommand(_ => KatKopyala());
            KatSilCommand = new RelayCommand(_ => KatSil());
            KolonlariKopyalaCommand = new RelayCommand(_ => KolonlariKopyala());
            PosLayerAcKapaCommand = new RelayCommand(_ => PosLayerAcKapa());
            OtomatikLayerlarCommand = new RelayCommand(_ => OtomatikLayerlar());
            GorunumYonuTespitCommand = new RelayCommand(_ => GorunumYonuTespit());
            NumaralandirCommand = new RelayCommand(_ => Numaralandir());
            BoruNumaralandirCommand = new RelayCommand(_ => BoruNumaralandir());
            SelectSimileCommand = new RelayCommand(_ => SelectSimile());
            EntitySecCommand = new RelayCommand(_ => EntitySec());
            KoridorBirlestirCommand = new RelayCommand(_ => KoridorBirlestir());
            KorumaAlaniTasarlaCommand = new RelayCommand(_ => KorumaAlaniTasarla());
            YaziyiGuncelleCommand = new RelayCommand(_ => YaziyiGuncelle());
            MedikalgazBoruCozCommand = new RelayCommand(_ => MedikalgazBoruCoz());
            MedikalgazCaplandirCommand = new RelayCommand(_ => MedikalgazCaplandir());
            MekanikCaplandirCommand = new RelayCommand(_ => MekanikCaplandir());
            ProjeKaydetCommand = new RelayCommand(_ => ProjeKaydet());
            ProjeAcCommand = new RelayCommand(_ => ProjeAc());
            ProjeListeleCommand = new RelayCommand(_ => ProjeListele());
            SonucSecimTablosuCommand = new RelayCommand(_ => SonucSecimTablosuOlustur());
            SemaRaporuCommand = new RelayCommand(_ => SemaRaporuOlustur());
            RaporExcelAktarCommand = new RelayCommand(_ => RaporExcelAktar());
            RaporCsvAktarCommand = new RelayCommand(_ => RaporCsvAktar());
            GorunumDegistirCommand = new RelayCommand(_ => GorunumDegistir());
            UCSIAyarlaCommand = new RelayCommand(_ => UCSIAyarla());
            BorlaCommand = new RelayCommand(_ => Borla());
            CokluBorlaCommand = new RelayCommand(_ => CokluBorla());
            JantEkleCommand = new RelayCommand(_ => JantEkle());
            VanaEkleCommand = new RelayCommand(_ => VanaEkle());
            KelepceEkleCommand = new RelayCommand(_ => KelepceEkle());
        }

        public void DosyaSec()
        {
            var belge = PanelServices.AktifDocument;
            if (belge == null)
            {
                Log("Aktif AutoCAD belgesi yok.");
                DurumMetni = "Belge yok";
                return;
            }

            try
            {
                // Seçim modeless pencereden doğrudan yapılmaz (eInvalidInput riski).
                // Komut bağlamında çalışan PANELSEC'e devredilir; sonuç PanelSecim.SonSecim'e yazılır.
                PanelSecim.SonSecim = null;
                belge.SendStringToExecute("PANELSEC\n", true, false, false);

                DurumMetni = "AutoCAD'de nesne seçin...";
                Log("AutoCAD komut satırından seçim istendi (PANELSEC). Seçimi yapıp Enter'a basın.");
                SecimSonucunuBekle();
            }
            catch (System.Exception ex)
            {
                Log("Seçim hatası: " + ex.Message);
                DurumMetni = "Seçim hatası";
            }
        }

        /// <summary>
        /// "Lejant Seç" — kullanıcı lejant bloklarını/yazılarını seçer; sadece seçim okunur.
        /// Mevcut "Lejant Oku" tüm çizimi tarar, bu ise seçime saygı duyar.
        /// </summary>
        public void LejantSec()
        {
            var belge = PanelServices.AktifDocument;
            if (belge == null)
            {
                Log("Aktif AutoCAD belgesi yok.");
                DurumMetni = "Belge yok";
                return;
            }

            try
            {
                PanelSecim.SonSecim = null;
                belge.SendStringToExecute("PANELSEC\n", true, false, false);

                DurumMetni = "AutoCAD'de lejantı seçin...";
                Log("Lejant seçimi istendi (PANELSEC). Lejant bloklarını/yazılarını seçip Enter'a basın.");
                SecimSonucunuBekle(true);
            }
            catch (System.Exception ex)
            {
                Log("Lejant seçim hatası: " + ex.Message);
                DurumMetni = "Lejant seçim hatası";
            }
        }

        /// <summary>
        /// Seçilen nesneleri Lejant Seçimi penceresine devreder: sembolleri yanlarındaki
        /// yazılarla eşleştirir, katalog önerisi sunar, onaylananları kütüphaneye öğretir.
        /// </summary>
        private void LejantSecimdenOku()
        {
            try
            {
                DurumMetni = "Lejant seçimi okunuyor...";

                // Aynı anda tek pencere: arka planda kalıp tekrar açılmasın.
                if (_lejantPencere != null && _lejantPencere.IsVisible)
                {
                    _lejantPencere.Activate();
                    DurumMetni = "Lejant seçimi penceresi zaten açık";
                    return;
                }

                _lejantPencere = new LejantSecimPenceresi(_secilenIdler.ToList(), _seciliProfil);
                _lejantPencere.Closed += (s, e) => _lejantPencere = null;
                _lejantPencere.Topmost = true;                 // AutoCAD penceresinin önünde açılsın
                _lejantPencere.Activated += (s, e) => { if (_lejantPencere != null) _lejantPencere.Topmost = false; };
                _lejantPencere.Show();
                DurumMetni = "Lejant seçimi penceresi açıldı";
            }
            catch (System.Exception ex)
            {
                Log("Lejant seçimi penceresi açılamadı: " + ex.Message);
                DurumMetni = "Lejant seçim hatası";
                MessageBox.Show("Lejant seçimi penceresi açılamadı:\n" + ex.Message, "Hata",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>PANELSEC komutunun sonucunu arka planda bekler (UI kilitlenmez).</summary>
        private void SecimSonucunuBekle(bool lejantModu = false)
        {
            int deneme = 0;
            var zamanlayici = new System.Windows.Threading.DispatcherTimer
            {
                Interval = System.TimeSpan.FromMilliseconds(400)
            };

            zamanlayici.Tick += (s, e) =>
            {
                deneme++;
                var secim = PanelSecim.SonSecim;

                if (secim == null)
                {
                    if (deneme > 900) // ~6 dakika
                    {
                        zamanlayici.Stop();
                        DurumMetni = "Seçim zaman aşımı";
                        Log("Seçim zaman aşımına uğradı; 'Nesne/Alan Seç' ile tekrar deneyin.");
                    }
                    return;
                }

                zamanlayici.Stop();
                _secilenIdler.Clear();
                foreach (var id in secim) _secilenIdler.Add(id);

                if (_secilenIdler.Count == 0)
                {
                    Log("Nesne seçimi iptal edildi.");
                    DurumMetni = "Seçim iptal";
                    return;
                }

                var belge = PanelServices.AktifDocument;
                if (belge != null) DosyaYolu = belge.Name;

                if (lejantModu)
                {
                    Log($"{_secilenIdler.Count} nesne seçildi (lejant modu).");
                    DurumMetni = $"{_secilenIdler.Count} nesne seçildi - lejant okunuyor...";
                    LejantSecimdenOku();
                    return;
                }

                Log($"{_secilenIdler.Count} nesne seçildi.");
                DurumMetni = $"{_secilenIdler.Count} nesne seçildi - 'Analiz Et' basın";
            };

            zamanlayici.Start();
        }

        private List<Point2D> SeciliNoktalariAl()
        {
            var belge = PanelServices.AktifDocument;
            if (belge == null) return new List<Point2D>();

            var noktalar = new List<Point2D>();
            try
            {
                using (DocumentLock kilit = belge.LockDocument())
                using (Transaction tr = belge.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    foreach (var id in _secilenIdler)
                    {
                        var ent = tr.GetObject(id, OpenMode.ForRead, false) as Entity;
                        if (ent is BlockReference br)
                        {
                            noktalar.Add(new Point2D(br.Position.X, br.Position.Y));
                        }
                        else if (ent is Curve curve)
                        {
                            noktalar.Add(new Point2D(curve.StartPoint.X, curve.StartPoint.Y));
                            noktalar.Add(new Point2D(curve.EndPoint.X, curve.EndPoint.Y));
                        }
                    }
                    tr.Commit();
                }
            }
            catch (System.Exception ex)
            {
                Log("Seçili noktalar okunamadı: " + ex.Message);
            }
            return noktalar;
        }

        public void AnalizEt()
        {
            var belge = PanelServices.AktifDocument;
            if (belge == null)
            {
                MessageBox.Show("Aktif AutoCAD belgesi yok. Önce bir çizim açın.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (_secilenIdler.Count == 0)
            {
                MessageBox.Show("Önce 'Nesne Seç' ile ölçülecek nesneleri seçin.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                DurumMetni = "Analiz ediliyor...";
                Log($"Analiz başlatıldı: {_secilenIdler.Count} seçili nesne.");

                var katalog = PanelMetrajMotorYeni.KutuphaneKatalogu(_seciliProfil);
                var sonuc = PanelMetrajMotorYeni.CalistirBasit(
                    belge, null, _secilenIdler,
                    KatmanFiltresi, KatmanAktif,
                    BlokFiltresi, BlokAktif,
                    katalog, _seciliProfil);

                if (!sonuc.Basarili)
                {
                    DurumMetni = "Hata!";
                    Log("Hata: " + sonuc.Hata);
                    MessageBox.Show("Analiz sırasında hata oluştu:\n" + sonuc.Hata, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                MetrajListesiniDoldur(sonuc.Kalemler);

                // Teşhis dosyası: %APPDATA%\MetrajPanel\teshis.txt (her analizde güncellenir).
                TeshisDosyayaYaz();

                // Disiplin standardı denetimi: metrajı değiştirmez, uyarı listesi üretir.
                try
                {
                    var snap = PanelMetrajMotorYeni.LastSnapshot;
                    if (snap != null)
                    {
                        var denetim = StandartDenetim.Denetle(snap, _seciliProfil, DenetimAyar);
                        snap.Denetim = denetim;
                        SonDenetim = denetim;
                        DenetimListesi.Clear();
                        foreach (var dm in denetim.Maddeler) DenetimListesi.Add(dm);
                        Log($"Denetim ({denetim.Standart}): {denetim.UyariSayisi} uyarı, {denetim.BilgiSayisi} bilgi.");
                    }
                }
                catch (System.Exception dex)
                {
                    Log("Denetim atlandı: " + dex.Message);
                }

                if (katalog.Count > 0)
                {
                    int tam = sonuc.Kalemler.Count(k => k.Durum == "tam");
                    int zayif = sonuc.Kalemler.Count(k => k.Durum == "zayif");
                    int yok = sonuc.Kalemler.Count(k => k.Durum == "yok");
                    Log("Kütüphane: " + katalog.Count + " malzeme | poz eşleşen: " + tam + " tam, "
                        + zayif + " zayıf, " + yok + " eşleşmedi");
                }

                if (MetrajListesi.Count == 0)
                {
                    DurumMetni = "Analiz bitti - 0 kalem";
                    Log("UYARI: Seçilen alanda ölçülebilir nesne bulunamadı. " +
                        "Okunan: " + sonuc.Okunan + ", atlanan: " + sonuc.Atlanan +
                        ". Katman/blok filtresi açıksa kapatıp tekrar deneyin.");
                    MessageBox.Show(
                        "Seçilen alanda ölçülebilir nesne bulunamadı.\n\n" +
                        "Okunan entity: " + sonuc.Okunan + "\n" +
                        "Atlanan: " + sonuc.Atlanan + "\n\n" +
                        "İpucu: Sol paneldeki katman/blok filtrelerini kapatıp tekrar deneyin.",
                        "Sonuç yok", MessageBoxButton.OK, MessageBoxImage.Information);
                }

                OzetListesi.Clear();
                foreach (var o in sonuc.Ozet) OzetListesi.Add(o);

                foreach (var u in sonuc.Uyarilar) Log(u);

                DurumMetni = "Analiz tamamlandı — " + sonuc.Kalemler.Count + " kalem, " +
                             sonuc.Okunan + " entity, " + sonuc.SureMs + " ms";
                var snapLog = PanelMetrajMotorYeni.LastSnapshot;
                string birimLog = snapLog != null && !string.IsNullOrWhiteSpace(snapLog.CizimBirimi) ? snapLog.CizimBirimi : "birim";
                double hamLog = snapLog != null && snapLog.Lineer != null
                    ? snapLog.Lineer.Sum(x => x.UzunlukHam > 0 ? x.UzunlukHam : x.UzunlukM)
                    : 0;
                Log("Okunan: " + sonuc.Okunan + ", atlanan: " + sonuc.Atlanan +
                    ", tekillestirilen: " + sonuc.Tekillestirilen +
                    ", toplam boru: " + hamLog.ToString("0.###", CultureInfo.InvariantCulture) + " " + birimLog
                    + " (" + Math.Round(sonuc.ToplamUzunluk, 2) + " m)");
                if (snapLog != null && snapLog.Nokta != null && snapLog.Nokta.Count > 0)
                    Log("Secilen bloklar: " + snapLog.Nokta.Count + " ("
                        + string.Join(", ", snapLog.Nokta.GroupBy(x => x.BlokAdi).Select(g => g.Key + "=" + g.Count())) + ")");

                // Sonuç varsa ayrı ekranda göster.
                if (MetrajListesi.Count > 0)
                    new MetrajSonucPenceresi(this).Show();
            }
            catch (System.Exception ex)
            {
                DurumMetni = "Hata!";
                Log("Hata: " + ex.ToString());
                MessageBox.Show("Analiz sırasında hata oluştu:\n\n" + ex.ToString(), "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public void FiltreleriUygula()
        {
            if (_secilenIdler.Count == 0)
            {
                MessageBox.Show("Önce nesne/alan seçin.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            AnalizEt();
        }

        /// <summary>
        /// Analiz sonrası teşhis metnini %APPDATA%\MetrajPanel\teshis.txt dosyasına yazar.
        /// (Buton ile aynı metin — tek yerden üretilir.)
        /// </summary>
        private void TeshisDosyayaYaz()
        {
            try
            {
                string klasor = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MetrajPanel");
                Directory.CreateDirectory(klasor);
                File.WriteAllText(Path.Combine(klasor, "teshis.txt"), TeshisMetni(), System.Text.Encoding.UTF8);
            }
            catch (System.Exception ex)
            {
                Log("Teşhis dosyası yazılamadı: " + ex.Message);
            }
        }

        /// <summary>
        /// Teşhis metnini üretir: birim, profil, eğri tipleri, boru katmanları + katman DN,
        /// DN yazıları (ham → ayrıştırılan), yazı→hat ataması, DN bazında metre,
        /// atlanan nesneler ve uyarılar. "Teşhis Kopyala" bunu panoya yazar.
        /// </summary>
        public string TeshisMetni()
        {
            var sb = new System.Text.StringBuilder();
            var snap = PanelMetrajMotorYeni.LastSnapshot;
            var belge = PanelServices.AktifDocument;
            sb.AppendLine("=== METRAJPANEL TESIS ===");
            sb.AppendLine("Tarih      : " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("Cizim      : " + (belge != null ? belge.Name : "-"));
            sb.AppendLine("Birim      : " + (snap != null ? snap.CizimBirimi : "?"));
            string insunits = "-", lunits = "-", meas = "-", dllSurum = "-";
            try { insunits = Autodesk.AutoCAD.ApplicationServices.Application.GetSystemVariable("INSUNITS")?.ToString() ?? "-"; } catch { }
            try { lunits = Autodesk.AutoCAD.ApplicationServices.Application.GetSystemVariable("LUNITS")?.ToString() ?? "-"; } catch { }
            try { meas = Autodesk.AutoCAD.ApplicationServices.Application.GetSystemVariable("MEASUREMENT")?.ToString() ?? "-"; } catch { }
            try { dllSurum = typeof(PanelViewModel).Assembly.GetName().Version?.ToString() ?? "-"; } catch { }
            sb.AppendLine("Ortam      : INSUNITS=" + insunits + " LUNITS=" + lunits + " MEASUREMENT=" + meas + " | DLL " + dllSurum);
            sb.AppendLine("Secim      : " + _secilenIdler.Count + " nesne | blok: "
                          + (snap != null && snap.Nokta != null ? snap.Nokta.Count : 0)
                          + (snap != null && snap.Nokta != null && snap.Nokta.Count > 0
                              ? " (" + string.Join(", ", snap.Nokta.GroupBy(b => b.BlokAdi).Select(g => g.Key + "=" + g.Count())) + ")"
                              : ""));
            sb.AppendLine("Profil     : " + (_seciliProfil.HasValue ? _seciliProfil.ToString() : "GEN"));
            sb.AppendLine("KatmanFltr : " + (KatmanAktif ? KatmanFiltresi : "(kapali)"));
            sb.AppendLine("BlokFltr   : " + (BlokAktif ? BlokFiltresi : "(kapali)"));
            sb.AppendLine("Metraj     : " + MetrajListesi.Count + " kalem");
            if (snap == null)
            {
                sb.AppendLine();
                sb.AppendLine("(Snapshot yok: once 'Analiz Et' calistirin.)");
                return sb.ToString();
            }
            sb.AppendLine("Lineer     : " + snap.Lineer.Count + " bolum | Blok: " + snap.Nokta.Count);
            sb.AppendLine();

            sb.AppendLine("-- SECIM DOKUMU (AutoCAD'den gelen nesneler, filtre oncesi) --");
            if (PanelMetrajMotorYeni.SonSecimDokumu.Count > 0)
            {
                foreach (var s in PanelMetrajMotorYeni.SonSecimDokumu) sb.AppendLine("   " + s);
            }
            else sb.AppendLine("   (kayit yok)");
            sb.AppendLine();

            sb.AppendLine("-- EGRI TIPLERI --");
            foreach (var kv in PanelMetrajMotorYeni.SonEgriTipleri.OrderByDescending(k => k.Value))
                sb.AppendLine("   " + kv.Key + " : " + kv.Value);
            sb.AppendLine();

            sb.AppendLine("-- BORU KATMANLARI (segment | metre | katman DN) --");
            foreach (var s in PanelMetrajMotorYeni.SonKatmanDnOzeti) sb.AppendLine("   " + s);
            sb.AppendLine();

            sb.AppendLine("-- DN YAZILARI (ham -> ayristirilan) --");
            if (snap.Metinler != null)
            {
                foreach (var m in snap.Metinler)
                {
                    var dn = OcDnCikar.MetindenDn(m.Metin);
                    if (dn.HasValue)
                        sb.AppendLine("   \"" + m.Metin + "\" -> DN" + dn.Value + " | katman: " + m.Layer);
                }
            }
            sb.AppendLine();

            sb.AppendLine("-- ATAMA (yazi -> boru hatti) --");
            foreach (var s in OcDnCikar.SonAtamaTeshisi) sb.AppendLine("   " + s);
            sb.AppendLine();

            sb.AppendLine("-- DN BAZINDA (atama sonrasi) --");
            string birimAd = string.IsNullOrWhiteSpace(snap.CizimBirimi) ? "birim" : snap.CizimBirimi;
            foreach (var g in snap.Lineer.GroupBy(b => b.Dn ?? 0).OrderBy(g => g.Key))
                sb.AppendLine("   " + (g.Key > 0 ? "DN" + g.Key : "DN TANIMSIZ") + " : " + g.Count() + " bolum | "
                              + g.Sum(x => x.UzunlukHam > 0 ? x.UzunlukHam : x.UzunlukM).ToString("0.###", CultureInfo.InvariantCulture) + " " + birimAd
                              + " (" + g.Sum(x => x.UzunlukM).ToString("0.###", CultureInfo.InvariantCulture) + " m)");
            sb.AppendLine();

            sb.AppendLine("-- BLOK SINIFLANDIRMASI --");
            if (snap.Nokta != null && snap.Nokta.Count > 0)
            {
                int sprink = 0, vana = 0, diger = 0;
                foreach (var b in snap.Nokta)
                {
                    string adB = (b.BlokAdi ?? "").ToUpperInvariant();
                    if (adB.Contains("VANA") || adB.Contains("VALF") || adB.Contains("VALVE")) vana++;
                    else if (adB.Contains("SPR")) sprink++;
                    else diger++;
                }
                sb.AppendLine("   SPRINK: " + sprink + " | VANA: " + vana + " | DIGER: " + diger + " | toplam blok: " + snap.Nokta.Count);
            }
            sb.AppendLine();

            sb.AppendLine("-- SECILEN BLOKLAR (handle | blok | katman | konum) --");
            if (snap.Nokta != null && snap.Nokta.Count > 0)
            {
                foreach (var b in snap.Nokta)
                    sb.AppendLine("   " + (b.Handle ?? "-") + " | " + (b.BlokAdi ?? "-") + " | " + (b.Layer ?? "-") + " | ("
                                  + b.Konum.X.ToString("0.##", CultureInfo.InvariantCulture) + ", "
                                  + b.Konum.Y.ToString("0.##", CultureInfo.InvariantCulture) + ")");
            }
            sb.AppendLine();

            sb.AppendLine("-- SEGMENT IZI (handle | katman | DN | cizim birimi) --");
            if (snap.Lineer != null)
            {
                foreach (var b in snap.Lineer.Take(60))
                    sb.AppendLine("   " + (b.Handle ?? "-") + " | " + (b.Layer ?? "-") + " | "
                                  + (b.Dn.HasValue ? "DN" + b.Dn.Value : "DN?") + " | "
                                  + (b.UzunlukHam > 0 ? b.UzunlukHam : b.UzunlukM).ToString("0.###", CultureInfo.InvariantCulture) + " " + birimAd
                                  + " (" + b.UzunlukM.ToString("0.###", CultureInfo.InvariantCulture) + " m)");
                if (snap.Lineer.Count > 60) sb.AppendLine("   ... (" + (snap.Lineer.Count - 60) + " satir daha)");
            }
            sb.AppendLine();

            sb.AppendLine("-- METRAJ MUTABAKATI --");
            double kaynakM = snap.Lineer != null ? snap.Lineer.Sum(x => x.UzunlukM) : 0;
            double kalemM = 0; int boruKalemSay = 0;
            foreach (var k in MetrajListesi)
                if (((k.Kategori ?? "").IndexOf("BORU", StringComparison.OrdinalIgnoreCase) >= 0)
                    || ((k.Kategori ?? "").IndexOf("KANAL", StringComparison.OrdinalIgnoreCase) >= 0))
                { kalemM += k.Miktar; boruKalemSay++; }
            sb.AppendLine("   Kaynak lineer: " + kaynakM.ToString("0.###", CultureInfo.InvariantCulture) + " m | Metraj lineer: "
                          + kalemM.ToString("0.###", CultureInfo.InvariantCulture) + " m (" + boruKalemSay + " kalem) | fark: "
                          + (kalemM - kaynakM).ToString("0.###", CultureInfo.InvariantCulture) + " m");
            sb.AppendLine();

            if (PanelMetrajMotorYeni.SonSupheliMetinler.Count > 0)
            {
                sb.AppendLine("-- SUPHELI YAZILAR (olcu gibi ama DN yok) --");
                foreach (var s in PanelMetrajMotorYeni.SonSupheliMetinler) sb.AppendLine("   \"" + s + "\"");
                sb.AppendLine();
            }

            sb.AppendLine("-- ATLANAN NESNELER --");
            if (snap.Atlananlar != null)
            {
                foreach (var g in snap.Atlananlar.GroupBy(a => a.Neden ?? "?").OrderByDescending(g => g.Count()).Take(12))
                    sb.AppendLine("   " + g.Count() + "x | " + g.Key + " | tip: "
                                  + string.Join(",", g.Select(a => a.EntityTipi).Distinct().Take(5).ToArray())
                                  + " | katman: " + string.Join(",", g.Select(a => a.Layer).Distinct().Take(5).ToArray()));
            }
            sb.AppendLine();

            sb.AppendLine("-- UYARILAR --");
            if (snap.Uyarilar != null)
                foreach (var u in snap.Uyarilar) sb.AppendLine("   " + u);
            return sb.ToString();
        }

        /// <summary>Teşhis metnini panoya ve %APPDATA%\MetrajPanel\teshis.txt dosyasına yazar.</summary>
        public void TeshisKopyala()
        {
            string metin = TeshisMetni();
            string yol = null;
            try
            {
                string klasor = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MetrajPanel");
                Directory.CreateDirectory(klasor);
                yol = Path.Combine(klasor, "teshis.txt");
                File.WriteAllText(yol, metin, System.Text.Encoding.UTF8);
            }
            catch (System.Exception ex)
            {
                Log("Teşhis dosyası yazılamadı: " + ex.Message);
            }

            bool kopyalandi = false;
            try
            {
                Clipboard.SetText(metin);
                kopyalandi = true;
            }
            catch (System.Exception ex)
            {
                Log("Panoya kopyalanamadı: " + ex.Message);
            }

            DurumMetni = kopyalandi ? "Teşhis panoya kopyalandı" : "Teşhis dosyaya yazıldı";
            Log(kopyalandi
                ? "Teşhis panoya kopyalandı (" + metin.Length + " karakter). WhatsApp'a yapıştırabilirsiniz."
                : "Teşhis panoya kopyalanamadı; dosya: " + (yol ?? "-"));
        }

        /// <summary>
        /// Son analiz üzerinde disiplin standardı denetimini çalıştırır ve raporu açar.
        /// Metraj miktarlarını değiştirmez.
        /// </summary>
        public void DenetimCalistir()
        {
            var snap = PanelMetrajMotorYeni.LastSnapshot;
            if (snap == null)
            {
                MessageBox.Show("Önce analiz yapın.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var denetim = StandartDenetim.Denetle(snap, _seciliProfil, DenetimAyar);
                snap.Denetim = denetim;
                SonDenetim = denetim;

                DenetimListesi.Clear();
                foreach (var m in denetim.Maddeler) DenetimListesi.Add(m);

                Log($"Denetim ({denetim.Standart}): {denetim.UyariSayisi} uyarı, {denetim.BilgiSayisi} bilgi.");
                new StandartDenetimPenceresi(denetim).Show();
            }
            catch (System.Exception ex)
            {
                Log("Denetim hatası: " + ex.Message);
                MessageBox.Show("Denetim sırasında hata oluştu:\n" + ex.Message, "Hata",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Son analizdeki boru/tava kalemleri için Kot / Çakışma penceresini açar.
        /// Kullanıcı her satıra kot yazar; çakışma denetimi girilen kotlarla yapılır.
        /// </summary>
        public void CakismaAc()
        {
            var snap = PanelMetrajMotorYeni.LastSnapshot;
            if (snap == null || snap.Lineer.Count == 0)
            {
                MessageBox.Show("Önce analiz yapın (boru/tava ölçümü oluşmalı).", "Uyarı",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var kalemler = new ObservableCollection<KotKaydi>();
            foreach (var b in snap.Lineer)
            {
                if (b.UzunlukM <= 1e-9) continue;
                kalemler.Add(new KotKaydi
                {
                    Handle = b.Handle,
                    Layer = b.Layer,
                    Baslangic = b.Baslangic,
                    Bitis = b.Bitis,
                    Dn = b.Dn,
                    Etiket = (b.Dn.HasValue ? "DN" + b.Dn.Value : "Boru") +
                             (string.IsNullOrEmpty(b.Layer) ? "" : " @ " + b.Layer),
                    Kot = ""
                });
            }

            new KotCakismaPenceresi(kalemler).Show();
        }

        /// <summary>AutoCAD'deki gerçek katmanları okur, listeyi doldurur (hepsi işaretli).</summary>
        public void KatmanlariYukle()
        {
            var belge = PanelServices.AktifDocument;
            if (belge == null)
            {
                Log("Katman listesi: aktif AutoCAD belgesi yok.");
                return;
            }

            try
            {
                var adlar = new List<string>();
                using (DocumentLock kilit = belge.LockDocument())
                using (Transaction tr = belge.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    // DOĞRU KAYNAK: katmanlar LayerTable'tan okunur (BlockTable değil!).
                    LayerTable lt = tr.GetObject(belge.Database.LayerTableId, OpenMode.ForRead) as LayerTable;
                    foreach (ObjectId id in lt)
                    {
                        var ltr = tr.GetObject(id, OpenMode.ForRead) as LayerTableRecord;
                        if (ltr != null) adlar.Add(ltr.Name);
                    }
                }

                adlar.Sort(StringComparer.OrdinalIgnoreCase);
                KatmanSecimler.Clear();
                foreach (var a in adlar) KatmanSecimler.Add(new KatmanSecim { Ad = a, IsChecked = true });

                // Aktifse işaretli katman adlarını filtreye yaz (motor bunu kullanır).
                SeciliKatmanlariFiltreyeYaz();

                Log("Katman listesi yüklendi: " + KatmanSecimler.Count + " katman (hepsi işaretli).");
                DurumMetni = KatmanSecimler.Count + " katman listelendi.";
            }
            catch (System.Exception ex)
            {
                Log("Katman listesi hatası: " + ex.Message);
            }
        }

        /// <summary>İşaretli katmanları virgülle ayrılmış filtre metnine yazar.</summary>
        public void SeciliKatmanlariFiltreyeYaz()
        {
            var secili = KatmanSecimler.Where(k => k.IsChecked).Select(k => k.Ad).ToList();

            if (KatmanSecimler.Count == 0)
            {
                // Liste hiç yüklenmediyse filtre kapalı kalsın (her şey ölçülür).
                KatmanFiltresi = "*";
                KatmanAktif = false;
                KatmanOzeti = "Katman listesi henüz yüklenmedi";
                return;
            }

            if (secili.Count == 0)
            {
                // Hiçbiri seçili değil: hiçbir katman ölçülmesin (uydurma desen).
                KatmanFiltresi = "__HICBIR_KATMAN__";
                KatmanAktif = true;
                KatmanOzeti = "Hiçbir katman seçili değil";
                return;
            }

            if (secili.Count >= KatmanSecimler.Count)
            {
                KatmanFiltresi = "*";
                KatmanAktif = false;
                KatmanOzeti = "Tüm katmanlar (" + KatmanSecimler.Count + ")";
                return;
            }

            KatmanFiltresi = string.Join(",", secili);
            KatmanAktif = true;
            KatmanOzeti = KatmanSecimler.Count + " katmandan " + secili.Count + " tanesi seçili";
        }

        /// <summary>Model space'teki blokları okur; hepsi işaretli başlar.</summary>
        public void BloklariYukle()
        {
            var belge = PanelServices.AktifDocument;
            if (belge == null)
            {
                Log("Blok listesi: aktif AutoCAD belgesi yok.");
                return;
            }

            try
            {
                var adlar = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
                using (DocumentLock kilit = belge.LockDocument())
                using (Transaction tr = belge.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    BlockTable bt = tr.GetObject(belge.Database.BlockTableId, OpenMode.ForRead) as BlockTable;
                    BlockTableRecord ms = tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead) as BlockTableRecord;
                    foreach (ObjectId id in ms)
                    {
                        var br = tr.GetObject(id, OpenMode.ForRead, false) as BlockReference;
                        if (br == null) continue;

                        string ad = br.Name;
                        if (string.IsNullOrWhiteSpace(ad))
                        {
                            ObjectId blkId = br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord;
                            var rec = tr.GetObject(blkId, OpenMode.ForRead, false) as BlockTableRecord;
                            ad = rec != null ? rec.Name : "";
                        }
                        if (!string.IsNullOrWhiteSpace(ad)) adlar.Add(ad);
                    }
                }

                BlokSecimler.Clear();
                foreach (var a in adlar) BlokSecimler.Add(new KatmanSecim { Ad = a, IsChecked = true });

                SeciliBloklariFiltreyeYaz();

                Log("Blok listesi yüklendi: " + BlokSecimler.Count + " blok (hepsi işaretli).");
                DurumMetni = BlokSecimler.Count + " blok listelendi.";
            }
            catch (System.Exception ex)
            {
                Log("Blok listesi hatası: " + ex.Message);
            }
        }

        /// <summary>İşaretli blokları filtre metnine yazar (motor blok adına göre eler).</summary>
        public void SeciliBloklariFiltreyeYaz()
        {
            var secili = BlokSecimler.Where(k => k.IsChecked).Select(k => k.Ad).ToList();

            if (BlokSecimler.Count == 0)
            {
                BlokFiltresi = "*";
                BlokAktif = false;
                BlokOzeti = "Blok listesi henüz yüklenmedi";
                return;
            }

            if (secili.Count == 0)
            {
                BlokFiltresi = "__HICBIR_BLOK__";
                BlokAktif = true;
                BlokOzeti = "Hiçbir blok seçili değil";
                return;
            }

            if (secili.Count >= BlokSecimler.Count)
            {
                BlokFiltresi = "*";
                BlokAktif = false;
                BlokOzeti = "Tüm bloklar (" + BlokSecimler.Count + ")";
                return;
            }

            BlokFiltresi = string.Join(",", secili);
            BlokAktif = true;
            BlokOzeti = BlokSecimler.Count + " bloktan " + secili.Count + " tanesi seçili";
        }

        /// <summary>Seçilen tesisat profilden filtreleri yükler (katman + blok desenleri).</summary>
        public void ProfilUygula(TesisatTipi tip)
        {
            try
            {
                var depo = new ProfileLoader();
                var sonuc = depo.Getir(tip);
                if (sonuc.Basarili && sonuc.Deger != null)
                {
                    KatmanFiltresi = string.Join(",", sonuc.Deger.LayerDesenleri ?? new List<string>());
                    BlokFiltresi = string.Join(",", sonuc.Deger.FittingBlokDesenleri ?? new List<string>());

                    // Profil seçildiğinde katman filtresi devreye girer (kullanıcı bilinçli seçti).
                    KatmanAktif = true;

                    // Kalem öneki + ekipman katmanı artık bu disipline göre üretilir (sadece YANGIN değil).
                    _seciliProfil = tip;
                    Features.Cad.CadKopru.AktifDisiplinOnek = DisiplinOneki(tip);

                    Log("Profil uygulandı: " + tip + " | katman: " + KatmanFiltresi + " | blok: " + BlokFiltresi
                        + " | filtre aktif | disiplin öneki: " + Features.Cad.CadKopru.AktifDisiplinOnek);
                    DurumMetni = "Profil: " + tip + " (katman filtresi aktif)";
                }
                else
                {
                    Log("Profil yüklenemedi: " + tip + " | " + (sonuc.HataListesi != null ? string.Join("; ", sonuc.HataListesi) : ""));
                }
            }
            catch (System.Exception ex)
            {
                Log("Profil hatası: " + ex.Message);
            }
        }

        /// <summary>Disiplin → katman/poz öneki (tek kaynak: <see cref="TesisatAdlari.Onek"/>).</summary>
        public static string DisiplinOneki(TesisatTipi tip) => TesisatAdlari.Onek(tip);

        public void LejantOku()
        {
            var belge = PanelServices.AktifDocument;
            if (belge == null)
            {
                MessageBox.Show("Aktif AutoCAD belgesi yok.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                DurumMetni = "Lejant okunuyor...";
                Log("Lejant okuma başlatıldı.");

                var lejantBloklar = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                var dnMetinleri = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
                int toplamBlok = 0;
                var teshis = new PanelDnteshis();

                using (DocumentLock kilit = belge.LockDocument())
                using (Transaction tr = belge.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    BlockTable bt = tr.GetObject(belge.Database.BlockTableId, OpenMode.ForRead) as BlockTable;
                    BlockTableRecord modelSpace = tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead) as BlockTableRecord;

                    foreach (ObjectId id in modelSpace)
                    {
                        Entity entity = tr.GetObject(id, OpenMode.ForRead, false) as Entity;
                        if (entity == null) continue;

                        if (entity is BlockReference blok)
                        {
                            teshis.Isle(blok, tr);
                            ObjectId blokId = blok.IsDynamicBlock ? blok.DynamicBlockTableRecord : blok.BlockTableRecord;
                            var kayit = tr.GetObject(blokId, OpenMode.ForRead, false) as BlockTableRecord;
                            string blokAdi = kayit?.Name ?? "";
                            if (LejantBlokMu(blokAdi))
                            {
                                toplamBlok++;
                                if (!lejantBloklar.ContainsKey(blokAdi)) lejantBloklar[blokAdi] = 0;
                                lejantBloklar[blokAdi]++;
                            }
                        }
                        else if (entity is DBText t)
                        {
                            string dn = DnMetniCoz(t.TextString);
                            if (dn != null) dnMetinleri.Add(dn);
                        }
                        else if (entity is MText mt)
                        {
                            string dn = DnMetniCoz(mt.Contents);
                            if (dn != null) dnMetinleri.Add(dn);
                        }
                    }

                    tr.Commit();
                }

                Log("Lejant blokları: " + toplamBlok + " adet, " + lejantBloklar.Count + " farklı tip.");
                foreach (var b in lejantBloklar.OrderByDescending(x => x.Value))
                    Log("  " + b.Key + " × " + b.Value);
                Log("Lejant DN metinleri: " + dnMetinleri.Count + " farklı › " + string.Join(", ", dnMetinleri.Take(20)));

                // --- Gerçek lejant okuma: sembol satırları + katalog eşleştirmesi ---
                var hamBloklar = LejantOkuyucu.Topla(belge);
                var katalog = PanelMetrajMotorYeni.KutuphaneKatalogu(_seciliProfil);
                var lejant = OcLejant.Eslestir(OcLejant.SatirlariUret(hamBloklar), katalog);
                PanelMetrajMotorYeni.LastLejant = lejant;

                int tam = lejant.Count(s => s.Durum == "tam");
                int zayif = lejant.Count(s => s.Durum == "zayif");
                int yok = lejant.Count(s => s.Durum == "yok");
                Log("Lejant satırları: " + lejant.Count + " | katalog: " + katalog.Count + " malzeme | eşleşen: "
                    + tam + " tam, " + zayif + " zayıf, " + yok + " eşleşmedi");

                foreach (var s in lejant.OrderByDescending(x => x.Adet))
                    Log("  " + s.BlokAdi + " ×" + s.Adet + " | " + s.OzetMetin
                        + " | " + (string.IsNullOrEmpty(s.MalzemeKodu) ? "EŞLEŞMEDİ" : s.MalzemeKodu + " " + s.MalzemeAdi)
                        + " (" + s.Durum + ")");

                SonuclariDosyayaYaz(lejant, katalog.Count);

                foreach (var satir in teshis.RaporSatirlari()) Log(satir);

                DurumMetni = "Lejant: " + toplamBlok + " blok, " + lejant.Count + " satır, " + yok + " eşleşmedi";
            }
            catch (System.Exception ex)
            {
                Log("Lejant hatası: " + ex.Message);
                DurumMetni = "Lejant hatası";
                MessageBox.Show("Lejant okuma hatası:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Lejant sonuçlarını Data\Kutuphane\lejant-eslesme-oneri.json'a yazar.
        /// Eşleşmeyen satırlar kullanıcı eşlemesi için listelenir; hiçbir eşleşme uydurulmaz.
        /// </summary>
        private void SonuclariDosyayaYaz(List<LejantSatiri> lejant, int katalogSayisi)
        {
            try
            {
                string klasor = Path.Combine(
                    Path.GetDirectoryName(typeof(PanelMetrajMotorYeni).Assembly.Location),
                    "Data", "Kutuphane");
                if (!Directory.Exists(klasor)) Directory.CreateDirectory(klasor);
                string yol = Path.Combine(klasor, "lejant-eslesme-oneri.json");

                var sb = new System.Text.StringBuilder();
                sb.AppendLine("{");
                sb.AppendLine("  \"uretildigi\": \"" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\",");
                sb.AppendLine("  \"katalog_malzeme\": " + katalogSayisi + ",");
                sb.AppendLine("  \"toplam_satir\": " + lejant.Count + ",");
                sb.AppendLine("  \"eslesen\": " + lejant.Count(s => s.Durum != "yok") + ",");
                sb.AppendLine("  \"eslesmeyen\": [");
                var yoklar = lejant.Where(s => s.Durum == "yok").ToList();
                for (int i = 0; i < yoklar.Count; i++)
                {
                    var s = yoklar[i];
                    sb.AppendLine("    {");
                    sb.AppendLine("      \"blok\": \"" + CsvKacir(s.BlokAdi) + "\",");
                    sb.AppendLine("      \"katman\": \"" + CsvKacir(s.Katman) + "\",");
                    sb.AppendLine("      \"adet\": " + s.Adet + ",");
                    sb.AppendLine("      \"dn\": " + (s.Dn.HasValue ? s.Dn.Value.ToString() : "null") + ",");
                    sb.AppendLine("      \"metin\": \"" + CsvKacir(s.OzetMetin) + "\"");
                    sb.AppendLine("    }" + (i < yoklar.Count - 1 ? "," : ""));
                }
                sb.AppendLine("  ]");
                sb.AppendLine("}");

                File.WriteAllText(yol, sb.ToString(), new System.Text.UTF8Encoding(false));
                Log("Lejant sonucu yazıldı: " + Path.GetFileName(yol) + " (" + yoklar.Count + " eşleşmeyen satır)");
            }
            catch (System.Exception ex)
            {
                Log("Lejant dosyası yazılamadı: " + ex.Message);
            }
        }

        private static string CsvKacir(string deger)
        {
            if (string.IsNullOrEmpty(deger)) return "";
            return deger.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ");
        }

        private static bool LejantBlokMu(string blokAdi)
        {
            if (string.IsNullOrEmpty(blokAdi)) return false;
            return blokAdi.IndexOf("LEJANT", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   blokAdi.IndexOf("LEGEND", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   blokAdi.IndexOf("SYMBOL", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   blokAdi.IndexOf("SEMBOL", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string DnMetniCoz(string metin)
        {
            if (string.IsNullOrWhiteSpace(metin)) return null;
            var m = System.Text.RegularExpressions.Regex.Match(metin, @"\bDN\s*[-:]?\s*(\d{2,3})\b",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return m.Success ? "DN" + m.Groups[1].Value : null;
        }

        /// <summary>Son hesaplanan ekipman BOM'u (BomPenceresi bu koleksiyonu gösterir).</summary>
        public ObservableCollection<BomSatiri> BomListesi { get; } = new ObservableCollection<BomSatiri>();

        private List<BomSatiri> _sonBom = new List<BomSatiri>();

        /// <summary>
        /// Ekipman BOM'u (malzeme listesi): son analizde toplanan blokları katalog desenleriyle
        /// eşleştirip adet + birim fiyat + tutar üretir. Çizimi değiştirmez.
        /// </summary>
        public void BomHesapla()
        {
            var snap = PanelMetrajMotorYeni.LastSnapshot;
            if (snap == null || snap.Nokta.Count == 0)
            {
                MessageBox.Show(
                    "BOM için önce \"Analiz Et\" çalıştırın.\n\nBloklar analiz sırasında toplanır; " +
                    "seçim yapıp Analiz Et dedikten sonra BOM hazırlanabilir.",
                    "Bilgi", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                DurumMetni = "BOM hesaplanıyor...";
                Log("BOM başlatıldı: " + snap.Nokta.Count + " blok.");
                // Teşhis: her blok tek satır — ekranda 4 görünüp 8 sayılması buradan anlaşılır.
                foreach (var b in snap.Nokta)
                    Log("  blok: " + b.Handle + " | " + b.Layer + " | " + b.BlokAdi);
                if (snap.Uyarilar != null)
                    foreach (var u in snap.Uyarilar)
                        if (u.ToLowerInvariant().Contains("tüm çizim") || u.ToLowerInvariant().Contains("tum cizim"))
                            Log("UYARI: " + u);

                var katalog = PanelMetrajMotorYeni.KutuphaneKatalogu(_seciliProfil);
                if (katalog == null || katalog.Count == 0)
                {
                    DurumMetni = "BOM: katalog boş";
                    Log("BOM durduruldu: kütüphane kataloğu yüklenemedi (Data\\Kutuphane).");
                    MessageBox.Show("Malzeme kataloğu yüklenemedi (Data\\Kutuphane).", "Uyarı",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var bom = BomMotor.EkipmanBomOlustur(snap.Nokta, katalog);
                _sonBom = bom;

                BomListesi.Clear();
                foreach (var s in bom) BomListesi.Add(s);

                int tam = bom.Count(s => s.Durum == "tam");
                int belirsiz = bom.Count(s => s.Durum == "dn-belirsiz");
                int yok = bom.Count(s => s.Durum == "yok");
                int adet = bom.Sum(s => s.Adet);
                double tutar = BomMotor.ToplamFiyatHesapla(bom);

                Log("BOM: " + bom.Count + " satır, " + adet + " adet | eşleşen " + tam +
                    ", DN belirsiz " + belirsiz + ", eşleşmeyen " + yok +
                    " | tutar " + tutar.ToString("N2") + " TL");
                if (yok > 0) Log("Eşleşmeyen bloklar için kütüphaneye kayıt eklenebilir (Data\\Kutuphane\\ek-kalemler.json).");
                if (tutar <= 0) Log("UYARI: birim fiyatlar 0 — 'Fiyat Yükle' ile fiyat listesi yükleyin.");

                DurumMetni = "BOM hazır: " + bom.Count + " satır / " + adet + " adet";
                new BomPenceresi(this).Show();
            }
            catch (System.Exception ex)
            {
                DurumMetni = "BOM hatası";
                Log("BOM hatası: " + ex.ToString());
                MessageBox.Show("BOM sırasında hata oluştu:\n\n" + ex.Message, "Hata",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>Son BOM'u CSV'ye yazar (UTF-8 BOM, Excel uyumlu, noktalı virgül ayraçlı).</summary>
        public void BomCsvAktar()
        {
            if (_sonBom.Count == 0)
            {
                MessageBox.Show("Önce BOM hesaplayın.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var dlg = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "CSV Dosyası (*.csv)|*.csv",
                    FileName = "BOM.csv"
                };
                if (dlg.ShowDialog() != true) return;

                var sb = new System.Text.StringBuilder();
                sb.AppendLine("Blok;DN;Malzeme Kodu;Malzeme Adi;Kategori;Birim;Adet;Birim Fiyat;Tutar;Durum");
                foreach (var s in _sonBom)
                {
                    sb.AppendLine(string.Join(";", new[]
                    {
                        CsvAlan(s.BlokAdi),
                        s.DnMm.HasValue ? s.DnMm.Value.ToString(CultureInfo.InvariantCulture) : "",
                        CsvAlan(s.MalzemeKodu),
                        CsvAlan(s.MalzemeAdi),
                        CsvAlan(s.Kategori),
                        CsvAlan(string.IsNullOrWhiteSpace(s.Birim) ? "Adet" : s.Birim),
                        s.Adet.ToString(CultureInfo.InvariantCulture),
                        s.BirimFiyat.ToString("0.00", CultureInfo.InvariantCulture),
                        s.ToplamFiyat.ToString("0.00", CultureInfo.InvariantCulture),
                        CsvAlan(s.Durum)
                    }));
                }
                sb.AppendLine("TOPLAM;;;;;;" + _sonBom.Sum(s => s.Adet).ToString(CultureInfo.InvariantCulture)
                    + ";;" + BomMotor.ToplamFiyatHesapla(_sonBom).ToString("0.00", CultureInfo.InvariantCulture) + ";");

                File.WriteAllText(dlg.FileName, sb.ToString(), new System.Text.UTF8Encoding(true));
                Log("BOM CSV'ye aktarıldı: " + dlg.FileName);
                DurumMetni = "BOM CSV'ye aktarıldı";
                MessageBox.Show("BOM CSV'ye aktarıldı.", "Bilgi", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (System.Exception ex)
            {
                Log("BOM CSV hatası: " + ex.Message);
                DurumMetni = "BOM CSV hatası";
            }
        }

        private static string CsvAlan(string deger)
        {
            if (string.IsNullOrEmpty(deger)) return "";
            return "\"" + deger.Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ") + "\"";
        }

        public void ExcelAktar()
        {
            if (MetrajListesi.Count == 0)
            {
                MessageBox.Show("Aktarılacak veri yok.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var dlg = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "Excel|*.xlsx",
                    FileName = "metraj-raporu_" + DateTime.Now.ToString("yyyy-MM-dd") + ".xlsx"
                };

                if (dlg.ShowDialog() == true)
                {
                    var snapshot = PanelMetrajMotorYeni.LastSnapshot;
                    if (snapshot == null)
                    {
                        MessageBox.Show("Önce analiz yapın.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    OcExcelCikti.ExcelYaz(snapshot, PanelMetrajMotorYeni.LastKatalog, dlg.FileName,
                        PanelMetrajMotorYeni.LastLejant, PanelMetrajMotorYeni.LastHakedis,
                        PanelMetrajMotorYeni.LastHakedisAyar);
                    Log("Excel kaydedildi (6 sayfa): " + System.IO.Path.GetFileName(dlg.FileName));
                    DurumMetni = "Excel kaydedildi";
                    MessageBox.Show("Excel çıktısı hazırlandı (Metraj / Keşif / İcmal / Hakediş / Bilgi / Lejant).", "Bilgi", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (System.Exception ex)
            {
                Log("Excel hatası: " + ex.Message);
                DurumMetni = "Excel hatası";
            }
        }

        public void PdfAktar()
        {
            if (MetrajListesi.Count == 0)
            {
                MessageBox.Show("Aktarılacak veri yok.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var dlg = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "PDF|*.pdf",
                    FileName = "metraj-raporu_" + DateTime.Now.ToString("yyyy-MM-dd") + ".pdf"
                };

                if (dlg.ShowDialog() == true)
                {
                    var snapshot = PanelMetrajMotorYeni.LastSnapshot;
                    if (snapshot == null)
                    {
                        MessageBox.Show("Önce analiz yapın.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    // Önce xlsx'ye yaz, sonra PDF'ye çevir
                    string xlsxYolu = System.IO.Path.Combine(
                        System.IO.Path.GetTempPath(),
                        "metraj_temp_" + Guid.NewGuid().ToString("N") + ".xlsx");
                    OcExcelCikti.ExcelYaz(snapshot, PanelMetrajMotorYeni.LastKatalog, xlsxYolu,
                    PanelMetrajMotorYeni.LastLejant, PanelMetrajMotorYeni.LastHakedis,
                    PanelMetrajMotorYeni.LastHakedisAyar);

                    OcPdf.XlsxToPdf(xlsxYolu, dlg.FileName);
                    try { System.IO.File.Delete(xlsxYolu); } catch { }

                    Log("PDF kaydedildi: " + System.IO.Path.GetFileName(dlg.FileName));
                    DurumMetni = "PDF kaydedildi";
                    MessageBox.Show("PDF çıktısı hazırlandı.", "Bilgi", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (System.Exception ex)
            {
                Log("PDF hatası: " + ex.Message);
                DurumMetni = "PDF hatası";
            }
        }

        private static bool PozFiyatiDene(PanelFiyatVeri veri, string pozNo, out double fiyat)
        {
            fiyat = 0;
            if (veri == null || string.IsNullOrWhiteSpace(pozNo)) return false;

            // Rakam dışı ayır, "P-" ön ekini kaldır, farklı biçimlerde dene.
            var rakamlar = new string(pozNo.Where(char.IsDigit).ToArray());
            var adaylar = new List<string>();
            if (pozNo.StartsWith("P-", StringComparison.OrdinalIgnoreCase)) adaylar.Add(pozNo.Substring(2));
            if (!string.IsNullOrEmpty(rakamlar)) { adaylar.Add(rakamlar); adaylar.Add("P-" + rakamlar); }
            adaylar.Add(pozNo.Trim());

            foreach (var a in adaylar)
            {
                if (!string.IsNullOrEmpty(a) && veri.PozFiyatlari.TryGetValue(a, out fiyat)) return true;
            }
            return false;
        }

        public void FiyatListesiYukle()
        {
            if (_tumKalemler.Count == 0 && MetrajListesi.Count == 0)
            {
                MessageBox.Show("Önce analiz yapın.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Fiyat Listesi|*.csv;*.xlsx;*.xls|Tümü|*.*"
            };
            if (dlg.ShowDialog() != true) return;

            var veri = PanelFiyatListesi.Yukle(dlg.FileName);
            if (!veri.Basarili)
            {
                Log("Fiyat hatası: " + veri.Hata);
                DurumMetni = "Fiyat hatası";
                MessageBox.Show("Fiyat listesi okunamadı:\n" + veri.Hata, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            int eslesen = 0;
            foreach (var k in _tumKalemler)
            {
                double fiyat;
                if (k.Dn.HasValue && veri.DnFiyatlari.TryGetValue(k.Dn.Value, out fiyat))
                {
                    k.BirimFiyat = fiyat;
                    eslesen++;
                }
                else if (!string.IsNullOrWhiteSpace(k.PozNo) && veri.PozFiyatlari.TryGetValue(k.PozNo, out fiyat))
                {
                    k.BirimFiyat = fiyat;
                    eslesen++;
                }
                else if (!string.IsNullOrWhiteSpace(k.PozNo) && PozFiyatiDene(veri, k.PozNo, out fiyat))
                {
                    // PozNo biçim farkı (P-001 / 001 / 1) için esnek eşleşme.
                    k.BirimFiyat = fiyat;
                    eslesen++;
                }
                else
                {
                    // OcKatalogArama ile eşanlamlı arama
                    string fold = OcKatalogArama.Fold(k.Tanim ?? "");
                    foreach (var fiyatKvp in veri.PozFiyatlari)
                    {
                        if (OcKatalogArama.Fold(fiyatKvp.Key).Contains(fold) || fold.Contains(OcKatalogArama.Fold(fiyatKvp.Key)))
                        {
                            k.BirimFiyat = fiyatKvp.Value;
                            eslesen++;
                            break;
                        }
                    }
                }
            }

            Log("Fiyat listesi: " + veri.OkunanSatir + " satır okundu, " + eslesen + " kalem eşleşti.");

            // Excel Keşif/Hakediş tutarları için katalog kataloğuna da işle.
            int yazilan = PanelMetrajMotorYeni.FiyatEnjekte(_tumKalemler);
            if (yazilan > 0)
                Log("Fiyatlar kataloğa işlendi: " + yazilan + " malzeme (Excel Keşif/Hakediş için).");

            // Endeks + bölge çarpanı tanımlıysa fiyatları bugünkü paraya uyarla.
            EndeksUygula();

            DurumMetni = "Fiyat yüklendi: " + eslesen + " kalem";
        }

        /// <summary>
        /// Data\hakedis.json'daki endeks serisi ve bölge faktörleriyle kalem fiyatlarını
        /// bugünkü paraya uyarlar (OcPriceIndex). Tanım yoksa hiçbir şey yapmaz.
        /// </summary>
        public void EndeksUygula()
        {
            try
            {
                var ayar = HakedisAyariYukle();
                PanelMetrajMotorYeni.LastHakedisAyar = ayar;
                bool zamanVar = ayar.EndeksSerisi.Count > 0 && !string.IsNullOrWhiteSpace(ayar.BazDonem)
                    && !string.IsNullOrWhiteSpace(ayar.HedefDonem);
                bool bolgeVar = ayar.BolgeFaktorleri.Count > 0
                    && (!string.IsNullOrWhiteSpace(ayar.BazBolge) || !string.IsNullOrWhiteSpace(ayar.HedefBolge));
                if (!zamanVar && !bolgeVar) return;

                decimal zaman = zamanVar ? OcPriceIndex.ZamanCarpani(ayar.EndeksSerisi, ayar.BazDonem, ayar.HedefDonem) : 1m;
                decimal bolge = bolgeVar ? OcPriceIndex.BolgeCarpani(ayar.BolgeFaktorleri, ayar.BazBolge, ayar.HedefBolge) : 1m;
                decimal birlesik = OcPriceIndex.BirlesikCarpan(zaman, bolge);

                int uyarlanan = 0;
                foreach (var k in _tumKalemler)
                {
                    if (k.BirimFiyat <= 0) continue;
                    k.BirimFiyat = (double)OcPriceIndex.Uyarla((decimal)k.BirimFiyat, zaman, bolge);
                    uyarlanan++;
                }

                PanelMetrajMotorYeni.FiyatEnjekte(_tumKalemler);
                Log("Endeks uygulandı: zaman " + zaman + " × bölge " + bolge + " = " + birlesik
                    + " | " + uyarlanan + " kalem güncellendi");
                DurumMetni = "Endeks: ×" + birlesik + " (" + uyarlanan + " kalem)";
            }
            catch (System.Exception ex)
            {
                Log("Endeks hatası: " + ex.Message);
            }
        }

        public void Temizle()
        {
            _tumKalemler.Clear();
            MetrajListesi.Clear();
            OzetListesi.Clear();
            LogListesi.Clear();
            _secilenIdler.Clear();
            _tumMahal.Clear();
            MahalListesi.Clear();
            EkipmanListesi.Clear();
            _katlar.Clear();
            DosyaYolu = string.Empty;
            DurumMetni = "Hazır";
            Log("Temizlendi.");
        }

        public void HakedisHesapla()
        {
            if (_tumKalemler.Count == 0)
            {
                MessageBox.Show("Önce analiz yapın.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var ayar = HakedisAyariYukle();
                PanelMetrajMotorYeni.LastHakedisAyar = ayar;

                var kalemler = _tumKalemler.Select(k => new HakedisSatir
                {
                    PozNo = k.PozNo ?? "",
                    Tanim = k.Tanim ?? "",
                    Birim = k.Birim ?? "",
                    Miktar = k.Miktar,
                    BirimFiyat = k.BirimFiyat,
                    Tutar = k.BirimFiyat * k.Miktar
                }).ToList();

                var hakedis = HakedisMotoru.Hesapla(kalemler, ayar);
                PanelMetrajMotorYeni.LastHakedis = hakedis;

                Log("Hakediş ayarı: sözleşme " + ayar.SozlesmeBedeli + " | dönem " + ayar.DonemSayisi
                    + " | avans " + ayar.AvansToplam + " | stopaj %" + ayar.StopajOrani
                    + " | pursantaj " + ayar.PursantajToplam);

                var hatalar = hakedis.Where(s => s.Durum == "hata").ToList();
                var uyarilar = hakedis.Where(s => s.Durum == "uyari").ToList();
                double netToplam = hakedis.Sum(s => s.NetOdenebilir);

                foreach (var s in hatalar.Take(20)) Log("Hakediş HATA: " + s.PozNo + " | " + s.Aciklama);
                foreach (var s in uyarilar.Take(20)) Log("Hakediş UYARI: " + s.PozNo + " | " + s.Aciklama);

                Log("Hakediş: " + hakedis.Count + " satır | net ödenebilir toplam " + netToplam.ToString("0.00")
                    + " | hata " + hatalar.Count + ", uyarı " + uyarilar.Count);

                DurumMetni = "Hakediş: " + hakedis.Count + " satır, net " + netToplam.ToString("0.00");

                if (hatalar.Count > 0)
                    MessageBox.Show("Hakediş hataları:\n" + string.Join("\n", hatalar.Take(10).Select(s => s.PozNo + ": " + s.Aciklama)),
                        "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
                else if (uyarilar.Count > 0)
                    MessageBox.Show("Hakediş uyarıları:\n" + string.Join("\n", uyarilar.Take(10).Select(s => s.PozNo + ": " + s.Aciklama)),
                        "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                else
                    MessageBox.Show("Hakediş kontrolü geçti.\nNet ödenebilir: " + netToplam.ToString("0.00"),
                        "Bilgi", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (System.Exception ex)
            {
                Log("Hakediş hatası: " + ex.Message);
                DurumMetni = "Hakediş hatası";
            }
        }

        /// <summary>JSON nesnesini decimal sözlüğüne çevirir (yoksa boş).</summary>
        private static Dictionary<string, decimal> KokOku(Newtonsoft.Json.Linq.JToken dugum)
        {
            var sonuc = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            if (dugum == null) return sonuc;
            foreach (var ozel in dugum.Children())
            {
                if (ozel is Newtonsoft.Json.Linq.JProperty p && decimal.TryParse(p.Value.ToString(),
                    NumberStyles.Any, CultureInfo.InvariantCulture, out var deger))
                    sonuc[p.Name] = deger;
            }
            return sonuc;
        }

        /// <summary>Data\hakedis.json ayarını okur; yoksa varsayılan döner.</summary>
        public static HakedisAyar HakedisAyariYukle()
        {
            var ayar = new HakedisAyar();
            try
            {
                string yol = Path.Combine(
                    Path.GetDirectoryName(typeof(PanelMetrajMotorYeni).Assembly.Location),
                    "Data", "hakedis.json");
                if (!File.Exists(yol)) return ayar;

                var kok = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(yol));
                ayar.SozlesmeBedeli = kok.Value<decimal?>("sozlesme_bedeli") ?? 0m;
                ayar.DonemSayisi = kok.Value<int?>("donem_sayisi") ?? 1;
                ayar.AvansToplam = kok.Value<decimal?>("avans_toplam") ?? 0m;
                ayar.StopajOrani = kok.Value<decimal?>("stopaj_orani") ?? 0m;
                ayar.PursantajToplam = kok.Value<decimal?>("pursantaj_toplam") ?? 0m;
                ayar.Not = kok.Value<string>("not") ?? "";

                // Ödeme şartları (yeni alanlar; yoksa varsayılan kalır)
                ayar.FaturaModu = kok.Value<string>("fatura_modu") ?? ayar.FaturaModu;
                ayar.StopajTabani = kok.Value<string>("stopaj_tabani") ?? ayar.StopajTabani;
                ayar.KdvOrani = kok.Value<decimal?>("kdv_orani") ?? ayar.KdvOrani;
                ayar.ParaBirimi = kok.Value<string>("para_birimi") ?? ayar.ParaBirimi;
                ayar.GarantiAktif = kok.Value<bool?>("garanti_aktif") ?? ayar.GarantiAktif;
                ayar.GarantiYuzdesi = kok.Value<decimal?>("garanti_yuzdesi") ?? ayar.GarantiYuzdesi;
                ayar.IskontoAktif = kok.Value<bool?>("iskonto_aktif") ?? ayar.IskontoAktif;
                ayar.IskontoYuzdesi = kok.Value<decimal?>("iskonto_yuzdesi") ?? ayar.IskontoYuzdesi;
                ayar.IskontoKapsami = kok.Value<string>("iskonto_kapsami") ?? ayar.IskontoKapsami;
                ayar.YuvarlamaAktif = kok.Value<bool?>("yuvarlama_aktif") ?? ayar.YuvarlamaAktif;
                ayar.YuvarlamaAdimi = kok.Value<decimal?>("yuvarlama_adimi") ?? ayar.YuvarlamaAdimi;
                ayar.AraVadeGun = kok.Value<int?>("ara_vade_gun") ?? ayar.AraVadeGun;
                ayar.SonVadeGun = kok.Value<int?>("son_vade_gun") ?? ayar.SonVadeGun;

                // Endeks / bölge / GFA
                ayar.BazDonem = kok.Value<string>("baz_donem") ?? ayar.BazDonem;
                ayar.HedefDonem = kok.Value<string>("hedef_donem") ?? ayar.HedefDonem;
                ayar.BazBolge = kok.Value<string>("baz_bolge") ?? ayar.BazBolge;
                ayar.HedefBolge = kok.Value<string>("hedef_bolge") ?? ayar.HedefBolge;
                ayar.GfaM2 = kok.Value<decimal?>("gfa_m2") ?? ayar.GfaM2;
                ayar.EndeksSerisi = KokOku(kok["endeks_serisi"]);
                ayar.BolgeFaktorleri = KokOku(kok["bolge_faktorleri"]);
            }
            catch { }
            return ayar;
        }

        public void Ara(string metin)
        {
            AramaMetni = metin;
            FiltreyiUygula(metin);
            DurumMetni = "Arama: " + MetrajListesi.Count + "/" + _tumKalemler.Count + " kalem";
        }

        /// <summary>Analiz sonucunu tam listeye alır ve mevcut aramayı uygular.</summary>
        private void MetrajListesiniDoldur(IEnumerable<PanelKalem> kaynak)
        {
            _tumKalemler.Clear();
            if (kaynak != null) _tumKalemler.AddRange(kaynak);
            FiltreyiUygula(AramaMetni);
        }

        /// <summary>Tam listeden arama metnine uyan kalemleri MetrajListesi'ne yazar.</summary>
        private void FiltreyiUygula(string arama)
        {
            MetrajListesi.Clear();

            string a = (arama ?? "").Trim();
            IEnumerable<PanelKalem> gosterilecek = _tumKalemler;

            // NOT: Katman ve blok filtreleri burada UYGULANMAZ.
            // Motor (PanelMetrajMotorYeni.CalistirBasit) bu filtreleri gerçek AutoCAD
            // katman/blok adları üzerinde zaten uyguluyor. PanelKalem.Kategori ise
            // "YNG.BORU" gibi bir sonuç sınıfıdır, katman adı değildir; burada tekrar
            // filtrelemek tüm satırları siliyordu. Bu yüzden yalnızca arama metni kalır.

            // Arama metni
            if (a.Length > 0)
            {
                gosterilecek = gosterilecek.Where(k =>
                    (k.Tanim ?? "").IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (k.Kategori ?? "").IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (k.PozNo ?? "").IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (k.Durum ?? "").IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (k.Dn.HasValue && k.Dn.Value.ToString(CultureInfo.InvariantCulture).IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0));
            }

            foreach (var k in gosterilecek) MetrajListesi.Add(k);
        }

        public void SeciliSatiriGoster()
        {
            Log("Satır gösteriliyor...");
        }

        private void Log(string mesaj)
        {
            LogListesi.Add(DateTime.Now.ToString("HH:mm:ss") + " | " + mesaj);
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged(string name)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        public void RadyatorDonanimiEkle()
        {
            Log("Radyatör donanımı ekleme isteği (UI bağlantısı bekliyor).");
            DurumMetni = "Radyatör donanımı ekle";
        }

        public void MahalKontrolEt()
        {
            try
            {
                Log("Mahal kontrolü başlatıldı.");
                DurumMetni = "Mahal kontrol ediliyor...";

                if (_tumMahal.Count == 0)
                {
                    Log("Mahal yok - kontrol edilebilecek alan yok.");
                    DurumMetni = "Mahal yok";
                    MessageBox.Show("Önce mahal (alan) ekleyin.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var kontrolSonuclari = new List<string>();
                var gecerliMahal = new List<MahalBilgisi>();

                foreach (var mahal in _tumMahal)
                {
                    var kontrol = new MahalKontrol
                    {
                        AlanM2 = mahal.AlanM2,
                        UstNokta = mahal.UstNokta.ToString(),
                        AltNokta = mahal.AltNokta.ToString(),
                        IsilmayanMi = mahal.IsilmayanMi
                    };

                    // Kontrol et
                    if (mahal.AlanM2 < 0)
                        kontrol.KontrolSonucu = "Hata: Negatif alan";
                    else if (mahal.AlanM2 > 1000)
                        kontrol.KontrolSonucu = "Uyarı: Büyük alan";
                    else
                        kontrol.KontrolSonucu = "Geçerli";

                    kontrolSonuclari.Add($"{mahal.Ad}: {kontrol.KontrolSonucu}");

                    if (kontrol.KontrolSonucu.Contains("Geçerli") || kontrol.KontrolSonucu.Contains("Uyarı"))
                        gecerliMahal.Add(mahal);
                }

                MahalListesi.Clear();
                foreach (var mahal in gecerliMahal)
                {
                    MahalListesi.Add(new MahalBilgisi
                    {
                        Id = mahal.Id,
                        Ad = mahal.Ad,
                        Kat = mahal.Kat,
                        AlanM2 = mahal.AlanM2,
                        UstNokta = mahal.UstNokta,
                        AltNokta = mahal.AltNokta,
                        IsilmayanMi = mahal.IsilmayanMi,
                        Numara = mahal.Numara,
                        SicaklikFarkiK = mahal.SicaklikFarkiK
                    });
                }

                foreach (var s in kontrolSonuclari) Log("Mahal kontrolü: " + s);
                Log($"Mahal kontrolü tamamlandı: {gecerliMahal.Count} geçerli mahal, {kontrolSonuclari.Count - gecerliMahal.Count} kontrol edildi.");

                DurumMetni = $"Mahal kontrolü tamamlandı: {gecerliMahal.Count} geçerli";
                MessageBox.Show("$gecerliMahal.Count mahal kontrol edildi.\nGecersiz kontroller:\n" + string.Join("\n", kontrolSonuclari.Where(s => !s.Contains("Geçerli"))), "Mahal Kontrolü", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (System.Exception ex)
            {
                Log("Mahal kontrolü hatası: " + ex.Message);
                DurumMetni = "Mahal kontrolü hatası";
                MessageBox.Show("Mahal kontrolü hatası:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public void KDegerKaydet()
        {
            Log("K değeri kaydetme isteği (UI bağlantısı bekliyor).");
            DurumMetni = "K değeri kaydediliyor";
        }

        /// <summary>
        /// AutoCAD açıksa gerçek komutu (MPxxx) gönderir ve true döner; demo yolu atlanır.
        /// AutoCAD yoksa (tasarım/test) false döner, çağıran metot demo verisiyle çalışır.
        /// </summary>
        private bool CadYonlendir(string komut, string baslik)
        {
            try
            {
                if (!Features.Cad.CadKopru.KomutGonder(komut)) return false;
                Log(baslik + ": AutoCAD komutu gönderildi (" + komut + "). Komut satırını izleyin.");
                DurumMetni = baslik + " — AutoCAD'de";
                return true;
            }
            catch (System.Exception ex)
            {
                Log(baslik + ": komut gönderilemedi — " + ex.Message);
                return false;
            }
        }

        public void KatKopyala()
        {
            if (CadYonlendir("MPKATKOPYALA", "Kat kopyala")) return;
            if (_katlar.Count == 0)
            {
                _katlar["Zemin"] = new KatBilgisi("Zemin", 0.0, 1);
                _katlar["Zemin"].Noktalar.Add(new Point2D(0, 0));
                _katlar["Zemin"].Noktalar.Add(new Point2D(10, 0));
                _katlar["Zemin"].Noktalar.Add(new Point2D(10, 10));
                _katlar["Zemin"].Noktalar.Add(new Point2D(0, 10));
                _katlar["Zemin"].KolonHandleListesi.Add("h_col_1");
                _katlar["Zemin"].KolonHandleListesi.Add("h_col_2");
            }

            var kaynak = _katlar.First().Value;
            var hedef = new KatBilgisi("Kat1", 3.0, 1);
            var kopya = OcKat.KatKopyala(kaynak, hedef, new Point2D(0, 0));
            _katlar[hedef.Kod] = hedef;
            Log("Kat kopyalandı: " + hedef.Kod + " (" + kopya.Count + " nokta)");
            DurumMetni = "Kat kopyalandı";
        }

        public void KatSil()
        {
            if (CadYonlendir("MPKATSIL", "Kat sil")) return;
            if (_katlar.Count == 0)
            {
                Log("Silinecek kat yok.");
                DurumMetni = "Kat yok";
                return;
            }
            var ilk = _katlar.First().Key;
            bool sonuc = OcKat.KatSil(ilk, _katlar);
            Log("Kat silindi: " + ilk + " (sonuc=" + sonuc + ")");
            DurumMetni = "Kat silindi";
        }

        public void KolonlariKopyala()
        {
            if (CadYonlendir("MPKOLONKOPYALA", "Kolonları kopyala")) return;
            if (_katlar.Count < 2)
            {
                _katlar["Zemin"] = new KatBilgisi("Zemin", 0.0, 1);
                _katlar["Zemin"].KolonHandleListesi.Add("h_col_1");
                _katlar["Zemin"].KolonHandleListesi.Add("h_col_2");
                _katlar["Kat1"] = new KatBilgisi("Kat1", 3.0, 1);
            }

            var src = _katlar.First().Value;
            var dst = _katlar.Last().Value;
            OcKat.KolonlariKopyala(src, dst);
            Log("Kolonlar kopyalandı: " + src.Kod + " -> " + dst.Kod + " (" + dst.KolonHandleListesi.Count + " kolon)");
            DurumMetni = "Kolonlar kopyalandı";
        }

        public void PosLayerAcKapa()
        {
            if (CadYonlendir("MPPOSLAYER", "POS katmanları")) return;
            var katmanlar = new List<string> { "FIRE", "SPRINKLER", "PIPE" };
            var durumlar = OcLayer.PosLayerAcKapa(katmanlar, true);
            Log("Layer durumları: " + durumlar.Count + " katman güncellendi.");
            DurumMetni = "Layerlar güncellendi";
        }

        public void OtomatikLayerlar()
        {
            if (CadYonlendir("MPOTOLAYER", "Otomatik katmanlar")) return;
            var layerlar = OcLayer.OtomatikLayerlar("Yangin");
            Log("Otomatik layerlar: " + string.Join(", ", layerlar));
            DurumMetni = "Layerlar üretildi";
        }

        public void GorunumYonuTespit()
        {
            if (CadYonlendir("MPGORUNUM", "Görünüm yönü")) return;
            List<Point2D> noktalar;
            if (_tumKalemler.Count > 0)
            {
                noktalar = _tumKalemler.Select(k => new Point2D(k.Miktar, k.Miktar)).ToList();
            }
            else
            {
                noktalar = new List<Point2D>
                {
                    new Point2D(0, 0),
                    new Point2D(20, 5),
                    new Point2D(5, 20)
                };
            }
            string yon = OcLayer.GorunumYonu(noktalar);
            Log("Görünüm yönü: " + yon);
            DurumMetni = "Yön: " + yon;
        }

        public void Numaralandir()
        {
            if (_tumKalemler.Count == 0)
            {
                Log("Numaralandırılacak kalem yok.");
                DurumMetni = "Kalem yok";
                return;
            }
            var kodlar = _tumKalemler.Select(k => k.Tanim ?? "").Distinct().ToList();
            var numaralar = OcAraclar.Numaralandir(kodlar, "NO_");
            int sayi = numaralar.Count;
            Log("Numaralandırma: " + sayi + " benzersiz kalem numaralandırıldı.");
            DurumMetni = "Numaralandırıldı: " + sayi;
        }

        public void KoridorBirlestir()
        {
            if (CadYonlendir("MPKORIDOR", "Koridor birleştir")) return;
            var segmentler = new List<Segment>
            {
                new Segment(new Point2D(0, 0), new Point2D(10, 0)),
                new Segment(new Point2D(10, 0), new Point2D(20, 0)),
                new Segment(new Point2D(0, 10), new Point2D(10, 10))
            };
            var birlestirilmis = OcAraclar.KoridorBirlestir(segmentler, 0.1);
            Log("Koridor birleştirme: " + segmentler.Count + " -> " + birlestirilmis.Count + " koridor");
            DurumMetni = "Koridorlar birleştirildi";
        }

        public void KorumaAlaniTasarla()
        {
            if (CadYonlendir("MPKORUMA", "Koruma alanı")) return;
            var noktalar = new List<Point2D>
            {
                new Point2D(5, 5),
                new Point2D(15, 5),
                new Point2D(10, 15)
            };
            var alan = OcAraclar.KorumaAlaniTasarla(noktalar, 2.0);
            Log("Koruma alanı: " + alan.Count + " köşe noktası.");
            DurumMetni = "Koruma alanı tasarlandı";
        }

        /// <summary>Toplu tarama penceresini açar (METRAJTARA — OdaOku.exe, AutoCAD'siz).</summary>
        public void TopluTaramaAc()
        {
            var belge = PanelServices.AktifDocument;
            if (belge == null)
            {
                Log("Aktif AutoCAD belgesi yok.");
                DurumMetni = "Belge yok";
                return;
            }

            try
            {
                belge.SendStringToExecute("METRAJTARA\n", true, false, false);
                DurumMetni = "Toplu tarama penceresi açılıyor...";
                Log("AutoCAD komut satırından METRAJTARA istendi. Toplu tarama penceresi açılacak.");
            }
            catch (System.Exception ex)
            {
                Log("Toplu tarama hatası: " + ex.Message);
                DurumMetni = "Toplu tarama hatası";
            }
        }

        public void YaziyiGuncelle()
        {
            if (CadYonlendir("MPYAZIGUNCELLE", "Yazı güncelle")) return;
            if (_tumKalemler.Count == 0)
            {
                Log("Güncellenecek metin yok.");
                DurumMetni = "Metin yok";
                return;
            }
            var tanimlar = _tumKalemler.Select(k => k.Tanim ?? "").ToList();
            var guncellenmis = OcAraclar.YaziyiGuncelle(tanimlar, "Boru", "Boru_Yeni");
            int degisen = guncellenmis.Count(t => t.Contains("Boru_Yeni"));
            Log("Metin güncelleme: " + degisen + " kayıt güncellendi.");
            DurumMetni = "Metinler güncellendi";
        }

        public void EkipmanListesiYukle()
        {
            // Örnek ekipman listesi yükleme (gerçekte dosya/veritabanından okunur).
            EkipmanListesi.Clear();

            var ornekListe = new List<EkipmanKalem>
            {
                new EkipmanKalem { Kod = "EKP-001", Ad = "Yangın Pompası", Kategori = "pompa", Birim = "Adet", Miktar = 2, BirimFiyat = 15000, Tedarikci = "Pompa A.Ş.", Durum = "stokta" },
                new EkipmanKalem { Kod = "EKP-002", Ad = "Hidrant Başlığı", Kategori = "hidrant", Birim = "Adet", Miktar = 10, BirimFiyat = 850, Tedarikci = "Hidrant Ltd.", Durum = "stokta" },
                new EkipmanKalem { Kod = "EKP-003", Ad = "Su Deposu 82 ton", Kategori = "depo", Birim = "Adet", Miktar = 1, BirimFiyat = 45000, Tedarikci = "Depo Ltd.", Durum = "kullanımda" },
                new EkipmanKalem { Kod = "EKP-004", Ad = "Branşman Anahtarı", Kategori = "valve", Birim = "Adet", Miktar = 5, BirimFiyat = 320, Tedarikci = "Vana A.Ş.", Durum = "stokta" },
                new EkipmanKalem { Kod = "EKP-005", Ad = "Jockey Pompası", Kategori = "pompa", Birim = "Adet", Miktar = 1, BirimFiyat = 8500, Tedarikci = "Pompa A.Ş.", Durum = "bakımda" }
            };

            foreach (var e in ornekListe) EkipmanListesi.Add(e);

            Log("Ekipman listesi yüklendi: " + ornekListe.Count + " kalem.");
            DurumMetni = "Ekipman yüklendi";
        }

        public void StokTakipExcel()
        {
            if (EkipmanListesi.Count == 0)
            {
                MessageBox.Show("Önce ekipman listesini yükleyin.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var dlg = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "CSV|*.csv",
                    FileName = "stok_takip_" + DateTime.Now.ToString("yyyy-MM-dd") + ".csv"
                };

                if (dlg.ShowDialog() == true)
                {
                    var katalog = _tumEkipmanlar.Select(e => new StokKatalogKalemi
                    {
                        MalzemeKodu = e.Kod,
                        MalzemeAdi = e.Ad,
                        Kategori = e.Kategori,
                        Birim = e.Birim,
                        MevcutStok = e.Miktar,
                        MinimumStok = 1,
                        MaksimumStok = 100,
                        BirimFiyat = e.BirimFiyat,
                        DepoKonumu = e.Tedarikci
                    }).ToList();

                    string csv = OcStok.StokTakipCsv(katalog);
                    System.IO.File.WriteAllText(dlg.FileName, csv, System.Text.Encoding.UTF8);

                    Log("Stok takip CSV kaydedildi: " + System.IO.Path.GetFileName(dlg.FileName));
                    DurumMetni = "Stok CSV kaydedildi";
                    MessageBox.Show("Stok takip dosyası hazırlandı.", "Bilgi", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (System.Exception ex)
            {
                Log("Stok CSV hatası: " + ex.Message);
                DurumMetni = "Stok CSV hatası";
            }
        }

        /// <summary>
        /// Medikal gaz boru çözümleme (Offset + Bağla) — test amaçlı basit segment üretimi.
        /// </summary>
        public void MedikalgazBoruCoz()
        {
            try
            {
                DurumMetni = "Medikal gaz boru çözülüyor...";
                Log("Medikal gaz boru çözümleme başlatıldı.");

                // Gerçek seçili nesnelerin uç/merkez noktaları
                var noktalar = SeciliNoktalariAl();
                if (noktalar.Count < 2)
                {
                    MessageBox.Show("En az iki nokta/nesne seçin.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // Segment üret
                var segmentler = MedikalgazCizimMotoru.SegmentUret(noktalar);

                // Boru çözümleme (Offset + Bağla)
                var sonuclar = MedikalgazCizimMotoru.BoruCoz(segmentler, offsetMesafesiMm: 100.0, koselerYumusak: true);

                // Sonuçları logla ve metraj listesine ekle
                foreach (var s in sonuclar)
                {
                    Log($"Segment: {s.SegmentId}, Gaz: {s.GazTuru}, DN: {s.DnMm}, Uzunluk: {s.ToplamUzunlukM:F2} m, Offset nokta: {s.OffsetNoktalari.Count}, Bağlantı: {s.BaglantiNoktalari.Count}");

                    MetrajListesi.Add(new PanelKalem
                    {
                        PozNo = "",
                        Tanim = $"MG Boru {s.GazTuru} DN{s.DnMm}",
                        Kategori = "MEDIKALGAZ",
                        Birim = "m",
                        Miktar = s.ToplamUzunlukM,
                        Dn = s.DnMm,
                        Durum = "çözümleme",
                        Kaynak = "MedikalgazCizimMotoru.BoruCoz",
                        BirimFiyat = 0,
                        Kat = ""
                    });
                }

                DurumMetni = $"Medikal gaz boru çözüldü: {sonuclar.Count} segment";
                Log($"Medikal gaz boru çözümleme tamamlandı: {sonuclar.Count} segment işlendi.");
            }
            catch (System.Exception ex)
            {
                Log("Medikal gaz boru çözümleme hatası: " + ex.Message);
                DurumMetni = "Medikal gaz hatası";
                MessageBox.Show("Medikal gaz boru çözümleme hatası:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Medikal gaz çaplandırma — Q1/Q2/V/M4/SAT/N2D/AQSS5 için DN atama.
        /// </summary>
        public void MedikalgazCaplandir()
        {
            try
            {
                DurumMetni = "Medikal gaz çaplandırılıyor...";
                Log("Medikal gaz çaplandırma başlatıldı.");

                // Gerçek seçili nesnelerin uç/merkez noktaları
                var noktalar = SeciliNoktalariAl();
                if (noktalar.Count < 2)
                {
                    MessageBox.Show("En az iki nokta/nesne seçin.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // Segment üret (varsayılan debilerle)
                var segmentler = MedikalgazCizimMotoru.SegmentUret(noktalar);

                // Çaplandırma yap (DN ata)
                MedikalgazCizimMotoru.Caplandir(segmentler, maxBasincKaybiKpaPerMetre: 50.0, C: 140.0);

                // Çap tablosu oluştur
                var capTablosu = MedikalgazCizimMotoru.CapTablosuOlustur(maxBasincKaybiKpaPerMetre: 50.0, C: 140.0);

                // Sonuçları logla
                foreach (var seg in segmentler)
                {
                    string detay = $"Segment: {seg.Id}, L={seg.UzunlukM:F2}m";
                    foreach (var gaz in MedikalgazCizimMotoru.GazTurleri)
                    {
                        double debi = seg.DebiOku(gaz);
                        int? dn = seg.DnOku(gaz);
                        if (debi > 0)
                            detay += $" | {gaz}: Q={debi:F1} L/dk › DN{dn}";
                    }
                    Log(detay);

                    MetrajListesi.Add(new PanelKalem
                    {
                        PozNo = "",
                        Tanim = $"MG Segment {seg.Id}",
                        Kategori = "MEDIKALGAZ",
                        Birim = "m",
                        Miktar = seg.UzunlukM,
                        Dn = seg.Q1_DnMm ?? seg.Q2_DnMm ?? seg.V_DnMm ?? seg.M4_DnMm ?? seg.SAT_DnMm ?? seg.N2D_DnMm ?? seg.AQSS5_DnMm,
                        Durum = "çaplandırma",
                        Kaynak = "MedikalgazCizimMotoru.Caplandir",
                        BirimFiyat = 0,
                        Kat = ""
                    });
                }

                // Çap tablosundan örnek satırları logla
                foreach (var gaz in MedikalgazCizimMotoru.GazTurleri)
                {
                    if (capTablosu.TryGetValue(gaz, out var satirlar))
                    {
                        var ornek = satirlar.Where(s => s.DebiLdk > 0).Take(3).ToList();
                        foreach (var s in ornek)
                        {
                            Log($"Çap Tablosu | {MedikalgazCizimMotoru.GazBasligi(gaz)}: Q={s.DebiLdk} L/dk › DN{s.OnerilenDnMm} (?P={s.BasincKaybiKpaPerMetre:F2} kPa/m)");
                        }
                    }
                }

                DurumMetni = $"Medikal gaz çaplandırıldı: {segmentler.Count} segment, 7 gaz türü";
                Log($"Medikal gaz çaplandırma tamamlandı: {segmentler.Count} segment işlendi.");
            }
            catch (System.Exception ex)
            {
                Log("Medikal gaz çaplandırma hatası: " + ex.Message);
                DurumMetni = "Medikal gaz hatası";
                MessageBox.Show("Medikal gaz çaplandırma hatası:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Mekanik Tesisat Çaplandırma — TÜM PROFİLLER (Yangın, PPR, PVC, Isıtma, TemizSu, AtıkSu, Doğalgaz, BasınçlıHava, Havalandırma, İzolasyon)
        /// DN tabloları, Hazen-Williams / Yerçekimli / Hava hızı kriterleri, Otomatik çap seçimi, CSV/Excel export.
        /// </summary>
        public void MekanikCaplandir()
        {
            try
            {
                DurumMetni = "Mekanik tesisat çaplandırılıyor...";
                Log("Mekanik çaplandırma başlatıldı (Tüm Profiller).");

                // Gerçek seçili nesnelerden ardışık segmentler
                var noktalar = SeciliNoktalariAl();
                if (noktalar.Count < 2)
                {
                    MessageBox.Show("En az iki nokta/nesne seçin.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                var segmentler = new List<MekanikBoruSegmenti>();
                for (int i = 0; i < noktalar.Count - 1; i++)
                {
                    double uzunluk = noktalar[i].Distance(noktalar[i + 1]);
                    if (uzunluk <= 1e-9) continue;
                    segmentler.Add(new MekanikBoruSegmenti
                    {
                        Id = $"SEG-{i + 1:000}",
                        BaslangicDugum = $"N{i}",
                        BitisDugum = $"N{i + 1}",
                        UzunlukM = uzunluk
                    });
                }
                if (segmentler.Count == 0)
                {
                    MessageBox.Show("Seçili nesnelerden ölçülebilir segment çıkmadı.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // Test edilecek profiller (AtıkSu, Havalandırma, İzolasyon hariç - farklı kriterler)
                var testProfiller = new[]
                {
                    TesisatTipi.Yangin,
                    TesisatTipi.PPR,
                    TesisatTipi.PVC,
                    TesisatTipi.Isitma,
                    TesisatTipi.TemizSu,
                    TesisatTipi.Dogalgaz,
                    TesisatTipi.BasincliHava
                };

                foreach (var profil in testProfiller)
                {
                    Log($"=== Profil: {profil} ===");

                    // Profil bazlı parametreler
                    double birimDebiLdk = ProfilBirimDebiAl(profil);
                    double kaynakBasinciBar = ProfilKaynakBasinciAl(profil);
                    double maxDp = MekanikCapTablolari.MaxBasincKaybiKpaPerMetreAl(profil);
                    double C = MekanikCapTablolari.C_KatsayisiAl(profil);

                    // Otomatik çaplandırma
                    var sonuc = OtomatikCaplandirMotoru.Caplandir(
                        segmentler,
                        profil,
                        birimDebiLdk: birimDebiLdk,
                        maxBasincKaybiKpaPerMetre: maxDp,
                        C: C,
                        kaynakBasinciBar: kaynakBasinciBar
                    );

                    // Sonuçları logla ve metraj listesine ekle
                    foreach (var seg in segmentler)
                    {
                        string detay = $"  {seg.Id}: L={seg.UzunlukM:F2}m, Q={seg.DebiLdk:F1} L/dk › DN{seg.DnMm} ({seg.Malzeme}), ?P={seg.BasincKaybiKpaPerMetre:F2} kPa/m";
                        Log(detay);

                        MetrajListesi.Add(new PanelKalem
                        {
                            PozNo = "",
                            Tanim = $"{profil} Boru {seg.Id}",
                            Kategori = profil.ToString(),
                            Birim = "m",
                            Miktar = seg.UzunlukM,
                            Dn = seg.DnMm,
                            Durum = "çaplandırma",
                            Kaynak = "OtomatikCaplandirMotoru.Caplandir",
                            BirimFiyat = 0,
                            Kat = ""
                        });
                    }

                    // Özet
                    Log($"  Toplam ?P: {sonuc.ToplamBasincKaybiKpa:F2} kPa");
                    if (kaynakBasinciBar > 0)
                        Log($"  Kaynak: {kaynakBasinciBar} bar › Uzak Nokta: {sonuc.EnUzakNoktaBasinciKpa / 100.0:F2} bar (Yeterli: {sonuc.KaynakBasinciYeterliMi})");
                    Log($"  Toplam Debi: {sonuc.ToplamDebiLdk:F1} L/dk");

                    // Çap tablosu CSV yaz (temp)
                    string csvTablo = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"{profil}_cap_tablosu.csv");
                    CapExport.CapTablosuCsvYaz(profil, csvTablo, debiArtis: 25.0);
                    Log($"  Çap tablosu: {csvTablo}");

                    // Segment sonuçları CSV yaz
                    string csvSeg = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"{profil}_cap_sonuclari.csv");
                    CapExport.CapSonuclariCsvYaz(segmentler, profil, csvSeg);
                    Log($"  Segment sonuçları: {csvSeg}");
                }

                // Atık Su (Yerçekimli) testi
                Log($"=== Profil: {TesisatTipi.AtikSuDrenaj} (Yerçekimli) ===");
                var atikSegmentler = new List<MekanikBoruSegmenti>
                {
                    new MekanikBoruSegmenti { Id = "ATK-001", BaslangicDugum = "N1", BitisDugum = "N2", UzunlukM = 30.0, DebiLdk = 500 },
                    new MekanikBoruSegmenti { Id = "ATK-002", BaslangicDugum = "N2", BitisDugum = "N3", UzunlukM = 25.0, DebiLdk = 800 },
                    new MekanikBoruSegmenti { Id = "ATK-003", BaslangicDugum = "N3", BitisDugum = "MANHOL", UzunlukM = 20.0, DebiLdk = 1200 }
                };
                var atikSonuc = OtomatikCaplandirMotoru.Caplandir(atikSegmentler, TesisatTipi.AtikSuDrenaj, birimDebiLdk: 0, egim: 0.015);
                foreach (var seg in atikSegmentler)
                {
                    Log($"  {seg.Id}: Q={seg.DebiLdk} L/dk › DN{seg.DnMm} ({seg.Malzeme}), Eğim=1.5%");
                    MetrajListesi.Add(new PanelKalem { PozNo = "", Tanim = $"AtıkSu {seg.Id}", Kategori = "ATIKSU", Birim = "m", Miktar = seg.UzunlukM, Dn = seg.DnMm, Durum = "çaplandırma", Kaynak = "OtomatikCaplandirMotoru", BirimFiyat = 0, Kat = "" });
                }
                CapExport.CapSonuclariCsvYaz(atikSegmentler, TesisatTipi.AtikSuDrenaj, System.IO.Path.Combine(System.IO.Path.GetTempPath(), "AtikSu_cap_sonuclari.csv"));

                // Havalandırma testi
                Log($"=== Profil: {TesisatTipi.Havalandirma} (Hava Hızı) ===");
                var havSegmentler = new List<MekanikBoruSegmenti>
                {
                    new MekanikBoruSegmenti { Id = "HAV-001", BaslangicDugum = "FAN", BitisDugum = "N1", UzunlukM = 15.0 },
                    new MekanikBoruSegmenti { Id = "HAV-002", BaslangicDugum = "N1", BitisDugum = "N2", UzunlukM = 20.0 },
                    new MekanikBoruSegmenti { Id = "HAV-003", BaslangicDugum = "N2", BitisDugum = "DISARI", UzunlukM = 10.0 }
                };
                var havSonuc = OtomatikCaplandirMotoru.Caplandir(havSegmentler, TesisatTipi.Havalandirma, debiM3Saat: 5000);
                foreach (var seg in havSegmentler)
                {
                    double debiLdk = seg.DebiLdk > 0 ? seg.DebiLdk : 5000 * 1000.0 / 60.0 / 3; // approx per segment
                    Log($"  {seg.Id}: Q?{debiLdk:F0} L/dk ({5000/3:F0} m³/sa) › DN{seg.DnMm} ({seg.Malzeme})");
                    MetrajListesi.Add(new PanelKalem { PozNo = "", Tanim = $"Havalandırma {seg.Id}", Kategori = "HAVALANDIRMA", Birim = "m", Miktar = seg.UzunlukM, Dn = seg.DnMm, Durum = "çaplandırma", Kaynak = "OtomatikCaplandirMotoru", BirimFiyat = 0, Kat = "" });
                }
                CapExport.CapSonuclariCsvYaz(havSegmentler, TesisatTipi.Havalandirma, System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Havalandirma_cap_sonuclari.csv"));

                // Birleşik çap tablosu (tüm profiller tek dosya)
                string csvBirlesik = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tum_profiller_cap_tablosu.csv");
                CapExport.TumProfillerCapTablosuCsvYaz(csvBirlesik, debiArtis: 50.0);
                Log($"Birleşik çap tablosu: {csvBirlesik}");

                DurumMetni = $"Mekanik çaplandırma tamamlandı: {testProfiller.Length + 2} profil test edildi";
                Log($"Mekanik çaplandırma tamamlandı — Tüm profiller işlendi.");
            }
            catch (System.Exception ex)
            {
                Log("Mekanik çaplandırma hatası: " + ex.Message);
                DurumMetni = "Mekanik çaplandırma hatası";
                MessageBox.Show("Mekanik çaplandırma hatası:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Profil için tipik birim cihaz debisi (L/dk).
        /// </summary>
        private static double ProfilBirimDebiAl(TesisatTipi profil)
        {
            switch (profil)
            {
                case TesisatTipi.Yangin: return 80.0;    // Sprinkler
                case TesisatTipi.PPR: return 15.0;      // Musluk/duş
                case TesisatTipi.PVC: return 20.0;      // Basınçlı su çıkışı
                case TesisatTipi.Isitma: return 10.0;   // Radyatör
                case TesisatTipi.TemizSu: return 12.0;  // Musluk
                case TesisatTipi.Dogalgaz: return 5.0;  // Cihaz
                case TesisatTipi.BasincliHava: return 50.0; // Pnömatik cihaz
                default: return 10.0;
            }
        }

        /// <summary>
        /// Profil için tipik kaynak basıncı (bar).
        /// </summary>
        private static double ProfilKaynakBasinciAl(TesisatTipi profil)
        {
            switch (profil)
            {
                case TesisatTipi.Yangin: return 10.0;    // Yangın pompası
                case TesisatTipi.PPR: return 4.0;        // Su basıncı artırıcı
                case TesisatTipi.PVC: return 6.0;        // Şehir suyu / pompa
                case TesisatTipi.Isitma: return 2.5;     // Kombi / merkezi
                case TesisatTipi.TemizSu: return 3.0;    // Şehir suyu
                case TesisatTipi.Dogalgaz: return 0.3;   // 300 mbar
                case TesisatTipi.BasincliHava: return 8.0; // Kompresör
                default: return 0.0;
            }
        }

        /// <summary>
        /// Boru numaralandırma (OtomatikNumaralandir) — metraj listesindeki boru kalemlerini numaralandırır.
        /// </summary>
        public void BoruNumaralandir()
        {
            if (_tumKalemler.Count == 0)
            {
                Log("Numaralandırılacak kalem yok.");
                DurumMetni = "Kalem yok";
                return;
            }

            try
            {
                // Sadece boru kalemlerini al (kategori veya tanımda "BORU" veya "DN" geçenler)
                var boruKalemler = _tumKalemler
                    .Where(k => (k.Kategori ?? "").IndexOf("BORU", StringComparison.OrdinalIgnoreCase) >= 0
                             || (k.Tanim ?? "").IndexOf("BORU", StringComparison.OrdinalIgnoreCase) >= 0
                             || (k.Tanim ?? "").IndexOf("DN", StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToList();

                if (boruKalemler.Count == 0)
                {
                    Log("Boru kalemi bulunamadı (kategori/tanim içinde BORU/DN ara).");
                    DurumMetni = "Boru kalemi yok";
                    return;
                }

                // BoruSegment'e dönüştür
                var segmentler = boruKalemler.Select(k => new BoruSegment
                {
                    Id = k.PozNo ?? Guid.NewGuid().ToString("N").Substring(0, 8),
                    BaslangicDugum = "N" + Guid.NewGuid().ToString("N").Substring(0, 4),
                    BitisDugum = "N" + Guid.NewGuid().ToString("N").Substring(0, 4),
                    UzunlukM = k.Miktar,
                    DnMm = k.Dn ?? 25
                }).ToList();

                var sonuc = OcNumaralandir.Numaralandir(segmentler, "P-", 1);

                // Sonuçları metraj listesine ekle (veya güncelle)
                foreach (var bn in sonuc.Numaralar)
                {
                    var eslesen = _tumKalemler.FirstOrDefault(k => k.Tanim != null && k.Tanim.Contains($"DN{bn.Dn}"));
                    if (eslesen != null)
                    {
                        eslesen.PozNo = bn.Id;
                        eslesen.Tanim = bn.Etiket;
                    }
                    else
                    {
                        MetrajListesi.Add(new PanelKalem
                        {
                            PozNo = bn.Id,
                            Tanim = bn.Etiket,
                            Kategori = "BORU",
                            Birim = "m",
                            Miktar = bn.Uzunluk,
                            Dn = bn.Dn,
                            Durum = "numaralandırıldı",
                            Kaynak = "OcNumaralandir.OtomatikNumaralandir",
                            BirimFiyat = 0,
                            Kat = ""
                        });
                    }
                }

                Log($"Boru numaralandırma: {sonuc.ToplamSegment} segment, toplam {sonuc.ToplamUzunlukM} m");
                DurumMetni = $"Numaralandırıldı: {sonuc.ToplamSegment} boru";

                if (sonuc.Uyarilar.Count > 0)
                {
                    foreach (var u in sonuc.Uyarilar) Log("Uyarı: " + u);
                }
            }
            catch (System.Exception ex)
            {
                Log("Boru numaralandırma hatası: " + ex.Message);
                DurumMetni = "Numaralandırma hatası";
            }
        }

        /// <summary>
        /// Select Simile — boru numaralarını filtreler/seçer.
        /// Parametre olarak seçim kriteri alır: "all", "dn:50", "uzunluk>10", "id:P-0001", "secili" vb.
        /// </summary>
        public void SelectSimile()
        {
            if (CadYonlendir("MPSELECTSIMILE", "SelectSimile")) return;
            if (_tumKalemler.Count == 0)
            {
                Log("Seçilecek kalem yok.");
                DurumMetni = "Kalem yok";
                return;
            }

            try
            {
                // Mevcut boru numaralarını topla (PozNo'su "P-" ile başlayanlar)
                var boruNumaralari = _tumKalemler
                    .Where(k => !string.IsNullOrEmpty(k.PozNo) && k.PozNo.StartsWith("P-", StringComparison.OrdinalIgnoreCase))
                    .Select(k => new BoruNumarasi
                    {
                        Id = k.PozNo,
                        Baslangic = "",
                        Bitis = "",
                        Uzunluk = k.Miktar,
                        Dn = k.Dn ?? 0,
                        SiraNo = 0,
                        Etiket = k.Tanim ?? "",
                        Secili = false
                    })
                    .ToList();

                if (boruNumaralari.Count == 0)
                {
                    Log("Numaralı boru kalemi yok (PozNo P- ile başlamalı).");
                    DurumMetni = "Numaralı boru yok";
                    return;
                }

                // Demo: DN50'leri seç
                var secim = "dn:50";
                var secilenler = OcNumaralandir.SelectSimile(boruNumaralari, secim);

                var ozet = OcNumaralandir.SeciliOzet(boruNumaralari);

                Log($"Select Simile [{secim}]: {secilenler.Count} boru seçildi (Toplam: {ozet.Adet} adet, {ozet.ToplamUzunluk} m)");
                DurumMetni = $"Seçim: {secilenler.Count} boru (DN50)";

                // Seçilenleri metraj listesinde vurgula (Durum = "seçili")
                foreach (var sn in secilenler)
                {
                    var k = _tumKalemler.FirstOrDefault(x => x.PozNo == sn.Id);
                    if (k != null) k.Durum = "seçili";
                }
                FiltreyiUygula(AramaMetni); // Listeyi yenile
            }
            catch (System.Exception ex)
            {
                Log("Select Simile hatası: " + ex.Message);
                DurumMetni = "Select Simile hatası";
            }
        }

        /// <summary>
        /// Entity Secim — AutoCAD entity'lerini seçer ve filtreler (Select Simile mantığı).
        /// Gerçek AutoCAD API çağrısı YOK, sadece veri modeli test/demo amaçlı.
        /// Parametre: "all", "layer:FIRE", "blok:SPR*", "dn:50", "tip:LINE", "uzunluk>10", "secili" vb.
        /// </summary>
        public void EntitySec()
        {
            if (CadYonlendir("MPENTITYSEC", "Entity özeti")) return;
            try
            {
                DurumMetni = "Entity seçimi başlatılıyor...";
                Log("EntitySec: Seçim motoru test ediliyor (demo veriyle).");

                // Demo entity listesi oluştur (gerçekte AutoCAD'dan SecimMotoru.SecimSetiAl() ile gelirdi)
                var demoSecimler = new List<EntitySecim>
                {
                    new EntitySecim { Handle = "H1", Layer = "FIRE-SPRKL", BlokAdi = "", Tip = "LINE", Konum = new Point2D(0, 0), Uzunluk = 10.5, Dn = 50 },
                    new EntitySecim { Handle = "H2", Layer = "FIRE-SPRKL", BlokAdi = "", Tip = "LINE", Konum = new Point2D(10, 0), Uzunluk = 15.0, Dn = 50 },
                    new EntitySecim { Handle = "H3", Layer = "FIRE-PIPE", BlokAdi = "", Tip = "LWPOLYLINE", Konum = new Point2D(0, 10), Uzunluk = 20.0, Dn = 65 },
                    new EntitySecim { Handle = "H4", Layer = "SPRINKLER", BlokAdi = "SPRKL-HEAD", Tip = "BLOCKREF", Konum = new Point2D(5, 5), Uzunluk = 0, Dn = 25 },
                    new EntitySecim { Handle = "H5", Layer = "SPRINKLER", BlokAdi = "SPRKL-HEAD", Tip = "BLOCKREF", Konum = new Point2D(15, 5), Uzunluk = 0, Dn = 25 },
                    new EntitySecim { Handle = "H6", Layer = "VALVE", BlokAdi = "VALVE-GATE", Tip = "BLOCKREF", Konum = new Point2D(20, 0), Uzunluk = 0, Dn = 80 }
                };

                // 1) Tümünü seç
                var allSecim = SecimMotoru.SelectSimile(demoSecimler, "all");
                Log($"EntitySec [all]: {allSecim.Count} entity seçildi.");

                // 2) Layer filtresi: FIRE*
                var fireSecim = SecimMotoru.SelectSimile(demoSecimler, "layer:FIRE*");
                Log($"EntitySec [layer:FIRE*]: {fireSecim.Count} entity seçildi.");

                // 3) Blok filtresi: SPRKL*
                var blokSecim = SecimMotoru.SelectSimile(demoSecimler, "blok:SPRKL*");
                Log($"EntitySec [blok:SPRKL*]: {blokSecim.Count} entity seçildi.");

                // 4) DN filtresi: 50
                var dnSecim = SecimMotoru.SelectSimile(demoSecimler, "dn:50");
                Log($"EntitySec [dn:50]: {dnSecim.Count} entity seçildi.");

                // 5) Tip filtresi: LINE
                var tipSecim = SecimMotoru.SelectSimile(demoSecimler, "tip:LINE");
                Log($"EntitySec [tip:LINE]: {tipSecim.Count} entity seçildi.");

                // 6) Uzunluk filtresi: >10
                var uzunSecim = SecimMotoru.SelectSimile(demoSecimler, "uzunluk>10");
                Log($"EntitySec [uzunluk>10]: {uzunSecim.Count} entity seçildi.");

                // 7) Secili modu: önceki seçimi koru
                var seciliSecim = SecimMotoru.SelectSimile(demoSecimler, "secili");
                Log($"EntitySec [secili]: {seciliSecim.Count} entity hala seçili.");

                // Özet
                var ozet = SecimMotoru.SeciliOzet(demoSecimler);
                Log($"EntitySec Özet: {ozet.Adet} adet, {ozet.ToplamUzunluk} m, Toplam DN: {ozet.ToplamDn}");

                // DN özeti
                var dnOzet = SecimMotoru.DnOzeti(demoSecimler);
                foreach (var kvp in dnOzet)
                {
                    Log($"  DN{kvp.Key}: {kvp.Value.Adet} adet, {kvp.Value.ToplamUzunluk} m");
                }

                // Layer özeti
                var layerOzet = SecimMotoru.LayerOzeti(demoSecimler);
                foreach (var kvp in layerOzet)
                {
                    Log($"  Layer {kvp.Key}: {kvp.Value.Adet} adet, {kvp.Value.ToplamUzunluk} m");
                }

                // FiltreliSecim demo (SecimFiltre sınıfıyla)
                var filtre = new SecimFiltre { Layer = "FIRE*", Dn = 50 };
                var filtreliSonuc = SecimMotoru.Filtrele(demoSecimler, filtre);
                Log($"EntitySec FiltreliSecim [Layer=FIRE*, DN=50]: {filtreliSonuc.Count} entity.");

                DurumMetni = $"Entity seçimi demo tamamlandı: {demoSecimler.Count} entity işlendi.";
                Log("EntitySec tamamlandı (demo).");
            }
            catch (System.Exception ex)
            {
                Log("EntitySec hatası: " + ex.Message);
                DurumMetni = "EntitySec hatası";
            }
        }

        /// <summary>
        /// Sonuç seçim tablosu oluşturur ve loglar.
        /// </summary>
        public void SonucSecimTablosuOlustur()
        {
            try
            {
                var parametreler = new Dictionary<string, string>
                {
                    { "DN65", "Sprinkler" },
                    { "Vana", "DN50" }
                };
                var katalog = new List<BomMalzemeKatalog>();
                var tablo = MetrajPanel.Core.Motor.OcRapor.SonucSecimTablosuOlustur(parametreler, katalog);
                foreach (var satir in tablo)
                {
                    Log($"Sonuç Seçim | {satir.Parametre}: {satir.Deger} › {satir.OnerilenMalzemeKodu} ({satir.OnerilenMalzemeAdi})");
                }
                DurumMetni = $"Sonuç seçim tablosu: {tablo.Count} satır";
            }
            catch (System.Exception ex)
            {
                Log("Sonuç seçim tablosu hatası: " + ex.Message);
                DurumMetni = "Sonuç seçim tablosu hatası";
            }
        }

        /// <summary>
        /// Şema raporu oluşturur ve loglar.
        /// </summary>
        public void SemaRaporuOlustur()
        {
            try
            {
                var segmentler = new List<MedikalgazBoruSegmenti>();
                var sonuclar = new List<BoruCozumSonuc>();
                var rapor = MetrajPanel.Core.Motor.OcRapor.SemaRaporuOlustur(segmentler, sonuclar);
                Log($"Şema Raporu | {rapor.Satirlar.Count} satır, {rapor.Ozet.ToplamUzunlukM} m toplam");
                DurumMetni = $"Şema raporu: {rapor.Satirlar.Count} satır";
            }
            catch (System.Exception ex)
            {
                Log("Şema raporu hatası: " + ex.Message);
                DurumMetni = "Şema raporu hatası";
            }
        }

        /// <summary>
        /// Seçim tablosunu veya şema raporunu Excel'e aktarır.
        /// </summary>
        public void RaporExcelAktar()
        {
            try
            {
                var dlg = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "Excel Dosyası (*.xlsx)|*.xlsx",
                    FileName = "Rapor.xlsx"
                };
                if (dlg.ShowDialog() == true)
                {
                    var parametreler = new Dictionary<string, string> { { "DN65", "Sprinkler" } };
                    var katalog = new List<BomMalzemeKatalog>();
                    var tablo = MetrajPanel.Core.Motor.OcRapor.SonucSecimTablosuOlustur(parametreler, katalog);
                    MetrajPanel.Core.Motor.OcRapor.ExcelAktar_SonucSecimTablosu(tablo, dlg.FileName);
                    Log("Rapor Excel'e aktarıldı: " + dlg.FileName);
                    DurumMetni = "Rapor Excel'e aktarıldı";
                    MessageBox.Show("Rapor Excel'e aktarıldı.", "Bilgi", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (System.Exception ex)
            {
                Log("Rapor Excel aktarım hatası: " + ex.Message);
                DurumMetni = "Rapor Excel aktarım hatası";
            }
        }

        /// <summary>
        /// Seçim tablosunu veya şema raporunu CSV'ye aktarır (UTF-8, Excel Interop gerektirmez).
        /// </summary>
        public void RaporCsvAktar()
        {
            try
            {
                var dlg = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "CSV Dosyası (*.csv)|*.csv",
                    FileName = "Rapor.csv"
                };
                if (dlg.ShowDialog() == true)
                {
                    var parametreler = new Dictionary<string, string> { { "DN65", "Sprinkler" } };
                    var katalog = new List<BomMalzemeKatalog>();
                    var tablo = MetrajPanel.Core.Motor.OcRapor.SonucSecimTablosuOlustur(parametreler, katalog);
                    MetrajPanel.Core.Motor.OcRapor.CsvAktar_SonucSecimTablosu(tablo, dlg.FileName);
                    Log("Rapor CSV'ye aktarıldı: " + dlg.FileName);
                    DurumMetni = "Rapor CSV'ye aktarıldı";
                    MessageBox.Show("Rapor CSV'ye aktarıldı (UTF-8, Excel Interop gerekmez).", "Bilgi", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (System.Exception ex)
            {
                Log("Rapor CSV aktarım hatası: " + ex.Message);
                DurumMetni = "Rapor CSV aktarım hatası";
            }
        }

        /// <summary>
        /// Projeyi JSON olarak kaydeder (.mty uzantılı).
        /// </summary>
        public void ProjeKaydet()
        {
            try
            {
                var dlg = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "MTY Proje Dosyası (*.mty)|*.mty",
                    FileName = "Proje.mty"
                };
                if (dlg.ShowDialog() == true)
                {
                    var proje = new ProjeBilgisi
                    {
                        Ad = System.IO.Path.GetFileNameWithoutExtension(dlg.FileName),
                        DosyaYolu = "",
                        Katlar = new List<string>(),
                        Ekipmanlar = new List<EkipmanKalem>(),
                        Notlar = "Metraj panel projesi"
                    };
                    bool basarili = ProjeIslemleri.ProjeKaydet(proje, dlg.FileName);
                    if (basarili)
                    {
                        Log("Proje kaydedildi: " + dlg.FileName);
                        DurumMetni = "Proje kaydedildi";
                        MessageBox.Show("Proje kaydedildi.", "Bilgi", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    else
                    {
                        Log("Proje kaydedilemedi.");
                        DurumMetni = "Proje kaydedilemedi";
                    }
                }
            }
            catch (System.Exception ex)
            {
                Log("Proje kaydetme hatası: " + ex.Message);
                DurumMetni = "Proje kaydetme hatası";
            }
        }

        /// <summary>
        /// Projeyi JSON dosyasından açar.
        /// </summary>
        public void ProjeAc()
        {
            try
            {
                var dlg = new Microsoft.Win32.OpenFileDialog
                {
                    Filter = "MTY Proje Dosyası (*.mty)|*.mty"
                };
                if (dlg.ShowDialog() == true)
                {
                    var proje = ProjeIslemleri.ProjeAc(dlg.FileName);
                    if (proje != null)
                    {
                        Log($"Proje açıldı: {proje.Ad} ({proje.Katlar.Count} kat, {proje.Ekipmanlar.Count} ekipman)");
                        DurumMetni = $"Proje açıldı: {proje.Ad}";
                        MessageBox.Show($"Proje açıldı: {proje.Ad}", "Bilgi", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    else
                    {
                        Log("Proje açılamadı.");
                        DurumMetni = "Proje açılamadı";
                    }
                }
            }
            catch (System.Exception ex)
            {
                Log("Proje açma hatası: " + ex.Message);
                DurumMetni = "Proje açma hatası";
            }
        }

        /// <summary>
        /// Klasördeki tüm .mty dosyalarını listeler.
        /// </summary>
        public void ProjeListele()
        {
            try
            {
                var dlg = new Microsoft.Win32.OpenFileDialog
                {
                    Filter = "MTY Proje Dosyası (*.mty)|*.mty",
                    CheckFileExists = false
                };
                if (dlg.ShowDialog() == true)
                {
                    string klasor = System.IO.Path.GetDirectoryName(dlg.FileName);
                    var projeler = ProjeIslemleri.ProjeListele(klasor);
                    foreach (var p in projeler)
                    {
                        Log($"Proje: {p.Ad} | {p.Katlar.Count} kat | {p.Ekipmanlar.Count} ekipman");
                    }
                    DurumMetni = $"{projeler.Count} proje bulundu";
                    MessageBox.Show($"{projeler.Count} proje bulundu:\n" + string.Join("\n", projeler.Select(p => p.Ad)), "Projeler", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (System.Exception ex)
            {
                Log("Proje listeleme hatası: " + ex.Message);
                DurumMetni = "Proje listeleme hatası";
            }
        }

        /// <summary>
        /// 2D/3D görünüm yönünü değiştirir ve test verisiyle görüntü üretir.
        /// </summary>
        public void GorunumDegistir()
        {
            try
            {
                DurumMetni = "Görünüm üretiliyor...";
                Log("Görünüm değiştirme başlatıldı.");

                // Test noktaları: basit 3D küp köşeleri
                var noktalar3D = new List<Point3D>
                {
                    new Point3D(0, 0, 0),
                    new Point3D(10, 0, 0),
                    new Point3D(10, 10, 0),
                    new Point3D(0, 10, 0),
                    new Point3D(0, 0, 5),
                    new Point3D(10, 0, 5),
                    new Point3D(10, 10, 5),
                    new Point3D(0, 10, 5)
                };

                // Mevcut metraj verisinden de nokta üretebiliriz
                if (_tumKalemler.Count > 0)
                {
                    // Basit: miktarları X,Y olarak kullan, Z=0
                    noktalar3D = _tumKalemler
                        .Where(k => k.Miktar > 0)
                        .Select(k => new Point3D(k.Miktar, k.Miktar * 0.5, 0))
                        .Take(20)
                        .ToList();
                    if (noktalar3D.Count == 0)
                    {
                        noktalar3D = new List<Point3D>
                        {
                            new Point3D(0, 0, 0),
                            new Point3D(10, 0, 0),
                            new Point3D(10, 10, 0),
                            new Point3D(0, 10, 0)
                        };
                    }
                }

                // Dört görünüm yönü için test
                var yonler = new[] { GorunumYonu.Ustten, GorunumYonu.Karsidan, GorunumYonu.Soldan, GorunumYonu.Izometrik };
                foreach (var yon in yonler)
                {
                    var ayarlar = new GorunumAyarlari { Yon = yon, Olcek = 1.0 };
                    var sonuc = OcGorunum.GorunumUret(noktalar3D, ayarlar);
                    Log($"Görünüm [{yon}]: {sonuc.Noktalar2D.Count} nokta 2D'ye projeksiyon yapıldı. UCS Orjin: {sonuc.KullanilanUCS.Orjin}, Yön Vektörü: {sonuc.KullanilanUCS.YonVektoru}");
                }

                // Varsayılan (üstten) görünümü detaylı logla
                var varsayilanAyar = new GorunumAyarlari { Yon = GorunumYonu.Ustten, Olcek = 1.0 };
                var varsayilanSonuc = OcGorunum.GorunumUret(noktalar3D, varsayilanAyar);
                foreach (var p in varsayilanSonuc.Noktalar2D.Take(5))
                    Log($"  2D Nokta: ({p.X:F2}, {p.Y:F2})");

                DurumMetni = "Görünüm üretildi: 4 yön test edildi";
                Log("Görünüm değiştirme tamamlandı.");
            }
            catch (System.Exception ex)
            {
                Log("Görünüm değiştirme hatası: " + ex.Message);
                DurumMetni = "Görünüm hatası";
                MessageBox.Show("Görünüm değiştirme hatası:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// UCS (Kullanıcı Koordinat Sistemi) ayarlarını yapar ve test eder.
        /// </summary>
        public void UCSIAyarla()
        {
            try
            {
                DurumMetni = "UCS ayarlanıyor...";
                Log("UCS ayarlama başlatıldı.");

                // Test noktaları
                var noktalar3D = new List<Point3D>
                {
                    new Point3D(0, 0, 0),
                    new Point3D(10, 0, 0),
                    new Point3D(10, 10, 0),
                    new Point3D(0, 10, 0),
                    new Point3D(5, 5, 5)
                };

                // 1. Varsayılan UCS (Dünya)
                var ucsDunya = UCSIDegerleri.Varsayilan;
                Log($"Varsayılan UCS: Orjin={ucsDunya.Orjin}, Yön={ucsDunya.YonVektoru}, X={ucsDunya.XEksen}, Y={ucsDunya.YEksen}, Z={ucsDunya.ZEksen}");

                // 2. Özel UCS: orjin kaydırılmış, döndürülmüş, ölçekli
                var ucsOzel = UCSIDegerleri.Olustur(
                    GorunumYonu.Izometrik,
                    orjin: new Point3D(100, 200, 0),
                    acisal: new Point3D(0, 0, 45), // 45° Z etrafında
                    olcek: new Point3D(2.0, 2.0, 1.0)
                );
                Log($"Özel UCS (İzometrik+45°+Ölçek2x): Orjin={ucsOzel.Orjin}, Yön={ucsOzel.YonVektoru}, X={ucsOzel.XEksen}, Y={ucsOzel.YEksen}");

                // 3. Nokta dönüşümü test et
                var testNokta = new Point3D(10, 10, 5);
                var p2dDunya = OcGorunum.NoktaDonustur(testNokta, ucsDunya, 1.0);
                var p2dOzel = OcGorunum.NoktaDonustur(testNokta, ucsOzel, 1.0);
                Log($"Nokta {testNokta} -> Dünya 2D: ({p2dDunya.X:F2}, {p2dDunya.Y:F2})");
                Log($"Nokta {testNokta} -> Özel 2D: ({p2dOzel.X:F2}, {p2dOzel.Y:F2})");

                // 4. Görünüm ayarları ile UCS kombinasyonu
                var ayarlar = new GorunumAyarlari
                {
                    Yon = GorunumYonu.Karsidan,
                    UCSI = ucsOzel,
                    Olcek = 0.5
                };
                var sonuc = OcGorunum.GorunumUret(noktalar3D, ayarlar);
                Log($"Görünüm [Karsidan + Özel UCS + Ölçek0.5]: {sonuc.Noktalar2D.Count} nokta");
                foreach (var p in sonuc.Noktalar2D)
                    Log($"  2D: ({p.X:F2}, {p.Y:F2})");

                // 5. UCS Matrisi hesapla
                var matris = OcGorunum.UCSMatrisHesapla(ucsOzel);
                Log($"UCS Matrisi (4x4):");
                for (int i = 0; i < 4; i++)
                {
                    Log($"  [{matris[0, i]:F3}, {matris[1, i]:F3}, {matris[2, i]:F3}, {matris[3, i]:F3}]");
                }

                // 6. Ters projeksiyon test
                var geri3d = ucsOzel.TersProjeKta3D(new Point2D(5, 5), 2.5);
                Log($"Ters projeksiyon 2D(5,5) derinlik=2.5 -> 3D: {geri3d}");

                DurumMetni = "UCS ayarlandı ve test edildi";
                Log("UCS ayarlama tamamlandı.");
            }
            catch (System.Exception ex)
            {
                Log("UCS ayarlama hatası: " + ex.Message);
                DurumMetni = "UCS hatası";
                MessageBox.Show("UCS ayarlama hatası:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Borla (Çize › H çekme) — tek boru hattı çizer ve metraj listesine ekler.
        /// Demo verisiyle test amaçlı çalışır.
        /// </summary>
        public void Borla()
        {
            if (CadYonlendir("MPBORLA", "Borla (tek hat)")) return;
            try
            {
                DurumMetni = "Borla (tek hat) başlatılıyor...";
                Log("Borla: Tek boru hattı çizimi başlatıldı (demo).");

                // Demo: L şeklinde boru hattı
                var baslangic = new Point2D(0, 0);
                var kose1 = new Point2D(10, 0);
                var bitis = new Point2D(10, 5);

                var hatt = BorlamaMotoru.HattCiz(
                    baslangic,
                    bitis,
                    dn: 50,
                    kat: "Zemin",
                    aralikNoktalari: new[] { kose1 },
                    gazTuru: "O2",
                    debiLdk: 12.5);

                Log($"Borla: Hatt oluşturuldu — Id={hatt.Id}, Nokta={hatt.Noktalar.Count}, DN={hatt.Dn}, Kat={hatt.Kat}, Uzunluk={hatt.Uzunluk:F2} m, Gaz={hatt.GazTuru}, Debi={hatt.DebiLdk} L/dk");

                // Metraj listesine ekle
                MetrajListesi.Add(new PanelKalem
                {
                    PozNo = hatt.Id,
                    Tanim = $"Boru DN{hatt.Dn} {hatt.GazTuru}",
                    Kategori = "BORU",
                    Birim = "m",
                    Miktar = Math.Round(hatt.Uzunluk, 2),
                    Dn = hatt.Dn,
                    Durum = "borla",
                    Kaynak = "BorlamaMotoru.HattCiz",
                    BirimFiyat = 0,
                    Kat = hatt.Kat
                });

                // Metraj kalemine de çevir (Liste)
                var metraj = BorlamaMotoru.HatlardanMetraj(new[] { hatt });
                foreach (var m in metraj)
                {
                    Log($"Metraj: {m.Ad} | {m.Miktar} {m.Birim} | DN{m.Dn} | Kat={hatt.Kat}");
                }

                DurumMetni = $"Borla tamamlandı: {hatt.Id} ({hatt.Uzunluk:F2} m)";
                Log("Borla tamamlandı.");
            }
            catch (System.Exception ex)
            {
                Log("Borla hatası: " + ex.Message);
                DurumMetni = "Borla hatası";
                MessageBox.Show("Borla hatası:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Çoklu Borla — birden fazla boru hattı tek seferde çizer, birleştirir, keser.
        /// Demo verisiyle test amaçlı çalışır.
        /// </summary>
        public void CokluBorla()
        {
            if (CadYonlendir("MPCOKLUBORLA", "Çoklu borla")) return;
            try
            {
                DurumMetni = "Çoklu borla başlatılıyor...";
                Log("CokluBorla: Çoklu boru hattı çizimi başlatıldı (demo).");

                // Demo girdiler: 3 hat
                var girdiler = new List<BorlamaMotoru.HattGirdisi>
                {
                    new BorlamaMotoru.HattGirdisi
                    {
                        Baslangic = new Point2D(0, 0),
                        Bitis = new Point2D(10, 0),
                        Dn = 50,
                        Kat = "Zemin",
                        GazTuru = "O2",
                        DebiLdk = 12.5
                    },
                    new BorlamaMotoru.HattGirdisi
                    {
                        Baslangic = new Point2D(10, 0),  // Uç uca birleşecek
                        Bitis = new Point2D(10, 10),
                        Dn = 50,
                        Kat = "Zemin",
                        GazTuru = "O2",
                        DebiLdk = 12.5
                    },
                    new BorlamaMotoru.HattGirdisi
                    {
                        Baslangic = new Point2D(20, 0),  // Ayrı hat (birleşmez)
                        Bitis = new Point2D(20, 10),
                        Dn = 65,
                        Kat = "Zemin",
                        GazTuru = "N2O",
                        DebiLdk = 8.3
                    }
                };

                var hatlar = BorlamaMotoru.CokluHattCiz(girdiler);
                Log($"CokluBorla: {hatlar.Count} hat çizildi (birleştirme öncesi).");

                foreach (var h in hatlar)
                {
                    Log($"  Hatt: Id={h.Id}, Nokta={h.Noktalar.Count}, DN={h.Dn}, Kat={h.Kat}, Uzunluk={h.Uzunluk:F2} m, Gaz={h.GazTuru}");
                    MetrajListesi.Add(new PanelKalem
                    {
                        PozNo = h.Id,
                        Tanim = $"Boru DN{h.Dn} {h.GazTuru}",
                        Kategori = "BORU",
                        Birim = "m",
                        Miktar = Math.Round(h.Uzunluk, 2),
                        Dn = h.Dn,
                        Durum = "coklu-borla",
                        Kaynak = "BorlamaMotoru.CokluHattCiz",
                        BirimFiyat = 0,
                        Kat = h.Kat
                    });
                }

                // Birleştirme (HattBirlestir) — 1. ve 2. hat uç uca, DN/Kat aynı › birleşmeli
                var birlesik = BorlamaMotoru.HattBirlestir(hatlar, tolerans: 0.01);
                Log($"HattBirlestir: {hatlar.Count} -> {birlesik.Count} hat (DN/Kat aynı uç uca birleşti).");

                foreach (var h in birlesik)
                {
                    Log($"  Birleşik: Id={h.Id}, Nokta={h.Noktalar.Count}, Uzunluk={h.Uzunluk:F2} m");
                    MetrajListesi.Add(new PanelKalem
                    {
                        PozNo = h.Id,
                        Tanim = $"Boru DN{h.Dn} {h.GazTuru} (birleşik)",
                        Kategori = "BORU",
                        Birim = "m",
                        Miktar = Math.Round(h.Uzunluk, 2),
                        Dn = h.Dn,
                        Durum = "birlesik",
                        Kaynak = "BorlamaMotoru.HattBirlestir",
                        BirimFiyat = 0,
                        Kat = h.Kat
                    });
                }

                // Kesme (HattKes) — 1. birleşik hati ortadan kes
                if (birlesik.Count > 0)
                {
                    var kesilecek = birlesik[0];
                    var kesmeNoktasi = new Point2D(5, 5); // 1. hat: (0,0)-(10,0)-(10,10), orta ~ (5,5) civarı
                    var (onceki, sonraki) = BorlamaMotoru.HattKes(kesilecek, kesmeNoktasi, tolerans: 0.01);

                    if (onceki != null && sonraki != null)
                    {
                        Log($"HattKes: {kesilecek.Id} -> {onceki.Id} (L={onceki.Uzunluk:F2}m) + {sonraki.Id} (L={sonraki.Uzunluk:F2}m)");
                        MetrajListesi.Add(new PanelKalem
                        {
                            PozNo = onceki.Id,
                            Tanim = $"Boru DN{onceki.Dn} {onceki.GazTuru} (kesik-önceki)",
                            Kategori = "BORU",
                            Birim = "m",
                            Miktar = Math.Round(onceki.Uzunluk, 2),
                            Dn = onceki.Dn,
                            Durum = "kesik",
                            Kaynak = "BorlamaMotoru.HattKes",
                            BirimFiyat = 0,
                            Kat = onceki.Kat
                        });
                        MetrajListesi.Add(new PanelKalem
                        {
                            PozNo = sonraki.Id,
                            Tanim = $"Boru DN{sonraki.Dn} {sonraki.GazTuru} (kesik-sonraki)",
                            Kategori = "BORU",
                            Birim = "m",
                            Miktar = Math.Round(sonraki.Uzunluk, 2),
                            Dn = sonraki.Dn,
                            Durum = "kesik",
                            Kaynak = "BorlamaMotoru.HattKes",
                            BirimFiyat = 0,
                            Kat = sonraki.Kat
                        });
                    }
                    else
                    {
                        Log("HattKes: Kesme noktası hat üzerinde değil, atlandı.");
                    }
                }

                DurumMetni = $"Çoklu borla tamamlandı: {hatlar.Count} çizdi, {birlesik.Count} birleşti";
                Log("CokluBorla tamamlandı.");
            }
            catch (System.Exception ex)
            {
                Log("CokluBorla hatası: " + ex.Message);
                DurumMetni = "Çoklu borla hatası";
                MessageBox.Show("Çoklu borla hatası:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>Demo: vana ekler.</summary>
        public void VanaEkle()
        {
            if (CadYonlendir("MPVANA", "Vana ekle")) return;
            try
            {
                var v = VanaMotoru.Ekle(VanaTesisatProfili.Yangin, VanaTipi.NRV, 50, "Demo-Kat1", 1, "NRV-50", "Demo vana");
                Log($"Vana eklendi: {v.Tip} DN{v.DN}");
                DurumMetni = "Vana eklendi";
            }
            catch (System.Exception ex) { Log("VanaEkle hatası: " + ex.Message); }
        }

        /// <summary>Demo: kelepçe ekler.</summary>
        public void KelepceEkle()
        {
            if (CadYonlendir("MPKELEPCE", "Kelepçe ekle")) return;
            try
            {
                var k = VanaMotoru.KelepceEkle(VanaTesisatProfili.Yangin, "Demo Kelepçe", "Kelepce", 100, "Demo-Bodrum", 1);
                Log($"Kelepçe eklendi: {k.Ad} DN{k.DN}");
                DurumMetni = "Kelepçe eklendi";
            }
            catch (System.Exception ex) { Log("KelepceEkle hatası: " + ex.Message); }
        }

        /// <summary>Demo: jant/fitting ekler.</summary>
        public void JantEkle()
        {
            if (CadYonlendir("MPJANT", "Jant ekle")) return;
            try
            {
                JantMotoru.Ekle(JantTesisatProfili.Yangin, JantTipi.Dirsek, 50, new Point2D(0, 0), 2, "Demo fitting");
                Log("Jant eklendi: Dirsek DN50");
                DurumMetni = "Jant eklendi";
            }
            catch (System.Exception ex) { Log("JantEkle hatası: " + ex.Message); }
        }

    }

    /// <summary>
    /// Metraj listesi kalemi.
    /// </summary>
    public class PanelKalem
    {
        public string PozNo { get; set; } = string.Empty;
        public string Tanim { get; set; } = string.Empty;
        public string Kategori { get; set; } = string.Empty;
        public string Birim { get; set; } = string.Empty;
        public double Miktar { get; set; }
        public int? Dn { get; set; }
        public string Bmk { get; set; } = string.Empty;
        public string Durum { get; set; } = string.Empty;
        public string Kaynak { get; set; } = string.Empty;
        public double BirimFiyat { get; set; }
        public string Kat { get; set; } = string.Empty;
        /// <summary>Ham blok adı (katalog eşleşmesi Tanim'ı değiştirse de bu korunur). Sembol öğretmede kullanılır.</summary>
        public string BlokAdi { get; set; } = string.Empty;
        /// <summary>Nesnenin çizim katmanı.</summary>
        public string Layer { get; set; } = string.Empty;
        /// <summary>Ham miktar (çizim biriminde). 0 ise Miktar gösterilir.</summary>
        public double MiktarHam { get; set; }
        /// <summary>Ham miktarın birim etiketi (ör. "mm"). Boş ise Birim gösterilir.</summary>
        public string BirimEtiket { get; set; } = string.Empty;

        /// <summary>Panelde gösterilecek miktar: çizimden geldiği gibi ham değer.</summary>
        public double MiktarGoster => MiktarHam > 0 ? MiktarHam : Miktar;
        /// <summary>Panelde gösterilecek birim: projenin kendi birimi.</summary>
        public string BirimGoster => string.IsNullOrEmpty(BirimEtiket) ? Birim : BirimEtiket;
    }

    /// <summary>
    /// Özet satırı.
    /// </summary>
    public class PanelOzet
    {
        public string Kategori { get; set; } = string.Empty;
        public double ToplamMiktar { get; set; }
    }

    /// <summary>
    /// Katman filtresi için bir satır: AutoCAD katman adı + işaret durumu.
    /// </summary>
    public class KatmanSecim : INotifyPropertyChanged
    {
        private bool _isChecked = true;
        public string Ad { get; set; } = string.Empty;
        public bool IsChecked
        {
            get => _isChecked;
            set { if (_isChecked != value) { _isChecked = value; OnPropertyChanged(nameof(IsChecked)); } }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        private void OnPropertyChanged(string ad) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(ad));
    }

    /// <summary>
    /// Basit ICommand implementasyonu.
    /// </summary>
    public class RelayCommand : ICommand
    {
        private readonly Action<object> _execute;
        private readonly Predicate<object> _canExecute;

        public RelayCommand(Action<object> execute, Predicate<object> canExecute = null)
        {
            _execute = execute;
            _canExecute = canExecute;
        }

        public bool CanExecute(object parameter)
        {
            return _canExecute == null || _canExecute(parameter);
        }

        public void Execute(object parameter)
        {
            _execute(parameter);
        }

        public event EventHandler CanExecuteChanged
        {
            add { CommandManager.RequerySuggested += value; }
            remove { CommandManager.RequerySuggested -= value; }
        }
    }
}
