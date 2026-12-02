using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace MetrajPanel.Core.Oda
{
    /// <summary>AutoCAD'den ve ODA'dan bağımsız 3B nokta.</summary>
    public sealed class Nokta3
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }

        public Nokta3() { }

        public Nokta3(double x, double y, double z)
        {
            X = x; Y = y; Z = z;
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "({0:0.###}, {1:0.###}, {2:0.###})", X, Y, Z);
        }
    }

    /// <summary>Eksen hizalı sınır kutusu.</summary>
    public sealed class SinirKutusu
    {
        public double MinX { get; set; }
        public double MinY { get; set; }
        public double MinZ { get; set; }
        public double MaxX { get; set; }
        public double MaxY { get; set; }
        public double MaxZ { get; set; }

        public double Genislik { get { return MaxX - MinX; } }
        public double Yukseklik { get { return MaxY - MinY; } }
        public double Derinlik { get { return MaxZ - MinZ; } }

        /// <summary>XY düzleminde kutu alanı (metrajda "yer kaplama" için).</summary>
        public double AlanXY { get { return Math.Max(0.0, Genislik) * Math.Max(0.0, Yukseklik); } }

        public Nokta3 Merkez
        {
            get { return new Nokta3((MinX + MaxX) / 2.0, (MinY + MaxY) / 2.0, (MinZ + MaxZ) / 2.0); }
        }
    }

    /// <summary>Bir eğri parçası: iki uç nokta + uzunluk (çizim birimi).</summary>
    public sealed class CizimParca
    {
        public double X1 { get; set; }
        public double Y1 { get; set; }
        public double X2 { get; set; }
        public double Y2 { get; set; }

        /// <summary>Parça uzunluğu (çizim birimi; yay varsa yay uzunluğu).</summary>
        public double Uzunluk { get; set; }

        public Nokta3 Baslangic { get { return new Nokta3(X1, Y1, 0.0); } }
        public Nokta3 Bitis { get { return new Nokta3(X2, Y2, 0.0); } }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture,
                "({0:0.###},{1:0.###})->({2:0.###},{3:0.###}) L={4:0.###}", X1, Y1, X2, Y2, Uzunluk);
        }
    }

    /// <summary>Çizimdeki tek bir varlık (entity). Kaynak: OdaOku JSON'u.</summary>
    public sealed class CizimEntity
    {
        public string Tip { get; set; }
        public string Katman { get; set; }
        public string Handle { get; set; }

        /// <summary>INSERT ise blok adı.</summary>
        public string BlokAdi { get; set; }

        /// <summary>Blok içinden geliyorsa üst INSERT'in handle'ı.</summary>
        public string Ebeveyn { get; set; }

        /// <summary>Blok iç içe geçme derinliği (0 = model space).</summary>
        public int Derinlik { get; set; }

        /// <summary>Çizim biriminde uzunluk.</summary>
        public double Uzunluk { get; set; }

        /// <summary>Çizim biriminde alan.</summary>
        public double Alan { get; set; }

        /// <summary>Çizim biriminde hacim.</summary>
        public double Hacim { get; set; }

        public string Metin { get; set; }
        public string Etiket { get; set; }
        public Nokta3 Konum { get; set; }
        public SinirKutusu Kutu { get; set; }
        public double Olcek { get; set; }
        public double Donus { get; set; }
        public string Not { get; set; }

        /// <summary>
        /// Uç noktası anlamlı varlıklarda (Line, Polyline) geometri parçaları.
        /// Kesişim/düğüm/vana konumu hesabı için gerekir; daire/yay'da boştur.
        /// </summary>
        public List<CizimParca> Parcalar { get; set; }

        /// <summary>Geometrisi olan (parçalara ayrılabilen) varlık mı?</summary>
        public bool GeometriVar { get { return Parcalar != null && Parcalar.Count > 0; } }

        public CizimEntity()
        {
            Tip = "";
            Katman = "";
            Handle = "";
            Olcek = 1.0;
            Parcalar = new List<CizimParca>();
        }

        public bool BlokIci { get { return !string.IsNullOrEmpty(Ebeveyn); } }

        public bool Blok { get { return Tip == "AcDbBlockReference"; } }

        public bool Yazi
        {
            get
            {
                return Tip == "AcDbText" || Tip == "AcDbMText" || Tip == "AcDbAttribute";
            }
        }

        /// <summary>Uzunluk taşıyabilen (eğri) tipler.</summary>
        public bool Egri
        {
            get
            {
                switch (Tip)
                {
                    case "AcDbLine":
                    case "AcDbPolyline":
                    case "AcDbPolyline2d":
                    case "AcDbPolyline3d":
                    case "AcDbArc":
                    case "AcDbCircle":
                    case "AcDbEllipse":
                    case "AcDbSpline":
                    case "AcDbRegion":
                        return true;
                    default:
                        return false;
                }
            }
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture,
                "{0} [{1}] {2:0.###}", Tip, Katman, Uzunluk);
        }
    }

    /// <summary>Bir DWG/DXF dosyasının okunmuş hâli.</summary>
    public sealed class CizimBelgesi
    {
        public string Dosya { get; set; }
        public string Surum { get; set; }
        public string Birim { get; set; }
        public int BirimKodu { get; set; }
        public double MetreKatsayi { get; set; }

        public List<CizimEntity> Entityler { get; set; }
        public Dictionary<string, int> Tipler { get; set; }
        public Dictionary<string, int> Katmanlar { get; set; }
        public Dictionary<string, double> UzunlukTipler { get; set; }
        public Dictionary<string, double> UzunlukKatmanlar { get; set; }
        public List<string> Uyarilar { get; set; }

        public double Uzunluk { get; set; }
        public double Alan { get; set; }
        public double Hacim { get; set; }

        public int BlokSayisi { get; set; }
        public int XrefSayisi { get; set; }
        public int YaziSayisi { get; set; }
        public int HataSayisi { get; set; }

        /// <summary>
        /// OdaOku'nun bildirdiği toplam varlık sayısı (JSON'daki entitySayisi).
        /// Detay kapalıyken Entityler boş gelir; bu alan 0 dönmesini engeller.
        /// </summary>
        public int OzetEntity { get; set; }

        /// <summary>Okuma anı (önbellek için).</summary>
        public DateTime OkumaZamani { get; set; }

        public CizimBelgesi()
        {
            Entityler = new List<CizimEntity>();
            Tipler = new Dictionary<string, int>(StringComparer.Ordinal);
            Katmanlar = new Dictionary<string, int>(StringComparer.Ordinal);
            UzunlukTipler = new Dictionary<string, double>(StringComparer.Ordinal);
            UzunlukKatmanlar = new Dictionary<string, double>(StringComparer.Ordinal);
            Uyarilar = new List<string>();
            Surum = "?";
            Birim = "Unitless";
            MetreKatsayi = 1.0;
            OkumaZamani = DateTime.Now;
        }

        public int EntitySayisi { get { return Entityler.Count > 0 ? Entityler.Count : OzetEntity; } }

        public double UzunlukMetre { get { return Uzunluk * MetreKatsayi; } }
        public double AlanMetreKare { get { return Alan * MetreKatsayi * MetreKatsayi; } }
        public double HacimMetreKup { get { return Hacim * MetreKatsayi * MetreKatsayi * MetreKatsayi; } }

        /// <summary>Verilen tiplerin toplam uzunluğu (çizim birimi).</summary>
        public double TipUzunluk(params string[] tipler)
        {
            if (tipler == null || tipler.Length == 0) return 0.0;
            double toplam = 0.0;
            for (int i = 0; i < tipler.Length; i++)
            {
                double v;
                if (UzunlukTipler.TryGetValue(tipler[i], out v)) toplam += v;
            }
            return toplam;
        }

        /// <summary>Katman uzunluğu (çizim birimi).</summary>
        public double KatmanUzunluk(string katman)
        {
            if (string.IsNullOrEmpty(katman)) return 0.0;
            double v;
            return UzunlukKatmanlar.TryGetValue(katman, out v) ? v : 0.0;
        }

        /// <summary>Katman adı verilen parçayı içeren katmanların toplam uzunluğu.</summary>
        public double KatmanIcerenUzunluk(string parca)
        {
            if (string.IsNullOrEmpty(parca)) return 0.0;
            double toplam = 0.0;
            foreach (var kv in UzunlukKatmanlar)
            {
                if (kv.Key.IndexOf(parca, StringComparison.OrdinalIgnoreCase) >= 0) toplam += kv.Value;
            }
            return toplam;
        }

        /// <summary>Yalnızca eğri varlıkların toplam uzunluğu.</summary>
        public double EgriUzunluk()
        {
            double toplam = 0.0;
            foreach (var kv in UzunlukTipler)
            {
                if (kv.Key == "AcDbLine" || kv.Key == "AcDbPolyline" || kv.Key == "AcDbPolyline2d" ||
                    kv.Key == "AcDbPolyline3d" || kv.Key == "AcDbArc" || kv.Key == "AcDbCircle" ||
                    kv.Key == "AcDbEllipse" || kv.Key == "AcDbSpline" || kv.Key == "AcDbRegion")
                {
                    toplam += kv.Value;
                }
            }
            return toplam;
        }

        /// <summary>Yazıları metin içeriğine göre süzer.</summary>
        public List<CizimEntity> Yazilar(string iceren)
        {
            var sonuc = new List<CizimEntity>();
            foreach (var e in Entityler)
            {
                if (!e.Yazi) continue;
                if (string.IsNullOrEmpty(e.Metin)) continue;
                if (iceren == null || e.Metin.IndexOf(iceren, StringComparison.OrdinalIgnoreCase) >= 0)
                    sonuc.Add(e);
            }
            return sonuc;
        }

        /// <summary>Tek satırlık özet (log / hata ayıklama).</summary>
        public string Ozet()
        {
            return string.Format(CultureInfo.InvariantCulture,
                "{0}: {1} varlik, {2:0.###} m, birim={3}, blok={4}, yazi={5}",
                System.IO.Path.GetFileName(Dosya ?? ""), EntitySayisi, UzunlukMetre, Birim, BlokSayisi, YaziSayisi);
        }

        /// <summary>Metraj tablosu için katman bazlı döküm (uzunluğa göre azalan).</summary>
        public List<KeyValuePair<string, double>> KatmanDokumu()
        {
            return UzunlukKatmanlar.OrderByDescending(kv => kv.Value).ToList();
        }
    }
}
