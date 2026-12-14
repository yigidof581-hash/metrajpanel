// SembolTopluOgrenPenceresi - lejant bloklarindan toplu sembol ogrenme.
// Cizim SALT OKUNUR (LockDocument + OpenMode.ForRead).
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using MetrajPanel.Core;
using MetrajPanel.Core.Motor;

namespace MetrajPanel.Features.Panel
{
    public sealed class SembolTopluOgrenPenceresi : Window
    {
        private sealed class AdaySatir : INotifyPropertyChanged
        {
            public bool Sec { get; set; }
            public string BlokAdi { get; set; } = "";
            public int Adet { get; set; }
            public string OneriDurum { get; set; } = "";
            public string OzetMetin { get; set; } = "";
            public SembolVaryant Imza { get; set; }
            public byte[] Png { get; set; }

            private string _malzemeKodu = "";
            private string _malzemeAdi = "";
            private string _malzemeBirim = "adet";
            private string _sonuc = "";

            public string MalzemeKodu { get => _malzemeKodu; set { _malzemeKodu = value; Degisti("MalzemeKodu"); Degisti("MalzemeGoster"); } }
            public string MalzemeAdi { get => _malzemeAdi; set { _malzemeAdi = value; Degisti("MalzemeAdi"); Degisti("MalzemeGoster"); } }
            public string MalzemeBirim { get => _malzemeBirim; set { _malzemeBirim = value; Degisti("MalzemeBirim"); } }
            public string MalzemeGoster => string.IsNullOrWhiteSpace(MalzemeKodu) ? "(seçilmedi)" : (MalzemeKodu + " - " + MalzemeAdi);
            public string Sonuc { get => _sonuc; set { _sonuc = value; Degisti("Sonuc"); } }

            public event PropertyChangedEventHandler PropertyChanged;
            private void Degisti(string ad) { PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(ad)); }
        }

        private readonly TesisatTipi? _profil;
        private readonly List<AdaySatir> _satirlar = new List<AdaySatir>();
        private readonly ListView _liste;
        private readonly TextBlock _durum;
        private List<MalzemeKatalog> _katalog = new List<MalzemeKatalog>();

