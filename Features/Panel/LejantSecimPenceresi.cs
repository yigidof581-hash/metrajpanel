// LejantSecimPenceresi - kullanicinin sectigi lejant satirlarini okur:
// sembol bloklari + yanlarindaki yazilar eslestirilir, katalogdan malzeme onerilir,
// onaylananlar tek tek / toplu olarak sembol kutuphanesine ogretilir. Cizim SALT OKUNUR.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using MetrajPanel.Core;
using MetrajPanel.Core.Motor;

namespace MetrajPanel.Features.Panel
{
    public sealed class LejantSecimPenceresi : Window
    {
        private sealed class Satir : INotifyPropertyChanged
        {
            public bool Sec { get; set; }
            public string BlokAdi { get; set; } = "";
            public string Katman { get; set; } = "";
            public string LejantYazisi { get; set; } = "";
            public string Durum { get; set; } = "";
            public string Sonuc { get; set; } = "";

            /// <summary>Önizlemede okunan geometri özeti (tanı için).</summary>
            public string Sekil { get; set; } = "";
            public SembolVaryant Imza { get; set; }
            public byte[] Png { get; set; }

            /// <summary>Listede gösterilen küçük sembol resmi.</summary>
            public ImageSource Onizleme { get; set; }

            private string _kod = "", _ad = "", _birim = "adet";
            public string MalzemeKodu { get => _kod; set { _kod = value; Degisti("MalzemeKodu"); Degisti("MalzemeGoster"); } }
            public string MalzemeAdi { get => _ad; set { _ad = value; Degisti("MalzemeAdi"); Degisti("MalzemeGoster"); } }
            public string MalzemeBirim { get => _birim; set { _birim = value; Degisti("MalzemeBirim"); } }
            public string MalzemeGoster => string.IsNullOrWhiteSpace(MalzemeKodu)
                ? "(seçilmedi)" : (MalzemeKodu + " - " + MalzemeAdi);

            public event PropertyChangedEventHandler PropertyChanged;
            private void Degisti(string ad) { PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(ad)); }
        }

        private readonly List<ObjectId> _idler;
        private readonly TesisatTipi? _profil;
        private readonly List<Satir> _satirlar = new List<Satir>();
        private readonly ListView _liste;
        private readonly TextBlock _durum;
        private System.Windows.Controls.Image _buyuk;
        private TextBlock _bilgi;
        private List<MalzemeKatalog> _katalog = new List<MalzemeKatalog>();

