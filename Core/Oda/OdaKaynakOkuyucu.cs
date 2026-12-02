using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;

namespace MetrajPanel.Core.Oda
{
    /// <summary>
    /// OdaOku.exe üzerinden çizim okuyan kaynak.
    ///
    /// Neden ayrı süreç: ODA native DLL'leri AutoCAD sürecine girmesin.
    /// Panel bu sınıfı kullanır; ODA'ya derleme zamanı bağımlılığı YOKTUR.
    /// </summary>
    public sealed class OdaKaynakOkuyucu : ICizimKaynagi
    {
        private readonly string _exeYolu;
        private readonly string _odaKlasoru;
        private readonly int _zamanAsimiMs;

        /// <summary>
        /// Yeni okuyucu.
        /// </summary>
        /// <param name="exeYolu">OdaOku.exe tam yolu. null ise otomatik aranır.</param>
        /// <param name="odaKlasoru">ODA bin klasörü. null ise exe kendi varsayılanını kullanır.</param>
        /// <param name="zamanAsimiMs">Tek dosya için zaman aşımı.</param>
        public OdaKaynakOkuyucu(string exeYolu = null, string odaKlasoru = null, int zamanAsimiMs = 120000)
        {
            _exeYolu = string.IsNullOrEmpty(exeYolu) ? Bul() : exeYolu;
            _odaKlasoru = odaKlasoru;
            _zamanAsimiMs = zamanAsimiMs > 0 ? zamanAsimiMs : 120000;
        }

        public string Ad { get { return "OdaOku"; } }

        public string ExeYolu { get { return _exeYolu; } }

        public bool Kullanilabilir
        {
            get { return !string.IsNullOrEmpty(_exeYolu) && File.Exists(_exeYolu); }
        }

        /// <summary>OdaOku.exe'yi bilinen konumlarda arar.</summary>
        public static string Bul()
        {
            try
            {
                string cevre = Environment.GetEnvironmentVariable("ODAOKU_EXE");
                if (!string.IsNullOrEmpty(cevre) && File.Exists(cevre)) return cevre;
            }
            catch { }

            string kok;
            try { kok = AppDomain.CurrentDomain.BaseDirectory; }
            catch { kok = null; }

            if (string.IsNullOrEmpty(kok)) return null;

            // 1) Doğrudan uygulama klasörü
            string aday = Path.Combine(kok, "OdaOku.exe");
            if (File.Exists(aday)) return aday;

            // 2) Uygulama klasörü altındaki OdaOku\bin
            aday = Path.Combine(kok, "OdaOku", "bin", "OdaOku.exe");
            if (File.Exists(aday)) return aday;

            // 3) Yukarı doğru tara: ...\OdaKaynak\OdaOku\bin\OdaOku.exe
            try
            {
                DirectoryInfo d = new DirectoryInfo(kok);
                for (int i = 0; i < 6 && d != null; i++)
                {
                    aday = Path.Combine(d.FullName, "OdaKaynak", "OdaOku", "bin", "OdaOku.exe");
                    if (File.Exists(aday)) return aday;

                    aday = Path.Combine(d.FullName, "OdaOku", "bin", "OdaOku.exe");
                    if (File.Exists(aday)) return aday;

                    d = d.Parent;
                }
            }
            catch { }

            return null;
        }

        public CizimBelgesi Oku(string dosyaYolu)
        {
            return Oku(dosyaYolu, false, 0);
        }

        /// <summary>Detay seçenekleriyle okur.</summary>
        public CizimBelgesi Oku(string dosyaYolu, bool detay, int enFazlaKayit)
        {
            if (string.IsNullOrEmpty(dosyaYolu))
                throw new CizimOkumaHatasi(dosyaYolu, "dosya yolu bos");

            if (!File.Exists(dosyaYolu))
                throw new CizimOkumaHatasi(dosyaYolu, "dosya bulunamadi");

            if (!Kullanilabilir)
                throw new CizimOkumaHatasi(dosyaYolu,
                    "OdaOku.exe bulunamadi (ODAOKU_EXE ortam degiskeni veya OdaKaynak\\OdaOku\\bin)");

            string argumanlar = Argumanlar(dosyaYolu, detay, enFazlaKayit);

            string stdout, stderr;
            int cikis;

            try
            {
                cikis = Calistir(argumanlar, out stdout, out stderr);
            }
            catch (TimeoutException ex)
            {
                throw new CizimOkumaHatasi(dosyaYolu, "okuma zaman asimina ugradi", -1, ex.Message);
            }
            catch (Exception ex)
            {
                throw new CizimOkumaHatasi(dosyaYolu,
                    "OdaOku baslatilamadi: " + ex.GetType().Name, -1, ex.Message);
            }

            if (string.IsNullOrEmpty(stdout))
            {
                throw new CikisHatasi(dosyaYolu, cikis, stderr);
            }

            return Cozumle(dosyaYolu, stdout, cikis, stderr);
        }

