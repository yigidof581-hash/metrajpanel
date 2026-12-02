// ocERP portu: modules/norm_expansion/material_match.py (saf kısım; DB sorguları atlandı)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Norm malzeme adı → katalog cost item eşleştirme: normalize_material_name (NFKD+casefold+ondalık ayraç)
// + prefiltre token + exact key eşitliği + deterministik tie-break (birim/bölge/tazelik/kod).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Eşleşen katalog adayı (cost item).</summary>
    public sealed class MaterialCandidate
    {
        public string Description { get; set; } = "";
        public string Unit { get; set; } = "";
        public string Region { get; set; } = "";
        public string Code { get; set; } = "";
        public DateTime? PriceAsOf { get; set; }
        public Dictionary<string, string> LocalizedDescriptions { get; set; } = new Dictionary<string, string>();
    }

    /// <summary>Çözülmüş malzeme eşleşmesi (provenance).</summary>
    public sealed class MaterialMatch
    {
        public MaterialCandidate Item { get; set; }
        public string Method { get; set; } = ""; // "cost_item_exact" | "cost_item_fuzzy"
        public decimal Confidence { get; set; }
        public bool NeedsReview { get; set; }
    }

    /// <summary>Malzeme eşleştirme (material_match.py saf kısım portu).</summary>
    public static class OcMalzemeEslestir
    {
        public const string CostItemExact = "cost_item_exact";
        public const string CostItemFuzzy = "cost_item_fuzzy";
        private const string DecimalMark = "·";
        private static readonly Regex DecimalSeparator = new Regex(@"(?<=\d)[.,](?=\d)", RegexOptions.Compiled);
        private static readonly Regex NonAlnum = new Regex(@"[^\w·]|_", RegexOptions.Compiled);
        private static readonly Regex TokenRe = new Regex(@"[^\W_]+", RegexOptions.Compiled);
        private const int MinTokenLen = 3;

        /// <summary>Malzeme adını karşılaştırma anahtarına indir (aksan/harf/noktalama at, ondalık ayraç işaretlenir).</summary>
        public static string NormalizeMaterialName(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var decomposed = text.Normalize(NormalizationForm.FormKD);
            var sb = new StringBuilder(decomposed.Length);
            foreach (var ch in decomposed)
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                    sb.Append(ch);
            var folded = sb.ToString().ToLowerInvariant().Replace(DecimalMark, "");
            folded = DecimalSeparator.Replace(folded, DecimalMark);
            return NonAlnum.Replace(folded, "");
        }

        /// <summary>≥3 uzunlukta, tekrarlanmayan token'lar (prefiltre).</summary>
        public static List<string> PrefilterTokens(string text)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var outp = new List<string>();
            if (string.IsNullOrEmpty(text)) return outp;
            foreach (Match m in TokenRe.Matches(text.ToLowerInvariant()))
            {
                var tok = m.Value;
                if (tok.Length < MinTokenLen || seen.Contains(tok)) continue;
                seen.Add(tok);
                outp.Add(tok);
            }
            return outp;
        }

        private static HashSet<string> CandidateKeys(MaterialCandidate item)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal) { NormalizeMaterialName(item.Description) };
            if (item.LocalizedDescriptions != null)
                foreach (var v in item.LocalizedDescriptions.Values)
                    if (!string.IsNullOrEmpty(v)) keys.Add(NormalizeMaterialName(v));
            keys.Remove("");
            return keys;
        }

        private static (int, int, int, long, string) TieBreak(MaterialCandidate item, string unit, string region)
        {
            var unitNorm = (unit ?? "").Trim().ToLowerInvariant();
            var itemUnit = (item.Unit ?? "").Trim().ToLowerInvariant();
            int unitRank = (unitNorm.Length > 0 && itemUnit == unitNorm) ? 0 : 1;
            var regionNorm = (region ?? "").Trim();
            var itemRegion = (item.Region ?? "").Trim();
            int regionRank = (regionNorm.Length > 0 && itemRegion == regionNorm) ? 0 : 1;
            int freshRank; long freshOrdinal;
            if (item.PriceAsOf != null) { freshRank = 0; freshOrdinal = -item.PriceAsOf.Value.Ticks; }
            else { freshRank = 1; freshOrdinal = 0; }
            return (unitRank, regionRank, freshRank, freshOrdinal, item.Code ?? "");
        }

        /// <summary>Normalize anahtarı eşit olan ilk adayı bul (exact tier); yoksa null.</summary>
        public static MaterialCandidate ResolveExact(string name, IEnumerable<MaterialCandidate> candidates, string unit = null, string region = null)
        {
            var key = NormalizeMaterialName(name);
            if (key.Length == 0) return null;
            var hits = (candidates ?? Enumerable.Empty<MaterialCandidate>())
                .Where(c => CandidateKeys(c).Contains(key))
                .OrderBy(c => TieBreak(c, unit, region))
                .ToList();
            return hits.Count > 0 ? hits[0] : null;
        }

        /// <summary>Malzeme adını cost item'a çöz (exact; fuzzy için ayrı matcher gerekir).</summary>
        public static MaterialMatch Resolve(string name, IEnumerable<MaterialCandidate> candidates, string unit = null, string region = null)
        {
            if (NormalizeMaterialName(name).Length == 0) return null;
            var exact = ResolveExact(name, candidates, unit, region);
            if (exact != null)
                return new MaterialMatch { Item = exact, Method = CostItemExact, Confidence = 1m, NeedsReview = false };
            return null; // fuzzy tier (match_cwicr_items) DB-bağımlı, port dışı
        }
    }
}