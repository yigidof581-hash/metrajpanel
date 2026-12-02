// ocERP portu: modules/measurement/model.py (govde degistirilmedi)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Olcum sayfasi modeli: formul tabanli miktar belirleme.
// Her satir bir formul, tekrar faktoru ve isaret (+/-) tasir; toplam miktar denetlenebilir.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Tek bir olcum (take-off) satiri — isaretli kismi miktar.</summary>
    public sealed class MeasurementLine
    {
        public string Description { get; set; } = string.Empty;
        public string Formula { get; set; } = string.Empty;
        public Dictionary<string, object> Variables { get; set; } = new Dictionary<string, object>();
        public decimal Factor { get; set; } = 1m;
        public string Sign { get; set; } = "+";   // "+" ekle, "-" duse
        public string Ref { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public string Error { get; set; } = string.Empty;
        // Dimension-based measurement (L/B/D/Nos)
        public decimal? Nos { get; set; }
        public decimal? Length { get; set; }
        public decimal? Breadth { get; set; }
        public decimal? Depth { get; set; }

        public bool HasDimensions => Nos != null || Length != null || Breadth != null || Depth != null;

        /// <summary>Isaretli katki: sign * factor * (formula veya L*B*D*Nos). Hata varsa 0.</summary>
        public decimal RawQuantity
        {
            get
            {
                if (!string.IsNullOrEmpty(Error)) return 0m;
                decimal value;
                if (HasDimensions)
                {
                    var n = Dec(Nos, "1");
                    var l = Dec(Length, "1");
                    var b = Dec(Breadth, "1");
                    var d = Dec(Depth, "1");
                    value = n * l * b * d;
                }
                else
                {
                    value = OcFormul.SafeEval(Formula, Variables);
                }
                var signed = SignIsNegative ? -value : value;
                return Dec(Factor, "1") * signed;
            }
        }

        public bool SignIsNegative => (Sign ?? string.Empty).Trim() == "-";

        internal static decimal Dec(object value, string dflt)
        {
            if (value is decimal d) return d;
            if (value == null || (value is string vs && vs.Length == 0)) return decimal.Parse(dflt, CultureInfo.InvariantCulture);
            try
            {
                var s = Convert.ToString(value, CultureInfo.InvariantCulture);
                if (decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var r)) return r;
            }
            catch { }
            return decimal.Parse(dflt, CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Bir BoQ kalemi icin tum take-off satirlari, toplam miktari verir.</summary>
    public sealed class MeasurementSheet
    {
        public string ItemRef { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public List<MeasurementLine> Lines { get; set; } = new List<MeasurementLine>();
        public string Currency { get; set; } = string.Empty; // simetri icin, kullanilmiyor
        public int? RowDecimals { get; set; } = null;

        /// <summary>Satirin toplama kattigi miktar (sheet soylerse yuvarlanmis).</summary>
        public decimal LineQuantity(MeasurementLine line)
        {
            var value = line.RawQuantity;
            if (RowDecimals == null) return value;
            return Math.Round(value, RowDecimals.Value, MidpointRounding.AwayFromZero);
        }

        public decimal TotalQuantity
        {
            get
            {
                decimal sum = 0m;
                foreach (var ln in Lines) sum += LineQuantity(ln);
                return sum;
            }
        }

        public bool HasErrors
        {
            get { foreach (var ln in Lines) if (!string.IsNullOrEmpty(ln.Error)) return true; return false; }
        }

        /// <summary>Sheet'i dict/listeden kurar; bos satir veya strict+gecersiz formul hatasi.</summary>
        public static MeasurementSheet Build(
            string itemRef,
            string description,
            string unit,
            IEnumerable<MeasurementLine> lines,
            bool strict = true,
            int? rowDecimals = null)
        {
            var built = new List<MeasurementLine>();
            if (lines != null)
                foreach (var ln in lines)
                {
                    if (ln == null) continue;
                    if (strict && !string.IsNullOrEmpty(ln.Error))
                        throw new MeasurementError("invalid formula: " + ln.Error);
                    if (strict && string.IsNullOrEmpty(ln.Error) && !ln.HasDimensions)
                    {
                        try { OcFormul.SafeEval(ln.Formula, ln.Variables); }
                        catch (MeasurementError ex) { if (strict) throw; ln.Error = ex.Message; }
                    }
                    built.Add(ln);
                }
            if (built.Count == 0)
                throw new MeasurementError("a measurement sheet needs at least one line");
            return new MeasurementSheet
            {
                ItemRef = (itemRef ?? string.Empty).Trim(),
                Description = (description ?? string.Empty).Trim(),
                Unit = unit ?? string.Empty,
                Lines = built,
                RowDecimals = RowDecimalsOrNone(rowDecimals)
            };
        }

        /// <summary>Toplam olcum miktarini hedefle karsilastirir, sapmayi raporlar.</summary>
        public static ReconcileResult Reconcile(MeasurementSheet sheet, object targetQuantity, object tolerance = null)
        {
            var measured = sheet.TotalQuantity;
            var target = Dec(targetQuantity, "0");
            var tol = Math.Abs(Dec(tolerance, "0.001"));
            var difference = measured - target;
            return new ReconcileResult
            {
                MeasuredQuantity = measured,
                TargetQuantity = target,
                Difference = difference,
                Tolerance = tol,
                Matches = Math.Abs(difference) <= tol
            };
        }

        public static int? RowDecimalsOrNone(object value)
        {
            if (value is bool) return null;
            if (value is string s && s.Trim().Length > 0 && IsAllDigits(s.Trim()))
                value = int.Parse(s.Trim(), CultureInfo.InvariantCulture);
            if (value is int iv && iv >= 0 && iv <= 6) return iv;
            return null;
        }

        private static bool IsAllDigits(string s)
        {
            foreach (var c in s) if (!char.IsDigit(c)) return false;
            return s.Length > 0;
        }

        private static decimal Dec(object value, string dflt)
        {
            if (value is decimal d) return d;
            if (value == null || (value is string vs && vs.Length == 0)) return decimal.Parse(dflt, CultureInfo.InvariantCulture);
            try
            {
                var s = Convert.ToString(value, CultureInfo.InvariantCulture);
                if (decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var r)) return r;
            }
            catch { }
            return decimal.Parse(dflt, CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Reconcile sonucu.</summary>
    public sealed class ReconcileResult
    {
        public decimal MeasuredQuantity { get; set; }
        public decimal TargetQuantity { get; set; }
        public decimal Difference { get; set; }
        public decimal Tolerance { get; set; }
        public bool Matches { get; set; }
    }
}