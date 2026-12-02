// ocERP portu: modules/boq/units.py (govde degistirilmedi)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// BOQ unit normaliser. "sanitize, don't gate" politikasi:
//  - ortak sinonimleri kanonik forma indir (tonne/t/mt -> t),
//  - digerlerini kucuk harf + kirpilmis olarak geri ver (her alfabede),
//  - sadece gercekten guvensiz sekilleri reddet (bos, >30, kontrol/HTML/SQL karakteri,
//    bas harf/rakam disi karakterle baslayan).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>BOQ birim normalizasyonu.</summary>
    public static class OcBirim
    {
        // ── Curated unit catalogue (kanonik forma tablosu) ───────────────
        public static readonly HashSet<string> ApprovedUnits = new HashSet<string>(StringComparer.Ordinal)
        {
            // length
            "m","mm","cm","km","lm","ll","ft","in","yd",
            // area
            "m2","cm2","ft2","yd2",
            // South Asian land area
            "marla","kanal",
            // US roofing square (100 sq ft)
            "sq",
            // volume
            "m3","cm3","l","ft3","gal",
            // US trade volume
            "cy","bdft",
            // mass / weight - metric
            "kg","g","t",
            // mass / weight - imperial
            "lb","ton_us","cwt",
            // counts / lump
            "pcs","ea","no","set","lsum","ls",
            // time / labour
            "hr","h","hrs","hour","hours","day","days","wk","month",
            // internal sentinel: section header rows
            "section",
        };

        // Canonical aliases - ortak sinonimler ayni kanonik birime bucket'lanir.
        private static readonly Dictionary<string, string> UnitAliases = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // mass - metric tonne
            ["tonne"]="t", ["tonnes"]="t", ["metric ton"]="t", ["metric tons"]="t",
            ["metric tonne"]="t", ["mt"]="t",
            // mass - imperial (bare "ton" = US short ton)
            ["ton"]="ton_us", ["tons"]="ton_us", ["short ton"]="ton_us", ["short tons"]="ton_us",
            ["shortton"]="ton_us", ["lbs"]="lb", ["pound"]="lb", ["pounds"]="lb",
            // length - meter / metre
            ["metre"]="m", ["metres"]="m", ["meter"]="m", ["meters"]="m",
            // area / volume plurals
            ["sqm"]="m2", ["sq.m"]="m2", ["sqft"]="ft2", ["sq.ft"]="ft2", ["sf"]="ft2",
            ["cum"]="m3", ["cu.m"]="m3", ["cuft"]="ft3", ["cu.ft"]="ft3", ["cf"]="ft3",
            // US trade units
            ["cuyd"]="cy", ["cu.yd"]="cy", ["yd3"]="cy", ["cubicyard"]="cy",
            ["bf"]="bdft", ["fbm"]="bdft", ["boardfoot"]="bdft", ["boardfeet"]="bdft",
            ["board foot"]="bdft", ["board feet"]="bdft", ["sqyd"]="yd2", ["sq.yd"]="yd2",
            // Pakistani / Indian trade spellings
            ["sft"]="ft2", ["s.ft"]="ft2", ["cft"]="ft3", ["c.ft"]="ft3", ["rft"]="ft",
            ["rmt"]="lm", ["r.mt"]="lm", ["r.m"]="lm",
            ["running metre"]="lm", ["running metres"]="lm", ["running meter"]="lm", ["running meters"]="lm",
            ["hundredweight"]="cwt", ["hundredweights"]="cwt", ["cwts"]="cwt",
            ["r.ft"]="ft", ["running ft"]="ft", ["running foot"]="ft", ["running feet"]="ft",
            ["marlas"]="marla", ["kanals"]="kanal", ["square"]="sq", ["squares"]="sq",
            // counts / lump
            ["piece"]="pcs", ["pieces"]="pcs", ["each"]="ea", ["nr"]="no",
            ["lump"]="lsum", ["lumpsum"]="lsum", ["lump-sum"]="lsum", ["lump sum"]="lsum", ["job"]="lsum",
            // time / labour
            ["hours"]="hr", ["hour"]="hr", ["h"]="hr", ["hrs"]="hr",
            ["weeks"]="wk", ["week"]="wk", ["months"]="month", ["mo"]="month", ["days"]="day",
        };

        // "m'" prime formlari (Hirvat/Sirp/Slovak/Bosna) - shape check oncesi cozulur.
        private static readonly HashSet<string> RunningMetrePrimeForms = new HashSet<string>(StringComparer.Ordinal)
        {
            "m'", "m’", "m′", "mʼ", "m´",
        };

        public const string RunningMetreUnit = "lm";
        private const int MaxUnitLen = 30;
        private const string BodyExtraChars = " ._-/²³%";
        private static readonly HashSet<char> ForbiddenChars = BuildForbidden();

        private static HashSet<char> BuildForbidden()
        {
            var set = new HashSet<char>();
            foreach (var c in "<>&\"'`;\\") set.Add(c);
            for (char c = '\x00'; c <= '\x0f'; c++) set.Add(c);
            return set;
        }

        private static bool IsSafeUnitShape(string unit)
        {
            if (string.IsNullOrEmpty(unit) || unit.Length > MaxUnitLen) return false;
            var head = unit[0];
            if (!(char.IsLetter(head) || char.IsDigit(head) || head == '%')) return false;
            foreach (var ch in unit)
            {
                if (ForbiddenChars.Contains(ch)) return false;
                if (char.IsLetterOrDigit(ch)) continue;
                if (BodyExtraChars.IndexOf(ch) >= 0) continue;
                return false;
            }
            return true;
        }

        /// <summary>Kanonik formu dondurur; guvenli degilse null.</summary>
        public static string NormaliseUnit(string unit)
        {
            if (string.IsNullOrEmpty(unit)) return null;
            var stripped = unit.Trim();
            if (RunningMetrePrimeForms.Contains(stripped.ToLowerInvariant())) return RunningMetreUnit;
            if (!IsSafeUnitShape(stripped)) return null;
            var lower = stripped.ToLowerInvariant();
            if (UnitAliases.TryGetValue(lower, out var alias)) return alias;
            if (ApprovedUnits.Contains(lower)) return lower;
            // Multi-prefix: "100 EA" / "1000 m" / "10 kg"
            var parts = stripped.Split((char[])null, 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 && parts[0].Length >= 1 && parts[0].Length <= 6 && IsAllDigits(parts[0]))
            {
                var head = parts[0];
                var tailLower = parts[1].Trim().ToLowerInvariant();
                if (tailLower.Length == 0) return null;
                if (UnitAliases.TryGetValue(tailLower, out var tailAlias))
                    return head + " " + tailAlias;
                return head + " " + tailLower;
            }
            return lower;
        }

        // Lump-sum ve tam-set birimler (folded formda karsilastirilir).
        public static readonly HashSet<string> LumpSumUnits = new HashSet<string>(StringComparer.Ordinal)
        {
            "lsum","ls","lump","lump sum","lumpsum","lump-sum","item",
            "psch","pausch","pauschal",
            "paus","pausal","pausalno",
            "forfait","fft","ens",
            "pa","gl","global","vb","verba","a corpo","corpo",
            "rycz","ryczalt",
            "kpl","kompl","komplet","compl","cpl","компл","комплект",
            "klt","atalany",
            "式","项","식",
        };

        /// <summary>Birim lump-sum / tam-set ise true. Aksan, nokta, harf duyarsiz.</summary>
        public static bool IsLumpSumUnit(string unit)
        {
            if (string.IsNullOrEmpty(unit)) return false;
            var decomposed = unit.Trim().ToLowerInvariant().TrimEnd('.');
            var sb = new StringBuilder(decomposed.Length);
            foreach (var ch in decomposed.Normalize(NormalizationForm.FormKD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                    sb.Append(ch);
            }
            var folded = sb.ToString().Replace("ł", "l");
            return LumpSumUnits.Contains(folded.Normalize(NormalizationForm.FormC));
        }

        /// <summary>Birimin guvenli sekli var mi (normalise_unit reddetmiyor mu).</summary>
        public static bool IsApprovedUnit(string unit) => NormaliseUnit(unit) != null;

        private static readonly Dictionary<char, char> SuperscriptDigits = new Dictionary<char, char>
        {
            ['²'] = '2', ['³'] = '3',
        };

        /// <summary>Iki birim yazimini kimlik icin karsilastirma anahtari.</summary>
        public static string UnitIdentityKey(string unit)
        {
            if (unit == null) return string.Empty;
            var sb = new StringBuilder(unit.Length);
            foreach (var ch in unit.Trim())
                sb.Append(SuperscriptDigits.TryGetValue(ch, out var d) ? d : ch);
            return sb.ToString().ToLowerInvariant();
        }

        /// <summary>Birim platformun bildigi biri mi (APPROVED_UNITS veya alias).</summary>
        public static bool IsRegistryUnit(string unit)
        {
            if (string.IsNullOrEmpty(unit)) return false;
            var key = UnitIdentityKey(unit);
            return ApprovedUnits.Contains(key) || UnitAliases.ContainsKey(key);
        }

        // ── Internal unit token -> GAEB <QU> code ────────────────────────
        public static readonly Dictionary<string, string> GaebUnitCodes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["m"]="m", ["cm"]="cm", ["mm"]="mm", ["km"]="km",
            ["m2"]="m2", ["m²"]="m2", ["sqm"]="m2",
            ["m3"]="m3", ["m³"]="m3", ["cbm"]="m3",
            ["l"]="l", ["liter"]="l",
            ["kg"]="kg", ["t"]="t", ["g"]="g", ["ton"]="t",
            ["pcs"]="Stk", ["piece"]="Stk", ["stk"]="Stk", ["stck"]="Stk", ["st"]="Stk", ["ea"]="Stk",
            ["lsum"]="psch", ["psch"]="psch", ["lump"]="psch", ["ls"]="psch",
            ["h"]="h", ["hour"]="h", ["d"]="d", ["day"]="d", ["month"]="Mo", ["mo"]="Mo",
            ["year"]="Jahr", ["a"]="Jahr",
            ["m3/h"]="m3/h",
        };

        public const int GaebUnitMaxChars = 10;

        /// <summary>Internal birim token icin GAEB QU kodu (yoksa kirpilmis girdi).</summary>
        public static string ToGaebUnitCode(string unit)
        {
            var text = (unit ?? string.Empty).Trim();
            if (text.Length == 0) return string.Empty;
            var mapped = GaebUnitCodes.TryGetValue(text.ToLowerInvariant(), out var m) ? m : text;
            return mapped.Length > GaebUnitMaxChars ? mapped.Substring(0, GaebUnitMaxChars) : mapped;
        }

        private static bool IsAllDigits(string s)
        {
            foreach (var c in s) if (!char.IsDigit(c)) return false;
            return s.Length > 0;
        }
    }
}