// SembolKaydetPenceresi — bir blogu kutuphaneye ogretirken malzeme secimi.
// Onizleme resmi + malzeme arama listesi + Kaydet/İptal.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MetrajPanel.Core.Motor;

namespace MetrajPanel.Features.Panel
{
    public sealed class SembolKaydetPenceresi : Window
    {
        private sealed class MalzemeSatir
        {
            public MalzemeKatalog Malzeme { get; set; }
            public override string ToString()
            {
                string poz = string.IsNullOrWhiteSpace(Malzeme.PozNo) ? (Malzeme.Kod ?? "") : Malzeme.PozNo;
                string birim = string.IsNullOrWhiteSpace(Malzeme.Birim) ? "adet" : Malzeme.Birim;
                return (string.IsNullOrWhiteSpace(poz) ? "(poz yok)" : poz) + " — " + (Malzeme.Ad ?? "") + " [" + birim + "]";
            }
        }

        private readonly SembolVaryant _imza;
        private readonly byte[] _png;
        private readonly List<MalzemeKatalog> _katalog;
        private ListBox _liste;
        private TextBox _arama;

        /// <summary>Kaydetme basarili olduysa true.</summary>
        public bool Kaydedildi { get; private set; }
        /// <summary>Kaydedilen varyant.</summary>
        public SembolVaryant Sonuc { get; private set; }

        public SembolKaydetPenceresi(
            SembolVaryant imza, byte[] png, List<MalzemeKatalog> katalog, string projeAdi)
        {
            _imza = imza;
            _png = png;
            _katalog = katalog ?? new List<MalzemeKatalog>();

            Title = "Sembolü Kütüphaneye Ekle";
            Width = 620;
            Height = 520;
            MinWidth = 520;
            MinHeight = 420;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF6, 0xF9));
            ShowInTaskbar = false;

