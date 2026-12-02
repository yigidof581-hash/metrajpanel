using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MetrajPanel.Core.Oda
{
    /// <summary>
    /// Klasördeki çizimleri toplu okur.
    ///
    /// Özellikler:
    ///  - Paralel okuma (her dosya ayrı süreç; varsayılan 2 eşzamanlı)
    ///  - Dosya değişiklik zamanına göre önbellek (aynı dosya iki kez okunmaz)
    ///  - İlerleme bildirimi (UI iş parçacığına çağıran taşır)
    ///  - Tek dosya hatası taramayı durdurmaz; hata listesine yazılır
    /// </summary>
    public sealed class KlasorTarayici
    {
        private readonly ICizimKaynagi _kaynak;
        private readonly object _kilit = new object();
        private readonly Dictionary<string, OnbellekKaydi> _onbellek;

        /// <summary>Her dosya bittiğinde tetiklenir (paralel iş parçacığından gelir).</summary>
        public event Action<TaramaIlerleme> Ilerleme;

        public KlasorTarayici(ICizimKaynagi kaynak)
        {
            if (kaynak == null) throw new ArgumentNullException("kaynak");
            _kaynak = kaynak;
            _onbellek = new Dictionary<string, OnbellekKaydi>(StringComparer.OrdinalIgnoreCase);
        }

        public ICizimKaynagi Kaynak { get { return _kaynak; } }

        public int OnbellekBoyutu
        {
            get { lock (_kilit) return _onbellek.Count; }
        }

        public void OnbellekBosalt()
        {
            lock (_kilit) _onbellek.Clear();
        }

        /// <summary>Klasördeki çizim dosyalarını bulur (sıralı).</summary>
        public static List<string> DosyalariBul(string klasor, TaramaSecenekleri sec)
        {
            if (string.IsNullOrEmpty(klasor))
                throw new CizimOkumaHatasi(klasor, "klasor belirtilmedi");

            if (!Directory.Exists(klasor))
                throw new CizimOkumaHatasi(klasor, "klasor bulunamadi");

            string desen = string.IsNullOrEmpty(sec.Duzensizlik) ? "*.dwg" : sec.Duzensizlik;
            SearchOption derinlik = sec.AltKlasorler ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;

            string[] dosyalar;
            try
            {
                dosyalar = Directory.GetFiles(klasor, desen, derinlik);
            }
            catch (UnauthorizedAccessException)
            {
                throw new CizimOkumaHatasi(klasor, "klasore erisim izni yok");
            }
            catch (IOException ex)
            {
                throw new CizimOkumaHatasi(klasor, "klasor okunamadi", -1, ex.Message);
            }

            return dosyalar.OrderBy(d => d, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>Klasörü tarar.</summary>
        public TaramaSonucu Tara(string klasor, TaramaSecenekleri sec)
        {
            if (sec == null) sec = new TaramaSecenekleri();

            var sonuc = new TaramaSonucu();
            sonuc.Klasor = klasor;
            sonuc.Baslangic = DateTime.Now;

            var saat = Stopwatch.StartNew();

            List<string> dosyalar = DosyalariBul(klasor, sec);
            if (dosyalar.Count == 0)
            {
                saat.Stop();
                sonuc.Sure = saat.Elapsed;
                return sonuc;
            }

            var belgeler = new List<CizimBelgesi>(dosyalar.Count);
            var hatalar = new List<TaramaHatasi>();
            int tamamlanan = 0;
            int atlanan = 0;

            var paralel = new ParallelOptions();
            paralel.MaxDegreeOfParallelism = Math.Max(1, sec.EsZamanli);

            Parallel.ForEach(dosyalar, paralel, dosya =>
            {
                CizimBelgesi belge = null;
                TaramaHatasi hata = null;
                bool onbellekten = false;

                try
                {
                    belge = OkuOnbellekli(dosya, sec, out onbellekten);
                }
                catch (CizimOkumaHatasi ex)
                {
                    hata = new TaramaHatasi { Dosya = dosya, Mesaj = ex.Message, CikisKodu = ex.CikisKodu };
                }
                catch (Exception ex)
                {
                    hata = new TaramaHatasi
                    {
                        Dosya = dosya,
                        Mesaj = ex.GetType().Name + ": " + ex.Message,
                        CikisKodu = -1
                    };
                }

                lock (_kilit)
                {
                    if (belge != null) belgeler.Add(belge);
                    else if (hata != null) hatalar.Add(hata);
                    if (onbellekten) atlanan++;
                }

                int n = Interlocked.Increment(ref tamamlanan);
                Action<TaramaIlerleme> h = Ilerleme;
                if (h != null)
                {
                    try
                    {
                        h(new TaramaIlerleme
                        {
                            Tamamlanan = n,
                            Toplam = dosyalar.Count,
                            Dosya = dosya,
                            Basarili = hata == null
                        });
                    }
                    catch { }
                }
            });

            saat.Stop();

            belgeler.Sort((a, b) => string.Compare(a.Dosya, b.Dosya, StringComparison.OrdinalIgnoreCase));
            hatalar.Sort((a, b) => string.Compare(a.Dosya, b.Dosya, StringComparison.OrdinalIgnoreCase));

            sonuc.Belgeler.AddRange(belgeler);
            sonuc.Hatalar.AddRange(hatalar);
            sonuc.Atlanan = atlanan;
            sonuc.Sure = saat.Elapsed;
            return sonuc;
        }

        /// <summary>Dosyayı okur; değişmemişse önbellekten döner.</summary>
        public CizimBelgesi OkuOnbellekli(string dosya, TaramaSecenekleri sec)
        {
            bool atlandi;
            return OkuOnbellekli(dosya, sec, out atlandi);
        }

        private CizimBelgesi OkuOnbellekli(string dosya, TaramaSecenekleri sec, out bool onbellekten)
        {
            onbellekten = false;

            if (sec == null) sec = new TaramaSecenekleri();

            string anahtar = (dosya ?? "") + "|" + (sec.Detay ? "d" : "o") + "|" + sec.EnFazlaKayit;

            FileInfo fi;
            try { fi = new FileInfo(dosya); }
            catch { fi = null; }

            if (fi != null && fi.Exists)
            {
                lock (_kilit)
                {
                    OnbellekKaydi kayit;
                    if (_onbellek.TryGetValue(anahtar, out kayit) && kayit.Gecerli(fi))
                    {
                        onbellekten = true;
                        return kayit.Belge;
                    }
                }
            }

            CizimBelgesi belge;

            OdaKaynakOkuyucu oda = _kaynak as OdaKaynakOkuyucu;
            if (oda != null)
                belge = oda.Oku(dosya, sec.Detay, sec.EnFazlaKayit);
            else
                belge = _kaynak.Oku(dosya);

            if (fi != null && fi.Exists)
            {
                lock (_kilit)
                {
                    _onbellek[anahtar] = new OnbellekKaydi(fi.LastWriteTimeUtc, fi.Length, belge);
                }
            }

            return belge;
        }

        /// <summary>Önbellek kaydı: dosya değiştiyse geçersiz.</summary>
        private sealed class OnbellekKaydi
        {
            private readonly DateTime _zaman;
            private readonly long _boyut;

            public readonly CizimBelgesi Belge;

            public OnbellekKaydi(DateTime zaman, long boyut, CizimBelgesi belge)
            {
                _zaman = zaman;
                _boyut = boyut;
                Belge = belge;
            }

            public bool Gecerli(FileInfo fi)
            {
                return fi.LastWriteTimeUtc == _zaman && fi.Length == _boyut;
            }
        }
    }
}