        private string Argumanlar(string dosya, bool detay, int enFazlaKayit)
        {
            var sb = new StringBuilder(256);
            sb.Append('"').Append(dosya).Append('"');

            if (detay)
            {
                sb.Append(" --detay");
                if (enFazlaKayit > 0)
                    sb.Append(" --max ").Append(enFazlaKayit.ToString(CultureInfo.InvariantCulture));
            }

            if (!string.IsNullOrEmpty(_odaKlasoru))
                sb.Append(" --oda \"").Append(_odaKlasoru).Append('"');

            return sb.ToString();
        }

        private int Calistir(string argumanlar, out string stdout, out string stderr)
        {
            var cikti = new StringBuilder(8192);
            var hata = new StringBuilder(2048);

            var psi = new ProcessStartInfo(_exeYolu, argumanlar)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = Path.GetDirectoryName(_exeYolu) ?? Environment.CurrentDirectory
            };

            using (var p = new Process())
            {
                p.StartInfo = psi;

                p.OutputDataReceived += (s, e) =>
                {
                    if (e.Data != null) lock (cikti) cikti.AppendLine(e.Data);
                };
                p.ErrorDataReceived += (s, e) =>
                {
                    if (e.Data != null) lock (hata) hata.AppendLine(e.Data);
                };

                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();

                if (!p.WaitForExit(_zamanAsimiMs))
                {
                    try { p.Kill(); }
                    catch { }

                    stdout = cikti.ToString();
                    stderr = hata.ToString();
                    throw new TimeoutException("OdaOku zaman asimi (" + _zamanAsimiMs + " ms)");
                }

                // Akışların boşalmasını bekle
                p.WaitForExit();

                stdout = cikti.ToString().Trim();
                stderr = hata.ToString().Trim();
                return p.ExitCode;
            }
        }

        private CizimBelgesi Cozumle(string dosya, string json, int cikisKodu, string stderr)
        {
            JObject kok;
            try
            {
                kok = JObject.Parse(json);
            }
            catch (Exception ex)
            {
                throw new CizimOkumaHatasi(dosya,
                    "OdaOku ciktisi okunamadi (gecersiz JSON)", cikisKodu,
                    Kisa(ex.Message + " | stderr: " + stderr + " | cikti: " + Kisa(json, 300)));
            }

            bool ok = B(kok, "ok");
            if (!ok)
            {
                string mesaj = S(kok, "hata");
                if (string.IsNullOrEmpty(mesaj)) mesaj = "bilinmeyen hata (cikis " + cikisKodu + ")";
                throw new CizimOkumaHatasi(dosya, mesaj, cikisKodu, Kisa(stderr));
            }

            var b = new CizimBelgesi();
            b.Dosya = S(kok, "dosya");
            if (string.IsNullOrEmpty(b.Dosya)) b.Dosya = dosya;

            b.Surum = S(kok, "surum");
            b.Birim = S(kok, "birim");
            b.BirimKodu = I(kok, "birimKodu");
            b.MetreKatsayi = D(kok, "metreKatsayi");
            if (b.MetreKatsayi <= 0.0) b.MetreKatsayi = 1.0;

            b.Uzunluk = D(kok, "uzunluk");
            b.Alan = D(kok, "alan");
            b.Hacim = D(kok, "hacim");
            b.BlokSayisi = I(kok, "blokSayisi");
            b.XrefSayisi = I(kok, "xrefSayisi");
            b.YaziSayisi = I(kok, "yaziSayisi");
            b.HataSayisi = I(kok, "hataSayisi");
            b.OzetEntity = I(kok, "entitySayisi");

            OkuSozluk(kok, "tipler", b.Tipler);
            OkuSozluk(kok, "katmanlar", b.Katmanlar);
            OkuOndalikSozluk(kok, "uzunlukTipler", b.UzunlukTipler);
            OkuOndalikSozluk(kok, "uzunlukKatmanlar", b.UzunlukKatmanlar);

            JArray uyarilar = kok["uyarilar"] as JArray;
            if (uyarilar != null)
            {
                foreach (var u in uyarilar)
                {
                    string s = u == null ? null : u.ToString();
                    if (!string.IsNullOrEmpty(s)) b.Uyarilar.Add(s);
                }
            }

            JArray kayitlar = kok["kayitlar"] as JArray;
            if (kayitlar != null)
            {
                foreach (JToken t in kayitlar)
                {
                    JObject o = t as JObject;
                    if (o == null) continue;
                    b.Entityler.Add(EntityOku(o));
                }
            }

            return b;
        }

