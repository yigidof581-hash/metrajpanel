// Katalog seçim penceresi — kütüphanedeki (Data\Kutuphane\*.json) kalemlerden seçim.
// Seçim yapılınca CadKatalogYerlestir.Secili'ye yazılır, panel MPLIBYERLESTIR komutunu gönderir.
// Tamamen C# ile kurulur (XAML yok, csproj jokeri Features\**\*.cs ile derlenir).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MetrajPanel.Core.Motor;
using MetrajPanel.Features.Cad;
using MetrajPanel.Features.Panel;

namespace MetrajPanel
{
    /// <summary>Kalem seçme satırı (DataGrid için).</summary>
    public sealed class KalemSatiri
    {
        public string Kod { get; set; } = "";
        public string Ad { get; set; } = "";
        public string Disiplin { get; set; } = "";
        public string Kategori { get; set; } = "";
        public int Dn { get; set; }
        public string Birim { get; set; } = "";
        public MalzemeKatalog Kaynak { get; set; }
    }

    /// <summary>
    /// Katalog seçici: disiplin filtresi + arama + kalem listesi.
    /// "Yerleştir" basınca seçili kalem CadKatalogYerlestir'e yazılır, MPLIBYERLESTIR gönderilir.
    /// </summary>
    public sealed class KatalogSecPenceresi : Window
    {
        private readonly PanelViewModel _vm;
        private ComboBox _cmbDisiplin;
        private TextBox _txtAra;
        private DataGrid _dg;
        private TextBlock _lblDurum;
        private List<KalemSatiri> _tum;

        public KatalogSecPenceresi(PanelViewModel vm)
        {
            _vm = vm ?? throw new ArgumentNullException(nameof(vm));

            Title = "Kalem Seç (Kütüphane)";
            Width = 720;
            Height = 560;
            MinWidth = 560;
            MinHeight = 420;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF6, 0xF9));

