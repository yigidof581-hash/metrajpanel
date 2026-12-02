// ocERP/yeni proje portu: motor/kat.py (saf kısım)
// Kat yönetimi — AutoCAD/DXF bağımsız topoloji.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.Motor
{
    /// <summary>
    /// Kat bilgisi taşıyıcısı.
    /// </summary>
    public sealed class KatBilgisi
    {
        public string Kod { get; set; } = "";
        public double Yukseklik { get; set; }
        public int BaslangicNo { get; set; }
        public List<Point2D> Noktalar { get; } = new List<Point2D>();
        public List<string> KolonHandleListesi { get; } = new List<string>();

        public KatBilgisi(string kod, double yukseklik = 3.0, int baslangicNo = 1)
        {
            Kod = kod ?? throw new ArgumentNullException(nameof(kod));
            Yukseklik = yukseklik;
            BaslangicNo = baslangicNo;
        }

        public Point2D Origin()
        {
            if (Noktalar.Count == 0) return new Point2D(0, 0);
            return new Point2D(
                Noktalar.Min(p => p.X),
                Noktalar.Min(p => p.Y));
        }
    }

    /// <summary>
    /// Kat yönetimi yardımcıları — tüm işlemler saf C#; AutoCAD erişimi YOK.
    /// </summary>
    public static class OcKat
    {
        /// <summary>
        /// Kaynak kattaki geometriyi hedef katta kopyalar.
        /// Tüm noktalar (refNokta - kaynakOrigin) ofseti ile hedef kata eklenir.
        /// Kolaynişaret listesi de kopyalanır.
        /// </summary>
        public static List<Point2D> KatKopyala(
            KatBilgisi kaynakKat,
            KatBilgisi hedefKat,
            Point2D refNokta)
        {
            if (kaynakKat == null) throw new ArgumentNullException(nameof(kaynakKat));
            if (hedefKat == null) throw new ArgumentNullException(nameof(hedefKat));
            if (kaynakKat.Noktalar.Count == 0) return new List<Point2D>();

            var kaynakOrigin = kaynakKat.Origin();
            var ofset = new Point2D(refNokta.X - kaynakOrigin.X, refNokta.Y - kaynakOrigin.Y);

            // Hedef kattaki eski noktaları temizle ve kopyala
            hedefKat.Noktalar.Clear();
            foreach (var p in kaynakKat.Noktalar)
            {
                hedefKat.Noktalar.Add(new Point2D(p.X + ofset.X, p.Y + ofset.Y));
            }

            // Kolaynişaret listesini kopyala
            hedefKat.KolonHandleListesi.Clear();
            hedefKat.KolonHandleListesi.AddRange(kaynakKat.KolonHandleListesi);

            // Kod çakışması kontrolü — "_KOPY" ekle
            if (hedefKat.Kod == kaynakKat.Kod)
                hedefKat.Kod = kaynakKat.Kod + "_KOPY";

            // Yükseklik ve baslangıçNo miras al
            hedefKat.Yukseklik = kaynakKat.Yukseklik;
            hedefKat.BaslangicNo = kaynakKat.BaslangicNo;

            return hedefKat.Noktalar.ToList();
        }

        /// <summary>
        /// Kolaynişaret (kolon) referanslarını src'den dst'ye kopyalar.
        /// </summary>
        public static void KolonlariKopyala(KatBilgisi src, KatBilgisi dst)
        {
            if (src == null) throw new ArgumentNullException(nameof(src));
            if (dst == null) throw new ArgumentNullException(nameof(dst));

            dst.KolonHandleListesi.Clear();
            foreach (var h in src.KolonHandleListesi)
                dst.KolonHandleListesi.Add(h);
        }

        /// <summary>
        /// Kat koduna göre katı koleksiyondan siler.
        /// </summary>
        public static bool KatSil(string katKodu, Dictionary<string, KatBilgisi> katlar)
        {
            if (string.IsNullOrWhiteSpace(katKodu)) return false;
            if (katlar == null) return false;

            return katlar.Remove(katKodu);
        }

        /// <summary>
        /// İki kat arasındaki dikey mesafeyi hesaplar.
        /// </summary>
        public static double DikeyMesafe(KatBilgisi kat1, KatBilgisi kat2)
        {
            if (kat1 == null || kat2 == null) return 0;
            return Math.Abs(kat1.Yukseklik - kat2.Yukseklik);
        }

        /// <summary>
        /// Katların yükseklik sırasına göre listesini döner.
        /// </summary>
        public static List<KatBilgisi> Siralanmis(List<KatBilgisi> katlar)
        {
            if (katlar == null) return new List<KatBilgisi>();
            return katlar.OrderBy(k => k.Yukseklik).ThenBy(k => k.BaslangicNo).ToList();
        }
    }
}