        private static CizimEntity EntityOku(JObject o)
        {
            var e = new CizimEntity();
            e.Tip = S(o, "tip");
            e.Katman = S(o, "katman");
            e.Handle = S(o, "handle");
            e.BlokAdi = S(o, "blok");
            e.Ebeveyn = S(o, "ebeveyn");
            e.Derinlik = I(o, "derinlik");
            e.Uzunluk = D(o, "uzunluk");
            e.Alan = D(o, "alan");
            e.Hacim = D(o, "hacim");
            e.Metin = S(o, "metin");
            e.Etiket = S(o, "etiket");
            e.Not = S(o, "not");

            double olcek = D(o, "olcek");
            e.Olcek = olcek > 0.0 ? olcek : 1.0;
            e.Donus = D(o, "donus");

            JArray konum = o["konum"] as JArray;
            if (konum != null && konum.Count >= 3)
            {
                e.Konum = new Nokta3(
                    konum[0].Value<double>(),
                    konum[1].Value<double>(),
                    konum[2].Value<double>());
            }

            JArray kutu = o["kutu"] as JArray;
            if (kutu != null && kutu.Count >= 6)
            {
                e.Kutu = new SinirKutusu
                {
                    MinX = kutu[0].Value<double>(),
                    MinY = kutu[1].Value<double>(),
                    MinZ = kutu[2].Value<double>(),
                    MaxX = kutu[3].Value<double>(),
                    MaxY = kutu[4].Value<double>(),
                    MaxZ = kutu[5].Value<double>()
                };
            }

            JArray parcalar = o["parcalar"] as JArray;
            if (parcalar != null)
            {
                foreach (JToken t in parcalar)
                {
                    JArray p = t as JArray;
                    if (p == null || p.Count < 5) continue;

                    e.Parcalar.Add(new CizimParca
                    {
                        X1 = p[0].Value<double>(),
                        Y1 = p[1].Value<double>(),
                        X2 = p[2].Value<double>(),
                        Y2 = p[3].Value<double>(),
                        Uzunluk = p[4].Value<double>()
                    });
                }
            }

            return e;
        }

        // --- JSON yardımcıları -------------------------------------------------

        private static void OkuSozluk(JObject kok, string ad, Dictionary<string, int> hedef)
        {
            JObject o = kok[ad] as JObject;
            if (o == null) return;

            foreach (var p in o.Properties())
            {
                int v = 0;
                try { v = p.Value.Value<int>(); }
                catch { }
                hedef[p.Name] = v;
            }
        }

        private static void OkuOndalikSozluk(JObject kok, string ad, Dictionary<string, double> hedef)
        {
            JObject o = kok[ad] as JObject;
            if (o == null) return;

            foreach (var p in o.Properties())
            {
                double v = 0.0;
                try { v = p.Value.Value<double>(); }
                catch { }
                hedef[p.Name] = v;
            }
        }

        private static string S(JObject o, string ad)
        {
            JToken t = o[ad];
            if (t == null || t.Type == JTokenType.Null) return null;
            return t.ToString();
        }

        private static int I(JObject o, string ad)
        {
            JToken t = o[ad];
            if (t == null || t.Type == JTokenType.Null) return 0;
            try { return t.Value<int>(); }
            catch { return 0; }
        }

        private static double D(JObject o, string ad)
        {
            JToken t = o[ad];
            if (t == null || t.Type == JTokenType.Null) return 0.0;
            try { return t.Value<double>(); }
            catch { return 0.0; }
        }

        private static bool B(JObject o, string ad)
        {
            JToken t = o[ad];
            if (t == null || t.Type == JTokenType.Null) return false;
            try { return t.Value<bool>(); }
            catch { return false; }
        }

        private static string Kisa(string s)
        {
            return Kisa(s, 400);
        }

        private static string Kisa(string s, int n)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace("\r", " ").Replace("\n", " ").Trim();
            return s.Length <= n ? s : s.Substring(0, n) + "...";
        }

        /// <summary>Süreç çalıştırılamadığında / çıktı boş olduğunda kullanılan iç hata.</summary>
        private sealed class CikisHatasi : CizimOkumaHatasi
        {
            public CikisHatasi(string dosya, int cikisKodu, string stderr)
                : base(dosya, Mesaj(cikisKodu, stderr), cikisKodu, stderr)
            {
            }

            private static string Mesaj(int kod, string stderr)
            {
                switch (kod)
                {
                    case 2: return "dosya veya parametre hatasi";
                    case 3: return "ODA baslatilamadi (klasor/assembly eksik)";
                    case 1: return "cizim okunamadi";
                    default:
                        return string.IsNullOrEmpty(stderr)
                            ? "OdaOku cikti vermedi (cikis " + kod + ")"
                            : "OdaOku cikti vermedi: " + Kisa(stderr, 200);
                }
            }
        }
    }
}
