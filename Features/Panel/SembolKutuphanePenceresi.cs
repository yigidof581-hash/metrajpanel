// SembolKutuphanePenceresi - ogrenilmis sembol kutuphanesi (galeri + sil/duzenle + toplu ogren).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MetrajPanel.Core;
using MetrajPanel.Core.Motor;

namespace MetrajPanel.Features.Panel
{
    public sealed class SembolKutuphanePenceresi : Window
    {
        private readonly TesisatTipi? _profil;
        private readonly ListBox _liste;
        private readonly Image _onizleme;
        private readonly TextBlock _detay;
        private readonly TextBlock _durum;
        private List<SembolVaryant> _varyantlar = new List<SembolVaryant>();

        public SembolKutuphanePenceresi(TesisatTipi? profil)
        {
            _profil = profil;

            Title = "Sembol Kütüphanesi";
            Width = 980;
            Height = 620;
            MinWidth = 820;
            MinHeight = 480;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF6, 0xF9));

            var kok = new Grid { Margin = new Thickness(12) };
            kok.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            kok.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(280) });
            kok.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            kok.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            kok.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var baslik = new TextBlock
            {
                Text = "Öğrenilmiş semboller (malzeme başına en fazla 5 varyant). Sağdaki önizleme seçili sembole aittir.",
                Margin = new Thickness(0, 0, 0, 8),
                Foreground = new SolidColorBrush(Color.FromRgb(0x27, 0x47, 0x66)),
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetColumnSpan(baslik, 2);
            kok.Children.Add(baslik);

            _liste = new ListBox { Margin = new Thickness(0, 0, 10, 0), FontSize = 12 };
            _liste.SelectionChanged += (s, e) => SecimiGoster();
            Grid.SetRow(_liste, 1);
            Grid.SetColumn(_liste, 0);
            kok.Children.Add(_liste);

            var sag = new StackPanel { Margin = new Thickness(0, 0, 0, 0) };
            var cerceve = new Border
            {
                Width = 260, Height = 260,
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xD5, 0xDD, 0xE5)),
                BorderThickness = new Thickness(1),
                Child = (_onizleme = new Image { Width = 248, Height = 248, Stretch = Stretch.Uniform })
            };
            sag.Children.Add(cerceve);
            _detay = new TextBlock
            {
                Margin = new Thickness(0, 10, 0, 0),
                TextWrapping = TextWrapping.Wrap,
                Foreground = new SolidColorBrush(Color.FromRgb(0x27, 0x47, 0x66)),
                FontSize = 12,
                Text = "Seçili sembol yok."
            };
            sag.Children.Add(_detay);
            Grid.SetRow(sag, 1);
            Grid.SetColumn(sag, 1);
            kok.Children.Add(sag);

            var alt = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            Grid.SetRow(alt, 2);
            Grid.SetColumnSpan(alt, 2);

            _durum = new TextBlock
            {
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = new SolidColorBrush(Color.FromRgb(0x55, 0x60, 0x66)),
                TextWrapping = TextWrapping.Wrap
            };
            DockPanel.SetDock(_durum, Dock.Left);
            alt.Children.Add(_durum);

            var dugmeler = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            dugmeler.Children.Add(Dugme("Yenile", Yenile_Click));
            dugmeler.Children.Add(Dugme("Düzenle (Malzeme)", Duzenle_Click));
            dugmeler.Children.Add(Dugme("Sil", Sil_Click));
            dugmeler.Children.Add(Dugme("Lejanttan Toplu Öğren", TopluOgren_Click, true));
            var kapat = Dugme("Kapat", (s, e) => Close());
            kapat.Margin = new Thickness(8, 0, 0, 0);
            dugmeler.Children.Add(kapat);
            DockPanel.SetDock(dugmeler, Dock.Right);
            alt.Children.Add(new Border()); // spacer
            alt.Children.Add(dugmeler);
            kok.Children.Add(alt);

            Content = kok;
            Loaded += (s, e) => Yenile();
        }

        private Button Dugme(string icerik, RoutedEventHandler tikla, bool vurgu = false)
        {
            var b = new Button
            {
                Content = icerik,
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 0, 8, 0),
                MinWidth = 90
            };
            if (vurgu)
            {
                b.Background = new SolidColorBrush(Color.FromRgb(0x00, 0x89, 0x7B));
                b.Foreground = Brushes.White;
                b.BorderThickness = new Thickness(0);
            }
            b.Click += tikla;
            return b;
        }

        private void Yenile_Click(object sender, RoutedEventArgs e) { Yenile(); }

        private void Yenile()
        {
            try
            {
                var kutuphane = SembolKutuphanesi.Yukle(null);
                _varyantlar = kutuphane.Varyantlar
                    .OrderBy(v => v.MalzemeKodu)
                    .ThenBy(v => v.BlokAdi)
                    .ThenBy(v => v.Tarih)
                    .ToList();

                _liste.ItemsSource = _varyantlar.Select(v => FormatSatir(v)).ToList();
                _durum.Text = "Toplam: " + _varyantlar.Count + " sembol | " +
                              _varyantlar.Select(v => v.MalzemeKodu).Distinct(StringComparer.OrdinalIgnoreCase).Count() +
                              " malzeme";
                if (_varyantlar.Count > 0) _liste.SelectedIndex = 0;
                else { _onizleme.Source = null; _detay.Text = "Henüz öğrenilmiş sembol yok."; }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Kütüphane okunamadı: " + ex.Message, "Hata",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static string FormatSatir(SembolVaryant v)
        {
            string kod = string.IsNullOrWhiteSpace(v.MalzemeKodu) ? "-" : v.MalzemeKodu;
            string ad = string.IsNullOrWhiteSpace(v.MalzemeAdi) ? "-" : v.MalzemeAdi;
            string blok = string.IsNullOrWhiteSpace(v.BlokAdi) ? "-" : v.BlokAdi;
            string kat = string.IsNullOrWhiteSpace(v.Katman) ? "-" : v.Katman;
            return kod + "  |  " + ad + "  [" + (v.MalzemeBirim ?? "adet") + "]  |  blok: " + blok + "  |  katman: " + kat + "  |  " + (v.Tarih ?? "");
        }

        private SembolVaryant Secili()
        {
            int i = _liste.SelectedIndex;
            if (i < 0 || i >= _varyantlar.Count) return null;
            return _varyantlar[i];
        }

        private void SecimiGoster()
        {
            var v = Secili();
            if (v == null)
            {
                _onizleme.Source = null;
                _detay.Text = "Seçili sembol yok.";
                return;
            }

            _onizleme.Source = PngYukle(v);
            _detay.Text =
                "Malzeme: " + (v.MalzemeKodu ?? "-") + " - " + (v.MalzemeAdi ?? "-") + "\n" +
                "Birim: " + (v.MalzemeBirim ?? "-") + "\n" +
                "Blok: " + (v.BlokAdi ?? "-") + "\n" +
                "Katman: " + (v.Katman ?? "-") + "\n" +
                "Kaynak: " + (v.KaynakProje ?? "-") + "\n" +
                "Tarih: " + (v.Tarih ?? "-") + "\n" +
                "Eşleşme sayısı: " + v.EslesmeSayaci + "\n" +
                "Şekil: " + SekilOzeti(v) + "\n" +
                "Dosya: " + (v.Dosya ?? "-");
        }

        private static string SekilOzeti(SembolVaryant v)
        {
            if (v == null || v.EntityTurleri == null || v.EntityTurleri.Count == 0) return "-";
            return string.Join(", ", v.EntityTurleri.OrderByDescending(k => k.Value).Select(k => k.Key + ":" + k.Value));
        }

        private static ImageSource PngYukle(SembolVaryant v)
        {
            try
            {
                if (v == null || string.IsNullOrWhiteSpace(v.Dosya) || string.IsNullOrWhiteSpace(v.PngDosya)) return null;
                string yol = Path.Combine(Path.GetDirectoryName(v.Dosya) ?? ".", v.PngDosya);
                if (!File.Exists(yol)) return null;
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(yol, UriKind.Absolute);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch { return null; }
        }

        private void Sil_Click(object sender, RoutedEventArgs e)
        {
            var v = Secili();
            if (v == null)
            {
                MessageBox.Show("Silmek için bir sembol seçin.", "Sembol Kütüphanesi",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var onay = MessageBox.Show(
                "Bu sembol silinsin mi?\n\nMalzeme: " + v.MalzemeKodu + " - " + v.MalzemeAdi +
                "\nBlok: " + v.BlokAdi,
                "Sembol Sil", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (onay != MessageBoxResult.Yes) return;

            try
            {
                var kutuphane = SembolKutuphanesi.Yukle(null);
                // Aynı kaydı dosya yolundan bul (liste örneği farklı yüklemeden gelebilir)
                var hedef = kutuphane.Varyantlar.FirstOrDefault(x =>
                    string.Equals(x.Dosya, v.Dosya, StringComparison.OrdinalIgnoreCase))
                    ?? v;
                if (!kutuphane.Sil(hedef, out string hata))
                {
                    MessageBox.Show("Silinemedi: " + hata, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                PanelMetrajMotorYeni.OgrenilenSembolleriYenile();
                Yenile();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Silme hatası: " + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Duzenle_Click(object sender, RoutedEventArgs e)
        {
            var v = Secili();
            if (v == null)
            {
                MessageBox.Show("Düzenlemek için bir sembol seçin.", "Sembol Kütüphanesi",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                var katalog = PanelMetrajMotorYeni.KutuphaneKatalogu(_profil);
                var secici = new MalzemeSecPenceresi(katalog, v.MalzemeKodu);
                secici.Owner = this;
                if (secici.ShowDialog() != true || secici.Secilen == null) return;

                var kutuphane = SembolKutuphanesi.Yukle(null);
                var hedef = kutuphane.Varyantlar.FirstOrDefault(x =>
                    string.Equals(x.Dosya, v.Dosya, StringComparison.OrdinalIgnoreCase))
                    ?? v;

                string yeniKod = !string.IsNullOrWhiteSpace(secici.Secilen.PozNo) ? secici.Secilen.PozNo : (secici.Secilen.Kod ?? "");
                if (!kutuphane.Guncelle(hedef, yeniKod, secici.Secilen.Ad ?? "", secici.Secilen.Birim ?? "adet", out string hata))
                {
                    MessageBox.Show("Güncellenemedi: " + hata, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                PanelMetrajMotorYeni.OgrenilenSembolleriYenile();
                Yenile();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Düzenleme hatası: " + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void TopluOgren_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var pencere = new SembolTopluOgrenPenceresi(_profil);
                pencere.Owner = this;
                pencere.ShowDialog();
                Yenile(); // toplu öğrenmeden sonra listeyi tazele
            }
            catch (Exception ex)
            {
                MessageBox.Show("Toplu öğrenme açılamadı: " + ex.Message, "Hata",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    /// <summary>Malzeme seçme diyaloğu (düzenleme için).</summary>
    internal sealed class MalzemeSecPenceresi : Window
    {
        private readonly List<MalzemeKatalog> _katalog;
        private readonly ListBox _liste;
        private readonly TextBox _arama;
        private readonly TextBox _serbest;
        public MalzemeKatalog Secilen { get; private set; }

        private sealed class Satir
        {
            public MalzemeKatalog M { get; set; }
            public override string ToString()
            {
                string poz = string.IsNullOrWhiteSpace(M.PozNo) ? (M.Kod ?? "") : M.PozNo;
                return (string.IsNullOrWhiteSpace(poz) ? "(poz yok)" : poz) + " — " + (M.Ad ?? "") + " [" + (M.Birim ?? "adet") + "]";
            }
        }

        public MalzemeSecPenceresi(List<MalzemeKatalog> katalog, string mevcutKod)
        {
            _katalog = katalog ?? new List<MalzemeKatalog>();
            Title = "Malzeme Seç";
            Width = 560;
            Height = 480;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF6, 0xF9));

            var kok = new DockPanel { Margin = new Thickness(12) };
            var ust = new TextBlock { Text = "Yeni malzemeyi seçin (ara ve çift tıkla veya Seç):", Margin = new Thickness(0, 0, 0, 6) };
            DockPanel.SetDock(ust, Dock.Top);
            kok.Children.Add(ust);

            _arama = new TextBox { Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(6, 4, 6, 4) };
            _arama.TextChanged += (s, e) => Doldur();
            DockPanel.SetDock(_arama, Dock.Top);
            kok.Children.Add(_arama);

            var serbestPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            serbestPanel.Children.Add(new TextBlock
            {
                Text = "veya serbest ad:",
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            });
            _serbest = new TextBox { Width = 300, Padding = new Thickness(6, 4, 6, 4) };
            _serbest.KeyDown += (s, e) => { if (e.Key == Key.Enter) SerbestKullan(); };
            serbestPanel.Children.Add(_serbest);
            var serbestDugme = new Button { Content = "Bu adı kullan", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(8, 0, 0, 0) };
            serbestDugme.Click += (s, e) => SerbestKullan();
            serbestPanel.Children.Add(serbestDugme);
            DockPanel.SetDock(serbestPanel, Dock.Top);
            kok.Children.Add(serbestPanel);

            var alt = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
            var iptal = new Button { Content = "İptal", Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 8, 0) };
            iptal.Click += (s, e) => DialogResult = false;
            var sec = new Button { Content = "Seç", Padding = new Thickness(12, 6, 12, 6) };
            sec.Click += (s, e) => Sec();
            alt.Children.Add(iptal); alt.Children.Add(sec);
            DockPanel.SetDock(alt, Dock.Bottom);
            kok.Children.Add(alt);

            _liste = new ListBox();
            _liste.MouseDoubleClick += (s, e) => Sec();
            kok.Children.Add(_liste);

            Content = kok;
            _arama.Text = mevcutKod ?? "";
            Doldur();
            Loaded += (s, e) => _arama.Focus();
        }

        private void Doldur()
        {
            string a = (_arama.Text ?? "").Trim();
            var uyanlar = _katalog.Where(m =>
            {
                if (a.Length == 0) return true;
                string metin = ((m.PozNo ?? "") + " " + (m.Kod ?? "") + " " + (m.Ad ?? "") + " " + (m.Kategori ?? "")).ToLowerInvariant();
                return a.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).All(p => metin.Contains(p));
            }).Take(500).Select(m => new Satir { M = m }).ToList();
            _liste.ItemsSource = uyanlar;
            if (uyanlar.Count > 0) _liste.SelectedIndex = 0;
        }

        /// <summary>Katalogda olmayan bir malzeme adını serbestçe kullanır (kod otomatik: OZEL-...).</summary>
        private void SerbestKullan()
        {
            string ad = (_serbest.Text ?? "").Trim();
            if (ad.Length == 0)
            {
                MessageBox.Show("Serbest ad kutusuna bir malzeme adı yazın.", "Malzeme", MessageBoxButton.OK, MessageBoxImage.Information);
                _serbest.Focus();
                return;
            }

            Secilen = new MalzemeKatalog
            {
                Kod = SerbestKod(ad),
                Ad = ad,
                Kategori = "Özel",
                Birim = "adet",
                OlcumTipi = "nokta"
            };
            DialogResult = true;
        }

        /// <summary>Serbest addan dosya/klasör güvenli, ASCII bir kod üretir (OZEL-...).</summary>
        private static string SerbestKod(string ad)
        {
            var sb = new StringBuilder("OZEL-");
            foreach (char ham in ad)
            {
                char c = ham;
                switch (ham)
                {
                    case 'Ç': case 'ç': c = 'C'; break;
                    case 'Ğ': case 'ğ': c = 'G'; break;
                    case 'İ': case 'ı': c = 'I'; break;
                    case 'i': c = 'I'; break;
                    case 'Ö': case 'ö': c = 'O'; break;
                    case 'Ş': case 'ş': c = 'S'; break;
                    case 'Ü': case 'ü': c = 'U'; break;
                }
                if (char.IsLetterOrDigit(c))
                {
                    sb.Append(char.ToUpperInvariant(c));
                }
                else if (sb[sb.Length - 1] != '-')
                {
                    sb.Append('-');
                }
                if (sb.Length >= 28) break;
            }
            string kod = sb.ToString().TrimEnd('-');
            return kod.Length <= 5 ? "OZEL-MALZEME" : kod;
        }

        private void Sec()
        {
            var s = _liste.SelectedItem as Satir;
            if (s == null) { MessageBox.Show("Bir malzeme seçin.", "Seçim", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            Secilen = s.M;
            DialogResult = true;
        }
    }
}
