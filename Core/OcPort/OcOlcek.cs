// ocERP portu: modules/takeoff/scale_detect.py (govde degistirilmedi)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Tier-1 cizim olcegi tespiti: zaten cikarilmis PDF metin katmanindan.
// Hicbir network/AI/DB/PDF okuma yok; saf string -> aday fonksiyonu.
// Kagit olcegi 1:N demek: 1 kagit birimi = N gercek birim.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Detekte edilmis bir cizim olcegi adayi.</summary>
    public sealed class ScaleCandidate
    {
        public int Ratio { get; set; }        // 1:N icin N
        public string Label { get; set; } = string.Empty;
        public double Confidence { get; set; }
        public int Page { get; set; }
        public string Evidence { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty; // "ratio" | "imperial"
        public Dictionary<string, object> Detail { get; set; } = new Dictionary<string, object>();
    }

    /// <summary>Bir sayfanin metni (detect_best_scale girdisi).</summary>
    public sealed class ScalePage
    {
        public int Page { get; set; }
        public string Text { get; set; } = string.Empty;
    }

    /// <summary>Cizim olcegi tespiti.</summary>
    public static class OcOlcek
    {
        private const int InchesPerFoot = 12;
        private const int MinRatio = 1;
        private const int MaxRatio = 10000;
        private const int ScaleKeywordWindow = 24;
        private const double ConfScaleKeyword = 0.95;
        private const double ConfImperial = 0.9;
        private const double ConfBareRatio = 0.7;

        private static readonly HashSet<string> ScaleWords = new HashSet<string>(StringComparer.Ordinal)
        {
            "scale","scaled","sc","scl","ech","echelle","échelle","escala",
            "massstab","maßstab","mst","masstab","schaal","skala","масштаб",
        };

        // Ratio token: "1:100", "1 : 50", "1:1 000".
        private static readonly Regex RatioRe = new Regex(
            "(?<![\\d.])(\\d{1,3})\\s*[:\\uFF1A]\\s*(\\d{1,3}(?:[ \\u00A0]\\d{3})*|\\d{1,6})(?![\\d.])",
            RegexOptions.Compiled);

        // Imperial: 1/4" = 1'-0"  3/8" = 1'-0"  1" = 20'
        private static readonly Regex ImperialRe = new Regex(
            "(?<![\\d.])(?<lmeas>\\d+(?:\\s+\\d+)?(?:\\s*/\\s*\\d+)?)\\s*" +
            "(?<lunit>\"|''|\\u2033|in\\b|inch\\b|inches\\b)\\s*=\\s*" +
            "(?:(?<rf>\\d+(?:\\.\\d+)?)\\s*(?:'|ft\\b|foot\\b|feet\\b|\\u2032))?" +
            "(?:\\s*[-\\u2013]?\\s*(?<ri>\\d+(?:\\.\\d+)?)\\s*(?:\"|''|\\u2033)?)?",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>Bir sayfanin metnindeki tum olcek adaylarini bulur (sirali degil).</summary>
        public static List<ScaleCandidate> DetectScalesInText(string text, int page = 1)
        {
            if (string.IsNullOrEmpty(text)) return new List<ScaleCandidate>();
            var candidates = new List<ScaleCandidate>();
            candidates.AddRange(ScanRatios(text, page));
            candidates.AddRange(ScanImperial(text, page));
            return Dedupe(candidates);
        }

        /// <summary>Adaylari en iyi- basta siralar.</summary>
        public static List<ScaleCandidate> RankCandidates(List<ScaleCandidate> candidates)
        {
            var deduped = Dedupe(candidates);
            deduped.Sort((a, b) =>
            {
                var c = b.Confidence.CompareTo(a.Confidence);
                if (c != 0) return c;
                c = a.Page.CompareTo(b.Page);
                if (c != 0) return c;
                return a.Ratio.CompareTo(b.Ratio);
            });
            return deduped;
        }

        /// <summary>Belgenin sayfa metinlerini tarar; (en iyi, tum siral liste) dondurur.</summary>
        public static (ScaleCandidate best, List<ScaleCandidate> all) DetectBestScale(IEnumerable<ScalePage> pages)
        {
            var found = new List<ScaleCandidate>();
            if (pages != null)
            {
                int idx = 0;
                foreach (var page in pages)
                {
                    if (page == null) { idx++; continue; }
                    var pageNo = page.Page != 0 ? page.Page : idx + 1;
                    if (!string.IsNullOrEmpty(page.Text))
                        found.AddRange(DetectScalesInText(page.Text, pageNo));
                    idx++;
                }
            }
            var ranked = RankCandidates(found);
            var best = ranked.Count > 0 ? ranked[0] : null;
            return (best, ranked);
        }

        // ── Yardimcilar ──────────────────────────────────────────────────
        private static List<ScaleCandidate> ScanRatios(string text, int page)
        {
            var outp = new List<ScaleCandidate>();
            foreach (Match m in RatioRe.Matches(text))
            {
                if (!TryNormalizeGroup(m.Groups[1].Value, out var left)) continue;
                if (!TryNormalizeGroup(m.Groups[2].Value, out var right)) continue;
                if (left != 1) continue;              // antecedent birlik olmali (1:N)
                if (!IsPlausible(right)) continue;

                var word = WordBefore(text, m.Index);
                var nearKeyword = ScaleWords.Contains(word);
                if (!nearKeyword)
                {
                    var start = Math.Max(0, m.Index - ScaleKeywordWindow);
                    var window = text.Substring(start, m.Index - start).ToLowerInvariant();
                    nearKeyword = window.Contains("scale") || window.Contains("échelle") ||
                                  window.Contains("echelle") || window.Contains("massstab") ||
                                  window.Contains("escala");
                }
                var confidence = nearKeyword ? ConfScaleKeyword : ConfBareRatio;
                outp.Add(new ScaleCandidate
                {
                    Ratio = right,
                    Label = "1:" + right,
                    Confidence = confidence,
                    Page = page,
                    Evidence = m.Value.Trim(),
                    Source = "ratio",
                    Detail = new Dictionary<string, object> { ["near_keyword"] = nearKeyword, ["antecedent"] = left }
                });
            }
            return outp;
        }

        private static List<ScaleCandidate> ScanImperial(string text, int page)
        {
            var outp = new List<ScaleCandidate>();
            foreach (Match m in ImperialRe.Matches(text))
            {
                var rf = m.Groups["rf"].Success ? m.Groups["rf"].Value : null;
                var ri = m.Groups["ri"].Success ? m.Groups["ri"].Value : null;
                if (rf == null && ri == null) continue;

                ParseLeftInches(m.Groups["lmeas"].Value, out var lw, out var ln, out var ld);
                if (lw == 0 && ln == null) continue;
                if (ln != null && ld == null) continue;   // "1/" paydayasiz

                double feet = rf != null && double.TryParse(rf, out var f) ? f : 0.0;
                double inches = ri != null && double.TryParse(ri, out var ii) ? ii : 0.0;

                var ratioF = ImperialRatio(lw, ln, ld, feet, inches);
                if (ratioF == null) continue;
                var ratio = (int)Math.Round(ratioF.Value);
                if (!IsPlausible(ratio)) continue;

                string leftLabel;
                if (ln != null && ld != null)
                    leftLabel = lw != 0 ? lw + " " + ln + "/" + ld : ln + "/" + ld;
                else
                    leftLabel = lw.ToString();

                var rightLabel = string.Empty;
                if (rf != null) rightLabel += Trim(rf) + "'";
                if (ri != null) rightLabel += rf != null ? "-" + Trim(ri) + "\"" : Trim(ri) + "\"";

                outp.Add(new ScaleCandidate
                {
                    Ratio = ratio,
                    Label = "1:" + ratio,
                    Confidence = ConfImperial,
                    Page = page,
                    Evidence = m.Value.Trim(),
                    Source = "imperial",
                    Detail = new Dictionary<string, object> { ["imperial"] = leftLabel + "\" = " + rightLabel }
                });
            }
            return outp;
        }

        private static void ParseLeftInches(string lmeas, out int whole, out int? num, out int? den)
        {
            whole = 0; num = null; den = null;
            var text = (lmeas ?? string.Empty).Trim();
            if (text.Contains("/"))
            {
                var slash = text.LastIndexOf('/');
                var head = text.Substring(0, slash);
                var fracPart = text.Substring(slash + 1);
                var headTokens = head.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (headTokens.Length == 2 && IsDigits(headTokens[0]) && IsDigits(headTokens[1]))
                {
                    whole = int.Parse(headTokens[0]);
                    num = int.Parse(headTokens[1]);
                }
                else if (headTokens.Length == 1 && IsDigits(headTokens[0]))
                {
                    num = int.Parse(headTokens[0]);
                }
                if (IsDigits(fracPart.Trim())) den = int.Parse(fracPart.Trim());
            }
            else if (IsDigits(text))
            {
                whole = int.Parse(text);
            }
        }

        private static double? ImperialRatio(int leftWhole, int? fracNum, int? fracDen, double feet, double inches)
        {
            double paperInches = leftWhole;
            if (fracNum != null && fracDen != null && fracDen != 0)
                paperInches += fracNum.Value / (double)fracDen.Value;
            double realInches = feet * InchesPerFoot + inches;
            if (paperInches <= 0 || realInches <= 0) return null;
            return realInches / paperInches;
        }

        private static bool TryNormalizeGroup(string numText, out int value)
        {
            value = 0;
            var cleaned = numText.Replace("\u00A0", string.Empty).Replace(" ", string.Empty);
            if (!IsDigits(cleaned)) return false;
            return int.TryParse(cleaned, out value);
        }

        private static string WordBefore(string text, int start)
        {
            int i = start;
            while (i > 0 && IsWordSep(text[i - 1])) i--;
            int end = i;
            while (i > 0 && (char.IsLetter(text[i - 1]) || "éèëà".IndexOf(text[i - 1]) >= 0)) i--;
            return text.Substring(i, end - i).ToLowerInvariant();
        }

        private static bool IsWordSep(char c) => " \t:\uFF1A=.-\u00A0".IndexOf(c) >= 0;

        private static bool IsPlausible(int ratio) => ratio >= MinRatio && ratio <= MaxRatio;

        private static List<ScaleCandidate> Dedupe(List<ScaleCandidate> candidates)
        {
            var best = new Dictionary<string, ScaleCandidate>(StringComparer.Ordinal);
            if (candidates != null)
                foreach (var c in candidates)
                {
                    var key = c.Ratio + "|" + c.Source;
                    if (!best.TryGetValue(key, out var existing) || c.Confidence > existing.Confidence)
                        best[key] = c;
                }
            return new List<ScaleCandidate>(best.Values);
        }

        private static string Trim(string numText)
        {
            if (double.TryParse(numText, out var f))
            {
                if (f == Math.Truncate(f)) return ((int)f).ToString();
                return f.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
            }
            return numText;
        }

        private static bool IsDigits(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (var c in s) if (!char.IsDigit(c)) return false;
            return true;
        }
    }
}