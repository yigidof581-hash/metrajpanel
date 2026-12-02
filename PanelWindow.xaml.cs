using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MetrajPanel.Core;

namespace MetrajPanel
{
    /// <summary>
    /// PanelWindow.xaml etkileşim kodu
    /// </summary>
    public partial class PanelWindow : UserControl
    {
        public PanelWindow()
        {
            InitializeComponent();
            DataContext = new PanelViewModel();
        }

        private void cmbTesisatProfili_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm == null) return;
            if (cmbTesisatProfili.SelectedItem is TesisatTipi tip)
            {
                vm.ProfilUygula(tip);
                txtKatmanFiltresi.Text = vm.KatmanFiltresi;
                txtBlokFiltresi.Text = vm.BlokFiltresi;
                // Profil seçimi katman filtresini açar; kullanıcı isterse kutuyu kapatabilir.
                if (chkKatmanAktif != null) chkKatmanAktif.IsChecked = vm.KatmanAktif;
            }
        }

        private void BtnDwgSec_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.DosyaSec();
        }

        private void BtnAnalizEt_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm == null)
                return;

            vm.KatmanFiltresi = txtKatmanFiltresi.Text;
            vm.BlokFiltresi = txtBlokFiltresi.Text;
            vm.KatmanAktif = chkKatmanAktif.IsChecked == true;
            vm.BlokAktif = chkBlokAktif.IsChecked == true;

            vm.AnalizEt();
        }

        private void BtnFiltreUygula_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
            {
                vm.KatmanFiltresi = txtKatmanFiltresi.Text;
                vm.BlokFiltresi = txtBlokFiltresi.Text;
                vm.KatmanAktif = chkKatmanAktif.IsChecked == true;
                vm.BlokAktif = chkBlokAktif.IsChecked == true;
                vm.FiltreleriUygula();
            }
        }

        private void BtnLejantOku_Click(object sender, RoutedEventArgs e)
        {
            var vm = DataContext as PanelViewModel;
            if (vm != null)
                vm.LejantOku();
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
    }
}