            Kur(projeAdi);
        }

        private void Kur(string projeAdi)
        {
            var kok = new Grid { Margin = new Thickness(14) };
            kok.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
            kok.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int i = 0; i < 3; i++) kok.RowDefinitions.Add(new RowDefinition());
            kok.RowDefinitions[0].Height = GridLength.Auto;
            kok.RowDefinitions[1].Height = new GridLength(1, GridUnitType.Star);
            kok.RowDefinitions[2].Height = GridLength.Auto;

            // Sol: onizleme + blok bilgisi
            var sol = new StackPanel();
            var cerceve = new Border
            {
                Width = 208, Height = 208,
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xD5, 0xDD, 0xE5)),
                BorderThickness = new Thickness(1),
                Child = new Image
                {
                    Width = 200, Height = 200,
                    Stretch = Stretch.Uniform,
                    Source = PngYukle()
                }
            };
            sol.Children.Add(cerceve);

            var bilgi = new TextBlock
            {
                Margin = new Thickness(0, 10, 0, 0),
                TextWrapping = TextWrapping.Wrap,
                Foreground = new SolidColorBrush(Color.FromRgb(0x27, 0x47, 0x66)),
                FontSize = 11.5,
                Text =
                    "Blok: " + (_imza?.BlokAdi ?? "-") + "\n" +
                    "Katman: " + (string.IsNullOrWhiteSpace(_imza?.Katman) ? "-" : _imza.Katman) + "\n" +
                    "Şekil: " + SekilOzeti(_imza) + "\n" +
                    "Proje: " + (string.IsNullOrWhiteSpace(projeAdi) ? "-" : projeAdi)
            };
            sol.Children.Add(bilgi);
            Grid.SetColumn(sol, 0);
            Grid.SetRowSpan(sol, 2);
            kok.Children.Add(sol);

            // Sağ: arama + liste
            var sag = new StackPanel();
            sag.Children.Add(new TextBlock
            {
                Text = "Bu sembol hangi malzeme? (ara ve seç)",
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x27, 0x47, 0x66)),
                Margin = new Thickness(0, 0, 0, 6)
            });

            _arama = new TextBox
            {
                Padding = new Thickness(6, 4, 6, 4),
                Margin = new Thickness(0, 0, 0, 6),
                ToolTip = "Poz no veya malzeme adı yazın"
            };
            _arama.TextChanged += (s, e) => ListeyiDoldur();
            sag.Children.Add(_arama);

            _liste = new ListBox
            {
                Height = 320
            };
            sag.Children.Add(_liste);

            Grid.SetColumn(sag, 1);
            Grid.SetRowSpan(sag, 2);
            sag.Margin = new Thickness(12, 0, 0, 0);
            kok.Children.Add(sag);

            // Alt: uyarı + düğmeler
            var alt = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            alt.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            alt.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var uyari = new TextBlock
            {
                Text = "Not: Malzeme başına en fazla 5 sembol varyantı tutulur.",
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = new SolidColorBrush(Color.FromRgb(0x70, 0x78, 0x82)),
                FontSize = 11
            };
            alt.Children.Add(uyari);

            var dugmeler = new StackPanel { Orientation = Orientation.Horizontal };
            var btnIptal = new Button
            {
                Content = "İptal",
                Padding = new Thickness(14, 6, 14, 6),
                Margin = new Thickness(0, 0, 8, 0)
            };
            btnIptal.Click += (s, e) => { DialogResult = false; };
            dugmeler.Children.Add(btnIptal);

            var btnKaydet = new Button
            {
                Content = "Kaydet",
                Padding = new Thickness(14, 6, 14, 6),
                Background = new SolidColorBrush(Color.FromRgb(0x00, 0x89, 0x7B)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            btnKaydet.Click += BtnKaydet_Click;
            dugmeler.Children.Add(btnKaydet);

            Grid.SetColumn(dugmeler, 1);
            alt.Children.Add(dugmeler);

            Grid.SetRow(alt, 2);
            Grid.SetColumnSpan(alt, 2);
            kok.Children.Add(alt);

            Content = kok;

            ListeyiDoldur();
            Loaded += (s, e) => _arama.Focus();
        }

        private ImageSource PngYukle()
        {
            if (_png == null || _png.Length == 0) return null;
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.StreamSource = new MemoryStream(_png);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch
            {
                return null;
            }
        }

        private static string SekilOzeti(SembolVaryant imza)
        {
            if (imza == null || imza.EntityTurleri == null || imza.EntityTurleri.Count == 0) return "-";
            return string.Join(", ", imza.EntityTurleri.OrderByDescending(k => k.Value)
                .Select(k => k.Key + ":" + k.Value));
        }

        private void ListeyiDoldur()
        {
            if (_liste == null) return;
            string a = (_arama?.Text ?? "").Trim();

            var uyanlar = _katalog.Where(m =>
            {
                if (a.Length == 0) return true;
                string metin = ((m.PozNo ?? "") + " " + (m.Kod ?? "") + " " + (m.Ad ?? "") + " " + (m.Kategori ?? "")).ToLowerInvariant();
                return a.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                    .All(p => metin.Contains(p));
            }).Take(400).Select(m => new MalzemeSatir { Malzeme = m }).ToList();

            _liste.ItemsSource = uyanlar;
            if (uyanlar.Count > 0) _liste.SelectedIndex = 0;
        }

        private void BtnKaydet_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var secili = _liste.SelectedItem as MalzemeSatir;
                if (secili == null)
                {
                    MessageBox.Show("Önce listeden bir malzeme seçin.", "Sembol",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                if (_imza == null)
                {
                    MessageBox.Show("Sembol imzası okunamadı (blok tanımı boş olabilir).", "Sembol",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var varyant = _imza.Kopyala();
                varyant.MalzemeKodu = !string.IsNullOrWhiteSpace(secili.Malzeme.PozNo)
                    ? secili.Malzeme.PozNo
                    : (secili.Malzeme.Kod ?? "");
                varyant.MalzemeAdi = secili.Malzeme.Ad ?? "";
                varyant.MalzemeBirim = string.IsNullOrWhiteSpace(secili.Malzeme.Birim) ? "adet" : secili.Malzeme.Birim;

                var kutuphane = SembolKutuphanesi.Yukle(null);
                var kayit = kutuphane.Kaydet(varyant, _png, out string hata);

                if (kayit == null)
                {
                    if (string.Equals(hata, "DOLU", StringComparison.OrdinalIgnoreCase))
                    {
                        var mevcut = kutuphane.MalzemeVaryantlari(varyant.MalzemeKodu);
                        string liste = string.Join("\n", mevcut.Select(v =>
                            "  • " + v.BlokAdi + " (" + v.Tarih + ")"));
                        MessageBox.Show(
                            "Bu malzemenin " + SembolKutuphanesi.MaksimumVaryant + " varyantı dolu:\n\n" +
                            liste + "\n\nYeni eklemek için önce birini silmeniz gerekir.",
                            "Sembol Kütüphanesi", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    MessageBox.Show("Sembol kaydedilemedi: " + (string.IsNullOrWhiteSpace(hata) ? "bilinmeyen hata" : hata),
                        "Sembol", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                Sonuc = kayit;
                Kaydedildi = true;
                DialogResult = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Sembol kaydetme hatası: " + ex.Message, "Hata",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
