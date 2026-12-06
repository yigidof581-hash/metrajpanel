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

        // B.M.K (boru merkez kotu): "B.M.K:2450", "BMK 2450", "B.M.K. = 2450"
        private static readonly Regex _bmkDesen = new Regex(
            @"B\s*\.?\s*M\s*\.?\s*K\s*[:\-=]?\s*(\d+(?:[.,]\d+)?)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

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
        /// Bir metinden B.M.K (boru merkez kotu) değerini çıkarır; bulamazsa null.
        /// Değer, yazıldığı gibi (virgül noktaya çevrilerek) döner.
        /// </summary>
        public static string MetindenBmk(string metin)
        {
            if (string.IsNullOrEmpty(metin))
                return null;

            var m = _bmkDesen.Match(metin);
            if (!m.Success)
                return null;

            return m.Groups[1].Value.Replace(',', '.');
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
            List<MetinPoco> metinler,
            double toleransM = 2.0)
        {
            if (metinler == null || metinler.Count == 0)
                return (borular, 0);

            // Metinleri bir kez ayrıştır: (konum, dn)
            var adaylar = new List<(Point2D Konum, int Dn)>();
            foreach (var m in metinler)
            {
                var dn = MetindenDn(m.Metin);
                if (dn.HasValue)
                    adaylar.Add((m.Konum, dn.Value));
            }

            if (adaylar.Count == 0)
                return (borular, 0);

            var sonuc = new List<BoruPoco>(borular.Count);

            // Boruları özgün nesneye (Handle) göre grupla: bir polyline'ın
            // tüm segmentleri tek hat sayılır. Böylece etiket, hat boyunca
            // doğru yere düşer ve komşu boruya kaptırılmaz.
            var gruplar = new Dictionary<string, List<int>>();
            for (int i = 0; i < borular.Count; i++)
            {
                sonuc.Add(borular[i]);
                if (borular[i].Dn.HasValue) continue;

                string h = borular[i].Handle ?? "";
                if (!gruplar.TryGetValue(h, out var liste))
                {
                    liste = new List<int>();
                    gruplar[h] = liste;
                }
                liste.Add(i);
            }

            if (gruplar.Count == 0)
                return (borular, 0);

            // Her hattın toplam uzunluğu (çizim birimi).
            var hatUzunluk = new Dictionary<string, double>();
            foreach (var kv in gruplar)
            {
                double toplam = 0.0;
                foreach (int idx in kv.Value)
                    toplam += Mesafe(borular[idx].Baslangic, borular[idx].Bitis);
                hatUzunluk[kv.Key] = toplam;
            }

            // HER ETİKETİ EN YAKIN HATTA ATA: kullanıcı isteği — "boruya yakın
            // olan yazı" geçerli. Bir yazı iki boruya birden yazılmaz.
            var etiketler = new Dictionary<string, List<(double S, int Dn)>>();
            foreach (var (konum, dn) in adaylar)
            {
                string enIyiHandle = null;
                double enIyiMesafe = toleransM;
                double enIyiS = 0.0;

                foreach (var kv in gruplar)
                {
                    if (hatUzunluk[kv.Key] <= 1e-9) continue;

                    double birikim = 0.0;
                    foreach (int idx in kv.Value)
                    {
                        var b = borular[idx];
                        double segLen = Mesafe(b.Baslangic, b.Bitis);
                        if (segLen <= 1e-9) { birikim += segLen; continue; }

                        var (mesafe, t) = NoktaSegmentKonumu(konum, b.Baslangic, b.Bitis);
                        if (mesafe < enIyiMesafe)
                        {
                            enIyiMesafe = mesafe;
                            enIyiHandle = kv.Key;
                            enIyiS = birikim + t * segLen;
                        }
                        birikim += segLen;
                    }
                }

                if (enIyiHandle != null)
                {
                    if (!etiketler.TryGetValue(enIyiHandle, out var l))
                    {
                        l = new List<(double, int)>();
                        etiketler[enIyiHandle] = l;
                    }
                    l.Add((enIyiS, dn));
                }
            }

            int atanan = 0;

            foreach (var kv in etiketler)
            {
                // Etiketleri hat boyunca sırala (0 = baş, toplam = son).
                var bantlar = kv.Value;
                bantlar.Sort((x, y) => x.S.CompareTo(y.S));

                var tek = new List<(double S, int Dn)>();
                foreach (var e in bantlar)
                {
                    if (tek.Count > 0 && Math.Abs(tek[tek.Count - 1].S - e.S) < 1e-6)
                        continue;
                    tek.Add(e);
                }

                // Bölge sınırları: ardışık etiketlerin tam ortası.
                // Çap artabilir de azalabilir de; sıra neyse o uygulanır.
                var sinirlar = new List<double>();
                for (int i = 0; i + 1 < tek.Count; i++)
                    sinirlar.Add((tek[i].S + tek[i + 1].S) / 2.0);

                int parca = 0;
                double birikim = 0.0;
                foreach (int idx in gruplar[kv.Key])
                {
                    var b = borular[idx];
                    double segLen = Mesafe(b.Baslangic, b.Bitis);
                    double bas = birikim;
                    double bit = birikim + segLen;
                    birikim = bit;

                    if (segLen <= 1e-9) continue;

                    // Segmenti, içine düşen bölge sınırlarından dilimle.
                    var kesme = new List<double> { bas };
                    foreach (double s in sinirlar)
                        if (s > bas + 1e-9 && s < bit - 1e-9)
                            kesme.Add(s);
                    kesme.Add(bit);
                    kesme.Sort();

                    for (int k = 0; k + 1 < kesme.Count; k++)
                    {
                        double a0 = kesme[k];
                        double a1 = kesme[k + 1];
                        if (a1 - a0 <= 1e-9) continue;

                        int dnSec = EnYakinDn(tek, (a0 + a1) / 2.0);

                        double t0 = (a0 - bas) / segLen;
                        double t1 = (a1 - bas) / segLen;

                        parca++;
                        sonuc[idx] = new BoruPoco
                        {
                            Handle = b.Handle + "-dn" + parca.ToString(CultureInfo.InvariantCulture),
                            Layer = b.Layer,
                            Baslangic = NoktaKonumu(b.Baslangic, b.Bitis, t0),
                            Bitis = NoktaKonumu(b.Baslangic, b.Bitis, t1),
                            UzunlukM = b.UzunlukM * (t1 - t0),
                            Dn = dnSec,
                            Bmk = b.Bmk
                        };
                        atanan++;
                    }
                }
            }

            return (sonuc, atanan);
        }

        /// <summary>Konum (s) en yakın olan etiketin DN'sini döndürür.</summary>
        private static int EnYakinDn(List<(double S, int Dn)> tek, double s)
        {
            int dn = tek[0].Dn;
            double en = Math.Abs(tek[0].S - s);
            for (int i = 1; i < tek.Count; i++)
            {
                double d = Math.Abs(tek[i].S - s);
                if (d < en) { en = d; dn = tek[i].Dn; }
            }
            return dn;
        }

        /// <summary>İki nokta arası düz mesafe (çizim birimi).</summary>
        private static double Mesafe(Point2D a, Point2D b)
        {
            double dx = b.X - a.X;
            double dy = b.Y - a.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>
        /// Noktanın segment üzerindeki izdüşüm parametresi (0..1) ve en kısa uzaklık.
        /// </summary>
        public static (double Uzaklik, double T) NoktaSegmentKonumu(Point2D nokta, Point2D a, Point2D b)
        {
            double dx = b.X - a.X;
            double dy = b.Y - a.Y;

            if (dx == 0.0 && dy == 0.0)
            {
                double d0 = Math.Sqrt((nokta.X - a.X) * (nokta.X - a.X) + (nokta.Y - a.Y) * (nokta.Y - a.Y));
                return (d0, 0.0);
            }

            double t = ((nokta.X - a.X) * dx + (nokta.Y - a.Y) * dy) / (dx * dx + dy * dy);
            t = Math.Max(0.0, Math.Min(1.0, t));

            double yakinX = a.X + t * dx;
            double yakinY = a.Y + t * dy;
            double d = Math.Sqrt((nokta.X - yakinX) * (nokta.X - yakinX) + (nokta.Y - yakinY) * (nokta.Y - yakinY));
            return (d, t);
        }

        private static Point2D NoktaKonumu(Point2D a, Point2D b, double t)
        {
            return new Point2D(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
        }

        /// <summary>
        /// B.M.K'si boş borulara, en yakın "B.M.K:xxxx" metnindeki kotu atar.
        /// Dönen tuple: (güncellenmiş boru listesi, kaç boruya kot atandığı).
        /// </summary>
        public static (List<BoruPoco> Borular, int AtananSayisi) BmkAta(
            List<BoruPoco> borular,
            List<MetinPoco> metinler,
            double toleransM = 2.0)
        {
            if (metinler == null || metinler.Count == 0)
                return (borular, 0);

            var adaylar = new List<(Point2D Konum, string Bmk)>();
            foreach (var m in metinler)
            {
                var bmk = MetindenBmk(m.Metin);
                if (!string.IsNullOrEmpty(bmk))
                    adaylar.Add((m.Konum, bmk));
            }

            if (adaylar.Count == 0)
                return (borular, 0);

            var sonuc = new List<BoruPoco>(borular.Count);
            int atanan = 0;

            foreach (var boru in borular)
            {
                if (!string.IsNullOrEmpty(boru.Bmk))
                {
                    sonuc.Add(boru);
                    continue;
                }

                string enIyiBmk = null;
                double enKisa = toleransM;

                foreach (var (konum, bmk) in adaylar)
                {
                    double uzaklik = NoktaSegmentUzakligi(konum, boru.Baslangic, boru.Bitis);
                    if (uzaklik < enKisa)
                    {
                        enKisa = uzaklik;
                        enIyiBmk = bmk;
                    }
                }

                if (!string.IsNullOrEmpty(enIyiBmk))
                {
                    sonuc.Add(new BoruPoco
                    {
                        Handle = boru.Handle,
                        Layer = boru.Layer,
                        Baslangic = boru.Baslangic,
                        Bitis = boru.Bitis,
                        UzunlukM = boru.UzunlukM,
                        Dn = boru.Dn,
                        Bmk = enIyiBmk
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