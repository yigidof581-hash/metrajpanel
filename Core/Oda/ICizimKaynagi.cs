using System;
using System.Collections.Generic;

namespace MetrajPanel.Core.Oda
{
    /// <summary>
    /// Çizim okuma kaynağı soyutlaması.
    ///
    /// Amaç: metraj motoru TEK kalır; veri iki yoldan gelebilir:
    ///   1) AutoCAD içinden (panel, mevcut yol)
    ///   2) OdaOku.exe üzerinden (AutoCAD kapalıyken, ayrı süreç)
    /// İkisi de aynı <see cref="CizimBelgesi"/> modelini üretir.
    /// </summary>
    public interface ICizimKaynagi
    {
        /// <summary>Kaynak adı ("AutoCAD", "OdaOku").</summary>
        string Ad { get; }

        /// <summary>Kaynak şu anda kullanılabilir mi (exe var mı, lisans tamam mı).</summary>
        bool Kullanilabilir { get; }

        /// <summary>Dosyayı okur. Hata durumunda <see cref="CizimOkumaHatasi"/> fırlatır.</summary>
        CizimBelgesi Oku(string dosyaYolu);
    }

    /// <summary>Çizim okuma hatası: kullanıcıya gösterilebilir, teknik ayrıntıyı taşır.</summary>
    public class CizimOkumaHatasi : Exception
    {
        public string Dosya { get; private set; }
        public int CikisKodu { get; private set; }
        public string TeknikAyrinti { get; private set; }

        public CizimOkumaHatasi(string dosya, string mesaj)
            : base(mesaj)
        {
            Dosya = dosya;
            CikisKodu = -1;
        }

        public CizimOkumaHatasi(string dosya, string mesaj, int cikisKodu, string teknik)
            : base(mesaj)
        {
            Dosya = dosya;
            CikisKodu = cikisKodu;
            TeknikAyrinti = teknik;
        }

        /// <summary>Kullanıcıya gösterilecek kısa metin.</summary>
        public string KullaniciMesaji
        {
            get
            {
                string ad = string.IsNullOrEmpty(Dosya) ? "?" : System.IO.Path.GetFileName(Dosya);
                return ad + ": " + Message;
            }
        }
    }

    /// <summary>Toplu tarama ilerleme bilgisi.</summary>
    public sealed class TaramaIlerleme
    {
        public int Tamamlanan { get; set; }
        public int Toplam { get; set; }
        public string Dosya { get; set; }
        public bool Basarili { get; set; }

        public double Oran
        {
            get { return Toplam <= 0 ? 0.0 : (double)Tamamlanan / Toplam; }
        }
    }

    /// <summary>Toplu taramada tek dosyanın hatası.</summary>
    public sealed class TaramaHatasi
    {
        public string Dosya { get; set; }
        public string Mesaj { get; set; }
        public int CikisKodu { get; set; }
    }

    /// <summary>Klasör taramasının sonucu.</summary>
    public sealed class TaramaSonucu
    {
        public string Klasor { get; set; }
        public List<CizimBelgesi> Belgeler { get; set; }
        public List<TaramaHatasi> Hatalar { get; set; }
        public TimeSpan Sure { get; set; }
        public DateTime Baslangic { get; set; }
        public int Atlanan { get; set; }

        public TaramaSonucu()
        {
            Belgeler = new List<CizimBelgesi>();
            Hatalar = new List<TaramaHatasi>();
        }

        public int DosyaSayisi { get { return Belgeler.Count + Hatalar.Count; } }

        public double ToplamUzunlukMetre
        {
            get
            {
                double toplam = 0.0;
                for (int i = 0; i < Belgeler.Count; i++) toplam += Belgeler[i].UzunlukMetre;
                return toplam;
            }
        }

        public int ToplamEntity
        {
            get
            {
                int toplam = 0;
                for (int i = 0; i < Belgeler.Count; i++) toplam += Belgeler[i].EntitySayisi;
                return toplam;
            }
        }

        /// <summary>Katman adına göre tüm dosyaların birleşik uzunluğu (metre).</summary>
        public Dictionary<string, double> KatmanToplamlari()
        {
            var sonuc = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            foreach (var b in Belgeler)
            {
                foreach (var kv in b.UzunlukKatmanlar)
                {
                    double v;
                    sonuc.TryGetValue(kv.Key, out v);
                    sonuc[kv.Key] = v + kv.Value * b.MetreKatsayi;
                }
            }
            return sonuc;
        }

        public string Ozet()
        {
            return string.Format("{0} dosya, {1} hata, {2:0.###} m, {3:0.0} sn",
                Belgeler.Count, Hatalar.Count, ToplamUzunlukMetre, Sure.TotalSeconds);
        }
    }

    /// <summary>Toplu tarama seçenekleri.</summary>
    public sealed class TaramaSecenekleri
    {
        /// <summary>Dosya süzgeci, örn. "*.dwg".</summary>
        public string Duzensizlik { get; set; }

        /// <summary>Alt klasörleri de tara.</summary>
        public bool AltKlasorler { get; set; }

        /// <summary>Aynı anda okunacak dosya sayısı (her biri ayrı süreç).</summary>
        public int EsZamanli { get; set; }

        /// <summary>Entity kayıtlarını da getir (daha büyük JSON, daha yavaş).</summary>
        public bool Detay { get; set; }

        /// <summary>Detayda en fazla kayıt (0 = sınırsız).</summary>
        public int EnFazlaKayit { get; set; }

        /// <summary>Dosya başına zaman aşımı (ms).</summary>
        public int ZamanAsimiMs { get; set; }

        public TaramaSecenekleri()
        {
            Duzensizlik = "*.dwg";
            AltKlasorler = false;
            EsZamanli = 2;
            Detay = false;
            EnFazlaKayit = 0;
            ZamanAsimiMs = 120000;
        }

        public TaramaSecenekleri Kopyala()
        {
            return new TaramaSecenekleri
            {
                Duzensizlik = Duzensizlik,
                AltKlasorler = AltKlasorler,
                EsZamanli = EsZamanli,
                Detay = Detay,
                EnFazlaKayit = EnFazlaKayit,
                ZamanAsimiMs = ZamanAsimiMs
            };
        }
    }
}
