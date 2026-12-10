// BOM (malzeme listesi) penceresi — "Analiz Et" sonrası blokların katalog eşleşmesi.
// Tamamen C# ile kurulur (XAML yok, csproj'a dokunmaz). Çizimi değiştirmez.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using MetrajPanel.Core.Motor;

namespace MetrajPanel
{
    /// <summary>
    /// Ekipman BOM tablosu: blok · DN · malzeme kodu/adı · birim · adet · fiyat · tutar · durum.
    /// Satır renkleri: kırmızımsı = katalogda yok, sarımsı = DN belirsiz.
    /// </summary>
    public sealed class BomPenceresi : Window
    {
        private readonly PanelViewModel _vm;
        private DataGrid _dg;
        private TextBlock _lblOzet;

        public BomPenceresi(PanelViewModel vm)
        {
            _vm = vm ?? throw new ArgumentNullException(nameof(vm));

            Title = "Malzeme Listesi (BOM)";
            Width = 1150;
            Height = 640;
            MinWidth = 820;
            MinHeight = 440;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF6, 0xF9));

            Kur();
        }

        private void Kur()
        {
            var kok = new Grid { Margin = new Thickness(12) };
            kok.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });                        // başlık
            kok.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });                        // özet + düğmeler
            kok.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });   // tablo
            kok.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });                        // alt toplam

            // Başlık
            var baslik = new TextBlock
            {
                Text = "Malzeme Listesi (BOM)",
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x27, 0x47, 0x66)),
                Margin = new Thickness(0, 0, 0, 6)
            };
            baslik.SetValue(Grid.RowProperty, 0);
            kok.Children.Add(baslik);

            // Özet + düğmeler
            var ust = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            ust.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ust.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ust.SetValue(Grid.RowProperty, 1);

            _lblOzet = new TextBlock
            {
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(0x44, 0x4F, 0x5A)),
                Text = OzetMetni()
            };
            _lblOzet.SetValue(Grid.ColumnProperty, 0);
            ust.Children.Add(_lblOzet);

            var dugmeler = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            dugmeler.SetValue(Grid.ColumnProperty, 1);

            var btnCsv = new Button
            {
                Content = "CSV'ye Aktar",
                Padding = new Thickness(12, 4, 12, 4),
                Margin = new Thickness(0, 0, 6, 0),
                MinWidth = 100
            };
            btnCsv.Click += (s, e) => _vm.BomCsvAktar();

            var btnKapat = new Button
            {
                Content = "Kapat",
                Padding = new Thickness(12, 4, 12, 4),
                MinWidth = 80
            };
            btnKapat.Click += (s, e) => Close();

            dugmeler.Children.Add(btnCsv);
            dugmeler.Children.Add(btnKapat);
            ust.Children.Add(dugmeler);
            kok.Children.Add(ust);

            // Tablo
            _dg = new DataGrid
            {
                AutoGenerateColumns = false,
                CanUserAddRows = false,
                IsReadOnly = true,
                SelectionMode = DataGridSelectionMode.Extended,
                SelectionUnit = DataGridSelectionUnit.FullRow,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                Background = Brushes.White,
                RowBackground = Brushes.White,
                AlternatingRowBackground = new SolidColorBrush(Color.FromRgb(0xF7, 0xF9, 0xFC)),
                RowHeight = 24,
                FontSize = 12,
                ItemsSource = _vm.BomListesi
            };
            SatirStili();
            KolonEkle("Blok", "BlokAdi", 150);
            KolonEkle("Katman", "Katman", 130);
            KolonEkle("DN", "DnMm", 60);
            KolonEkle("Malzeme Kodu", "MalzemeKodu", 110);
            KolonEkle("Malzeme Adı", "MalzemeAdi", 300);
            KolonEkle("Kategori", "Kategori", 130);
            KolonEkle("Birim", "Birim", 60);
            KolonEkle("Adet", "Adet", 65, "N0");
            KolonEkle("Birim Fiyat", "BirimFiyat", 95, "N2");
            KolonEkle("Tutar", "ToplamFiyat", 110, "N2");
            KolonEkle("Durum", "Durum", 95);
            _dg.SetValue(Grid.RowProperty, 2);
            kok.Children.Add(_dg);

            // Alt toplam
            var alt = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xF6)),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 8, 0, 0),
                CornerRadius = new CornerRadius(4)
            };
            alt.SetValue(Grid.RowProperty, 3);

            var altGrid = new Grid();
            altGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            altGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var not = new TextBlock
            {
                Text = "Adet = çizimdeki blok sayısı · Tutar = adet × birim fiyat",
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(0x55, 0x5F, 0x6B)),
                VerticalAlignment = VerticalAlignment.Center
            };
            not.SetValue(Grid.ColumnProperty, 0);

            var toplam = new TextBlock
            {
                Text = "TOPLAM: " + _vm.BomListesi.Sum(s => s.Adet).ToString("N0") + " adet · " +
                       BomMotor.ToplamFiyatHesapla(_vm.BomListesi.ToList()).ToString("N2") + " TL",
                FontWeight = FontWeights.SemiBold,
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(0x27, 0x47, 0x66))
            };
            toplam.SetValue(Grid.ColumnProperty, 1);

            altGrid.Children.Add(not);
            altGrid.Children.Add(toplam);
            alt.Child = altGrid;
            kok.Children.Add(alt);

            Content = kok;
        }

        private void KolonEkle(string baslik, string yol, double genislik, string sayiFormati = null)
        {
            var kolon = new DataGridTextColumn
            {
                Header = baslik,
                Width = new DataGridLength(genislik),
                IsReadOnly = true
            };

            var binding = new Binding(yol);
            if (sayiFormati != null)
            {
                binding.StringFormat = sayiFormati;
                kolon.ElementStyle = new Style(typeof(TextBlock));
                kolon.ElementStyle.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, TextAlignment.Right));
            }
            else if (yol == "Durum")
            {
                kolon.ElementStyle = new Style(typeof(TextBlock));
                kolon.ElementStyle.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, TextAlignment.Center));
            }
            kolon.Binding = binding;
            _dg.Columns.Add(kolon);
        }

        private void SatirStili()
        {
            var stil = new Style(typeof(DataGridRow));
            stil.Setters.Add(new Setter(DataGridRow.BackgroundProperty, Brushes.White));

            var yok = new DataTrigger { Binding = new Binding("Durum"), Value = "yok" };
            yok.Setters.Add(new Setter(DataGridRow.BackgroundProperty,
                new SolidColorBrush(Color.FromRgb(0xFD, 0xE7, 0xE7))));
            stil.Triggers.Add(yok);

            var belirsiz = new DataTrigger { Binding = new Binding("Durum"), Value = "dn-belirsiz" };
            belirsiz.Setters.Add(new Setter(DataGridRow.BackgroundProperty,
                new SolidColorBrush(Color.FromRgb(0xFF, 0xF7, 0xDC))));
            stil.Triggers.Add(belirsiz);

            _dg.RowStyle = stil;
        }

        private string OzetMetni()
        {
            var liste = _vm.BomListesi.ToList();
            int tam = liste.Count(s => s.Durum == "tam");
            int belirsiz = liste.Count(s => s.Durum == "dn-belirsiz");
            int yok = liste.Count(s => s.Durum == "yok");
            return string.Format(CultureInfo.InvariantCulture,
                "{0} satır · eşleşen {1} · DN belirsiz {2} · eşleşmeyen {3}",
                liste.Count, tam, belirsiz, yok);
        }
    }
}
