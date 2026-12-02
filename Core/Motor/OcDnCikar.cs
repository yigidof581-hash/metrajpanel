using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace MetrajPanel.Core.Motor
{
    /// <summary>
    /// Metinden DN (çap) çıkarma ve boruya yakınlıkla atama.
    /// AutoCAD/ezdxf bağımsız: sadece metin + koordinat alır.
    /// </summary>
    public static class OcDnCikar
    {
        // Sıra önemli: "DN65" önce, sonra "Ø50", en son "50 mm".
        private static readonly Regex[] _desenler =
        {
            new Regex(@"DN\s*[-_ ]?\s*(\d{1,4})", RegexOptions.IgnoreCase | RegexOptions.Compiled),
            new Regex(@"[Ø⌀Φφ]\s*(\d{1,4})", RegexOptions.Compiled),
            new Regex(@"(\d{1,4})\s*mm\b", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        };

        // İnç gösterimi: 2" / 2″ / 1 1/2"
        private static readonly Regex _incDesen = new Regex(@"(\d+(?:[.,]\d+)?)\s*[""″”]", RegexOptions.Compiled);

        // İnç → DN karşılığı (yaygın nominal çaplar)
        private static readonly Dictionary<double, int> _incDn = new Dictionary<double, int>
        {
            { 0.5, 15 }, { 0.75, 20 }, { 1.0, 25 }, { 1.25, 32 }, { 1.5, 40 }, { 2.0, 50 },
            { 2.5, 65 }, { 3.0, 80 }, { 4.0, 100 }, { 5.0, 125 }, { 6.0, 150 }, { 8.0, 200 },
        };

        private const int DN_ALT_SINIR = 6;
        private const int DN_UST_SINIR = 2000;

        /// <summary>
        /// Bir metinden DN çıkarır. Bulamazsa null (sessiz sıfır yok).
        /// </summary>
        public static int? MetindenDn(string metin)
        {
            if (string.IsNullOrEmpty(metin))
                return null;

            foreach (var desen in _desenler)
            {
                var eslesme = desen.Match(metin);
                if (eslesme.Success)
                {
                    if (int.TryParse(eslesme.Groups[1].Value, out int deger))
                    {
                        if (DN_ALT_SINIR <= deger && deger <= DN_UST_SINIR)
                            return deger;
                    }
                }
            }

            var inc = _incDesen.Match(metin);
            if (inc.Success)
            {
                string sayi = inc.Groups[1].Value.Replace(',', '.');
                if (double.TryParse(sayi, NumberStyles.Float, CultureInfo.InvariantCulture, out double deger))
                {
                    var yuvarla = Math.Round(deger, 2);
                    if (_incDn.TryGetValue(yuvarla, out int dn))
                        return dn;
                }
            }

            return null;
        }

        /// <summary>
        /// Bir noktanın a-b segmentine en kısa uzaklığı.
        /// </summary>
        public static double NoktaSegmentUzakligi(Point2D nokta, Point2D a, Point2D b)
        {
            double dx = b.X - a.X;
            double dy = b.Y - a.Y;

            if (dx == 0.0 && dy == 0.0)
                return Math.Sqrt((nokta.X - a.X) * (nokta.X - a.X) + (nokta.Y - a.Y) * (nokta.Y - a.Y));

            double t = ((nokta.X - a.X) * dx + (nokta.Y - a.Y) * dy) / (dx * dx + dy * dy);
            t = Math.Max(0.0, Math.Min(1.0, t));

            double yakinX = a.X + t * dx;
            double yakinY = a.Y + t * dy;

            return Math.Sqrt((nokta.X - yakinX) * (nokta.X - yakinX) + (nokta.Y - yakinY) * (nokta.Y - yakinY));
        }

        /// <summary>
        /// DN'si boş borulara, en yakın metindeki çapı atar.
        /// Dönen tuple: (güncellenmiş boru listesi, kaç boruya DN atandığı).
        /// Tolerans dışında kalan boruya dokunulmaz — DN'siz kalır, uydurulmaz.
        /// </summary>
        public static (List<BoruPoco> Borular, int AtananSayisi) DnAta(
            List<BoruPoco> borular,
            List<(Point2D Konum, string Metin)> metinler,
            double toleransM = 2.0)
        {
            if (metinler == null || metinler.Count == 0)
                return (borular, 0);

            // Metinleri bir kez ayrıştır: (konum, dn)
            var adaylar = new List<(Point2D Konum, int Dn)>();
            foreach (var (konum, metin) in metinler)
            {
                var dn = MetindenDn(metin);
                if (dn.HasValue)
                    adaylar.Add((konum, dn.Value));
            }

            if (adaylar.Count == 0)
                return (borular, 0);

            var sonuc = new List<BoruPoco>(borular.Count);
            int atanan = 0;

            foreach (var boru in borular)
            {
                if (boru.Dn.HasValue)
                {
                    sonuc.Add(boru);
                    continue;
                }

                int? enIyiDn = null;
                double enKisa = toleransM;

                foreach (var (konum, dn) in adaylar)
                {
                    double uzaklik = NoktaSegmentUzakligi(konum, boru.Baslangic, boru.Bitis);
                    if (uzaklik < enKisa)
                    {
                        enKisa = uzaklik;
                        enIyiDn = dn;
                    }
                }

                if (enIyiDn.HasValue)
                {
                    // BoruPoco sealed class olduğu için yeni instance oluşturuyoruz
                    sonuc.Add(new BoruPoco
                    {
                        Handle = boru.Handle,
                        Layer = boru.Layer,
                        Baslangic = boru.Baslangic,
                        Bitis = boru.Bitis,
                        UzunlukM = boru.UzunlukM,
                        Dn = enIyiDn.Value
                    });
                    atanan++;
                }
                else
                {
                    sonuc.Add(boru);
                }
            }

            return (sonuc, atanan);
        }
    }
}