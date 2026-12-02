// ocERP portu: modules/allowances/allowance_math.py (saf kısım)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Allowance/kıdem (provisional/PC sum/contingency) register: kalan = held - drawdowns;
// para birimi asla karışmaz; over-draw negatif remaining (advisory). Decimal, 2dp.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Bir allowance + drawdown'ları (register girdisi).</summary>
    public sealed class AllowanceLine
    {
        public string AllowanceType { get; set; } = "";
        public string Currency { get; set; } = "";
        public decimal Held { get; set; }
        public List<decimal> Drawdowns { get; set; } = new List<decimal>();
    }

    /// <summary>Bir allowance türü (bir para biriminde) rollup.</summary>
    public sealed class AllowanceTypeRollup
    {
        public string AllowanceType { get; set; } = "";
        public decimal Held { get; set; }
        public decimal Drawn { get; set; }
        public decimal Remaining { get; set; }
        public int Count { get; set; }
        public bool Overdrawn { get; set; }
    }

    /// <summary>Bir para birimi rollup (asla harmanlanmaz).</summary>
    public sealed class AllowanceCurrencyRollup
    {
        public string Currency { get; set; } = "";
        public decimal Held { get; set; }
        public decimal Drawn { get; set; }
        public decimal Remaining { get; set; }
        public int Count { get; set; }
        public bool Overdrawn { get; set; }
        public List<AllowanceTypeRollup> ByType { get; set; } = new List<AllowanceTypeRollup>();
    }

    /// <summary>Register özeti (para birimi başına bir satır).</summary>
    public sealed class AllowanceRegisterSummary
    {
        public List<AllowanceCurrencyRollup> ByCurrency { get; set; } = new List<AllowanceCurrencyRollup>();
        public string PrimaryCurrency { get; set; } = "";
        public int AllowanceCount { get; set; }
    }

    /// <summary>Allowance register (allowance_math.py portu).</summary>
    public static class OcAllowance
    {
        public const string ProvisionalSum = "provisional_sum";
        public const string PcSum = "pc_sum";
        public const string Contingency = "contingency";
        public static readonly string[] AllowanceTypes = { ProvisionalSum, PcSum, Contingency };
        private const decimal TwoPlaces = 0.01m;

        private static readonly Dictionary<string, int> TypeOrder = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            [ProvisionalSum] = 0, [PcSum] = 1, [Contingency] = 2,
        };

        public static decimal ToDecimal(object value, decimal defaultVal = 0m)
        {
            if (value is decimal d) return d;
            var s = Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim();
            if (string.IsNullOrEmpty(s)) return defaultVal;
            return decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var r) ? r : defaultVal;
        }

        public static decimal QuantizeMoney(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

        public static decimal TotalDrawn(IEnumerable<object> drawdowns)
        {
            decimal running = 0m;
            foreach (var a in drawdowns ?? Enumerable.Empty<object>()) running += ToDecimal(a);
            return QuantizeMoney(running);
        }

        public static decimal Remaining(object held, IEnumerable<object> drawdowns)
        {
            decimal drawn = 0m;
            foreach (var a in drawdowns ?? Enumerable.Empty<object>()) drawn += ToDecimal(a);
            return QuantizeMoney(ToDecimal(held) - drawn);
        }

        public static bool IsOverdrawn(object held, object drawn) => ToDecimal(drawn) > ToDecimal(held);

        private sealed class TypeAcc { public int Count; public decimal Held; public decimal Drawn; }
        private sealed class CurrencyAcc { public int Count; public decimal Held; public decimal Drawn; public readonly Dictionary<string, TypeAcc> ByType = new Dictionary<string, TypeAcc>(StringComparer.Ordinal); }

        /// <summary>Allowance'ları para birimi + türe göre rollup eder.</summary>
        public static AllowanceRegisterSummary RollUpRegister(IEnumerable<AllowanceLine> lines)
        {
            var currencies = new Dictionary<string, CurrencyAcc>(StringComparer.Ordinal);

            foreach (var line in lines ?? Enumerable.Empty<AllowanceLine>())
            {
                decimal held = ToDecimal(line.Held);
                decimal drawn = 0m;
                foreach (var a in line.Drawdowns) drawn += ToDecimal(a);

                if (!currencies.TryGetValue(line.Currency, out var acc))
                {
                    acc = new CurrencyAcc();
                    currencies[line.Currency] = acc;
                }
                acc.Count++;
                acc.Held += held;
                acc.Drawn += drawn;

                if (!acc.ByType.TryGetValue(line.AllowanceType, out var ta))
                {
                    ta = new TypeAcc();
                    acc.ByType[line.AllowanceType] = ta;
                }
                ta.Count++;
                ta.Held += held;
                ta.Drawn += drawn;
            }

            var rows = new List<AllowanceCurrencyRollup>();
            foreach (var pair in currencies)
            {
                var currency = pair.Key;
                var acc = pair.Value;
                var typeList = acc.ByType
                    .OrderBy(kv => TypeOrder.TryGetValue(kv.Key, out var o) ? o : AllowanceTypes.Length)
                    .ThenBy(kv => kv.Key, StringComparer.Ordinal)
                    .Select(kv => new AllowanceTypeRollup {
                        AllowanceType = kv.Key,
                        Held = QuantizeMoney(kv.Value.Held),
                        Drawn = QuantizeMoney(kv.Value.Drawn),
                        Remaining = QuantizeMoney(kv.Value.Held - kv.Value.Drawn),
                        Count = kv.Value.Count,
                        Overdrawn = kv.Value.Drawn > kv.Value.Held,
                    }).ToList();

                rows.Add(new AllowanceCurrencyRollup {
                    Currency = currency,
                    Held = QuantizeMoney(acc.Held),
                    Drawn = QuantizeMoney(acc.Drawn),
                    Remaining = QuantizeMoney(acc.Held - acc.Drawn),
                    Count = acc.Count,
                    Overdrawn = acc.Drawn > acc.Held,
                    ByType = typeList,
                });
            }

            rows = rows.OrderByDescending(r => r.Held).ThenBy(r => r.Currency, StringComparer.Ordinal).ToList();
            return new AllowanceRegisterSummary {
                ByCurrency = rows,
                PrimaryCurrency = rows.Count > 0 ? rows[0].Currency : "",
                AllowanceCount = rows.Sum(r => r.Count),
            };
        }
    }
}