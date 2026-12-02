// Metraj sonuç penceresi — "Analiz Et" sonucu ayrı ekranda gösterilir.
// Tamamen C# ile kurulur (XAML yok, csproj'a dokunmaz).
// Sol: metraj kalemleri tablosu, Sağ: kategori özeti. Alt: Excel'e aktar.
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MetrajPanel
{
    /// <summary>
    /// Ayrı sonuç ekranı: metraj listesi + özet + Excel butonu.
    /// PanelViewModel'deki MetrajListesi/OzetListesi'ni bağlar.
    /// </summary>
    public sealed class MetrajSonucPenceresi : Window
    {
        private readonly PanelViewModel _vm;
        private DataGrid _dgMetraj;
        private DataGrid _dgOzet;
        private TextBlock _lblBaslik;
        private Button _btnExcel;

        public MetrajSonucPenceresi(PanelViewModel vm)
        {
            _vm = vm ?? throw new ArgumentNullException(nameof(vm));

            Title = "Metraj Sonuçları";
            Width = 1100;
            Height = 680;
            MinWidth = 800;
            MinHeight = 480;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF6, 0xF9));

            Kur();
        }

        private void Kur()
        {
            var kok = new Grid();
            kok.Margin = new Thickness(12);

            var rows = new RowDefinition[3];
            rows[0].Height = GridLength.Auto;
            rows[1].Height = new GridLength(1, GridUnitType.Star);
            rows[2].Height = GridLength.Auto;
            foreach (var r in rows) kok.RowDefinitions.Add(r);

            // Başlık
            _lblBaslik = new TextBlock
            {
                Text = "Metraj Sonuçları",
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x27, 0x47, 0x66)),
                Margin = new Thickness(0, 0, 0, 8)
            };
            _lblBaslik.SetValue(Grid.RowProperty, 0);
            kok.Children.Add(_lblBaslik);

            // Orta: metraj tablosu + özet (yan yana)
            var orta = new Grid();
            orta.SetValue(Grid.RowProperty, 1);
            orta.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            orta.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            orta.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(280) });

            _dgMetraj = new DataGrid
            {
                AutoGenerateColumns = false,
                CanUserAddRows = false,
                IsReadOnly = true,
                SelectionMode = DataGridSelectionMode.Extended,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                Background = Brushes.White,
                RowBackground = Brushes.White,
                AlternatingRowBackground = new SolidColorBrush(Color.FromRgb(0xF7, 0xF9, 0xFC)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xDD, 0xE3, 0xEA)),
                BorderThickness = new Thickness(1)
            };
            EkleKolon(_dgMetraj, "Poz No", "PozNo", 90);
            EkleKolon(_dgMetraj, "Tanım", "Tanim", 220);
            EkleKolon(_dgMetraj, "Kategori", "Kategori", 120);
            EkleKolon(_dgMetraj, "Birim", "Birim", 60);
            EkleKolon(_dgMetraj, "Miktar", "Miktar", 80);
            EkleKolon(_dgMetraj, "DN", "Dn", 60);
            EkleKolon(_dgMetraj, "Durum", "Durum", 80);
            EkleKolon(_dgMetraj, "Kaynak", "Kaynak", 90);
            _dgMetraj.ItemsSource = _vm.MetrajListesi;
            Grid.SetColumn(_dgMetraj, 0);
            orta.Children.Add(_dgMetraj);

            var ozetBaslik = new TextBlock
            {
                Text = "Özet",
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x27, 0x47, 0x66)),
                Margin = new Thickness(0, 0, 0, 4)
            };
            Grid.SetColumn(ozetBaslik, 2);
            orta.Children.Add(ozetBaslik);

            _dgOzet = new DataGrid
            {
                AutoGenerateColumns = false,
                CanUserAddRows = false,
                IsReadOnly = true,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xDD, 0xE3, 0xEA)),
                BorderThickness = new Thickness(1)
            };
            EkleKolon(_dgOzet, "Kategori", "Kategori", 160);
            EkleKolon(_dgOzet, "Toplam", "ToplamMiktar", 100);
            _dgOzet.ItemsSource = _vm.OzetListesi;
            Grid.SetColumn(_dgOzet, 2);
            Grid.SetRow(_dgOzet, 1);
            // Özet başlığı ile aynı kolonda alt satıra yerleştir.
            orta.Children.Add(_dgOzet);

            kok.Children.Add(orta);

            // Alt: Excel butonu + durum
            var alt = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 10, 0, 0)
            };
            alt.SetValue(Grid.RowProperty, 2);

            _btnExcel = new Button
            {
                Content = "Excel'e Aktar",
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 0, 10, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x37, 0x6F, 0xB8)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            _btnExcel.Click += BtnExcel_Click;
            alt.Children.Add(_btnExcel);

            var toplam = _vm.MetrajListesi.Count;
            var kalem = new TextBlock
            {
                Text = toplam + " kalem",
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = new SolidColorBrush(Color.FromRgb(0x55, 0x65, 0x75))
            };
            alt.Children.Add(kalem);

            kok.Children.Add(alt);
            Content = kok;

            _lblBaslik.Text = "Metraj Sonuçları — " + toplam + " kalem";
        }

        private static void EkleKolon(DataGrid dg, string baslik, string yol, double genislik)
        {
            dg.Columns.Add(new DataGridTextColumn
            {
                Header = baslik,
                Binding = new System.Windows.Data.Binding(yol),
                Width = new DataGridLength(genislik)
            });
        }

        private void BtnExcel_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                _vm.ExcelAktar();
                MessageBox.Show("Excel dosyası oluşturuldu.", "Metraj Sonuçları",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Excel hatası: " + ex.Message, "Hata",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}