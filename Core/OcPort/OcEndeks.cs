// ocERP portu: modules/price_index/index_math.py (saf kısım)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Baz→güncel maliyet endeksi ayarı: zamansal faktör (endeks oranı) × bölgesel faktör.
// Tüm aritmetik decimal; faktör 6dp, para 2dp ROUND_HALF_UP.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Endeks serisinde dönem yoksa firlatılır.</summary>
    public sealed class PeriodNotFoundError : Exception
    {
        public string Period { get; }
        public PeriodNotFoundError(string period) : base("period '" + period + "' not found in cost-index series") { Period = period; }
    }

    /// <summary>Baz→güncel endeks ayarı (index_math.py portu).</summary>
    public static class OcEndeks
    {
        public const decimal FactorQuantum = 0.000001m; // 6dp
        public const decimal MoneyQuantum = 0.01m;       // 2dp

        public static decimal ToDecimal(object value)
        {
            if (value == null) throw new MeasurementError("value must not be null");
            if (value is bool) throw new MeasurementError("boolean is not a valid numeric value");
            decimal dec;
            if (value is decimal d) dec = d;
            else
            {
                var s = Convert.ToString(value, CultureInfo.InvariantCulture);
                if (!decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out dec))
                    throw new MeasurementError("cannot parse " + s + " as a decimal");
            }
            return dec;
        }

        public static decimal QuantizeFactor(object value) => Math.Round(ToDecimal(value), 6, MidpointRounding.AwayFromZero);

        /// <summary>Tarihin ISO yıl-ay dönemini "YYYY-MM" döner.</summary>
        public static string PeriodForDate(DateTime day) => day.Year.ToString("0000") + "-" + day.Month.ToString("00");

        private static Dictionary<string, decimal> Normalise(IDictionary<string, object> points)
        {
            var outp = new Dictionary<string, decimal>(StringComparer.Ordinal);
            if (points == null) return outp;
            foreach (var kv in points)
            {
                if (string.IsNullOrWhiteSpace(kv.Key)) continue;
                outp[kv.Key.Trim()] = ToDecimal(kv.Value);
            }
            return outp;
        }

        /// <summary>Zamansal tırmanma faktörü: index(target)/index(base).</summary>
        public static decimal ResolveFactor(IDictionary<string, object> seriesPoints, string basePeriod, string targetPeriod)
        {
            var lookup = Normalise(seriesPoints);
            var baseKey = basePeriod?.Trim() ?? "";
            var targetKey = targetPeriod?.Trim() ?? "";
            if (!lookup.ContainsKey(baseKey)) throw new PeriodNotFoundError(basePeriod);
            if (!lookup.ContainsKey(targetKey)) throw new PeriodNotFoundError(targetPeriod);
            var baseValue = lookup[baseKey];
            if (baseValue <= 0) throw new MeasurementError("base period '" + basePeriod + "' has a non-positive index value");
            return QuantizeFactor(lookup[targetKey] / baseValue);
        }

        /// <summary>Bölgesel çarpan: region(target)/region(base); boş region=1 (ulusal baz).</summary>
        public static decimal LocationMultiplier(IDictionary<string, object> regionFactors, string baseRegion, string targetRegion)
        {
            var lookup = Normalise(regionFactors);
            decimal Resolve(string region)
            {
                if (string.IsNullOrWhiteSpace(region)) return 1m;
                if (lookup.TryGetValue(region.Trim(), out var v) && v > 0) return v;
                return 1m;
            }
            var baseValue = Resolve(baseRegion);
            var targetValue = Resolve(targetRegion);
            if (baseValue <= 0) throw new MeasurementError("base region factor must be positive");
            return QuantizeFactor(targetValue / baseValue);
        }

        /// <summary>Tek uygulanan çarpan: temporal × location (6dp).</summary>
        public static decimal CombinedFactor(object temporalFactor, object locationFactor)
            => QuantizeFactor(ToDecimal(temporalFactor) * ToDecimal(locationFactor));

        /// <summary>Ayarlı para: amount × temporal × location (2dp).</summary>
        public static decimal Adjust(object amount, object temporalFactor, object locationFactor)
        {
            var product = ToDecimal(amount) * ToDecimal(temporalFactor) * ToDecimal(locationFactor);
            return Math.Round(product, 2, MidpointRounding.AwayFromZero);
        }
    }
}