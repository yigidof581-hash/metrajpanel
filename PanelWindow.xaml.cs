using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MetrajPanel.Core;
using MetrajPanel.Core.Motor;

namespace MetrajPanel
{
    /// <summary>
    /// PanelWindow.xaml etkileşim kodu
    /// </summary>
    public partial class PanelWindow : UserControl
    {
        private bool _logKaydirmaBekliyor;

        public PanelWindow()
        {
            InitializeComponent();
            var vm = new PanelViewModel();
            DataContext = vm;
            // İşlem Geçmişi otomatik olarak son satıra kaysın.
            // ÖNEMLİ: ScrollIntoView, CollectionChanged içinde çağrılırsa WPF'in çizim
            // (layout) işine girer ve "ItemsControl is inconsistent with its items source"
            // hatasıyla AutoCAD'i çökertir. Bu yüzden kaydırma gecikmeli ve tek sefer yapılır.
            vm.LogListesi.CollectionChanged += (s, e) =>
            {
                if (e.Action != System.Collections.Specialized.NotifyCollectionChangedAction.Add) return;
                if (_logKaydirmaBekliyor) return;
                _logKaydirmaBekliyor = true;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _logKaydirmaBekliyor = false;
                    if (lbLog == null || lbLog.Items.Count == 0) return;
                    lbLog.ScrollIntoView(lbLog.Items[lbLog.Items.Count - 1]);
                }), System.Windows.Threading.DispatcherPriority.Background);
            };
            // Panel açılınca katman ve blok listeleri hazır olsun.
            // ApplicationIdle: pencere ilk çizimini bitirdikten sonra çalışır. Background
            // önceliğinde log listesine yazmak ilk layout sırasında çökmeye yol açıyordu.
            Loaded += (s, e) => Dispatcher.BeginInvoke(new Action(() =>
            {
                var vm2 = DataContext as PanelViewModel;
                if (vm2 == null) return;
                try
                {
                    if (vm2.KatmanSecimler.Count == 0) vm2.KatmanlariYukle();
                    if (vm2.BlokSecimler.Count == 0) vm2.BloklariYukle();
                }
                catch { }
            }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        private void cmbTesisatProfili_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm == null) return;
            if (cmbTesisatProfili.SelectedItem is TesisatTipi tip)
            {
                vm.ProfilUygula(tip);
                // Katman listesi varsa işaretli hallerini filtreye yazar.
                vm.SeciliKatmanlariFiltreyeYaz();
                StandartKontrolleriniGuncelle(tip);
            }
        }

        private void chkSifirKatmanHaric_CheckedChanged(object sender, RoutedEventArgs e)
        {
            MetrajPanel.Features.Panel.PanelMetrajMotorYeni.SifirKatmanHaric = chkSifirKatmanHaric != null && chkSifirKatmanHaric.IsChecked == true;
        }

        /// <summary>Seçili profile göre standart adını ve parametre kutularını gösterir.</summary>
        private void StandartKontrolleriniGuncelle(TesisatTipi tip)
        {
            bool yangin = tip == TesisatTipi.Yangin;
            bool hava = tip == TesisatTipi.Havalandirma;
            bool isitma = tip == TesisatTipi.Isitma;

            if (cmbTehlike != null)
                cmbTehlike.Visibility = yangin ? Visibility.Visible : Visibility.Collapsed;
            if (cmbSmacna != null)
                cmbSmacna.Visibility = hava ? Visibility.Visible : Visibility.Collapsed;
            if (chkIzolasyon != null)
                chkIzolasyon.Visibility = isitma ? Visibility.Visible : Visibility.Collapsed;

            if (lblStandart != null)
                lblStandart.Text = StandartDenetim.StandartAdi(tip);
        }

        /// <summary>Arayüzdeki standart parametrelerini ViewModel'e yazar.</summary>
        private void DenetimAyarlariniUygula(PanelViewModel vm)
        {
            if (vm == null) return;

            if (cmbTehlike?.SelectedItem is ComboBoxItem th && th.Tag is string ts)
                vm.DenetimAyar.TehlikeSinifi = ts;

            if (cmbSmacna?.SelectedItem is ComboBoxItem sm && sm.Tag is string sms
                && int.TryParse(sms, out int pa))
                vm.DenetimAyar.SmacnaBasincPa = pa;

            if (chkIzolasyon != null)
                vm.DenetimAyar.IzolasyonZorunlu = chkIzolasyon.IsChecked == true;
        }

        private void BtnDenetle_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm == null) return;

            DenetimAyarlariniUygula(vm);
            vm.DenetimCalistir();
        }

        private void BtnTeshisKopyala_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) vm.TeshisKopyala();
        }

        private void BtnCakisma_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm == null) return;
            vm.CakismaAc();
        }

        private void BtnDwgSec_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.DosyaSec();
        }

        private void BtnKatmanDropdown_Click(object sender, RoutedEventArgs e)
        {
            // Popup ToggleButton ile açılır; asıl yükleme PopKatmanlar_Opened'da.
            var vm = DataContext as PanelViewModel;
            if (vm != null && vm.KatmanSecimler.Count == 0) vm.KatmanlariYukle();
        }

        private void PopKatmanlar_Opened(object sender, EventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm == null) return;
            if (icKatmanlar != null) icKatmanlar.ItemsSource = vm.KatmanSecimler;
        }

        private void TxtKatmanAra_GotFocus(object sender, RoutedEventArgs e)
        {
            if (txtKatmanAra.Text == "Ara...") txtKatmanAra.Text = "";
        }

        private void TxtKatmanAra_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtKatmanAra.Text)) txtKatmanAra.Text = "Ara...";
        }

        private void TxtKatmanAra_TextChanged(object sender, TextChangedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm == null || icKatmanlar == null) return;
            string a = (txtKatmanAra.Text ?? "").Trim();
            if (a.Length == 0 || a == "Ara...") { icKatmanlar.ItemsSource = vm.KatmanSecimler; return; }
            icKatmanlar.ItemsSource = vm.KatmanSecimler
                .Where(k => (k.Ad ?? "").IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        }

        private void BtnKatmanTum_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) foreach (var k in vm.KatmanSecimler) k.IsChecked = true;
        }

        private void BtnKatmanHic_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) foreach (var k in vm.KatmanSecimler) k.IsChecked = false;
        }

        private void BtnKatmanUygula_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) vm.SeciliKatmanlariFiltreyeYaz();
            if (popKatmanlar != null) popKatmanlar.IsOpen = false;
        }

        // ---- Blok filtresi ----

        private void BtnBlokDropdown_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null && vm.BlokSecimler.Count == 0) vm.BloklariYukle();
        }

        private void PopBloklar_Opened(object sender, EventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm == null) return;
            if (icBloklar != null) icBloklar.ItemsSource = vm.BlokSecimler;
        }

        private void TxtBlokAra_GotFocus(object sender, RoutedEventArgs e)
        {
            if (txtBlokAra.Text == "Ara...") txtBlokAra.Text = "";
        }

        private void TxtBlokAra_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtBlokAra.Text)) txtBlokAra.Text = "Ara...";
        }

        private void TxtBlokAra_TextChanged(object sender, TextChangedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm == null || icBloklar == null) return;
            string a = (txtBlokAra.Text ?? "").Trim();
            if (a.Length == 0 || a == "Ara...") { icBloklar.ItemsSource = vm.BlokSecimler; return; }
            icBloklar.ItemsSource = vm.BlokSecimler
                .Where(k => (k.Ad ?? "").IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        }

        private void BtnBlokTum_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) foreach (var k in vm.BlokSecimler) k.IsChecked = true;
        }

        private void BtnBlokHic_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) foreach (var k in vm.BlokSecimler) k.IsChecked = false;
        }

        private void BtnBlokUygula_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) vm.SeciliBloklariFiltreyeYaz();
            if (popBloklar != null) popBloklar.IsOpen = false;
        }

        private void BtnAnalizEt_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm == null)
                return;

            // İşaretli katmanları ve blokları filtreye yaz (dinamik listeler).
            vm.SeciliKatmanlariFiltreyeYaz();
            vm.SeciliBloklariFiltreyeYaz();

            // Standart parametrelerini analizden önce uygula (denetim bunları kullanır).
            DenetimAyarlariniUygula(vm);

            vm.AnalizEt();
        }

        private void BtnFiltreUygula_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
            {
                vm.SeciliKatmanlariFiltreyeYaz();
                vm.SeciliBloklariFiltreyeYaz();
                vm.FiltreleriUygula();
            }
        }

        private void BtnLejantOku_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.LejantOku();
        }

        private void BtnLejantSec_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.LejantSec();
        }

        private void BtnSembolKutuphane_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var vm = DataContext as PanelViewModel;
                var profil = vm != null ? vm.SeciliProfil : null;
                var pencere = new MetrajPanel.Features.Panel.SembolKutuphanePenceresi(profil);
                pencere.Owner = Window.GetWindow(this);
                pencere.Show();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Sembol kütüphanesi açılamadı: " + ex.Message, "Hata",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnExcelAktar_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.ExcelAktar();
        }

        private void BtnTemizle_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.Temizle();
        }

        private void txtAra_GotFocus(object sender, RoutedEventArgs e)
        {
            if (txtAra.Text == "Ara...")
                txtAra.Text = "";
        }

        private void txtAra_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtAra.Text))
                txtAra.Text = "Ara...";
        }

        private void txtAra_TextChanged(object sender, TextChangedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm == null)
                return;

            vm.Ara(txtAra.Text);
        }

        private void dgMetraj_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.SeciliSatiriGoster();
        }

        private void BtnProjeKaydet_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.ProjeKaydet();
        }

        private void BtnProjeAc_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.ProjeAc();
        }

        private void BtnProjeListele_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.ProjeListele();
        }

        private void BtnMedikalgazCoz_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.MedikalgazBoruCoz();
        }

        private void BtnMedikalgazCaplandir_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.MedikalgazCaplandir();
        }

        private void BtnSonucSecim_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.SonucSecimTablosuOlustur();
        }

        private void BtnSemaRaporu_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.SemaRaporuOlustur();
        }

        private void BtnRaporExcel_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.RaporExcelAktar();
        }

        private void BtnPdfAktar_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.PdfAktar();
        }

        private void BtnFiyatYukle_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.FiyatListesiYukle();
        }

        private void BtnHakedis_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.HakedisHesapla();
        }

        private void BtnStokExcel_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.StokTakipExcel();
        }

        private void BtnRaporCsv_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.RaporCsvAktar();
        }

        private void BtnMekanikCaplandir_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.MekanikCaplandir();
        }

        private void BtnBoruNumaralandir_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.BoruNumaralandir();
        }

        private void BtnMahalKontrol_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.MahalKontrolEt();
        }

        // --- Üçüncü sıra: gerçek AutoCAD komutları (Features/Cad) ---

        private void BtnPosLayer_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) vm.PosLayerAcKapa();
        }

        private void BtnOtomatikLayer_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) vm.OtomatikLayerlar();
        }

        private void BtnKatKopyala_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) vm.KatKopyala();
        }

        private void BtnKatSil_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) vm.KatSil();
        }

        private void BtnKolonKopyala_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) vm.KolonlariKopyala();
        }

        private void BtnYaziGuncelle_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) vm.YaziyiGuncelle();
        }

        private void BtnGorunumYonu_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) vm.GorunumYonuTespit();
        }

        private void BtnEntitySec_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) vm.EntitySec();
        }

        private void BtnSelectSimile_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) vm.SelectSimile();
        }

        // --- Dördüncü sıra: etkileşimli çizim komutları ---

        private void BtnBorla_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) vm.Borla();
        }

        private void BtnCokluBorla_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) vm.CokluBorla();
        }

        private void BtnVanaEkle_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) vm.VanaEkle();
        }

        private void BtnKelepceEkle_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) vm.KelepceEkle();
        }

        private void BtnJantEkle_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) vm.JantEkle();
        }

        private void BtnKoridor_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) vm.KoridorBirlestir();
        }

        private void BtnKoruma_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) vm.KorumaAlaniTasarla();
        }

        // --- Beşinci sıra: AutoCAD'siz toplu tarama (Oda) ---

        private void BtnTopluTarama_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) vm.TopluTaramaAc();
        }

        private void BtnBom_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) vm.BomHesapla();
        }

        private void BtnKalemSec_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null) new KatalogSecPenceresi(vm).Show();
        }
    }
}
