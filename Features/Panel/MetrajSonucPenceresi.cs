// Metraj sonuç penceresi — "Analiz Et" sonucu ayrı ekranda gösterilir.
// Tamamen C# ile kurulur (XAML yok, csproj'a dokunmaz).
// Sol: metraj kalemleri tablosu, Sağ: kategori özeti. Alt: Excel'e aktar.
using System;
using System.Collections.Generic;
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
        private readonly List<string> _kolonlar = new List<string>
            { "PozNo", "Tanim", "Kategori", "Birim", "Miktar", "Dn", "Bmk", "Durum", "Kaynak" };
        private readonly Dictionary<string, CheckBox> _kolonChk = new Dictionary<string, CheckBox>();
        private readonly Dictionary<string, DataGridColumn> _kolonCol = new Dictionary<string, DataGridColumn>();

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

            var rows = new RowDefinition[4];
            for (int i = 0; i < rows.Length; i++) rows[i] = new RowDefinition();
            rows[0].Height = GridLength.Auto;
            rows[1].Height = GridLength.Auto;
            rows[2].Height = new GridLength(1, GridUnitType.Star);
            rows[3].Height = GridLength.Auto;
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
            orta.SetValue(Grid.RowProperty, 2);
            orta.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            orta.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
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
            EkleKolon(_dgMetraj, "Birim", "BirimGoster", 60);
            EkleKolon(_dgMetraj, "Miktar", "MiktarGoster", 80);
            EkleKolon(_dgMetraj, "DN", "Dn", 60);
            EkleKolon(_dgMetraj, "B.M.K", "Bmk", 80);
            EkleKolon(_dgMetraj, "Durum", "Durum", 80);
            EkleKolon(_dgMetraj, "Kaynak", "Kaynak", 90);
            _dgMetraj.ItemsSource = _vm.MetrajListesi;

            // Sağ tık: sembolü kütüphaneye öğret (yalnızca blok/ekipman satırları için).
            var sembolMenu = new ContextMenu();
            var miSembol = new MenuItem { Header = "Sembolü kütüphaneye ekle (öğret)" };
            miSembol.Click += SembolOgren_Click;
            sembolMenu.Items.Add(miSembol);
            _dgMetraj.ContextMenu = sembolMenu;

            // Sağ tık satırı seçsin (WPF DataGrid varsayılanı garanti değil).
            _dgMetraj.PreviewMouseRightButtonDown += (s, e) =>
            {
                DependencyObject dep = e.OriginalSource as DependencyObject;
                while (dep != null && !(dep is DataGridRow)) dep = VisualTreeHelper.GetParent(dep);
                if (dep is DataGridRow satir) satir.IsSelected = true;
            };
            Grid.SetColumn(_dgMetraj, 0);
            Grid.SetRowSpan(_dgMetraj, 2);
            orta.Children.Add(_dgMetraj);

            // Kolon seçimi (fikir 3): hangi kolonlar görünsün — Excel gibi tik.
            var kolonPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            kolonPanel.SetValue(Grid.RowProperty, 1);
            var lblK = new TextBlock { Text = "Kolonlar:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), Foreground = new SolidColorBrush(Color.FromRgb(0x27, 0x47, 0x66)) };
            kolonPanel.Children.Add(lblK);
            foreach (var baslik in new[] { "Poz No", "Tanım", "Kategori", "Birim", "Miktar", "DN", "B.M.K", "Durum", "Kaynak" })
            {
                var ch = new CheckBox { Content = baslik, IsChecked = true, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
                ch.Click += KolonTik_Click;
                kolonPanel.Children.Add(ch);
            }
            kok.Children.Add(kolonPanel);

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
            alt.SetValue(Grid.RowProperty, 3);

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

            var btnKesim = new Button
            {
                Content = "Kesim Listesi",
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 0, 10, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x00, 0x89, 0x7B)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            btnKesim.Click += BtnKesim_Click;
            alt.Children.Add(btnKesim);

            var btnDenetim = new Button
            {
                Content = "Denetim",
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 0, 10, 0),
                Background = new SolidColorBrush(Color.FromRgb(0xB0, 0x3A, 0x2E)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            btnDenetim.Click += BtnDenetim_Click;
            alt.Children.Add(btnDenetim);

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

        private void SembolOgren_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var kalem = _dgMetraj?.SelectedItem as PanelKalem;
                if (kalem == null)
                {
                    MessageBox.Show("Önce metraj tablosundan bir satır seçin.", "Sembol",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                if (!string.Equals(kalem.Kaynak, "nokta", StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show("Yalnızca blok (ekipman) satırları öğretilebilir; boru/kanal satırları şekil olarak öğretilmez.",
                        "Sembol", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var belge = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument;
                if (belge == null)
                {
                    MessageBox.Show("Aktif AutoCAD çizimi yok.", "Sembol",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                MetrajPanel.Core.Motor.SembolVaryant imza = null;
                MetrajPanel.Features.Panel.SembolOnizlemeVerisi onizleme = null;

                using (belge.LockDocument())
                using (var tr = belge.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    var bt = tr.GetObject(belge.Database.BlockTableId,
                        Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead)
                        as Autodesk.AutoCAD.DatabaseServices.BlockTable;

                    if (bt != null)
                    {
                        foreach (Autodesk.AutoCAD.DatabaseServices.ObjectId bid in bt)
                        {
                            var rec = tr.GetObject(bid,
                                Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead, false)
                                as Autodesk.AutoCAD.DatabaseServices.BlockTableRecord;
                            if (rec == null) continue;
                            if (!string.Equals(rec.Name, kalem.BlokAdi, StringComparison.OrdinalIgnoreCase)) continue;

                            imza = MetrajPanel.Features.Panel.SembolYakalayici.ImzaOlustur(
                                rec, tr, kalem.Layer, belge.Name, out onizleme);
                            break;
                        }
                    }
                    tr.Commit();
                }

                if (imza == null)
                {
                    MessageBox.Show("Blok tanımı bulunamadı: " + (string.IsNullOrWhiteSpace(kalem.BlokAdi) ? "?" : kalem.BlokAdi),
                        "Sembol", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                byte[] png = MetrajPanel.Features.Panel.SembolOnizleme.PngUret(onizleme);
                var katalog = MetrajPanel.Features.Panel.PanelMetrajMotorYeni.KutuphaneKatalogu(_vm.SeciliProfil);

                var pencere = new MetrajPanel.Features.Panel.SembolKaydetPenceresi(imza, png, katalog, belge.Name)
                {
                    Owner = this
                };

                bool? sonuc = pencere.ShowDialog();
                if (sonuc == true && pencere.Kaydedildi)
                {
                    MetrajPanel.Features.Panel.PanelMetrajMotorYeni.OgrenilenSembolleriYenile();
                    MessageBox.Show(
                        "Sembol öğrenildi: " + (pencere.Sonuc?.MalzemeAdi ?? "") + "\n\n" +
                        "Doğrulamak için aynı seçimi tekrar analiz edin: Durum sütununda " +
                        "'tam (öğrenilmiş)' görmelisiniz.",
                        "Sembol Kütüphanesi", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Sembol öğretme hatası: " + ex.Message, "Hata",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void EkleKolon(DataGrid dg, string baslik, string yol, double genislik)
        {
            var col = new DataGridTextColumn
            {
                Header = baslik,
                Binding = new System.Windows.Data.Binding(yol),
                Width = new DataGridLength(genislik)
            };
            dg.Columns.Add(col);
            // Sadece metraj tablosu kolonlarını (özet tablosu hariç) izle.
            if (dg == _dgMetraj) _kolonCol[baslik] = col;
        }

        private void KolonTik_Click(object sender, RoutedEventArgs e)
        {
            var ch = sender as CheckBox;
            if (ch == null || _dgMetraj == null) return;
            if (_kolonCol.TryGetValue(ch.Content as string ?? "", out var col))
                col.Visibility = ch.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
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

        private void BtnDenetim_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                _vm.DenetimCalistir();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Denetim hatası: " + ex.Message, "Hata",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnKesim_Click(object sender, RoutedEventArgs e)
        {
            // Toplam "m" birimli boru uzunluğunu standart boya böl (fikir 1).
            double toplamM = _vm.MetrajListesi
                .Where(k => (k.Kategori ?? "").IndexOf("BORU", StringComparison.OrdinalIgnoreCase) >= 0
                         || string.Equals(k.Kaynak, "lineer", StringComparison.OrdinalIgnoreCase))
                .Sum(k => k.Miktar);
            if (toplamM <= 0)
            {
                MessageBox.Show("Metrajda 'm' birimli boru kalemi yok.", "Kesim Listesi",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var (tam, kalan, kesim) = Core.Motor.StandartMotoru.StandartBoyunaBol(
                _vm.SeciliProfil?.ToString()?.ToLowerInvariant(), toplamM);
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Toplam boru: " + toplamM.ToString("0.00") + " m");
            sb.AppendLine("Standart boy: 6.0 m");
            sb.AppendLine("Tam parça: " + tam + " adet");
            if (kalan > 0) sb.AppendLine("Kalan parça: " + kalan.ToString("0.00") + " m");
            sb.AppendLine("Kesim listesi (" + kesim.Count + " parça):");
            for (int i = 0; i < kesim.Count; i++)
                sb.AppendLine("  " + (i + 1) + ". " + kesim[i].ToString("0.00") + " m");
            MessageBox.Show(sb.ToString(), "Kesim Listesi", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}