            Kur();
            Yukle();
        }

        private void Kur()
        {
            var kok = new Grid();
            kok.Margin = new Thickness(12);
            kok.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            kok.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            kok.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            kok.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var baslik = new TextBlock
            {
                Text = "Kalem Seç — Kütüphaneden",
                FontSize = 16, FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x27, 0x47, 0x66)),
                Margin = new Thickness(0, 0, 0, 8)
            };
            kok.Children.Add(baslik);

            // Filtre satırı
            var filtre = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            filtre.Children.Add(new TextBlock { Text = "Disiplin:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            _cmbDisiplin = new ComboBox { Width = 140, Margin = new Thickness(0, 0, 12, 0) };
            _cmbDisiplin.Items.Add("(Tümü)");
            foreach (var d in TumDisiplinler()) _cmbDisiplin.Items.Add(d);
            _cmbDisiplin.SelectedIndex = 0;
            _cmbDisiplin.SelectionChanged += (s, e) => Filtrele();
            filtre.Children.Add(_cmbDisiplin);

            filtre.Children.Add(new TextBlock { Text = "Ara:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            _txtAra = new TextBox { Width = 220, Text = "Ara..." };
            _txtAra.GotFocus += (s, e) => { if (_txtAra.Text == "Ara...") _txtAra.Text = ""; };
            _txtAra.LostFocus += (s, e) => { if (string.IsNullOrWhiteSpace(_txtAra.Text)) _txtAra.Text = "Ara..."; };
            _txtAra.TextChanged += (s, e) => Filtrele();
            filtre.Children.Add(_txtAra);
            Grid.SetRow(filtre, 1);
            kok.Children.Add(filtre);

            _dg = new DataGrid
            {
                AutoGenerateColumns = false, CanUserAddRows = false, IsReadOnly = true,
                SelectionMode = DataGridSelectionMode.Single,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                Background = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(0xDD, 0xE3, 0xEA)),
                BorderThickness = new Thickness(1)
            };
            Kolon(_dg, "Kod", "Kod", 90);
            Kolon(_dg, "Tanım", "Ad", 260);
            Kolon(_dg, "Disiplin", "Disiplin", 80);
            Kolon(_dg, "Kategori", "Kategori", 140);
            Kolon(_dg, "DN", "Dn", 55);
            Kolon(_dg, "Birim", "Birim", 60);
            Grid.SetRow(_dg, 2);
            kok.Children.Add(_dg);

            _lblDurum = new TextBlock { Text = "", Foreground = new SolidColorBrush(Color.FromRgb(0x55, 0x65, 0x75)), Margin = new Thickness(0, 8, 0, 8) };
            Grid.SetRow(_lblDurum, 3);

            var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Grid.SetRow(bar, 3);
            bar.Children.Add(Buton("Yerleştir", (s, e) => Yerlestir()));
            kok.Children.Add(bar);
            // Not: durum ve bar aynı satırda; bar sağa yaslı.
            _lblDurum.HorizontalAlignment = HorizontalAlignment.Left;

            Content = kok;
        }

        private static void Kolon(DataGrid dg, string baslik, string yol, double w)
        {
            dg.Columns.Add(new DataGridTextColumn { Header = baslik, Binding = new System.Windows.Data.Binding(yol), Width = new DataGridLength(w) });
        }

        private Button Buton(string metin, RoutedEventHandler h)
        {
            var b = new Button { Content = metin, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(4, 0, 0, 0), Cursor = System.Windows.Input.Cursors.Hand };
            b.Click += h;
            return b;
        }

        private static List<string> TumDisiplinler()
        {
            var set = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in _cache)
                if (!string.IsNullOrWhiteSpace(m.Disiplin)) set.Add(m.Disiplin);
            return set.ToList();
        }

        private static List<MalzemeKatalog> _cache = new List<MalzemeKatalog>();

        private void Yukle()
        {
            try
            {
                _cache = PanelMetrajMotorYeni.KutuphaneKatalogu(_vm.SeciliProfil);
            }
            catch { _cache = new List<MalzemeKatalog>(); }

            _tum = _cache.Select(m => new KalemSatiri
            {
                Kod = m.Kod, Ad = m.Ad, Disiplin = m.Disiplin, Kategori = m.Kategori,
                Dn = m.Dn, Birim = m.Birim, Kaynak = m
            }).ToList();

            // Disiplin listesini yeniden doldur (cache'ten sonra).
            _cmbDisiplin.Items.Clear();
            _cmbDisiplin.Items.Add("(Tümü)");
            foreach (var d in TumDisiplinler()) _cmbDisiplin.Items.Add(d);
            _cmbDisiplin.SelectedIndex = 0;

            Filtrele();
        }

        private void Filtrele()
        {
            if (_tum == null) return;
            string d = _cmbDisiplin?.SelectedItem as string;
            string a = (_txtAra?.Text ?? "").Trim();
            bool araAktif = a.Length > 0 && a != "Ara...";

            IEnumerable<KalemSatiri> q = _tum;
            if (!string.IsNullOrEmpty(d) && d != "(Tümü)")
                q = q.Where(x => string.Equals(x.Disiplin, d, StringComparison.OrdinalIgnoreCase));
            if (araAktif)
                q = q.Where(x => (x.Ad ?? "").IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0
                              || (x.Kod ?? "").IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0);

            _dg.ItemsSource = q.ToList();
            _lblDurum.Text = _dg.Items.Count + " kalem";
        }

        private void Yerlestir()
        {
            var satir = _dg.SelectedItem as KalemSatiri;
            if (satir == null || satir.Kaynak == null)
            {
                MessageBox.Show("Önce listeden bir kalem seçin.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var k = satir.Kaynak;
            CadKatalogYerlestir.Secili = new SeciliKalem
            {
                Kod = k.Kod, Ad = k.Ad, Kategori = k.Kategori, Disiplin = k.Disiplin,
                Dn = k.Dn, Birim = k.Birim,
                BlokDesenleri = k.BlokDesenleri ?? new List<string>(),
                LayerDesenleri = k.LayerDesenleri ?? new List<string>()
            };

            // Panel -> AutoCAD komutu.
            bool gonderildi = CadKopru.KomutGonder("MPLIBYERLESTIR");
            if (!gonderildi)
            {
                MessageBox.Show("AutoCAD belgesi yok.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            DialogResult = true;
            Close();
        }
    }
}