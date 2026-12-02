// ocERP/yeni proje portu: motor/proje.py
// Proje kaydet/aç/listele — JSON formatı, .mty uzantısı.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using MetrajPanel.Core.OcPort;

namespace MetrajPanel.Core.Motor
{
    /// <summary>
    /// Proje bilgi modeli — metraj, ekipman, kat ve notları taşır.
    /// </summary>
    public sealed class ProjeBilgisi
    {
        public string Ad { get; set; } = "";
        public string DosyaYolu { get; set; } = "";       // Kaynak DWG/DXF yolu
        public List<string> Katlar { get; set; } = new List<string>();
        public List<EkipmanKalem> Ekipmanlar { get; set; } = new List<EkipmanKalem>();
        public string Notlar { get; set; } = "";
        public DateTime OlusturmaTarihi { get; set; } = DateTime.Now;
        public DateTime GuncellemeTarihi { get; set; } = DateTime.Now;
        public string Surum { get; set; } = "1.0";
    }

    /// <summary>
    /// Proje dosya işlemleri: kaydet, aç, listele.
    /// </summary>
    public static class ProjeIslemleri
    {
        private const string Uzanti = ".mty";
        private static readonly JsonSerializerSettings JsonAyarlar = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            DateFormatString = "yyyy-MM-ddTHH:mm:ss",
            NullValueHandling = NullValueHandling.Ignore,
            DefaultValueHandling = DefaultValueHandling.Ignore
        };

        /// <summary>
        /// Projeyi JSON olarak kaydeder (.mty uzantılı).
        /// </summary>
        /// <param name="proje">Kaydedilecek proje.</param>
        /// <param name="yol">Dosya yolu (uzantı verilmezse .mty eklenir).</param>
        /// <returns>Başarılıysa true.</returns>
        public static bool ProjeKaydet(ProjeBilgisi proje, string yol)
        {
            if (proje == null) throw new ArgumentNullException(nameof(proje));
            if (string.IsNullOrWhiteSpace(yol)) throw new ArgumentException("Yol boş olamaz.", nameof(yol));

            try
            {
                // Uzantı kontrolü
                if (!yol.EndsWith(Uzanti, StringComparison.OrdinalIgnoreCase))
                    yol += Uzanti;

                // Dizin yoksa oluştur
                string dizin = Path.GetDirectoryName(yol);
                if (!string.IsNullOrEmpty(dizin) && !Directory.Exists(dizin))
                    Directory.CreateDirectory(dizin);

                proje.GuncellemeTarihi = DateTime.Now;

                string json = JsonConvert.SerializeObject(proje, JsonAyarlar);
                File.WriteAllText(yol, json, System.Text.Encoding.UTF8);

                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Projeyi .mty dosyasından açar.
        /// </summary>
        /// <param name="yol">Dosya yolu.</param>
        /// <returns>ProjeBilgisi nesnesi; hata durumunda null.</returns>
        public static ProjeBilgisi ProjeAc(string yol)
        {
            if (string.IsNullOrWhiteSpace(yol)) return null;
            if (!File.Exists(yol)) return null;

            try
            {
                string json = File.ReadAllText(yol, System.Text.Encoding.UTF8);
                var proje = JsonConvert.DeserializeObject<ProjeBilgisi>(json, JsonAyarlar);
                return proje;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Klasördeki tüm .mty proje dosyalarını listeler.
        /// </summary>
        /// <param name="klasor">Aranacak klasör.</param>
        /// <returns>ProjeBilgisi listesi (sadece temel bilgiler: Ad, DosyaYolu, tarihler).</returns>
        public static List<ProjeBilgisi> ProjeListele(string klasor)
        {
            var liste = new List<ProjeBilgisi>();

            if (string.IsNullOrWhiteSpace(klasor)) return liste;
            if (!Directory.Exists(klasor)) return liste;

            try
            {
                var dosyalar = Directory.GetFiles(klasor, "*" + Uzanti, SearchOption.TopDirectoryOnly);

                foreach (var dosya in dosyalar)
                {
                    try
                    {
                        var proje = ProjeAc(dosya);
                        if (proje != null)
                        {
                            // Ekipman listesi boş dönebilir, listeleme için yeterli temel bilgiler
                            liste.Add(proje);
                        }
                    }
                    catch
                    {
                        // Bozuk dosya atlanır
                    }
                }

                // En yeni önce
                liste.Sort((a, b) => b.GuncellemeTarihi.CompareTo(a.GuncellemeTarihi));
            }
            catch (Exception)
            {
                // Klasör erişim hatası vb.
            }

            return liste;
        }
    }
}