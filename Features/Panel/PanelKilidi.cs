// Panel açılış kilidi (v2 — süreli şifre + admin anahtarı).
// - İki ayrı sır: (1) kullanıcı şifresi (bitiş tarihli, arkadaşa verilir),
//   (2) admin anahtarı (süresiz, sadece yönetici bilir).
// - Kullanıcı şifresinin bir bitiş tarihi vardır; süre dolunca panel açılmaz,
//   "yöneticiye başvurun" der. Kullanıcı kendi şifresini belirleyemez.
// - Yeni şifre + yeni tarih yalnızca admin anahtarı ile (PANELKILIT) belirlenir.
// - Şifre düz metin saklanmaz: PBKDF2-SHA256 (rastgele tuz + 200.000 tur).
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
    /// PANEL komutu açılmadan önce çalışan taşınabilir, süreli şifre kilidi.
    /// </summary>
    public static class PanelKilidi
    {
        private const int Turlar = 200000;
        private const int EnAzUzunluk = 4;
        private const string Surum = "v2";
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
                            "Kilit dosyasını silmek şifreyi kaldırmaz. Yönetici ile iletişime geçin " +
                            "(MetrajPanel.lock dosyası DLL ile aynı klasörde olmalı).",
                            "Metraj Panel", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return false;
                    }

                    return IlkKurulum();
                }

                var k = KilitOku(kilit);

                // Eski sürüm (v1) kilit: yeni sürüme geçiş için yeniden kurulum.
                if (k.Surum != Surum)
                    return IlkKurulum();

                // Süre kontrolü: dolduysa giriş YOK, kullanıcı kendi şifresini belirleyemez.
                long kalanGun = (k.BitisTarihi - DateTime.UtcNow.Ticks) / TimeSpan.TicksPerDay;
                if (k.BitisTarihi <= DateTime.UtcNow.Ticks)
                {
                    MessageBox.Show(
                        "Şifrenin kullanım süresi doldu.\n\n" +
                        "Yeni şifre için yönetici ile iletişime geçin.\n" +
                        "(Kullanıcı kendi şifresini belirleyemez.)",
                        "Metraj Panel", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return false;
                }

                int kalan = KalanBeklemeSaniye();
                if (kalan > 0)
                {
                    MessageBox.Show(BeklemeMetni(kalan), "Metraj Panel",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return false;
                }

                bool girdi = Giris(k, "Panel girişi",
                    "Metraj Panel'e girmek için şifreni gir.\n" +
                    "Kalan kullanım süresi: " + kalanGun + " gün.");

                if (girdi)
                {
                    try
                    {
                        if (!File.Exists(BayrakYolu))
                            File.WriteAllText(BayrakYolu, DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
                    }
                    catch { }
                }

                return girdi;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Panel kilidi hatası:\n\n" + ex.Message, "Metraj Panel",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }

        /// <summary>PANELKILIT komutu: admin anahtarı doğrulanınca yeni şifre + tarih yazılır.</summary>
        public static void SifreDegistir()
        {
            try
            {
                var kilit = MevcutKilit();
                if (kilit == null)
                {
                    MessageBox.Show("Henüz şifre belirlenmemiş. PANEL komutunu bir kez açıp kurulumu tamamlayın.",
                        "Metraj Panel", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var k = KilitOku(kilit);
                if (k.Surum != Surum)
                {
                    MessageBox.Show("Eski formatta kilit. PANEL komutunu açıp yeniden kurulum yapın.",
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

                // Admin anahtarı (süre dolmuş olsa da admin yenileyebilir).
                string anahtar;
                if (!SifreSor("Admin anahtarı",
                        "Yeni şifre ve tarih belirlemek için admin anahtarını gir.",
                        false, "Doğrula", out anahtar))
                    return;

                if (!Esit(Ozetle(anahtar, k.Tuz, k.Tur), k.AdminHash))
                {
                    DenemeArttir();
                    MessageBox.Show("Admin anahtarı yanlış.", "Metraj Panel",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // Admin anahtarı isteğe bağlı değiştirilebilir (boş = aynı kalsın).
                string yeniAnahtar;
                if (!YeniAdminAnahtarSor(out yeniAnahtar)) return;
                string anahtarYaz = string.IsNullOrEmpty(yeniAnahtar) ? anahtar : yeniAnahtar;

                if (!YeniSifreYaz(anahtarYaz, k)) return;

                MessageBox.Show(string.IsNullOrEmpty(yeniAnahtar)
                        ? "Şifre ve kullanım süresi güncellendi."
                        : "Şifre, admin anahtarı ve kullanım süresi güncellendi.",
                    "Metraj Panel", MessageBoxButton.OK, MessageBoxImage.Information);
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
            string sifre;
            if (!SifreSor("Yeni kullanıcı şifresi belirle",
                    "Panele girmek için bir şifre oluştur (en az 4 karakter).\n" +
                    "Bu şifre süreli olacak; bitince yönetici yeniler.",
                    true, "Kaydet", out sifre))
                return false;

            string anahtar;
            if (!SifreSor("Admin anahtarı belirle",
                    "Yeni şifre/tarih belirlemek için gereken anahtar (sadece sen bil).\n" +
                    "Arkadaşın bu anahtarı bilmez; süresi dolunca senden ister.",
                    true, "Kaydet", out anahtar))
                return false;

            DateTime bitis;
            if (!TarihSor("Kullanım bitiş tarihi",
                    "Bu şifre hangi tarihe kadar geçerli olacak?", out bitis))
                return false;

            YazKilit(sifre, anahtar, bitis);
            try { File.WriteAllText(BayrakYolu, DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)); }
            catch { /* bayrak yazılamazsa kilit yine çalışır */ }

            long gun = (bitis.Ticks - DateTime.UtcNow.Ticks) / TimeSpan.TicksPerDay;
            MessageBox.Show("Şifre kaydedildi.\n\nGeçerlilik: " + gun + " gün (" +
                bitis.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) + " tarihine kadar).\n" +
                "Süre dolunca kullanıcı kendi şifresini belirleyemez; admin anahtarıyla yenile.",
                "Metraj Panel", MessageBoxButton.OK, MessageBoxImage.Information);
            return true;
        }

        private static bool Giris(KilitVeri k, string baslik, string aciklama)
        {
            while (true)
            {
                string s;
                if (!SifreSor(baslik, aciklama, false, "Giriş", out s))
                    return false;

                if (Esit(Ozetle(s, k.Tuz, k.Tur), k.KullaniciHash))
                {
                    DenemeleriSifirla();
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

        private static bool YeniSifreYaz(string adminAnahtar, KilitVeri mevcut)
        {
            string sifre;
            if (!SifreSor("Yeni kullanıcı şifresi", "Yeni şifreyi iki kez gir.", true, "Kaydet", out sifre))
                return false;

            DateTime bitis;
            if (!TarihSor("Yeni kullanım bitiş tarihi",
                    "Bu şifre hangi tarihe kadar geçerli olacak?", out bitis))
                return false;

            YazKilit(sifre, adminAnahtar, bitis);
            DenemeleriSifirla();
            return true;
        }

        // ---------- veri modeli / hash / dosya ----------

        private sealed class KilitVeri
        {
            public string Surum;
            public int Tur;
            public byte[] Tuz;
            public byte[] KullaniciHash;
            public byte[] AdminHash;
            public long BitisTarihi;
        }

        private static KilitVeri KilitOku(string yol)
        {
            var satir = File.ReadAllLines(yol);
            if (satir.Length == 0 || string.IsNullOrWhiteSpace(satir[0]))
                throw new InvalidDataException("Kilit dosyası boş.");

            string surum = satir[0].Trim();

            // Sürüm uyuşmazlığı: hata verme, çağıran tarafa bildir
            // (eski v1 / tanınmayan format → yeniden kurulum / migrasyon).
            if (surum != Surum)
                return new KilitVeri { Surum = surum };

            // v2 kilit: 6 satır (sürüm + 5 alan).
            if (satir.Length < 6)
                throw new InvalidDataException("Kilit dosyası bozuk veya tanınmıyor.");

            return new KilitVeri
            {
                Surum = surum,
                Tur = int.Parse(satir[1].Trim(), CultureInfo.InvariantCulture),
                Tuz = Convert.FromBase64String(satir[2].Trim()),
                KullaniciHash = Convert.FromBase64String(satir[3].Trim()),
                AdminHash = Convert.FromBase64String(satir[4].Trim()),
                BitisTarihi = long.Parse(satir[5].Trim(), CultureInfo.InvariantCulture)
            };
        }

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

        private static void YazKilit(string sifre, string adminAnahtar, DateTime bitis)
        {
            byte[] tuz = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(tuz);

            string icerik = string.Join("\n", new[]
            {
                Surum,
                Turlar.ToString(CultureInfo.InvariantCulture),
                Convert.ToBase64String(tuz),
                Convert.ToBase64String(Ozetle(sifre, tuz, Turlar)),
                Convert.ToBase64String(Ozetle(adminAnahtar, tuz, Turlar)),
                bitis.Ticks.ToString(CultureInfo.InvariantCulture)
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

        // ---------- tarih penceresi ----------

        private static bool TarihSor(string baslik, string aciklama, out DateTime tarih)
        {
            tarih = DateTime.Today.AddDays(30);

            var pencere = new Window
            {
                Title = "Metraj Panel",
                Width = 380,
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
                FontSize = 17,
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

            var dp = new DatePicker
            {
                SelectedDate = DateTime.Today.AddDays(30),
                Margin = new Thickness(0, 14, 0, 0),
                FontSize = 14
            };
            yigin.Children.Add(dp);

            var hata = new TextBlock
            {
                Margin = new Thickness(0, 8, 0, 0),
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
            var tamam = new Button { Content = "Kaydet", Width = 90, Height = 30, IsDefault = true };
            dugmeler.Children.Add(iptal);
            dugmeler.Children.Add(tamam);
            yigin.Children.Add(dugmeler);

            DateTime secilen = tarih;
            tamam.Click += (s, e) =>
            {
                if (!dp.SelectedDate.HasValue)
                {
                    hata.Text = "Geçerli bir tarih seç.";
                    hata.Visibility = Visibility.Visible;
                    return;
                }
                secilen = dp.SelectedDate.Value.Date;
                pencere.DialogResult = true;
            };
            iptal.Click += (s, e) => { pencere.DialogResult = false; };
            pencere.Content = yigin;

            bool onay = pencere.ShowDialog() == true;
            if (onay) tarih = secilen;
            return onay;
        }

        // ---------- şifre penceresi ----------

        /// <summary>
        /// Yeni admin anahtarını sorar. Boş bırakılırsa anahtar değişmez (true + null döner).
        /// Girilirse en az <see cref="EnAzUzunluk"/> karakter ve iki alan aynı olmalı.
        /// İptal edilirse false döner.
        /// </summary>
        private static bool YeniAdminAnahtarSor(out string yeniAnahtar)
        {
            yeniAnahtar = null;
            string sonuc = null;
            bool vazgec = false;

            var pencere = new Window
            {
                Title = "Metraj Panel",
                Width = 430,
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
                Text = "Admin anahtarı",
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x1F, 0x29, 0x37))
            });

            yigin.Children.Add(new TextBlock
            {
                Text = "Yeni admin anahtarını iki kez gir. Değiştirmek istemiyorsan " +
                       "alanları boş bırakıp \"Kaydet\" düğmesine bas.",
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
            var p2 = new PasswordBox
            {
                Margin = new Thickness(0, 8, 0, 0),
                Height = 32,
                Padding = new Thickness(8, 4, 8, 4),
                FontSize = 14
            };
            yigin.Children.Add(p1);
            yigin.Children.Add(p2);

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
            var tamam = new Button { Content = "Kaydet", Width = 90, Height = 30, IsDefault = true };
            dugmeler.Children.Add(iptal);
            dugmeler.Children.Add(tamam);
            yigin.Children.Add(dugmeler);

            tamam.Click += (s, e) =>
            {
                string a = p1.Password ?? string.Empty;
                if (a.Length == 0 && (p2.Password ?? string.Empty).Length == 0)
                {
                    sonuc = null; // boş = değişmesin
                    pencere.DialogResult = true;
                    return;
                }
                if (a.Length < EnAzUzunluk)
                {
                    hata.Text = "En az " + EnAzUzunluk + " karakter olmalı.";
                    hata.Visibility = Visibility.Visible;
                    return;
                }
                if (a != p2.Password)
                {
                    hata.Text = "Girdiklerin aynı değil.";
                    hata.Visibility = Visibility.Visible;
                    return;
                }
                sonuc = a;
                pencere.DialogResult = true;
            };

            iptal.Click += (s, e) =>
            {
                vazgec = true;
                pencere.DialogResult = false;
            };
            pencere.Loaded += (s, e) => p1.Focus();
            pencere.Content = yigin;

            bool onay = pencere.ShowDialog() == true;
            if (!onay || vazgec) return false;
            yeniAnahtar = sonuc;
            return true;
        }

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
                    hata.Text = "En az " + EnAzUzunluk + " karakter olmalı.";
                    hata.Visibility = Visibility.Visible;
                    return;
                }
                if (ciftAlan && a != p2.Password)
                {
                    hata.Text = "Girdiklerin aynı değil.";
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