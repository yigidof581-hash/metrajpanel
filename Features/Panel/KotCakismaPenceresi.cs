// Kot / Çakışma penceresi: her boru/tava için elle kot girişi + kotalı çakışma raporu.
// Kot girilmeyen kalem çakışma denetimine girmez. Metraj miktarlarını değiştirmez.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MetrajPanel.Core.Motor;

namespace MetrajPanel.Features.Panel
{
    public sealed class KotCakismaPenceresi : Window
    {
        private readonly ObservableCollection<KotKaydi> _kalemler;
        private readonly DataGrid _dg;
        private readonly DataGrid _dgSonuc;
        private readonly TextBox _txtEsik;
        private readonly TextBlock _lblDurum;

        public KotCakismaPenceresi(ObservableCollection<KotKaydi> kalemler)
        {
            _kalemler = kalemler ?? new ObservableCollection<KotKaydi>();

            Title = "Kot / Çakışma Denetimi";
            Width = 1180;
            Height = 720;
            MinWidth = 900;
            MinHeight = 520;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(0xF5, 0xF7, 0xFA));

            var kok = new Grid { Margin = new Thickness(14) };
            kok.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            kok.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            kok.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            kok.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            kok.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var baslik = new TextBlock
            {
                Text = "Kot Girişi — her boru/tava satırına kot yazın (m). Boş satır denetime girmez.",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x27, 0x47, 0x66)),
                Margin = new Thickness(0, 0, 0, 8)
            };
            Grid.SetRow(baslik, 0);
            kok.Children.Add(baslik);

            _dg = new DataGrid
            {
                AutoGenerateColumns = false,
                CanUserAddRows = false,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xDD, 0xE3, 0xEA)),
                BorderThickness = new Thickness(1)
            };
            _dg.Columns.Add(Sutun("Tanım", "Etiket", 240, true));
            _dg.Columns.Add(Sutun("Katman", "Layer", 200, true));
            _dg.Columns.Add(Sutun("DN", "DnGoster", 70, true));
            _dg.Columns.Add(Sutun("Kot (m)", "Kot", 110, false)); // düzenlenebilir
            _dg.ItemsSource = _kalemler;
            Grid.SetRow(_dg, 1);
            kok.Children.Add(_dg);

            // Alt araç çubuğu: eşik + denetle + durum
            var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
            bar.Children.Add(new TextBlock
            {
                Text = "Kot farkı eşiği (m):",
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = new SolidColorBrush(Color.FromRgb(0x27, 0x47, 0x66)),
                FontWeight = FontWeights.SemiBold
            });
            _txtEsik = new TextBox
            {
                Text = "0.10",
                Width = 80,
                Margin = new Thickness(8, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            bar.Children.Add(_txtEsik);

            var btnDenetle = new Button
            {
                Content = "Çakışma Denetle",
                Padding = new Thickness(14, 6, 14, 6),
                Background = new SolidColorBrush(Color.FromRgb(0xB0, 0x3A, 0x2E)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            btnDenetle.Click += BtnDenetle_Click;
            bar.Children.Add(btnDenetle);

            _lblDurum = new TextBlock
            {
                Text = "",
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(16, 0, 0, 0),
                Foreground = new SolidColorBrush(Color.FromRgb(0x60, 0x6A, 0x76))
            };
            bar.Children.Add(_lblDurum);
            Grid.SetRow(bar, 2);
            kok.Children.Add(bar);

            _dgSonuc = new DataGrid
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
            _dgSonuc.Columns.Add(Sutun("Önem", "Onem", 80, true));
            _dgSonuc.Columns.Add(Sutun("Kalem A", "KalemA", 240, true));
            _dgSonuc.Columns.Add(Sutun("Kalem B", "KalemB", 240, true));
            _dgSonuc.Columns.Add(Sutun("Kot A", "KotAGoster", 80, true));
            _dgSonuc.Columns.Add(Sutun("Kot B", "KotBGoster", 80, true));
            _dgSonuc.Columns.Add(Sutun("Fark", "KotFarkGoster", 80, true));
            _dgSonuc.Columns.Add(Sutun("Kesişim", "KesimNoktasi", 160, true));
            Grid.SetRow(_dgSonuc, 3);
            kok.Children.Add(_dgSonuc);

            var alt = new TextBlock
            {
                Text = "Not: 2D çizimde kot, sizin girdiğiniz değerlerden okunur. Farklı kottaki kalemler çakışmaz.",
                Foreground = new SolidColorBrush(Color.FromRgb(0x60, 0x6A, 0x76)),
                FontStyle = FontStyles.Italic,
                Margin = new Thickness(0, 8, 0, 0)
            };
            Grid.SetRow(alt, 4);
            kok.Children.Add(alt);

            Content = kok;
        }

        private static DataGridTextColumn Sutun(string baslik, string alan, double genislik, bool saltOkuma)
        {
            var c = new DataGridTextColumn
            {
                Header = baslik,
                Binding = new System.Windows.Data.Binding(alan)
                {
                    Mode = saltOkuma ? System.Windows.Data.BindingMode.OneWay
                                     : System.Windows.Data.BindingMode.TwoWay,
                    UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged
                },
                Width = new DataGridLength(genislik),
                IsReadOnly = saltOkuma
            };
            return c;
        }

        private void BtnDenetle_Click(object sender, RoutedEventArgs e)
        {
            double esik = 0.10;
            double.TryParse((_txtEsik.Text ?? "").Replace(',', '.'), NumberStyles.Float,
                CultureInfo.InvariantCulture, out esik);

            int kotlu = 0;
            foreach (var k in _kalemler) if (k.KotDeger().HasValue) kotlu++;

            var sonuc = CakismaMotoru.Denetle(_kalemler, esik);

            // Gosterim alanlarını doldur (DataGrid binding için).
            _kalemlerGosterim.Clear();
            foreach (var m in sonuc)
            {
                _kalemlerGosterim.Add(new CakismaGosterim
                {
                    Onem = m.Onem,
                    KalemA = m.KalemA,
                    KalemB = m.KalemB,
                    KotAGoster = m.KotA.ToString("0.00", CultureInfo.InvariantCulture),
                    KotBGoster = m.KotB.ToString("0.00", CultureInfo.InvariantCulture),
                    KotFarkGoster = m.KotFark.ToString("0.000", CultureInfo.InvariantCulture),
                    KesimNoktasi = m.KesimNoktasi
                });
            }

            _dgSonuc.ItemsSource = _kalemlerGosterim;
            _lblDurum.Text = $"{kotlu} kalemde kot var | {sonuc.Count} çakışma bulundu (eşik {esik:0.00} m)";
        }

        private readonly ObservableCollection<CakismaGosterim> _kalemlerGosterim =
            new ObservableCollection<CakismaGosterim>();
    }

    /// <summary>DataGrid gösterim için düz alanlı çakışma satırı.</summary>
    public sealed class CakismaGosterim
    {
        public string Onem { get; set; } = "";
        public string KalemA { get; set; } = "";
        public string KalemB { get; set; } = "";
        public string KotAGoster { get; set; } = "";
        public string KotBGoster { get; set; } = "";
        public string KotFarkGoster { get; set; } = "";
        public string KesimNoktasi { get; set; } = "";
    }
}