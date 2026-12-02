// Katman seçim penceresi — AutoCAD'deki tüm katmanlar Excel filtre mantığıyla listelenir.
// Her katmanın başındaki tik kaldırılınca o katman ölçüm dışı kalır.
// Tamamen C# ile kurulur (XAML yok, csproj jokeri Features\**\*.cs ile derlenir).
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MetrajPanel
{
    /// <summary>
    /// Katman filtresi penceresi: dinamik katman listesi + tik (Excel autfiltre gibi).
    /// "Uygula" basınca işaretli katmanlar filtreye yazılır, pencere kapanır.
    /// </summary>
    public sealed class KatmanSecimPenceresi : Window
    {
        private readonly PanelViewModel _vm;
        private DataGrid _dg;
        private TextBlock _lblDurum;
        private TextBox _txtAra;

        public KatmanSecimPenceresi(PanelViewModel vm)
        {
            _vm = vm ?? throw new ArgumentNullException(nameof(vm));

            Title = "Katmanlar";
            Width = 460;
            Height = 560;
            MinWidth = 360;
            MinHeight = 400;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF6, 0xF9));

            Kur();
        }

        private void Kur()
        {
            var kok = new Grid();
            kok.Margin = new Thickness(12);
            kok.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // başlık
            kok.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // ara
            kok.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // liste
            kok.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // durum
            kok.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // butonlar

            var baslik = new TextBlock
            {
                Text = "Katmanlar (" + _vm.KatmanSecimler.Count + " adet)",
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x27, 0x47, 0x66)),
                Margin = new Thickness(0, 0, 0, 8)
            };
            kok.Children.Add(baslik);

            _txtAra = new TextBox
            {
                Margin = new Thickness(0, 0, 0, 8),
                Padding = new Thickness(6, 4, 6, 4),
                Text = "Ara..."
            };
            _txtAra.GotFocus += (s, e) => { if (_txtAra.Text == "Ara...") _txtAra.Text = ""; };
            _txtAra.LostFocus += (s, e) => { if (string.IsNullOrWhiteSpace(_txtAra.Text)) _txtAra.Text = "Ara..."; };
            _txtAra.TextChanged += TxtAra_TextChanged;
            Grid.SetRow(_txtAra, 1);
            kok.Children.Add(_txtAra);

            _dg = new DataGrid
            {
                AutoGenerateColumns = false,
                CanUserAddRows = false,
                HeadersVisibility = DataGridHeadersVisibility.None,
                GridLinesVisibility = DataGridGridLinesVisibility.None,
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xDD, 0xE3, 0xEA)),
                BorderThickness = new Thickness(1)
            };

            // Tik kolonu
            var chkCol = new DataGridTemplateColumn { Width = new DataGridLength(40) };
            chkCol.CellTemplate = SablonYap(
                "<CheckBox xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
                "IsChecked=\"{Binding IsChecked, Mode=TwoWay}\" HorizontalAlignment=\"Center\"/>");
            _dg.Columns.Add(chkCol);

            // Katman adı kolonu
            var adCol = new DataGridTextColumn
            {
                Binding = new System.Windows.Data.Binding("Ad"),
                Width = new DataGridLength(1, DataGridLengthUnitType.Star),
                IsReadOnly = true
            };
            _dg.Columns.Add(adCol);

            _dg.ItemsSource = _vm.KatmanSecimler;
            Grid.SetRow(_dg, 2);
            kok.Children.Add(_dg);

            _lblDurum = new TextBlock
            {
                Text = DurumYazisi(),
                Foreground = new SolidColorBrush(Color.FromRgb(0x55, 0x65, 0x75)),
                Margin = new Thickness(0, 8, 0, 8)
            };
            Grid.SetRow(_lblDurum, 3);
            kok.Children.Add(_lblDurum);

            // Butonlar
            var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Grid.SetRow(bar, 4);

            var btnTum = ButonYap("Tümünü seç", (s, e) => TumunuSec(true));
            var btnHic = ButonYap("Hiçbiri", (s, e) => TumunuSec(false));
            var btnUygula = ButonYap("Uygula", (s, e) => Uygula());
            btnUygula.Background = new SolidColorBrush(Color.FromRgb(0x37, 0x6F, 0xB8));
            btnUygula.Foreground = Brushes.White;

            bar.Children.Add(btnTum);
            bar.Children.Add(btnHic);
            bar.Children.Add(btnUygula);
            kok.Children.Add(bar);

            Content = kok;
        }

        private static DataTemplate SablonYap(string xaml)
        {
            return (DataTemplate)System.Windows.Markup.XamlReader.Parse(
                "<DataTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">" +
                xaml + "</DataTemplate>");
        }

        private Button ButonYap(string metin, RoutedEventHandler h)
        {
            var b = new Button
            {
                Content = metin,
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(4, 0, 0, 0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            b.Click += h;
            return b;
        }

        private void TumunuSec(bool durum)
        {
            foreach (var k in _vm.KatmanSecimler) k.IsChecked = durum;
            _lblDurum.Text = DurumYazisi();
        }

        private string DurumYazisi()
        {
            int secili = _vm.KatmanSecimler.Count(k => k.IsChecked);
            return secili + " / " + _vm.KatmanSecimler.Count + " katman işaretli";
        }

        private void TxtAra_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_dg == null) return;
            string a = (_txtAra.Text ?? "").Trim();
            var goster = string.IsNullOrEmpty(a) || a == "Ara..."
                ? _vm.KatmanSecimler.ToList()
                : _vm.KatmanSecimler.Where(k => (k.Ad ?? "").IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            _dg.ItemsSource = goster;
        }

        private void Uygula()
        {
            _vm.SeciliKatmanlariFiltreyeYaz();
            DialogResult = true;
            Close();
        }
    }
}