using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Oda;
using Oda.DatabaseServices;
using OdaOku.Model;
using OdaOku.Okuyucu;

namespace OdaOku
{
    /// <summary>
    /// OdaOku — AutoCAD olmadan DWG/DXF okuyucu (ODA Drawings SDK).
    ///
    /// Panelden AYRI bir süreçtir; MetrajPanel.csproj bu dosyayı derlemez.
    /// Amaç: ODA native DLL'lerini AutoCAD sürecine sokmamak.
    ///
    /// Kullanım:
    ///   OdaOku.exe &lt;dosya&gt; [secenekler]
    ///
    /// Seçenekler:
    ///   --detay            Tüm varlık kayıtlarını JSON'a ekle
    ///   --max &lt;N&gt;          Detayda en fazla N kayıt (0 = sinirsiz)
    ///   --blok-yok         Blok içine inme
    ///   --derinlik &lt;N&gt;     Blok iç içe geçme sınırı (varsayılan 6)
    ///   --oda &lt;klasor&gt;     ODA bin klasörü
    ///
    /// Çıkış kodları: 0 ok, 1 okuma hatası, 2 kullanım/dosya yok, 3 ODA başlatma hatası
    /// </summary>
    internal static class Program
    {
        // ODA trial: boş bilgi yeterli (ThirdParty\activation\trial\OdActivationInfo.cs)
        private const string UserInfo = "";
        private const string UserSignature = "";

        private const string VarsayilanOdaBin =
            @"C:\Users\Furkan\Desktop\ODAToolkit\exe\vc16_amd64dll";

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetDllDirectory(string lpPathName);

        private static string _odaBin;

        private static int Main(string[] args)
        {
            try { Console.OutputEncoding = Encoding.UTF8; }
            catch { }

            if (args.Length < 1 || args[0] == "--help" || args[0] == "-h" || args[0] == "/?")
            {
                Kullanim();
                return 2;
            }

            string dosya = null;
            bool detay = false;
            bool bloklar = true;
            int max = 0;
            int derinlik = Blok.VarsayilanDerinlik;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                switch (a)
                {
                    case "--detay": detay = true; break;
                    case "--blok-yok": bloklar = false; break;
                    case "--max":
                        if (i + 1 < args.Length) { int.TryParse(args[++i], out max); }
                        break;
                    case "--derinlik":
                        if (i + 1 < args.Length) { int.TryParse(args[++i], out derinlik); }
                        break;
                    case "--oda":
                        if (i + 1 < args.Length) { _odaBin = args[++i]; }
                        break;
                    default:
                        if (a.StartsWith("-", StringComparison.Ordinal))
                        {
                            Console.WriteLine(JsonYazici.Hata("bilinmeyen secenek: " + a));
                            return 2;
                        }
                        if (dosya == null) dosya = a;
                        break;
                }
            }

            if (dosya == null)
            {
                Console.WriteLine(JsonYazici.Hata("dosya belirtilmedi"));
                return 2;
            }

            if (derinlik < 0) derinlik = 0;
            if (derinlik > 32) derinlik = 32;

            if (string.IsNullOrEmpty(_odaBin))
            {
                string cevre = null;
                try { cevre = Environment.GetEnvironmentVariable("ODA_TOOLKIT_BIN"); }
                catch { }
                _odaBin = string.IsNullOrEmpty(cevre) ? VarsayilanOdaBin : cevre;
            }

            if (!File.Exists(dosya))
            {
                Console.WriteLine(JsonYazici.Hata("dosya bulunamadi: " + dosya));
                return 2;
            }

            if (!Directory.Exists(_odaBin))
            {
                Console.WriteLine(JsonYazici.Hata("ODA klasoru bulunamadi: " + _odaBin));
                return 3;
            }

            try
            {
                SetDllDirectory(_odaBin);
            }
            catch { }

            AppDomain.CurrentDomain.AssemblyResolve += CozAssembly;

            try
            {
                CizimSonucu sonuc = Oku(dosya, bloklar, derinlik);
                Console.WriteLine(JsonYazici.Yaz(sonuc, detay, max));
                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine(JsonYazici.Hata(ex.GetType().Name + ": " + ex.Message));
                return 1;
            }
        }

        private static Assembly CozAssembly(object sender, ResolveEventArgs e)
        {
            try
            {
                string ad = new AssemblyName(e.Name).Name;
                string yol = Path.Combine(_odaBin, ad + ".dll");
                if (File.Exists(yol)) return Assembly.LoadFrom(yol);
            }
            catch { }
            return null;
        }

        private static CizimSonucu Oku(string dosya, bool bloklar, int derinlik)
        {
            CizimSonucu sonuc;

            Oda.Runtime.Services.odActivate(UserInfo, UserSignature);

            using (Oda.Runtime.Services srv = new Oda.Runtime.Services())
            using (Database db = new Database(false, false))
            {
                db.ReadDwgFile(dosya, FileShare.Read, true, "");
                HostApplicationServices.WorkingDatabase = db;

                sonuc = Tarayici.Tara(db, bloklar, derinlik);
                sonuc.Dosya = dosya;

                if (string.IsNullOrEmpty(sonuc.Surum) || sonuc.Surum == "?")
                {
                    try { sonuc.Surum = db.OriginalFileVersion.ToString(); }
                    catch { }
                }
            }

            return sonuc;
        }

        private static void Kullanim()
        {
            Console.WriteLine("kullanim: OdaOku.exe <dosya.dwg|dosya.dxf> [secenekler]");
            Console.WriteLine();
            Console.WriteLine("  --detay          Tum varlik kayitlarini JSON'a ekle");
            Console.WriteLine("  --max <N>        Detayda en fazla N kayit (0 = sinirsiz)");
            Console.WriteLine("  --blok-yok       Blok icerigine inme");
            Console.WriteLine("  --derinlik <N>   Blok ic ice gecme siniri (varsayilan " + Blok.VarsayilanDerinlik + ")");
            Console.WriteLine("  --oda <klasor>   ODA bin klasoru");
            Console.WriteLine();
            Console.WriteLine("ODA klasoru sirasi: --oda > ODA_TOOLKIT_BIN > varsayilan yol");
            Console.WriteLine("Cikis: 0 ok, 1 okuma hatasi, 2 kullanim, 3 ODA hatasi");
        }
    }
}
