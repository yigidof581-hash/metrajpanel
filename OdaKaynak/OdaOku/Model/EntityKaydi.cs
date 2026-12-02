using System;
using System.Collections.Generic;
using System.Globalization;

namespace OdaOku.Model
{
    /// <summary>
    /// Tek bir çizim varlığının (entity) ölçülmüş kaydı.
    /// ODA tiplerine bağımlı DEĞİLDİR: okuyucular doldurur, JSON yazıcı okur.
    /// </summary>
    public sealed class EntityKaydi
    {
        /// <summary>ODA sınıf adı: "AcDbLine", "AcDbBlockReference" ...</summary>
        public string Tip = "";

        /// <summary>Katman adı.</summary>
        public string Katman = "";

        /// <summary>Çizim içi kalıcı tanıtıcı (hex).</summary>
        public string Handle = "";

        /// <summary>INSERT ise blok adı, XREF ise yol.</summary>
        public string BlokAdi;

        /// <summary>Blok içinden geliyorsa üst INSERT'in handle'ı.</summary>
        public string Ebeveyn;

        /// <summary>Blok iç içe geçme derinliği (0 = model space).</summary>
        public int Derinlik;

        /// <summary>Ölçülen uzunluk (çizim birimi).</summary>
        public double Uzunluk;

        /// <summary>Ölçülen alan (çizim birimi²).</summary>
        public double Alan;

        /// <summary>Ölçülen hacim (çizim birimi³).</summary>
        public double Hacim;

        /// <summary>TEXT / MTEXT / ATTRIB içeriği.</summary>
        public string Metin;

        /// <summary>ATTRIB etiket adı (TAG).</summary>
        public string Etiket;

        /// <summary>Konum (varsa).</summary>
        public double X, Y, Z;
        public bool KonumVar;

        /// <summary>Sınır kutusu: minX, minY, minZ, maxX, maxY, maxZ.</summary>
        public double[] Kutu;
        public bool SinirVar;

        /// <summary>Blok ölçeği (birleşik).</summary>
        public double Olcek = 1.0;

        /// <summary>Blok dönüşü (derece).</summary>
        public double Donus;

        /// <summary>Okuma notu / uyarı ("geometri cikarilmadi" gibi).</summary>
        public string Not;

        /// <summary>
        /// Geometri parçaları: her öğe {x1, y1, x2, y2, uzunluk} (çizim birimi).
        /// Metraj motoru kesişim/düğüm/vana konumu için uç noktalara ihtiyaç duyar;
        /// yalnızca uç noktası anlamlı varlıklarda (Line, Polyline) doldurulur.
        /// </summary>
        public List<double[]> Parcalar;

        public void ParcaEkle(double x1, double y1, double x2, double y2, double uzunluk)
        {
            if (Parcalar == null) Parcalar = new List<double[]>(2);
            if (Parcalar.Count >= 20000) return; // güvenlik sınırı
            Parcalar.Add(new[] { x1, y1, x2, y2, uzunluk });
        }

        public void KonumAta(double x, double y, double z)
        {
            X = x; Y = y; Z = z;
            KonumVar = true;
        }

        public void KutuAta(double minX, double minY, double minZ, double maxX, double maxY, double maxZ)
        {
            Kutu = new[] { minX, minY, minZ, maxX, maxY, maxZ };
            SinirVar = true;
        }
    }

    /// <summary>Bir çizim dosyasının okuma sonucu (özet + kayıtlar).</summary>
    public sealed class CizimSonucu
    {
        public string Dosya = "";
        public string Surum = "?";
        public string Birim = "Unitless";
        public int BirimKodu;
        public double MetreKatsayi = 1.0;

        public readonly List<EntityKaydi> Kayitlar = new List<EntityKaydi>();
        public readonly Dictionary<string, int> Tipler = new Dictionary<string, int>(StringComparer.Ordinal);
        public readonly Dictionary<string, int> Katmanlar = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>Tip bazında uzunluk toplamı (metraj filtresi için).</summary>
        public readonly Dictionary<string, double> UzunlukTipler = new Dictionary<string, double>(StringComparer.Ordinal);

        /// <summary>Katman bazında uzunluk toplamı (metraj filtresi için).</summary>
        public readonly Dictionary<string, double> UzunlukKatmanlar = new Dictionary<string, double>(StringComparer.Ordinal);
        public readonly List<string> Uyarilar = new List<string>();

        public double Uzunluk;
        public double Alan;
        public double Hacim;

        public int BlokSayisi;
        public int XrefSayisi;
        public int YaziSayisi;
        public int HataSayisi;

        public int EntitySayisi { get { return Kayitlar.Count; } }

        public void Ekle(EntityKaydi k)
        {
            if (k == null) return;

            Kayitlar.Add(k);
            Arttir(Tipler, k.Tip ?? "");
            Arttir(Katmanlar, k.Katman ?? "");

            if (k.Uzunluk != 0.0)
            {
                EkleD(UzunlukTipler, k.Tip ?? "", k.Uzunluk);
                EkleD(UzunlukKatmanlar, k.Katman ?? "", k.Uzunluk);
            }

            Uzunluk += k.Uzunluk;
            Alan += k.Alan;
            Hacim += k.Hacim;

            if (k.Tip == "AcDbBlockReference")
            {
                if (k.Not == "xref") XrefSayisi++;
                else BlokSayisi++;
            }

            if (!string.IsNullOrEmpty(k.Metin)) YaziSayisi++;
            if (k.Tip != null && k.Tip.StartsWith("HATA:", StringComparison.Ordinal)) HataSayisi++;
        }

        public void Uyar(string mesaj)
        {
            if (string.IsNullOrEmpty(mesaj)) return;
            if (Uyarilar.Count >= 200) return;
            Uyarilar.Add(mesaj);
        }

        private static void Arttir(Dictionary<string, int> d, string anahtar)
        {
            if (anahtar == null) anahtar = "";
            int v;
            d.TryGetValue(anahtar, out v);
            d[anahtar] = v + 1;
        }

        private static void EkleD(Dictionary<string, double> d, string anahtar, double deger)
        {
            if (anahtar == null) anahtar = "";
            double v;
            d.TryGetValue(anahtar, out v);
            d[anahtar] = v + deger;
        }

        public static string F(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "0";
            return v.ToString("0.######", CultureInfo.InvariantCulture);
        }
    }
}
