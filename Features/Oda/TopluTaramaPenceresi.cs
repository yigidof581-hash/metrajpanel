// Toplu tarama penceresi — tamamen C# ile kurulur (XAML yok, csproj'a dokunmaz).
// Yalnızca arayüz; iş mantığı TopluTaramaViewModel'de.
using System;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace MetrajPanel.Features.Oda
{
    /// <summary>Klasör seç → tara → tabloya bas penceresi (AutoCAD'den bağımsız okuma).</summary>
    public sealed class TopluTaramaPenceresi : Window
    {
        private readonly TopluTaramaViewModel _vm;

        /// <summary>Data\Profiles klasörünü derleme konumundan yukarı doğru bulur.</summary>
        private static string ProfilKlasoru()
        {
            string taban = Path.GetDirectoryName(typeof(TopluTaramaViewModel).Assembly.Location) ?? "";
            for (int i = 0; i < 6 && !string.IsNullOrEmpty(taban); i++)
            {
                string aday = Path.Combine(taban, "Data", "Profiles");
                if (Directory.Exists(aday)) return aday;

                var ust = Directory.GetParent(taban);
                taban = ust == null ? null : ust.FullName;
            }
            return Path.Combine(taban ?? "", "Data", "Profiles");
        }

        private TextBox _txtKlasor;
        private ComboBox _cmbDesen;
        private TextBox _txtEsZamanli;
        private CheckBox _chkAlt;
        private CheckBox _chkDetay;
        private ComboBox _cmbProfil;
        private Button _btnTara;
        private Button _btnDurdur;
        private Button _btnExcel;
        private Button _btnMetrajHesapla;
        private ProgressBar _bar;
        private TextBlock _lblDurum;
        private TextBlock _lblOzet;
        private TextBlock _lblKaynak;
        private DataGrid _dgDosya;
        private DataGrid _dgKatman;
        private DataGrid _dgHata;
        private DataGrid _dgMetraj;
        private ListBox _lstUyari;
        private ListBox _lstLog;

        public TopluTaramaPenceresi()
            : this(null)
        {
        }

        public TopluTaramaPenceresi(string exeYolu)
        {
            _vm = new TopluTaramaViewModel(exeYolu);
            Kur();
            _vm.PropertyChanged += VmDegisti;
            Loaded += (s, e) => DurumGuncelle();
        }

        public TopluTaramaViewModel Model { get { return _vm; } }

        // --- arayüz kurulumu --------------------------------------------------

        private void Kur()
        {
            Title = "Toplu Tarama — AutoCAD'siz DWG/DXF";
            Width = 1020;
            Height = 660;
            MinWidth = 760;
            MinHeight = 460;
            Background = Firca("#F5F8FC");
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI");
            FontSize = 12;

            var kok = new Grid { Margin = new Thickness(12) };
            kok.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            kok.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            kok.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            kok.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var ust = UstPanel();
            Grid.SetRow(ust, 0);
            kok.Children.Add(ust);

            var orta = IlerlemePanel();
            Grid.SetRow(orta, 1);
            kok.Children.Add(orta);

            var sekmeler = Sekmeler();
            Grid.SetRow(sekmeler, 2);
            kok.Children.Add(sekmeler);

            var alt = AltPanel();
            Grid.SetRow(alt, 3);
            kok.Children.Add(alt);

            Content = kok;
        }

        private Border UstPanel()
        {
            var ic = new Grid();
            ic.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ic.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ic.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ic.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ic.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var etiket = new TextBlock
            {
                Text = "Klasör:",
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0),
                Foreground = Firca("#5B738B")
            };
            Grid.SetColumn(etiket, 0);
            ic.Children.Add(etiket);

            _txtKlasor = new TextBox
            {
                Height = 30,
                Padding = new Thickness(6, 2, 6, 2),
                VerticalContentAlignment = VerticalAlignment.Center,
                BorderBrush = Firca("#D8E2ED"),
                Background = Brushes.White,
                Margin = new Thickness(0, 0, 6, 0)
            };
            Grid.SetColumn(_txtKlasor, 1);
            ic.Children.Add(_txtKlasor);

            var btnGozat = Dugme("Klasör Seç…", false);
            btnGozat.Click += Gozat_Click;
            Grid.SetColumn(btnGozat, 2);
            ic.Children.Add(btnGozat);

            _btnTara = Dugme("Tara", true);
            _btnTara.Click += Tara_Click;
            Grid.SetColumn(_btnTara, 3);
            ic.Children.Add(_btnTara);

            _btnDurdur = Dugme("Durdur", false);
            _btnDurdur.IsEnabled = false;
            _btnDurdur.Click += (s, e) => _vm.Iptal();
            Grid.SetColumn(_btnDurdur, 4);
            ic.Children.Add(_btnDurdur);

            var secenek = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 8, 0, 0)
            };

            secenek.Children.Add(new TextBlock
            {
                Text = "Dosya türü:",
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0),
                Foreground = Firca("#5B738B")
            });

            _cmbDesen = new ComboBox { Width = 140, Height = 28, Margin = new Thickness(0, 0, 14, 0) };
            foreach (var d in _vm.Desenler) _cmbDesen.Items.Add(d);
            _cmbDesen.SelectedIndex = 0;
            secenek.Children.Add(_cmbDesen);

            secenek.Children.Add(new TextBlock
            {
                Text = "Profil:",
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0),
                Foreground = Firca("#5B738B")
            });

            _cmbProfil = new ComboBox { Width = 150, Height = 28, Margin = new Thickness(0, 0, 14, 0) };
            _vm.ProfilleriYukle(ProfilKlasoru());
            foreach (var p in _vm.Profiller) _cmbProfil.Items.Add(p);
            if (_cmbProfil.Items.Count > 0) _cmbProfil.SelectedIndex = 0;
            _cmbProfil.SelectedItem = _vm.SeciliProfil;
            secenek.Children.Add(_cmbProfil);

            secenek.Children.Add(new TextBlock
            {
                Text = "Eşzamanlı:",
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0),
                Foreground = Firca("#5B738B")
            });

            _txtEsZamanli = new TextBox
            {
                Text = "2",
                Width = 46,
                Height = 28,
                Margin = new Thickness(0, 0, 14, 0),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            secenek.Children.Add(_txtEsZamanli);

            _chkAlt = new CheckBox
            {
                Content = "Alt klasörler",
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 14, 0)
            };
            secenek.Children.Add(_chkAlt);

            _chkDetay = new CheckBox
            {
                Content = "Varlık detayı da oku (yavaş)",
                VerticalAlignment = VerticalAlignment.Center
            };
            secenek.Children.Add(_chkDetay);

            var yigin = new StackPanel();
            yigin.Children.Add(ic);
            yigin.Children.Add(secenek);

            return Kart(yigin);
        }

        private Border IlerlemePanel()
        {
            var yigin = new StackPanel();

            _bar = new ProgressBar
            {
                Height = 14,
                Minimum = 0,
                Maximum = 100,
                Foreground = Firca("#1F5FAE"),
                Background = Firca("#ECF2F8"),
                Margin = new Thickness(0, 0, 0, 6)
            };
            yigin.Children.Add(_bar);

            _lblDurum = new TextBlock { Text = "Hazır.", Foreground = Firca("#274766") };
            yigin.Children.Add(_lblDurum);

            _lblOzet = new TextBlock
            {
                Text = "",
                Foreground = Firca("#1F5FAE"),
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 4, 0, 0)
            };
            yigin.Children.Add(_lblOzet);

            return Kart(yigin);
        }

        private TabControl Sekmeler()
        {
            var tab = new TabControl { Background = Brushes.White, BorderBrush = Firca("#D8E2ED") };

            _dgDosya = Tablo(new[]
            {
                Kolon("Dosya", "Ad", 260),
                Kolon("Birim", "Birim", 90),
                Kolon("Varlık", "Entity", 70),
                Kolon("Uzunluk (m)", "UzunlukMetre", 110, "N3"),
                Kolon("Blok", "Blok", 60),
                Kolon("Yazı", "Yazi", 60),
                Kolon("Katman", "KatmanSayisi", 70)
            }, _vm.Dosyalar);

            _dgKatman = Tablo(new[]
            {
                Kolon("Katman", "Katman", 300),
                Kolon("Uzunluk (m)", "UzunlukMetre", 140, "N3"),
                Kolon("Dosya Sayısı", "DosyaSayisi", 110)
            }, _vm.Katmanlar);

            _dgHata = Tablo(new[]
            {
                Kolon("Dosya", "Dosya", 320),
                Kolon("Mesaj", "Mesaj", 420),
                Kolon("Kod", "CikisKodu", 60)
            }, _vm.Hatalar);

            _lstLog = new ListBox
            {
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11,
                BorderThickness = new Thickness(0)
            };
            _lstLog.SetBinding(ItemsControl.ItemsSourceProperty,
                new Binding { Source = _vm.Log });

            _lstUyari = new ListBox
            {
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11,
                BorderThickness = new Thickness(0)
            };
            _lstUyari.SetBinding(ItemsControl.ItemsSourceProperty,
                new Binding { Source = _vm.MetrajUyarilar });

            _dgMetraj = Tablo(new[]
            {
                Kolon("Dosya", "Dosya", 200),
                Kolon("Poz No", "PozNo", 170),
                Kolon("Tanım", "Tanim", 240),
                Kolon("Kategori", "Kategori", 85),
                Kolon("DN", "Dn", 50),
                Kolon("Miktar", "Miktar", 90, "N2"),
                Kolon("Birim", "Birim", 55),
                Kolon("Eşleşme", "Durum", 70),
                Kolon("B.Fiyat", "BirimFiyat", 80, "N2"),
                Kolon("Tutar", "Tutar", 90, "N2")
            }, _vm.MetrajKalemler);

            tab.Items.Add(new TabItem { Header = "Dosyalar", Content = _dgDosya });
            tab.Items.Add(new TabItem { Header = "Katman Toplamları", Content = _dgKatman });
            tab.Items.Add(new TabItem { Header = "Hatalar", Content = _dgHata });
            tab.Items.Add(new TabItem { Header = "Metraj Kalemleri", Content = _dgMetraj });
            tab.Items.Add(new TabItem { Header = "Uyarılar", Content = _lstUyari });
            tab.Items.Add(new TabItem { Header = "Günlük", Content = _lstLog });

            return tab;
        }

        private Border AltPanel()
        {
            var izgara = new Grid();
            izgara.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            izgara.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            izgara.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _lblKaynak = new TextBlock
            {
                Text = "OdaOku: " + _vm.OdaOkuYolu,
                Foreground = _vm.OdaOkuVar ? Firca("#5B738B") : Firca("#B3261E"),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                FontSize = 11
            };
            Grid.SetColumn(_lblKaynak, 0);
            izgara.Children.Add(_lblKaynak);

            _btnExcel = Dugme("Excel'e Aktar", false);
            _btnExcel.Click += Excel_Click;
            Grid.SetColumn(_btnExcel, 1);
            izgara.Children.Add(_btnExcel);

            _btnMetrajHesapla = Dugme("Metraj Hesapla", false);
            _btnMetrajHesapla.Click += MetrajHesapla_Click;
            Grid.SetColumn(_btnMetrajHesapla, 2);
            izgara.Children.Add(_btnMetrajHesapla);

            return Kart(izgara);
        }

        // --- olaylar ----------------------------------------------------------

        private void Gozat_Click(object sender, RoutedEventArgs e)
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog())
            {
                dlg.Description = "Çizim klasörünü seçin";
                dlg.ShowNewFolderButton = false;

                if (!string.IsNullOrWhiteSpace(_txtKlasor.Text) && System.IO.Directory.Exists(_txtKlasor.Text))
                    dlg.SelectedPath = _txtKlasor.Text;

                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    _txtKlasor.Text = dlg.SelectedPath;
            }
        }

        private async void Tara_Click(object sender, RoutedEventArgs e)
        {
            if (!_vm.OdaOkuVar)
            {
                MessageBox.Show(this,
                    "OdaOku.exe bulunamadi.\n\n" +
                    "ODAOKU_EXE ortam degiskenini ayarlayin ya da exe'yi\n" +
                    "OdaKaynak\\OdaOku\\bin altinda birakin.\n\n" +
                    "Aranan yol: " + _vm.OdaOkuYolu,
                    "OdaOku bulunamadi", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _vm.Klasor = (_txtKlasor.Text ?? "").Trim();
            _vm.AltKlasorler = _chkAlt.IsChecked == true;
            _vm.Detay = _chkDetay.IsChecked == true;
            _vm.DesenIndex = _cmbDesen.SelectedIndex < 0 ? 0 : _cmbDesen.SelectedIndex;
            if (_cmbProfil.SelectedItem is string) _vm.SeciliProfil = (string)_cmbProfil.SelectedItem;

            int n;
            if (int.TryParse((_txtEsZamanli.Text ?? "").Trim(), out n)) _vm.EsZamanli = n;

            await _vm.TaraAsync();
            DurumGuncelle();
        }

        private void Excel_Click(object sender, RoutedEventArgs e)
        {
            if (_vm.Bos)
            {
                MessageBox.Show(this, "Aktarilacak sonuc yok. Once tarama yapin.",
                    "Bos sonuc", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Tarama sonucunu kaydet",
                Filter = "Excel calisma kitabi|*.xlsx",
                FileName = "toplu-tarama.xlsx",
                DefaultExt = ".xlsx"
            };

            if (dlg.ShowDialog(this) != true) return;

            try
            {
                _vm.ExcelAktar(dlg.FileName);
                MessageBox.Show(this, "Excel yazildi:\n" + dlg.FileName,
                    "Tamam", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    "Excel yazilamadi:\n" + ex.Message + "\n\nExcel kurulu mu?",
                    "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void MetrajHesapla_Click(object sender, RoutedEventArgs e)
        {
            if (_vm.MetrajHesaplandi && _vm.MetrajKalemler.Count == 0 && string.IsNullOrEmpty(_vm.MetrajHata))
            {
                MessageBox.Show(this, "Metraj hesaplanacak kayit yok. Once tarama yapin.",
                    "Bos sonuc", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _btnMetrajHesapla.IsEnabled = false;
            _lblDurum.Text = "Metraj hesaplaniyor...";

            if (_cmbProfil.SelectedItem is string) _vm.SeciliProfil = (string)_cmbProfil.SelectedItem;

            try
            {
                await _vm.MetrajHesaplaAsync();
                DurumGuncelle();

                if (!string.IsNullOrEmpty(_vm.MetrajHata))
                {
                    MessageBox.Show(this, _vm.MetrajHata, "Metraj", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                else
                {
                    _vm.GuncelLog("Metraj hesaplandi: " + _vm.MetrajKalemler.Count + " kalem.");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    "Metraj hesaplanamadi:\n" + ex.Message,
                    "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _btnMetrajHesapla.IsEnabled = true;
            }
        }

        private void VmDegisti(object sender, PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case "Ilerleme":
                    _bar.Value = _vm.Ilerleme;
                    break;
                case "Durum":
                    _lblDurum.Text = _vm.Durum;
                    break;
                case "Ozet":
                    _lblOzet.Text = _vm.Ozet;
                    break;
                case "DevamEdiyor":
                    DurumGuncelle();
                    break;
            }
        }

        private void DurumGuncelle()
        {
            bool mesgul = _vm.DevamEdiyor;
            _btnTara.IsEnabled = !mesgul;
            _btnDurdur.IsEnabled = mesgul;
            _btnExcel.IsEnabled = !mesgul && !_vm.Bos;
            _btnMetrajHesapla.IsEnabled = !mesgul && !_vm.Bos;
            _txtKlasor.IsEnabled = !mesgul;
            _chkAlt.IsEnabled = !mesgul;
            _chkDetay.IsEnabled = !mesgul;
            _cmbDesen.IsEnabled = !mesgul;
            _cmbProfil.IsEnabled = !mesgul;
            _txtEsZamanli.IsEnabled = !mesgul;
        }

        // --- küçük yardımcılar ------------------------------------------------

        private static Brush Firca(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        private static Border Kart(UIElement icerik)
        {
            return new Border
            {
                Background = Brushes.White,
                BorderBrush = Firca("#D8E2ED"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 0, 8),
                Child = icerik
            };
        }

        private static Button Dugme(string metin, bool birincil)
        {
            return new Button
            {
                Content = metin,
                Height = 30,
                Padding = new Thickness(12, 0, 12, 0),
                Margin = new Thickness(0, 0, 6, 0),
                Background = Firca(birincil ? "#1F5FAE" : "#ECF2F8"),
                Foreground = Firca(birincil ? "#FFFFFF" : "#274766"),
                BorderBrush = Firca(birincil ? "#1F5FAE" : "#D8E2ED"),
                FontWeight = birincil ? FontWeights.SemiBold : FontWeights.Normal,
                Cursor = System.Windows.Input.Cursors.Hand
            };
        }

        private static DataGrid Tablo(DataGridColumn[] kolonlar, System.Collections.IEnumerable kaynak)
        {
            var dg = new DataGrid
            {
                AutoGenerateColumns = false,
                IsReadOnly = true,
                CanUserAddRows = false,
                CanUserDeleteRows = false,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                RowHeaderWidth = 0,
                BorderThickness = new Thickness(0),
                AlternatingRowBackground = Firca("#F7FAFD"),
                ItemsSource = kaynak
            };

            foreach (var k in kolonlar) dg.Columns.Add(k);
            return dg;
        }

        private static DataGridTextColumn Kolon(string baslik, string yol, double genislik, string bicim = null)
        {
            var baglanti = new Binding(yol);
            if (!string.IsNullOrEmpty(bicim)) baglanti.StringFormat = bicim;

            return new DataGridTextColumn
            {
                Header = baslik,
                Binding = baglanti,
                Width = genislik,
                IsReadOnly = true
            };
        }
    }
}
