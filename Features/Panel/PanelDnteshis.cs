// Panel DN teşhis toplayıcı — SPRKL100 bloklarının CAP/DIC/BOY/YUK attribute dağılımını
// toplar, DIC(iç çap)→DN decode tablosu + sayım-tablo (NFPA13 LH) üretir. LejantOku içinden çağrılır.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.DatabaseServices;

namespace MetrajPanel.Features.Panel
{
    /// <summary>Per-DN sayım satırı (sayım-tablo için).</summary>
    public sealed class DnSayimSatir
    {
        public int N;            // segment sayısı
        public int YukDolu;      // YUK dolu segment
        public int YukMax;       // en büyük YUK
        public double YukSum;    // ΣYUK
        public double BoySum;    // ΣBOY (cm)
    }

    /// <summary>Sprinkler bloğu (SPRKL100) teşhis sonucu.</summary>
    public sealed class PanelDnteshisSonuc
    {
        public int SprklToplam;
        public int CapDolu, DicDolu, BoyDolu, YukDolu;
        public readonly Dictionary<string, int> CapDagilim = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, int> DicDagilim = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        // DN -> (DIC -> adet)
        public readonly Dictionary<string, Dictionary<string, int>> DnDicEslesme = new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
        public readonly List<double> BoyDegerler = new List<double>();
        // DN (int) -> sayım
        public readonly Dictionary<int, DnSayimSatir> DnSayim = new Dictionary<int, DnSayimSatir>();

        public double BoyMedyan
        {
            get
            {
                if (BoyDegerler.Count == 0) return 0;
                var s = BoyDegerler.OrderBy(x => x).ToList();
                int n = s.Count;
                return (n % 2 == 1) ? s[n / 2] : (s[n / 2 - 1] + s[n / 2]) / 2.0;
            }
        }
    }

    /// <summary>SPRKL100 attribute teşhisi — CAP/DIC/BOY/YUK topla, DIC→DN decode + sayım-tablo üret.</summary>
    public sealed class PanelDnteshis
    {
        private static readonly Regex DnIfadesi =
            new Regex(@"\bDN\s*[-:]?\s*(\d{2,3})\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // NFPA 13 hafif tehlike (LH) azami sprinkler sayısı / boru çapı (DN)
        private static readonly Dictionary<int, int> Nfpa13Lh = new Dictionary<int, int>
        {
            {25,2},{32,3},{40,5},{50,10},{65,30},{80,60},{100,100},{125,100},{150,100},{200,100}
        };

        private readonly PanelDnteshisSonuc _s = new PanelDnteshisSonuc();

        public PanelDnteshisSonuc Sonuc => _s;

        private static void Ekle(Dictionary<string, int> d, string k)
        {
            if (d.ContainsKey(k)) d[k]++; else d[k] = 1;
        }

        /// <summary>Blok SPRKL100 ise attribute'larını oku ve biriktir.</summary>
        public void Isle(BlockReference blok, Transaction tr)
        {
            ObjectId blokId = blok.IsDynamicBlock ? blok.DynamicBlockTableRecord : blok.BlockTableRecord;
            var kayit = tr.GetObject(blokId, OpenMode.ForRead, false) as BlockTableRecord;
            string blokAdi = kayit?.Name ?? "";
            if (!(blokAdi == "SPRKL100" || blokAdi.EndsWith("SPRKL100", StringComparison.OrdinalIgnoreCase)))
                return;

            _s.SprklToplam++;

            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (ObjectId aid in blok.AttributeCollection)
            {
                var attr = tr.GetObject(aid, OpenMode.ForRead, false) as AttributeReference;
                if (attr == null) continue;
                d[attr.Tag] = attr.TextString ?? "";
            }

            string cap = d.TryGetValue("CAP", out var c) ? c.Trim() : "";
            string dic = d.TryGetValue("DIC", out var di) ? di.Trim() : "";
            string boy = d.TryGetValue("BOY", out var b) ? b.Trim() : "";
            string yuk = d.TryGetValue("YUK", out var y) ? y.Trim() : "";

            string dnStr = CapDnbul(cap);
            int dnInt = DnIntBul(dnStr);
            if (cap.Length > 0) { _s.CapDolu++; Ekle(_s.CapDagilim, dnStr); }
            if (dic.Length > 0)
            {
                _s.DicDolu++; Ekle(_s.DicDagilim, dic);
                if (dnStr != null)
                {
                    if (!_s.DnDicEslesme.TryGetValue(dnStr, out var m))
                    { m = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); _s.DnDicEslesme[dnStr] = m; }
                    Ekle(m, dic);
                }
            }
            double bv = 0;
            if (boy.Length > 0 && double.TryParse(boy, NumberStyles.Any, CultureInfo.InvariantCulture, out bv))
            { _s.BoyDolu++; _s.BoyDegerler.Add(bv); }
            if (yuk.Length > 0) { _s.YukDolu++; }

            // sayım-tablo birikimi
            if (dnInt > 0)
            {
                if (!_s.DnSayim.TryGetValue(dnInt, out var sr))
                { sr = new DnSayimSatir(); _s.DnSayim[dnInt] = sr; }
                sr.N++;
                if (bv > 0) sr.BoySum += bv;
                if (yuk.Length > 0 && double.TryParse(yuk, NumberStyles.Any, CultureInfo.InvariantCulture, out var yv))
                {
                    sr.YukDolu++; sr.YukSum += yv;
                    if (yv > sr.YukMax) sr.YukMax = (int)Math.Round(yv);
                }
            }
        }

