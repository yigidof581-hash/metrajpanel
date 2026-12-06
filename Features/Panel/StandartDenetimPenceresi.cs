// Standart denetimi sonuç penceresi: sadece uyarı/bilgi listesi gösterir.
// Metraj miktarlarına dokunmaz; proje şartnamesi ve yerel yönetmelik esastır.
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MetrajPanel.Core.Motor;

namespace MetrajPanel.Features.Panel
{
    public sealed class StandartDenetimPenceresi : Window
    {
        public StandartDenetimPenceresi(DenetimSonucu sonuc)
        {
            Title = "Standart Denetimi — " + (sonuc?.Standart ?? "");
            Width = 980;
            Height = 620;
            MinWidth = 760;
            MinHeight = 460;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(0xF5, 0xF7, 0xFA));

            var kok = new Grid { Margin = new Thickness(16) };
            kok.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            kok.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            kok.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            kok.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var baslik = new TextBlock
            {
                Text = "Standart Denetimi — " + (sonuc?.Standart ?? ""),
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x27, 0x47, 0x66)),
                Margin = new Thickness(0, 0, 0, 6)
            };
            Grid.SetRow(baslik, 0);
            kok.Children.Add(baslik);

            int uyari = sonuc?.UyariSayisi ?? 0;
            int bilgi = sonuc?.BilgiSayisi ?? 0;
            var ozet = new TextBlock
            {
                Text = $"Profil: {sonuc?.Profil ?? "-"}   |   {uyari} uyarı, {bilgi} bilgi",
                Foreground = uyari > 0
                    ? new SolidColorBrush(Color.FromRgb(0xB0, 0x3A, 0x2E))
                    : new SolidColorBrush(Color.FromRgb(0x2E, 0x7D, 0x32)),
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 10)
            };
            Grid.SetRow(ozet, 1);
            kok.Children.Add(ozet);

            var dg = new DataGrid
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

            dg.Columns.Add(new DataGridTextColumn
            {
                Header = "Önem",
                Binding = new System.Windows.Data.Binding("Onem"),
                Width = new DataGridLength(70)
            });
            dg.Columns.Add(new DataGridTextColumn
            {
                Header = "Kural",
                Binding = new System.Windows.Data.Binding("Kural"),
                Width = new DataGridLength(190)
            });
            dg.Columns.Add(new DataGridTextColumn
            {
                Header = "Mesaj",
                Binding = new System.Windows.Data.Binding("Mesaj"),
                Width = new DataGridLength(430)
            });
            dg.Columns.Add(new DataGridTextColumn
            {
                Header = "Adet",
                Binding = new System.Windows.Data.Binding("Adet"),
                Width = new DataGridLength(60)
            });
            dg.Columns.Add(new DataGridTextColumn
            {
                Header = "İlgili",
                Binding = new System.Windows.Data.Binding("Ilgili"),
                Width = new DataGridLength(140)
            });

            dg.ItemsSource = sonuc?.Maddeler ?? new List<DenetimMaddesi>();
            Grid.SetRow(dg, 2);
            kok.Children.Add(dg);

            var alt = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 10, 0, 0)
            };

            var not = new TextBlock
            {
                Text = "Bilgilendirme amaçlıdır; proje şartnamesi ve yerel yönetmelik esastır.",
                Foreground = new SolidColorBrush(Color.FromRgb(0x60, 0x6A, 0x76)),
                VerticalAlignment = VerticalAlignment.Center
            };
            alt.Children.Add(not);

            var btnKapat = new Button
            {
                Content = "Kapat",
                Padding = new Thickness(14, 6, 14, 6),
                Margin = new Thickness(16, 0, 0, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x37, 0x6F, 0xB8)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            btnKapat.Click += (s, e) => Close();
            alt.Children.Add(btnKapat);

            Grid.SetRow(alt, 3);
            kok.Children.Add(alt);

            Content = kok;
        }
    }
}