        public LejantSecimPenceresi(List<ObjectId> idler, TesisatTipi? profil)
        {
            _idler = idler ?? new List<ObjectId>();
            _profil = profil;

            Title = "Lejant Seçimi — Sembol Öğrenme";
            Width = 1120;
            Height = 650;
            MinWidth = 900;
            MinHeight = 480;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF6, 0xF9));

            var kok = new DockPanel { Margin = new Thickness(12) };

            var ust = new TextBlock
            {
                Text = "Seçtiğin lejant satırları okundu. Her sembol en yakın yazıyla eşleştirildi ve kütüphanede arandı. " +
                       "Onayladıklarını 'Kütüphaneye Öğret' ile kaydet. (Çizim değiştirilmez.)",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8),
                Foreground = new SolidColorBrush(Color.FromRgb(0x27, 0x47, 0x66))
            };
            DockPanel.SetDock(ust, Dock.Top);
            kok.Children.Add(ust);

            var butonlar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            butonlar.Children.Add(Dugme("Malzeme Değiştir...", MalzemeDegistir_Click));
            butonlar.Children.Add(Dugme("Tümünü Seç", (s, e) => TumunuSec(true)));
            butonlar.Children.Add(Dugme("Tümünü Kaldır", (s, e) => TumunuSec(false)));
            butonlar.Children.Add(Dugme("Kütüphaneye Öğret", Kaydet_Click, true));
            butonlar.Children.Add(Dugme("Kapat", (s, e) => Close()));
            DockPanel.SetDock(butonlar, Dock.Top);
            kok.Children.Add(butonlar);

            _durum = new TextBlock { Margin = new Thickness(0, 0, 0, 6), Foreground = new SolidColorBrush(Color.FromRgb(0x55, 0x60, 0x66)) };
            DockPanel.SetDock(_durum, Dock.Top);
            kok.Children.Add(_durum);

            _liste = new ListView();
            var gv = new GridView();
            gv.Columns.Add(SutunCek("Sec", "Seç", 40));
            gv.Columns.Add(OnizlemeSutunu());
            gv.Columns.Add(SutunIpucu("BlokAdi", "Blok", 250));
            gv.Columns.Add(Sutun("Katman", "Katman", 110));
            gv.Columns.Add(Sutun("LejantYazisi", "Lejant Yazısı", 230));
            gv.Columns.Add(Sutun("Durum", "Eşleşme", 70));
            gv.Columns.Add(Sutun("MalzemeGoster", "Malzeme (öğretilecek)", 260));
            gv.Columns.Add(Sutun("Sekil", "Şekil", 100));
            gv.Columns.Add(Sutun("Sonuc", "Sonuç", 240));
            _liste.View = gv;
            _liste.ItemsSource = _satirlar;

            var sag = new StackPanel { Width = 250, Background = Brushes.White, Margin = new Thickness(8, 0, 0, 0) };
            _buyuk = new System.Windows.Controls.Image
            {
                Width = 220,
                Height = 220,
                Stretch = Stretch.Uniform,
                Margin = new Thickness(8)
            };
            _bilgi = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(8, 0, 8, 8),
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(0x33, 0x3D, 0x47))
            };
            sag.Children.Add(_buyuk);
            sag.Children.Add(_bilgi);
            DockPanel.SetDock(sag, Dock.Right);
            kok.Children.Add(sag);

            _liste.SelectionChanged += (s, e) => SeciliGoster();
            kok.Children.Add(_liste);

            Content = kok;
            Loaded += (s, e) => Oku();
        }

        private void SeciliGoster()
        {
            var satir = _liste.SelectedItem as Satir;
            _buyuk.Source = satir?.Onizleme;
            _bilgi.Text = satir == null
                ? "Satır seç → sembol büyük görünür."
                : "Blok: " + satir.BlokAdi + "\n\nKatman: " + satir.Katman +
                  "\n\nYazı: " + satir.LejantYazisi +
                  "\n\nŞekil: " + satir.Sekil +
                  "\n\nÖneri: " + satir.MalzemeGoster +
                  "\n\n" + satir.Sonuc;
        }

        private static GridViewColumn SutunIpucu(string yol, string baslik, double genislik)
        {
            var tb = new FrameworkElementFactory(typeof(TextBlock));
            tb.SetBinding(TextBlock.TextProperty, new Binding(yol));
            tb.SetBinding(ToolTipProperty, new Binding(yol));
            tb.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            return new GridViewColumn { Header = baslik, Width = genislik, CellTemplate = new DataTemplate { VisualTree = tb } };
        }

        private static GridViewColumn Sutun(string yol, string baslik, double genislik)
            => new GridViewColumn { Header = baslik, Width = genislik, DisplayMemberBinding = new Binding(yol) };

        private static GridViewColumn SutunCek(string yol, string baslik, double genislik)
        {
            var cb = new FrameworkElementFactory(typeof(CheckBox));
            cb.SetBinding(CheckBox.IsCheckedProperty, new Binding(yol) { Mode = BindingMode.TwoWay });
            cb.SetValue(CheckBox.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            return new GridViewColumn { Header = baslik, Width = genislik, CellTemplate = new DataTemplate { VisualTree = cb } };
        }

        /// <summary>Sembolun küçük resmi — kullanıcı hangi satırın hangi sembol olduğunu görsün.</summary>
        private static GridViewColumn OnizlemeSutunu()
        {
            var img = new FrameworkElementFactory(typeof(System.Windows.Controls.Image));
            img.SetBinding(System.Windows.Controls.Image.SourceProperty, new Binding("Onizleme"));
            img.SetValue(System.Windows.Controls.Image.WidthProperty, 60.0);
            img.SetValue(System.Windows.Controls.Image.HeightProperty, 46.0);
            img.SetValue(System.Windows.Controls.Image.StretchProperty, Stretch.Uniform);
            img.SetValue(System.Windows.Controls.Image.MarginProperty, new Thickness(2));
            return new GridViewColumn
            {
                Header = "Sembol",
                Width = 70,
                CellTemplate = new DataTemplate { VisualTree = img }
            };
        }

        private static ImageSource PngYukle(byte[] png)
        {
            if (png == null || png.Length == 0) return null;
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.StreamSource = new MemoryStream(png);
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch { return null; }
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

        private sealed class MetinNoktasi
        {
            public Point3d Konum;
            public string Metin = "";
        }

        private void Oku()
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
                var metinler = new List<MetinNoktasi>();
                var blokVerileri = new List<Tuple<BlockReference, BlockTableRecord>>();

                using (belge.LockDocument())
                using (Transaction tr = belge.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    foreach (var id in _idler)
                    {
                        Entity ent = null;
                        try { ent = tr.GetObject(id, OpenMode.ForRead, false) as Entity; } catch { }
                        if (ent == null) continue;

                        if (ent is BlockReference br)
                        {
                            ObjectId blokId = br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord;
                            var rec = tr.GetObject(blokId, OpenMode.ForRead, false) as BlockTableRecord;
                            if (rec == null) continue;

                            string ad = rec.Name ?? "";
                            // Manuel secimde isim sarti yok; sadece anonim/yardimci bloklar haric.
                            if (string.IsNullOrWhiteSpace(ad) || ad.StartsWith("*")) continue;
                            if (string.Equals(br.Layer, "DEFPOINTS", StringComparison.OrdinalIgnoreCase)) continue;

                            blokVerileri.Add(Tuple.Create(br, rec));
                        }
                        else if (ent is DBText dt)
                        {
                            if (!string.IsNullOrWhiteSpace(dt.TextString))
                                metinler.Add(new MetinNoktasi { Konum = dt.Position, Metin = dt.TextString.Trim() });
                        }
                        else if (ent is MText mt)
                        {
                            if (!string.IsNullOrWhiteSpace(mt.Contents))
                                metinler.Add(new MetinNoktasi { Konum = mt.Location, Metin = TemizMetin(mt.Contents) });
                        }
                    }

                    // Blok imzalari + yakin yazi eslestirmesi (transaction icinde).
                    foreach (var ikili in blokVerileri)
                    {
                        var br = ikili.Item1;
                        var rec = ikili.Item2;
                        string ad = rec.Name ?? "";

                        SembolVaryant imza = null;
                        byte[] png = null;
                        SembolOnizlemeVerisi onizleme = null;
                        string sekil = "geometri yok";
                        try
                        {
                            imza = SembolYakalayici.ImzaOlustur(rec, tr, br.Layer, belge.Name, out onizleme);
                            png = SembolOnizleme.PngUret(onizleme);
                            if (onizleme != null)
                                sekil = onizleme.Cizgiler.Count + " çizgi / " + onizleme.Daireler.Count + " daire";
                        }
                        catch (Exception ex) { sekil = "okuma hatası: " + ex.Message; }

                        // Lejant kabı: blok tek sembol degil, tum tabloyu iceriyor (patlatilmamis
                        // xref/lejant blogu). Boyle bir bloktan sembol ogretilemez.
                        int geometri = onizleme == null ? 0 : onizleme.Cizgiler.Count + onizleme.Daireler.Count;
                        bool lejantKabi = geometri > 200;
                        if (lejantKabi) sekil += " (lejant kabı)";

                        // Kendi atributlari
                        var parcalar = new List<string>();
                        try
                        {
                            foreach (ObjectId okuId in br.AttributeCollection)
                            {
                                if (tr.GetObject(okuId, OpenMode.ForRead, false) is AttributeReference attr
                                    && !string.IsNullOrWhiteSpace(attr.TextString))
                                    parcalar.Add(attr.TextString.Trim());
                            }
                        }
                        catch { }

                        // Blok tanimi icindeki metinler
                        try
                        {
                            foreach (ObjectId icId in rec)
                            {
                                var ic = tr.GetObject(icId, OpenMode.ForRead, false);
                                string m = ic is DBText t ? t.TextString : ic is MText mt2 ? TemizMetin(mt2.Contents) : null;
                                if (!string.IsNullOrWhiteSpace(m)) parcalar.Add(m.Trim());
                            }
                        }
                        catch { }

                        // En yakin harici yazi
                        Point3d merkez = Point3d.Origin;
                        bool merkezVar = false;
                        try
                        {
                            var ext = br.GeometricExtents;
                            merkez = new Point3d((ext.MinPoint.X + ext.MaxPoint.X) / 2.0, (ext.MinPoint.Y + ext.MaxPoint.Y) / 2.0, 0);
                            merkezVar = true;
                        }
                        catch { }

                        string enYakin = "";
                        if (merkezVar && metinler.Count > 0)
                        {
                            double enIyi = double.MaxValue;
                            foreach (var m in metinler)
                            {
                                double d = merkez.DistanceTo(m.Konum);
                                if (d < enIyi) { enIyi = d; enYakin = m.Metin; }
                            }
                        }
                        if (!string.IsNullOrWhiteSpace(enYakin)) parcalar.Insert(0, enYakin);

                        string toplamMetin = string.Join(" | ", parcalar.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct());
                        int? dn = OcLejant.DnCoz(toplamMetin);

                        var satir = new Satir
                        {
                            BlokAdi = ad,
                            Katman = br.Layer ?? "",
                            LejantYazisi = string.IsNullOrWhiteSpace(enYakin) ? toplamMetin : enYakin,
                            Imza = imza,
                            Png = png,
                            Onizleme = PngYukle(png),
                            Sekil = sekil,
                            Durum = "yok"
                        };

                        if (lejantKabi)
                        {
                            satir.Durum = "kap";
                            satir.Sec = false;
                            satir.Sonuc = "lejant kabı: blok tek sembol değil, tüm lejant tablosunu içeriyor — " +
                                          "öğretilemez (kaynak çizimde satırları ayrı bloklara bölünmeli)";
                            _satirlar.Add(satir);
                            continue;
                        }

                        if (imza == null)
                        {
                            satir.Sonuc = "imza okunamadı";
                            satir.Sec = false;
                            _satirlar.Add(satir);
                            continue;
                        }

                        try
                        {
                            var malzeme = OneriBul(ad, br.Layer, dn, satir.LejantYazisi, toplamMetin,
                                out string durum, out string aciklama);
                            satir.Durum = durum;
                            if (malzeme != null && durum != "yok")
                            {
                                satir.MalzemeKodu = string.IsNullOrWhiteSpace(malzeme.PozNo) ? (malzeme.Kod ?? "") : malzeme.PozNo;
                                satir.MalzemeAdi = malzeme.Ad ?? "";
                                satir.MalzemeBirim = string.IsNullOrWhiteSpace(malzeme.Birim) ? "adet" : malzeme.Birim;
                                satir.Sec = durum == "tam";
                                satir.Sonuc = aciklama;
                            }
                            else
                            {
                                satir.Sec = false;
                                satir.Sonuc = string.IsNullOrWhiteSpace(aciklama)
                                    ? "katalogda karşılık yok — 'Malzeme Değiştir' ile seç"
                                    : aciklama;
                            }
                        }
                        catch (Exception ex)
                        {
                            satir.Sonuc = "eşleşme hatası: " + ex.Message;
                            satir.Sec = false;
                        }

                        _satirlar.Add(satir);
                    }

                    tr.Commit();
                }

                IsaretleAyniGorseller();

                _liste.Items.Refresh();
                _durum.Text = "Lejant satırı: " + _satirlar.Count +
                              " | öneri bulunan: " + _satirlar.Count(x => !string.IsNullOrWhiteSpace(x.MalzemeKodu)) +
                              " | imzası olan: " + _satirlar.Count(x => x.Imza != null) +
                              " | katalog: " + _katalog.Count;

                if (_satirlar.Count == 0)
                    MessageBox.Show("Seçimde blok bulunamadı. Lejant sembollerini (blokları) içerecek şekilde seçin.",
                        "Lejant Seçimi", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lejant seçimi okunamadı: " + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Malzeme önerisi: önce lejant yazısı ↔ katalog adı benzerliği (asıl kanıt),
        /// yalnızca yazıdan sonuç çıkmazsa blok adı/katman deseni. Katman tek başına "tam" sayılmaz.
        /// </summary>
        private MalzemeKatalog OneriBul(string blokAdi, string katman, int? dn,
            string lejantYazisi, string tumMetin, out string durum, out string aciklama)
        {
            durum = "yok";
            aciklama = "";

            string metin = !string.IsNullOrWhiteSpace(lejantYazisi) ? lejantYazisi : tumMetin;

            // 1) Yazı → malzeme adı eşleşmesi
            MalzemeKatalog enIyi = null;
            int enIyiPuan = 0;
            if (!string.IsNullOrWhiteSpace(metin))
            {
                foreach (var m in _katalog)
                {
                    int p = MetinPuani(metin, m, dn);
                    if (p > enIyiPuan) { enIyiPuan = p; enIyi = m; }
                }
            }

            if (enIyi != null && enIyiPuan >= 55)
            {
                durum = "tam";
                aciklama = "yazı eşleşmesi (" + enIyiPuan + ")";
                return enIyi;
            }
            if (enIyi != null && enIyiPuan >= 30)
            {
                durum = "zayif";
                aciklama = "yazı benzerliği zayıf (" + enIyiPuan + ") — kontrol et";
                return enIyi;
            }

            // 2) Blok adı / katman deseni (yedek) — lejant kabı bloklarında güvenilmez.
            bool lejantKabi = blokAdi.IndexOf("LEJANT", StringComparison.OrdinalIgnoreCase) >= 0
                           || blokAdi.IndexOf("LEGEND", StringComparison.OrdinalIgnoreCase) >= 0
                           || blokAdi.IndexOf("$0$", StringComparison.Ordinal) >= 0;
            if (lejantKabi)
            {
                aciklama = "lejant kabı blok — yalnızca yazı dikkate alındı";
                return null;
            }

            var blok = OcPozEslestir.PozEslestirMalzeme(blokAdi, katman, dn, _katalog, out EslesmeSonucu es);
            if (blok != null && !string.Equals(es.Durum, "yok", StringComparison.OrdinalIgnoreCase))
            {
                bool blokTuttu = OcPozEslestir.BlokDeseniEslesir(blok, blokAdi);
                durum = blokTuttu && string.Equals(es.Durum, "tam", StringComparison.OrdinalIgnoreCase) ? "tam" : "zayif";
                aciklama = (blokTuttu ? "blok deseni: " : "yalnızca katman: ") + (es.Aciklama ?? "");
                return blok;
            }

            return null;
        }

        private static readonly string[] DurmaKelimeleri =
            { "DN", "PN", "ADET", "TIP", "TIPI", "ILE", "VE", "NO", "VB", "MM", "CM", "M2", "M3", "X" };

        private static List<string> Tokenle(string metin)
        {
            var liste = new List<string>();
            if (string.IsNullOrWhiteSpace(metin)) return liste;

            string s = metin.ToUpperInvariant()
                .Replace('İ', 'I').Replace('Ş', 'S').Replace('Ğ', 'G')
                .Replace('Ü', 'U').Replace('Ö', 'O').Replace('Ç', 'C').Replace('Â', 'A');

            foreach (var parca in System.Text.RegularExpressions.Regex.Split(s, @"[^A-Z0-9]+"))
            {
                if (parca.Length < 3) continue;
                if (DurmaKelimeleri.Contains(parca)) continue;
                liste.Add(parca);
            }
            return liste;
        }

        /// <summary>Lejant yazısı ile malzeme adı/etiketleri arasındaki benzerlik (0-100).</summary>
        private static int MetinPuani(string metin, MalzemeKatalog m, int? dn)
        {
            var metinToken = new HashSet<string>(Tokenle(metin));
            var adToken = Tokenle(m.Ad);
            if (metinToken.Count == 0 || adToken.Count == 0) return 0;

            bool Esles(string a, string b) =>
                a == b || (a.Length >= 4 && b.Length >= 4 && (a.StartsWith(b) || b.StartsWith(a)));

            int hit = adToken.Count(at => metinToken.Any(mt => Esles(mt, at)));
            if (hit == 0) return 0;

            int puan = (int)Math.Round(100.0 * hit / adToken.Count);

            var ekToken = Tokenle(m.Kategori + " " + string.Join(" ", m.Etiketler ?? new List<string>()));
            int ekHit = ekToken.Where(et => !adToken.Contains(et))
                               .Count(et => metinToken.Any(mt => Esles(mt, et)));
            if (ekHit > 0) puan += Math.Min(20, ekHit * 5);

            if (dn.HasValue && m.Dn > 0 && dn.Value == m.Dn) puan += 10;

            return Math.Min(100, puan);
        }

        /// <summary>
        /// Aynı blok tanımından gelen (özdeş görünen) satırları işaretler: bu satırlar
        /// ayrı sembol gibi öğretilemez. İlk satır seçili kalır, diğerleri kapatılır.
        /// </summary>
        private void IsaretleAyniGorseller()
        {
            var gorulen = new Dictionary<string, Satir>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in _satirlar)
            {
                if (s.Png == null || s.Png.Length == 0) continue;

                string anahtar;
                using (var sha = System.Security.Cryptography.SHA256.Create())
                    anahtar = BitConverter.ToString(sha.ComputeHash(s.Png));

                if (gorulen.TryGetValue(anahtar, out var ilk))
                {
                    s.Sec = false;
                    s.Durum = "yok";
                    s.Sonuc = "görsel aynı: \"" + ilk.BlokAdi + "\" ile ortak blok tanımı";
                }
                else
                {
                    gorulen[anahtar] = s;
                }
            }
        }

        private static string TemizMetin(string mtext)
        {
            if (string.IsNullOrWhiteSpace(mtext)) return "";
            // MText bicim kodlarini kabaca temizle.
            string s = System.Text.RegularExpressions.Regex.Replace(mtext, @"\\[A-Za-z][^;]*;", " ");
            s = s.Replace("{", " ").Replace("}", " ").Replace("\\P", " ");
            return System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " ").Trim();
        }

        private void MalzemeDegistir_Click(object sender, RoutedEventArgs e)
        {
            var satir = _liste.SelectedItem as Satir;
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
            satir.Sonuc = "";
            _liste.Items.Refresh();
        }

        private void Kaydet_Click(object sender, RoutedEventArgs e)
        {
            var secilenler = _satirlar.Where(s => s.Sec).ToList();
            if (secilenler.Count == 0)
            {
                MessageBox.Show("Kaydedilecek satır seçili değil.", "Lejant Seçimi", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            int kaydedilen = 0, atlanan = 0, hataSay = 0;
            try
            {
                var kutuphane = SembolKutuphanesi.Yukle(null);
                foreach (var s in secilenler)
                {
                    if (s.Imza == null) { s.Sonuc = "atlandı (imza yok)"; atlanan++; continue; }
                    if (string.IsNullOrWhiteSpace(s.MalzemeKodu)) { s.Sonuc = "atlandı (malzeme yok)"; atlanan++; continue; }

                    var v = s.Imza.Kopyala();
                    v.MalzemeKodu = s.MalzemeKodu.Trim();
                    v.MalzemeAdi = (s.MalzemeAdi ?? "").Trim();
                    v.MalzemeBirim = string.IsNullOrWhiteSpace(s.MalzemeBirim) ? "adet" : s.MalzemeBirim.Trim();

                    var kayit = kutuphane.Kaydet(v, s.Png, out string hata);
                    if (kayit != null) { s.Sonuc = "kaydedildi"; kaydedilen++; }
                    else if (string.Equals(hata, "DOLU", StringComparison.OrdinalIgnoreCase)) { s.Sonuc = "dolu (5/5)"; atlanan++; }
                    else { s.Sonuc = "hata: " + hata; hataSay++; }
                }

                PanelMetrajMotorYeni.OgrenilenSembolleriYenile();
                _liste.Items.Refresh();
                _durum.Text = "Sonuç: " + kaydedilen + " kaydedildi, " + atlanan + " atlandı, " + hataSay + " hata.";

                MessageBox.Show(
                    "Sembol öğrenme tamamlandı.\n\nKaydedilen: " + kaydedilen +
                    "\nAtlanan: " + atlanan + "\nHata: " + hataSay,
                    "Sembol Kütüphanesi", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Kaydetme hatası: " + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