        private static string CapDnbul(string cap)
        {
            var m = DnIfadesi.Match(cap);
            if (m.Success) return "DN" + m.Groups[1].Value;
            if (cap.StartsWith("%%c", StringComparison.Ordinal)) return "Ø" + cap.Substring(3);
            return cap;
        }

        private static int DnIntBul(string dnStr)
        {
            if (string.IsNullOrEmpty(dnStr)) return 0;
            if (dnStr.StartsWith("DN", StringComparison.OrdinalIgnoreCase))
                return int.TryParse(dnStr.Substring(2), out var v) ? v : 0;
            return 0;
        }

        /// <summary>Kısa log satırları üret (LejantOku sonunda Log'a basılır).</summary>
        public IEnumerable<string> RaporSatirlari()
        {
            var satir = new List<string>();
            int toplam = _s.SprklToplam;
            if (toplam == 0) { satir.Add("SPRKL100 teşhis: blok bulunamadı."); return satir; }

            satir.Add("SPRKL100 teşhis: " + toplam + " blok");
            satir.Add("  Doluluk: CAP %" + Pct(_s.CapDolu, toplam)
                + " · DIC %" + Pct(_s.DicDolu, toplam)
                + " · BOY %" + Pct(_s.BoyDolu, toplam)
                + " · YUK %" + Pct(_s.YukDolu, toplam));
            int anaHat = toplam - _s.YukDolu;
            if (anaHat > 0)
                satir.Add("  Ana hat (YUK boş, sprinkler-yüksüz): " + anaHat + " blok — CAP+BOY ile metraja girer, sprinkler sayılmaz.");
            satir.Add("  CAP→DN: " + string.Join(", ", _s.CapDagilim.OrderByDescending(kv => kv.Value).Select(kv => kv.Key + "=" + kv.Value)));
            satir.Add("  DIC→DN decode:");
            foreach (var dn in _s.DnDicEslesme.OrderBy(kv => kv.Key))
            {
                var dicEn = dn.Value.OrderByDescending(kv => kv.Value).First().Key;
                satir.Add("    " + dn.Key + " → DIC " + dicEn + " mm (" + dn.Value.Count + " varyant)");
            }
            if (_s.BoyDegerler.Count > 0)
                satir.Add("  BOY: min " + _s.BoyDegerler.Min() + " / medyan " + _s.BoyMedyan + " / max " + _s.BoyDegerler.Max() + " cm");

            // SAYIM-TABLO (NFPA13 LH)
            satir.Add("  SAYIM-TABLO (NFPA13 LH):");
            satir.Add("    DN | seg | ΣBOY(m) | ΣYUK | maxYUK | limit | durum");
            double boyTot = 0, yukTot = 0;
            foreach (var kv in _s.DnSayim.OrderBy(k => k.Key))
            {
                int dn = kv.Key; var sr = kv.Value;
                boyTot += sr.BoySum; yukTot += sr.YukSum;
                string limit = Nfpa13Lh.TryGetValue(dn, out var lim) ? lim.ToString() : "-";
                string durum = "";
                if (Nfpa13Lh.TryGetValue(dn, out var lim2))
                    durum = sr.YukMax <= lim2 ? "OK" : "ASILDI(" + sr.YukMax + ">" + lim2 + ")";
                satir.Add("    DN" + dn + " | " + sr.N + " | " + (sr.BoySum / 100.0).ToString("0.0", CultureInfo.InvariantCulture)
                    + " | " + sr.YukSum.ToString("0", CultureInfo.InvariantCulture) + " | " + sr.YukMax + " | " + limit + " | " + durum);
            }
            satir.Add("    TOPLAM ΣYUK=" + yukTot.ToString("0", CultureInfo.InvariantCulture)
                + " · ΣBOY=" + (boyTot / 100.0).ToString("0.0", CultureInfo.InvariantCulture) + " m");
            return satir;
        }

        private static string Pct(int dolu, int toplam)
            => toplam == 0 ? "0" : (100.0 * dolu / toplam).ToString("0.##", CultureInfo.InvariantCulture);
    }
}