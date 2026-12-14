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
        /// <summary>Son DnAta çağrısının atama dökümü (teşhis butonu için).</summary>
        public static List<string> SonAtamaTeshisi { get; private set; } = new List<string>();

        // Sıra önemli: "DN65" önce, sonra "Ø50", en son "50 mm".
        private static readonly Regex[] _desenler =
        {
            new Regex(@"DN\s*[-_ ]?\s*(\d{1,4})", RegexOptions.IgnoreCase | RegexOptions.Compiled),
            new Regex(@"[Ø⌀Φφ]\s*(\d{1,4})", RegexOptions.Compiled),
            new Regex(@"(\d{1,4})\s*mm\b", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        };

        // İnç işareti: " ” ″ veya iki kesme ('' — AutoCAD'de en yaygın) ya da tek kesme,
        // ayrıca "inch / inç / parmak" son eki.
        private const string IncIsaret = @"(?:[""″”]|'{1,2}|\s*(?:inch|inç|parmak)\b)";

        // İnç gösterimi: önce karışık kesir (1 1/2", 1-1/2", 1 1/2''), sonra basit kesir (3/4"),
        // en son tam sayı (2"). İşaretsiz "1 1/4" için ayrı kural var.
        private static readonly Regex _incKarisik = new Regex(
            @"(\d+)\s*(?:[-\u2013]\s*|\s+)(\d+)\s*/\s*(\d+)\s*" + IncIsaret, RegexOptions.Compiled);
        private static readonly Regex _incKesir = new Regex(
            @"(\d+)\s*/\s*(\d+)\s*" + IncIsaret, RegexOptions.Compiled);
        private static readonly Regex _incTam = new Regex(
            @"(\d+(?:[.,]\d+)?)\s*" + IncIsaret, RegexOptions.Compiled);

        // Metnin TAMAMI "1 1/4" gibi karma kesirse inç kabul et (boru etiketlerinde yaygın).
        private static readonly Regex _incIsaretsiz = new Regex(
            @"^\s*(\d{1,2})\s+(\d{1,2})\s*/\s*(\d{1,2})\s*$", RegexOptions.Compiled);

        // Tek karakter kesirler (1¼", ½") → normalleştirilir.
        private static readonly Dictionary<char, string> _kesirKarakter = new Dictionary<char, string>
        {
            { '\u00BC', "1/4" }, { '\u00BD', "1/2" }, { '\u00BE', "3/4" },
            { '\u215B', "1/8" }, { '\u215C', "3/8" }, { '\u215D', "5/8" }, { '\u215E', "7/8" },
            { '\u2153', "1/3" }, { '\u2154', "2/3" },
        };

        // B.M.K (boru merkez kotu): "B.M.K:2450", "BMK 2450", "B.M.K. = 2450"
        private static readonly Regex _bmkDesen = new Regex(
            @"B\s*\.?\s*M\s*\.?\s*K\s*[:\-=]?\s*(\d+(?:[.,]\d+)?)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // İnç → DN karşılığı (yaygın nominal çaplar)
        private static readonly Dictionary<double, int> _incDn = new Dictionary<double, int>
        {
            { 0.375, 10 }, { 0.5, 15 }, { 0.625, 18 }, { 0.75, 20 }, { 0.875, 22 },
            { 1.0, 25 }, { 1.125, 28 }, { 1.25, 32 }, { 1.375, 35 }, { 1.5, 40 }, { 1.75, 45 },
            { 2.0, 50 }, { 2.5, 65 }, { 3.0, 80 }, { 3.5, 90 }, { 4.0, 100 },
            { 5.0, 125 }, { 6.0, 150 }, { 8.0, 200 }, { 10.0, 250 }, { 12.0, 300 },
        };

        // Yalın çap yazısı: "110", "PVC-110", "ATIKSU_160" → yalnız nominal DN listesindekiler kabul.
        private static readonly Regex _yalinSayi = new Regex(
            @"(?:^|[-\u2013_ ])(\d{2,4})\s*$", RegexOptions.Compiled);

        // "160'lık", "50 lik" gibi yazılar → yalnız nominal DN listesindekiler kabul.
        private static readonly Regex _likDesen = new Regex(
            @"(\d{2,4})\s*['\u2019`]?\s*l[\u0131i]k\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly HashSet<int> _nominalDn = new HashSet<int>
        {
            6, 8, 10, 15, 18, 20, 22, 25, 28, 32, 35, 40, 45, 50, 65, 80, 90,
            100, 110, 125, 150, 160, 200, 250, 300, 350, 400
        };

        private const int DN_ALT_SINIR = 6;
        private const int DN_UST_SINIR = 2000;

        /// <summary>
        /// Bir metinden DN çıkarır. Bulamazsa null (sessiz sıfır yok).
        /// Sıra: DN/Ø/mm → inç (kesir dahil) → yalın nominal çap.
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

            if (InctenDn(metin, out int dnInc)) return dnInc;

            var lik = _likDesen.Match(metin);
            if (lik.Success && int.TryParse(lik.Groups[1].Value, out int dnLik)
                && _nominalDn.Contains(dnLik))
                return dnLik;

            if (YalinCapDn(metin, out int dnYalin)) return dnYalin;

            return null;
        }

        /// <summary>
        /// İnç yazısını DN'e çevirir: "1 1/2\"" → 40, "1 1/4\"" → 32, "3/4\"" → 20, "2\"" → 50.
        /// Karışık kesir, tek başına "4\"" diye okunmasın diye kesir kalıpları önce denenir.
        /// </summary>
        private static bool InctenDn(string metin, out int dn)
        {
            dn = 0;

            // Tek karakter kesirleri normalleştir: "1¼\"" → "1 1/4\"", "½\"" → "1/2\"".
            metin = KesirleriNormallestir(metin);

            var k = _incKarisik.Match(metin);
            if (k.Success
                && double.TryParse(k.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out double tam)
                && double.TryParse(k.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out double pay)
                && double.TryParse(k.Groups[3].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out double payda)
                && payda > 0)
            {
                return IncDnBul(tam + pay / payda, out dn);
            }

            // İşaretsiz karma kesir: metnin tamamı "1 1/4" ise inç kabul et.
            var s = _incIsaretsiz.Match(metin);
            if (s.Success
                && double.TryParse(s.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out double sTam)
                && double.TryParse(s.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out double sPay)
                && double.TryParse(s.Groups[3].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out double sPayda)
                && sPayda > 0)
            {
                return IncDnBul(sTam + sPay / sPayda, out dn);
            }

            var f = _incKesir.Match(metin);
            if (f.Success
                && double.TryParse(f.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out double fpay)
                && double.TryParse(f.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out double fpayda)
                && fpayda > 0)
            {
                // Önce düz bölme: "3/4" -> 0.75, "1/2" -> 0.5.
                if (IncDnBul(fpay / fpayda, out dn))
                    return true;

                // Boşluksuz karışık kesir: AutoCAD'de sık geçen "11/2"" (=1 1/2"), "11/4"" (=1 1/4"),
                // "21/2"" (=2 1/2"). Pay iki haneli, payda tek haneli ise ilk hane tam sayıdır:
                // "11/2" -> 1 + 1/2 = 1.5 -> DN40; "11/4" -> 1 + 1/4 = 1.25 -> DN32.
                // Bölme yorumu nominal DN üretmediyse (5.5"/2.75" gibi) karışık kesir olarak dene.
                if (fpay >= 10 && fpayda < 10)
                {
                    double tamSayi = Math.Floor(fpay / 10.0);
                    double kesirPay = fpay - tamSayi * 10.0;
                    if (IncDnBul(tamSayi + kesirPay / fpayda, out dn))
                        return true;
                }
                return false;
            }

            var t = _incTam.Match(metin);
            if (t.Success
                && double.TryParse(t.Groups[1].Value.Replace(',', '.'), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out double deger))
            {
                return IncDnBul(deger, out dn);
            }

            return false;
        }

        private static string KesirleriNormallestir(string metin)
        {
            if (string.IsNullOrEmpty(metin)) return metin;
            string s = metin;
            foreach (var kv in _kesirKarakter)
            {
                if (s.IndexOf(kv.Key) >= 0)
                    s = s.Replace(kv.Key.ToString(), " " + kv.Value);
            }
            return s;
        }

        private static bool IncDnBul(double inc, out int dn)
        {
            dn = 0;
            double yuvarla = Math.Round(inc, 3);
            if (_incDn.TryGetValue(yuvarla, out dn))
                return true;

            // Küçük yuvarlama farkları (1,2499 gibi) için ±0,02 tolerans.
            foreach (var kv in _incDn)
            {
                if (Math.Abs(kv.Key - yuvarla) <= 0.02)
                {
                    dn = kv.Value;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// "110", "PVC-110", "ATIKSU_160" gibi yazılardan çap okur; yalnız nominal DN listesi geçerli.
        /// (Kot, ölçü, yıl gibi sayılar DN sanılmaz.)
        /// </summary>
        private static bool YalinCapDn(string metin, out int dn)
        {
            dn = 0;
            var m = _yalinSayi.Match(metin.Trim());
            if (!m.Success) return false;
            return int.TryParse(m.Groups[1].Value, out dn) && _nominalDn.Contains(dn);
        }

        /// <summary>
        /// Çap yazısına benzeyen ama okunamayan metinleri döndürür (en fazla <paramref name="enFazla"/> tekil).
        /// "1''" / "1 1/4''" gibi tanınmayan inç yazıları sessizce kaybolmasın diye kullanılır.
        /// </summary>
        public static List<string> SupheliMetinler(IEnumerable<MetinPoco> metinler, int enFazla = 10)
        {
            var sonuc = new List<string>();
            if (metinler == null || enFazla <= 0) return sonuc;

            foreach (var m in metinler)
            {
                if (m == null || string.IsNullOrWhiteSpace(m.Metin)) continue;

                string t = m.Metin.Trim();
                if (MetindenDn(t).HasValue) continue;

                // Tarih (12/09/2026) ölçü sanılmasın.
                if (Regex.IsMatch(t, @"^\d{1,2}[/.]\d{1,2}[/.]\d{2,4}$")) continue;

                bool olcuGibi = Regex.IsMatch(t, @"\d") &&
                                Regex.IsMatch(t, @"[""″”']|[¼½¾⅛⅜⅝⅞]|\d+\s*/\s*\d+|\bmm\b|DN|Ø|parmak|inch|inç",
                                    RegexOptions.IgnoreCase);
                if (!olcuGibi) continue;

                if (!sonuc.Contains(t)) sonuc.Add(t);
                if (sonuc.Count >= enFazla) break;
            }

            return sonuc;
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
        /// <paramref name="mevcutDnEzersiz"/> true ise katmandan gelen DN de yazıyla değiştirilir
        /// (yazı, çizimi çizenin niyetidir; katman adı yalnızca yedek bilgidir).
        /// Dönen tuple: (güncellenmiş boru listesi, kaç boruya DN atandığı).
        /// Tolerans dışında kalan boruya dokunulmaz — DN'siz kalır, uydurulmaz.
        /// </summary>
        public static (List<BoruPoco> Borular, int AtananSayisi) DnAta(
            List<BoruPoco> borular,
            List<MetinPoco> metinler,
            double toleransM = 2.0,
            bool mevcutDnEzersiz = false)
        {
            if (metinler == null || metinler.Count == 0)
                return (borular, 0);

            // Metinleri bir kez ayrıştır: (konum, dn, ham metin)
            var adaylar = new List<(Point2D Konum, int Dn, string Metin)>();
            SonAtamaTeshisi = new List<string>();
            foreach (var m in metinler)
            {
                var dn = MetindenDn(m.Metin);
                if (dn.HasValue)
                    adaylar.Add((m.Konum, dn.Value, m.Metin));
            }

            if (adaylar.Count == 0)
            {
                SonAtamaTeshisi.Add("DN yazisi bulunamadi: ayrıştırılan 0 / toplam yazı " + metinler.Count);
                return (borular, 0);
            }

            var sonuc = new List<BoruPoco>(borular.Count);

            // Boruları özgün nesneye (Handle) göre grupla: bir polyline'ın
            // tüm segmentleri tek hat sayılır. Böylece etiket, hat boyunca
            // doğru yere düşer ve komşu boruya kaptırılmaz.
            var gruplar = new Dictionary<string, List<int>>();
            for (int i = 0; i < borular.Count; i++)
            {
                sonuc.Add(borular[i]);
                if (borular[i].Dn.HasValue && !mevcutDnEzersiz) continue;

                string h = borular[i].Handle ?? "";
                if (!gruplar.TryGetValue(h, out var liste))
                {
                    liste = new List<int>();
                    gruplar[h] = liste;
                }
                liste.Add(i);
            }

            if (gruplar.Count == 0)
            {
                SonAtamaTeshisi.Add("Atanacak boru hatti yok (DN yazisi var, boru yok).");
                return (borular, 0);
            }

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
            foreach (var (konum, dn, hamMetin) in adaylar)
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
                    SonAtamaTeshisi.Add("\"" + hamMetin + "\" -> DN" + dn + " | hat " + enIyiHandle
                                        + " | mesafe " + enIyiMesafe.ToString("0.##", CultureInfo.InvariantCulture));
                }
                else
                {
                    SonAtamaTeshisi.Add("\"" + hamMetin + "\" -> DN" + dn + " | ATANMADI (yakinda boru bulunamadi)");
                }
            }

            int atanan = 0;

            // Segment birden çok dilime bölünürse ilk dilim yerinde kalır,
            // kalanlar burada biriktirilir (üst üste yazıp parça kaybetmemek için).
            var ekler = new Dictionary<int, List<BoruPoco>>();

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
                        var yeni = new BoruPoco
                        {
                            Handle = b.Handle + "-dn" + parca.ToString(CultureInfo.InvariantCulture),
                            Layer = b.Layer,
                            Baslangic = NoktaKonumu(b.Baslangic, b.Bitis, t0),
                            Bitis = NoktaKonumu(b.Baslangic, b.Bitis, t1),
                            UzunlukM = b.UzunlukM * (t1 - t0),
                            UzunlukHam = b.UzunlukHam * (t1 - t0),
                            Dn = dnSec,
                            Bmk = b.Bmk
                        };
                        if (parca == 1)
                        {
                            sonuc[idx] = yeni;
                        }
                        else
                        {
                            if (!ekler.TryGetValue(idx, out var ek))
                            {
                                ek = new List<BoruPoco>();
                                ekler[idx] = ek;
                            }
                            ek.Add(yeni);
                        }
                        atanan++;
                    }
                }
            }

            if (ekler.Count == 0)
                return (sonuc, atanan);

            // Dilimleri özgün sıraya göre birleştir.
            var birlesik = new List<BoruPoco>(sonuc.Count + ekler.Count);
            for (int i = 0; i < sonuc.Count; i++)
            {
                birlesik.Add(sonuc[i]);
                if (ekler.TryGetValue(i, out var ek))
                    birlesik.AddRange(ek);
            }

            return (birlesik, atanan);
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
                        UzunlukHam = boru.UzunlukHam,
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