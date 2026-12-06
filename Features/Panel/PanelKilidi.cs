// Panel açılış kilidi.
// - İlk açılışta şifre belirlenir, sonraki açılışlarda sorulur.
// - Şifre düz metin saklanmaz: PBKDF2-SHA256 (rastgele tuz + 200.000 tur).
// - Kilit dosyası DLL'in yanında durur; klasör başka makineye kopyalanınca şifre de taşınır.
// - 3 yanlış denemede 5 dk, sonra 15 dk, sonra 30 dk bekleme (AutoCAD kapansa da sürer).
using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MetrajPanel
{
    /// <summary>
    /// PANEL komutu açılmadan önce çalışan taşınabilir şifre kilidi.
    /// </summary>
    public static class PanelKilidi
    {
        private const int Turlar = 200000;
        private const int EnAzUzunluk = 4;
        private const string KilitAdi = "MetrajPanel.lock";
        private static readonly int[] BeklemeDakika = { 5, 15, 30 };

        // ---------- yollar ----------

        private static string DllKlasoru
        {
            get
            {
                try { return Path.GetDirectoryName(typeof(PanelKilidi).Assembly.Location); }
                catch { return null; }
            }
        }

        private static string AppDataKlasoru
        {
            get
            {
                var d = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "MetrajPanel");
                Directory.CreateDirectory(d);
                return d;
            }
        }

        private static string KilitYoluDll
        {
            get { var k = DllKlasoru; return string.IsNullOrEmpty(k) ? null : Path.Combine(k, KilitAdi); }
        }

        private static string KilitYoluAppData { get { return Path.Combine(AppDataKlasoru, KilitAdi); } }
        private static string BayrakYolu { get { return Path.Combine(AppDataKlasoru, "setup.flag"); } }
        private static string DenemeYolu { get { return Path.Combine(AppDataKlasoru, "denemeler.txt"); } }

        /// <summary>Önce DLL klasörü, sonra %APPDATA% aranır.</summary>
        private static string MevcutKilit()
        {
            var dll = KilitYoluDll;
            if (dll != null && File.Exists(dll)) return dll;
            if (File.Exists(KilitYoluAppData)) return KilitYoluAppData;
            return null;
        }

        // ---------- giriş noktası ----------

        /// <summary>true dönerse panel açılabilir.</summary>
        public static bool Dogrula()
        {
            try
            {
                var kilit = MevcutKilit();

                if (kilit == null)
                {
                    // Aynı makinede kilit dosyası silinerek sıfırlama denemesini kapat.
                    if (File.Exists(BayrakYolu))
                    {
                        MessageBox.Show(
                            "Panel kilit dosyası bulunamadı.\n\n" +
                            "Kilit dosyasını silmek şifreyi kaldırmaz. Klasörü yeniden kurun " +
                            "(MetrajPanel.lock dosyası DLL ile aynı klasörde olmalı).",
                            "Metraj Panel", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return false;
                    }

                    return IlkKurulum();
                }

                int kalan = KalanBeklemeSaniye();
                if (kalan > 0)
                {
                    MessageBox.Show(BeklemeMetni(kalan), "Metraj Panel",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return false;
                }

                return Giris(kilit);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Panel kilidi hatası:\n\n" + ex.Message, "Metraj Panel",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }

        /// <summary>PANELKILIT komutu: mevcut şifre doğrulanınca yeni şifre yazılır.</summary>
        public static void SifreDegistir()
        {
            try
            {
                var kilit = MevcutKilit();
                if (kilit == null)
                {
                    MessageBox.Show("Henüz şifre belirlenmemiş. PANEL komutunu bir kez açıp şifre oluşturun.",
                        "Metraj Panel", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                int kalan = KalanBeklemeSaniye();
                if (kalan > 0)
                {
                    MessageBox.Show(BeklemeMetni(kalan), "Metraj Panel",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (!Giris(kilit)) return;

                if (!YeniSifreYaz()) return;

                MessageBox.Show("Şifre değiştirildi.", "Metraj Panel",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Şifre değiştirme hatası:\n\n" + ex.Message, "Metraj Panel",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ---------- ilk kurulum / giriş ----------

        private static bool IlkKurulum()
        {
            string yeni;
            if (!SifreSor("Yeni şifre belirle",
                    "Panele girmek için bir şifre oluştur (en az 4 karakter).\n" +
                    "Şifre bu klasörle taşınır: başka bilgisayarda da aynı şifre sorulur.",
                    true, "Kaydet", out yeni))
                return false;

            YazKilit(yeni);
            try { File.WriteAllText(BayrakYolu, DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)); }
            catch { /* bayrak yazılamazsa kilit yine çalışır */ }

            MessageBox.Show("Şifre kaydedildi.\n\nŞifreyi unutursan panel açılmaz; not almayı unutma.",
                "Metraj Panel", MessageBoxButton.OK, MessageBoxImage.Information);
            return true;
        }

        private static bool Giris(string kilitYolu)
        {
            var satir = File.ReadAllLines(kilitYolu);
            if (satir.Length < 4 || satir[0].Trim() != "v1")
                throw new InvalidDataException("Kilit dosyası bozuk veya tanınmıyor.");

            int tur = int.Parse(satir[1].Trim(), CultureInfo.InvariantCulture);
            byte[] tuz = Convert.FromBase64String(satir[2].Trim());
            byte[] beklenen = Convert.FromBase64String(satir[3].Trim());

            while (true)
            {
                string s;
                if (!SifreSor("Panel girişi", "Metraj Panel'e girmek için şifreni gir.",
                        false, "Giriş", out s))
                    return false;

                if (Esit(Ozetle(s, tuz, tur), beklenen))
                {
                    DenemeleriSifirla();
                    // Bu makinede başarılı giriş yapıldı: kilit dosyası silinirse
                    // yeniden şifre belirleme ekranı açılmasın.
                    try
                    {
                        if (!File.Exists(BayrakYolu))
                            File.WriteAllText(BayrakYolu, DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
                    }
                    catch { }
                    return true;
                }

                int hak = DenemeArttir();
                int kalan = KalanBeklemeSaniye();
                if (kalan > 0)
                {
                    MessageBox.Show(BeklemeMetni(kalan), "Metraj Panel",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return false;
                }

                MessageBox.Show("Şifre yanlış. Kalan hak: " + hak, "Metraj Panel",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private static bool YeniSifreYaz()
        {
            string yeni;
            if (!SifreSor("Yeni şifre", "Yeni şifreyi iki kez gir.", true, "Kaydet", out yeni))
                return false;

            YazKilit(yeni);
            DenemeleriSifirla();
            return true;
        }

        // ---------- hash / dosya ----------

        private static byte[] Ozetle(string sifre, byte[] tuz, int tur)
        {
            using (var pbkdf2 = new Rfc2898DeriveBytes(sifre, tuz, tur, HashAlgorithmName.SHA256))
                return pbkdf2.GetBytes(32);
        }

        private static bool Esit(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int fark = 0;
            for (int i = 0; i < a.Length; i++) fark |= a[i] ^ b[i];
            return fark == 0;
        }

        private static void YazKilit(string sifre)
        {
            byte[] tuz = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(tuz);

            string icerik = string.Join("\n", new[]
            {
                "v1",
                Turlar.ToString(CultureInfo.InvariantCulture),
                Convert.ToBase64String(tuz),
                Convert.ToBase64String(Ozetle(sifre, tuz, Turlar))
            });

            // Önce DLL'in yanına yaz (taşınabilir olsun), olmazsa %APPDATA%.
            var dll = KilitYoluDll;
            if (dll != null)
            {
                try
                {
                    File.WriteAllText(dll, icerik, new UTF8Encoding(false));
                    return;
                }
                catch (UnauthorizedAccessException) { }
                catch (IOException) { }
            }

            File.WriteAllText(KilitYoluAppData, icerik, new UTF8Encoding(false));
        }

        // ---------- deneme sayacı ----------

        /// <summary>Yanlış denemeyi artırır; kalan hakkı döner (0 = bekleme başladı).</summary>
        private static int DenemeArttir()
        {
            int sayi, seviye;
            long bitis;
            OkuDeneme(out sayi, out seviye, out bitis);

            sayi++;
            if (sayi >= 3)
            {
                int dk = BeklemeDakika[Math.Min(seviye, BeklemeDakika.Length - 1)];
                bitis = DateTime.UtcNow.AddMinutes(dk).Ticks;
                seviye++;
                sayi = 0;
            }

            try
            {
                File.WriteAllText(DenemeYolu, string.Join("|", new[]
                {
                    sayi.ToString(CultureInfo.InvariantCulture),
                    seviye.ToString(CultureInfo.InvariantCulture),
                    bitis.ToString(CultureInfo.InvariantCulture)
                }));
            }
            catch { }

            return sayi == 0 ? 0 : 3 - sayi;
        }

        private static void OkuDeneme(out int sayi, out int seviye, out long bitis)
        {
            sayi = 0; seviye = 0; bitis = 0;
            try
            {
                if (!File.Exists(DenemeYolu)) return;
                var p = File.ReadAllText(DenemeYolu).Split('|');
                if (p.Length >= 3)
                {
                    int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out sayi);
                    int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out seviye);
                    long.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out bitis);
                }
            }
            catch { sayi = 0; seviye = 0; bitis = 0; }
        }

        private static int KalanBeklemeSaniye()
        {
            int sayi, seviye;
            long bitis;
            OkuDeneme(out sayi, out seviye, out bitis);
            if (bitis <= 0) return 0;

            long kalan = bitis - DateTime.UtcNow.Ticks;
            if (kalan <= 0)
            {
                // Süre doldu: bekleme damgasını sil, seviye korunur (sonraki bekleme daha uzun).
                try
                {
                    File.WriteAllText(DenemeYolu, string.Join("|", new[]
                    {
                        "0",
                        seviye.ToString(CultureInfo.InvariantCulture),
                        "0"
                    }));
                }
                catch { }
                return 0;
            }

            return (int)Math.Ceiling(kalan / (double)TimeSpan.TicksPerSecond);
        }

        private static void DenemeleriSifirla()
        {
            try { if (File.Exists(DenemeYolu)) File.Delete(DenemeYolu); } catch { }
        }

        private static string BeklemeMetni(int saniye)
        {
            int dk = saniye / 60;
            int sn = saniye % 60;
            return "Çok fazla yanlış deneme.\n\nKalan bekleme: " + dk + " dk " + sn + " sn";
        }

        // ---------- şifre penceresi ----------

        private static bool SifreSor(string baslik, string aciklama, bool ciftAlan,
                                     string dugmeYazi, out string sifre)
        {
            sifre = null;
            string sonuc = null;

            var pencere = new Window
            {
                Title = "Metraj Panel",
                Width = 400,
                SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false,
                Topmost = true,
                Background = new SolidColorBrush(Color.FromRgb(0xF7, 0xF8, 0xFA)),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 13
            };

            var yigin = new StackPanel { Margin = new Thickness(22) };

            yigin.Children.Add(new TextBlock
            {
                Text = baslik,
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x1F, 0x29, 0x37))
            });

            yigin.Children.Add(new TextBlock
            {
                Text = aciklama,
                Margin = new Thickness(0, 8, 0, 0),
                TextWrapping = TextWrapping.Wrap,
                Foreground = new SolidColorBrush(Color.FromRgb(0x4B, 0x55, 0x63))
            });

            var p1 = new PasswordBox
            {
                Margin = new Thickness(0, 16, 0, 0),
                Height = 32,
                Padding = new Thickness(8, 4, 8, 4),
                FontSize = 14
            };
            yigin.Children.Add(p1);

            PasswordBox p2 = null;
            if (ciftAlan)
            {
                p2 = new PasswordBox
                {
                    Margin = new Thickness(0, 8, 0, 0),
                    Height = 32,
                    Padding = new Thickness(8, 4, 8, 4),
                    FontSize = 14
                };
                yigin.Children.Add(p2);
            }

            var hata = new TextBlock
            {
                Margin = new Thickness(0, 8, 0, 0),
                TextWrapping = TextWrapping.Wrap,
                Foreground = new SolidColorBrush(Color.FromRgb(0xB0, 0x25, 0x25)),
                Visibility = Visibility.Collapsed
            };
            yigin.Children.Add(hata);

            var dugmeler = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 18, 0, 0)
            };

            var iptal = new Button { Content = "İptal", Width = 90, Height = 30, IsCancel = true, Margin = new Thickness(0, 0, 8, 0) };
            var tamam = new Button { Content = dugmeYazi, Width = 90, Height = 30, IsDefault = true };
            dugmeler.Children.Add(iptal);
            dugmeler.Children.Add(tamam);
            yigin.Children.Add(dugmeler);

            tamam.Click += (s, e) =>
            {
                string a = p1.Password;
                if (a.Length < EnAzUzunluk)
                {
                    hata.Text = "Şifre en az " + EnAzUzunluk + " karakter olmalı.";
                    hata.Visibility = Visibility.Visible;
                    return;
                }
                if (ciftAlan && a != p2.Password)
                {
                    hata.Text = "Şifreler aynı değil.";
                    hata.Visibility = Visibility.Visible;
                    return;
                }
                sonuc = a;
                pencere.DialogResult = true;
            };

            iptal.Click += (s, e) => { pencere.DialogResult = false; };
            pencere.Loaded += (s, e) => p1.Focus();
            pencere.Content = yigin;

            bool onay = pencere.ShowDialog() == true;
            if (onay) sifre = sonuc;
            return onay;
        }
    }
}