        public SembolTopluOgrenPenceresi(TesisatTipi? profil)
        {
            _profil = profil;
            Title = "Lejanttan Toplu Sembol Öğrenme";
            Width = 1100;
            Height = 640;
            MinWidth = 900;
            MinHeight = 480;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF6, 0xF9));

            var kok = new DockPanel { Margin = new Thickness(12) };

            var ust = new TextBlock
            {
                Text = "Aktif çizimdeki lejant bloklarını okur, blok imzası çıkarır ve katalog eşleşmesi önerir. " +
                       "Onayladıklarınızı 'Seçilenleri Öğret' ile kütüphaneye kaydedin. (Çizim değiştirilmez.)",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8),
                Foreground = new SolidColorBrush(Color.FromRgb(0x27, 0x47, 0x66))
            };
            DockPanel.SetDock(ust, Dock.Top);
            kok.Children.Add(ust);

            var butonlar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            butonlar.Children.Add(Dugme("Lejantı Oku", Oku_Click, true));
            butonlar.Children.Add(Dugme("Malzeme Değiştir...", MalzemeDegistir_Click));
            butonlar.Children.Add(Dugme("Tümünü Seç", (s, e) => TumunuSec(true)));
            butonlar.Children.Add(Dugme("Tümünü Kaldır", (s, e) => TumunuSec(false)));
            butonlar.Children.Add(Dugme("Seçilenleri Öğret", Kaydet_Click, true));
            butonlar.Children.Add(Dugme("Kapat", (s, e) => Close()));
            DockPanel.SetDock(butonlar, Dock.Top);
            kok.Children.Add(butonlar);

            _durum = new TextBlock { Margin = new Thickness(0, 0, 0, 6), Foreground = new SolidColorBrush(Color.FromRgb(0x55, 0x60, 0x66)) };
            DockPanel.SetDock(_durum, Dock.Top);
            kok.Children.Add(_durum);

            _liste = new ListView();
            var gv = new GridView();
            gv.Columns.Add(SutunCek("Sec", "Seç", 45));
            gv.Columns.Add(Sutun("BlokAdi", "Blok", 180));
            gv.Columns.Add(Sutun("Adet", "Adet", 55));
            gv.Columns.Add(Sutun("OneriDurum", "Eşleşme", 70));
            gv.Columns.Add(Sutun("MalzemeGoster", "Malzeme (öğretilecek)", 320));
            gv.Columns.Add(Sutun("OzetMetin", "Lejant Metni", 240));
            gv.Columns.Add(Sutun("Sonuc", "Sonuç", 140));
            _liste.View = gv;
            _liste.ItemsSource = _satirlar;
            kok.Children.Add(_liste);

            Content = kok;
        }

        private static GridViewColumn Sutun(string yol, string baslik, double genislik)
        {
            return new GridViewColumn { Header = baslik, Width = genislik, DisplayMemberBinding = new Binding(yol) };
        }

        private static GridViewColumn SutunCek(string yol, string baslik, double genislik)
        {
            var cb = new FrameworkElementFactory(typeof(CheckBox));
            cb.SetBinding(CheckBox.IsCheckedProperty, new Binding(yol) { Mode = BindingMode.TwoWay });
            cb.SetValue(CheckBox.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            return new GridViewColumn { Header = baslik, Width = genislik, CellTemplate = new DataTemplate { VisualTree = cb } };
        }

        private Button Dugme(string icerik, RoutedEventHandler tikla, bool vurgu = false)
        {
            var b = new Button { Content = icerik, Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 8, 0), MinWidth = 90 };
            if (vurgu) { b.Background = new SolidColorBrush(Color.FromRgb(0x00, 0x89, 0x7B)); b.Foreground = Brushes.White; b.BorderThickness = new Thickness(0); }
            b.Click += tikla;
            return b;
        }

        private void TumunuSec(bool deger)
        {
            foreach (var s in _satirlar) s.Sec = deger;
            _liste.Items.Refresh();
        }

        private void Oku_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Document belge = PanelServices.AktifDocument;
                if (belge == null)
                {
                    MessageBox.Show("Aktif AutoCAD belgesi yok.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                _katalog = PanelMetrajMotorYeni.KutuphaneKatalogu(_profil);
                var hamBloklar = LejantOkuyucu.Topla(belge);
                var eslesmis = OcLejant.Eslestir(OcLejant.SatirlariUret(hamBloklar), _katalog);

                // Blok imzalarını çizimden oku (salt okuma)
                var imzalar = ImzalariOku(belge, eslesmis.Select(x => x.BlokAdi).Distinct(StringComparer.OrdinalIgnoreCase).ToList());

                _satirlar.Clear();
                foreach (var s in eslesmis.OrderByDescending(x => x.Adet))
                {
                    imzalar.TryGetValue(s.BlokAdi, out var imzaBilgi);
                    var satir = new AdaySatir
                    {
                        Sec = !string.IsNullOrWhiteSpace(s.MalzemeKodu) && imzaBilgi?.Imza != null,
                        BlokAdi = s.BlokAdi,
                        Adet = s.Adet,
                        OneriDurum = s.Durum,
                        OzetMetin = s.OzetMetin ?? "",
                        MalzemeKodu = s.MalzemeKodu ?? "",
                        MalzemeAdi = s.MalzemeAdi ?? "",
                        MalzemeBirim = "adet",
                        Imza = imzaBilgi?.Imza,
                        Png = imzaBilgi?.Png
                    };

                    // Birim bilgisini katalogdan tamamla
                    if (!string.IsNullOrWhiteSpace(satir.MalzemeKodu))
                    {
                        var mk = _katalog.FirstOrDefault(m =>
                            string.Equals(m.PozNo, satir.MalzemeKodu, StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(m.Kod, satir.MalzemeKodu, StringComparison.OrdinalIgnoreCase));
                        if (mk != null && !string.IsNullOrWhiteSpace(mk.Birim)) satir.MalzemeBirim = mk.Birim;
                    }

                    if (satir.Imza == null)
                        satir.Sonuc = "imza okunamadı";
                    _satirlar.Add(satir);
                }

                _liste.Items.Refresh();
                _durum.Text = "Lejant: " + _satirlar.Count + " blok | katalog: " + _katalog.Count +
                              " | malzeme önerisi olan: " + _satirlar.Count(x => !string.IsNullOrWhiteSpace(x.MalzemeKodu)) +
                              " | imzası alınan: " + _satirlar.Count(x => x.Imza != null);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lejant okuma hatası: " + ex.Message, "Hata",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private sealed class ImzaBilgi
        {
            public SembolVaryant Imza;
            public byte[] Png;
        }

        private static Dictionary<string, ImzaBilgi> ImzalariOku(Document belge, List<string> blokAdlari)
        {
            var sonuc = new Dictionary<string, ImzaBilgi>(StringComparer.OrdinalIgnoreCase);
            if (belge == null || belge.Database == null || blokAdlari == null || blokAdlari.Count == 0) return sonuc;
            var istenen = new HashSet<string>(blokAdlari.Where(x => !string.IsNullOrWhiteSpace(x)), StringComparer.OrdinalIgnoreCase);
            if (istenen.Count == 0) return sonuc;

            try
            {
                using (belge.LockDocument())
                using (Transaction tr = belge.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    var bt = (BlockTable)tr.GetObject(belge.Database.BlockTableId, OpenMode.ForRead);
                    foreach (string ad in istenen)
                    {
                        try
                        {
                            if (!bt.Has(ad)) continue;
                            var rec = tr.GetObject(bt[ad], OpenMode.ForRead) as BlockTableRecord;
                            if (rec == null) continue;

                            var imza = SembolYakalayici.ImzaOlustur(rec, tr, "", belge.Name, out SembolOnizlemeVerisi onizleme);
                            byte[] png = SembolOnizleme.PngUret(onizleme);
                            sonuc[ad] = new ImzaBilgi { Imza = imza, Png = png };
                        }
                        catch { /* tek blok hatasi tum okumayi durdurmaz */ }
                    }
                    tr.Commit();
                }
            }
            catch { }

            return sonuc;
        }

        private void MalzemeDegistir_Click(object sender, RoutedEventArgs e)
        {
            var satir = _liste.SelectedItem as AdaySatir;
            if (satir == null)
            {
                MessageBox.Show("Önce listeden bir satır seçin.", "Seçim", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var secici = new MalzemeSecPenceresi(_katalog, satir.MalzemeKodu);
            secici.Owner = this;
            if (secici.ShowDialog() != true || secici.Secilen == null) return;

            satir.MalzemeKodu = !string.IsNullOrWhiteSpace(secici.Secilen.PozNo) ? secici.Secilen.PozNo : (secici.Secilen.Kod ?? "");
            satir.MalzemeAdi = secici.Secilen.Ad ?? "";
            satir.MalzemeBirim = string.IsNullOrWhiteSpace(secici.Secilen.Birim) ? "adet" : secici.Secilen.Birim;
            satir.Sec = true;
            _liste.Items.Refresh();
        }

        private void Kaydet_Click(object sender, RoutedEventArgs e)
        {
            var secilenler = _satirlar.Where(s => s.Sec).ToList();
            if (secilenler.Count == 0)
            {
                MessageBox.Show("Kaydedilecek satır seçili değil.", "Toplu Öğrenme",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            int kaydedilen = 0, atlanan = 0, hataSay = 0;
            try
            {
                var kutuphane = SembolKutuphanesi.Yukle(null);
                foreach (var s in secilenler)
                {
                    if (s.Imza == null)
                    {
                        s.Sonuc = "atlandı (imza yok)";
                        atlanan++;
                        continue;
                    }
                    if (string.IsNullOrWhiteSpace(s.MalzemeKodu))
                    {
                        s.Sonuc = "atlandı (malzeme yok)";
                        atlanan++;
                        continue;
                    }

                    var v = s.Imza.Kopyala();
                    v.MalzemeKodu = s.MalzemeKodu.Trim();
                    v.MalzemeAdi = (s.MalzemeAdi ?? "").Trim();
                    v.MalzemeBirim = string.IsNullOrWhiteSpace(s.MalzemeBirim) ? "adet" : s.MalzemeBirim.Trim();

                    var kayit = kutuphane.Kaydet(v, s.Png, out string hata);
                    if (kayit != null)
                    {
                        s.Sonuc = "kaydedildi";
                        kaydedilen++;
                    }
                    else if (string.Equals(hata, "DOLU", StringComparison.OrdinalIgnoreCase))
                    {
                        s.Sonuc = "dolu (5/5)";
                        atlanan++;
                    }
                    else
                    {
                        s.Sonuc = "hata: " + (hata ?? "");
                        hataSay++;
                    }
                }

                PanelMetrajMotorYeni.OgrenilenSembolleriYenile();
                _liste.Items.Refresh();
                _durum.Text = "Sonuç: " + kaydedilen + " kaydedildi, " + atlanan + " atlandı, " + hataSay + " hata.";

                MessageBox.Show(
                    "Toplu öğrenme tamamlandı.\n\nKaydedilen: " + kaydedilen +
                    "\nAtlanan: " + atlanan + "\nHata: " + hataSay,
                    "Sembol Kütüphanesi", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Toplu öğrenme hatası: " + ex.Message, "Hata",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
