// ocERP portu: modules/equipment/rate_math.py (saf kısım)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// İç makine/ekipman sahip olma maliyeti (aylık/günlük/saatlik) — doğrusal amortisman.
// Ara terimler tam hassasiyet; sadece final rate 2dp half-up.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Formül girdisi geçersizse firlatılır.</summary>
    public sealed class RateInputError : Exception
    {
        public RateInputError(string message) : base(message) { }
    }

    /// <summary>Bir makinenin formül girdileri.</summary>
    public sealed class RateInputs
    {
        public decimal Value { get; set; }
        public decimal Residual { get; set; }
        public decimal LifeYears { get; set; }
        public decimal MonthsPerYear { get; set; }
        public decimal Interest { get; set; }
        public decimal Repair { get; set; }
        public decimal? HoursPerMonth { get; set; }
    }

    /// <summary>Yuvarlanmamış yapı taşları + yuvarlanmış rate'ler.</summary>
    public sealed class RateResult
    {
        public decimal Depreciation { get; set; }
        public decimal Interest { get; set; }
        public decimal Repair { get; set; }
        public decimal MonthlyRaw { get; set; }
        public decimal Monthly { get; set; }
        public decimal? Hourly { get; set; }
        public decimal? Daily { get; set; }
    }

    /// <summary>Makine/ekipman rate (rate_math.py portu).</summary>
    public static class OcMakineUcret
    {
        public const string AverageValue = "average_value";
        public const string AverageAnnualInvestment = "average_annual_investment";
        private const decimal Cents = 0.01m;
        private const decimal Two = 2m;

        /// <summary>Boş/okunamayan → null; finite Decimal.</summary>
        public static decimal? ToDecimal(object value)
        {
            if (value == null || value is bool) return null;
            decimal outp;
            if (value is decimal d) outp = d;
            else
            {
                var text = Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim();
                if (string.IsNullOrEmpty(text)) return null;
                if (!decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out outp)) return null;
            }
            return outp;
        }

        public static decimal Money(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

        public static decimal DepreciationPerMonth(decimal p, decimal rv, decimal n, decimal v) => (p - rv) / (n * v);

        public static decimal InterestPerMonth(decimal p, decimal rv, decimal n, decimal v, decimal i, string convention = AverageValue)
        {
            decimal baseVal;
            if (convention == AverageAnnualInvestment)
                baseVal = (p - rv) * (n + 1) / (Two * n) + rv;
            else if (convention == AverageValue)
                baseVal = (p + rv) / Two;
            else
                throw new RateInputError("unknown interest convention '" + convention + "'");
            return baseVal * i / v;
        }

        public static decimal RepairPerMonth(decimal p, decimal r, decimal n, decimal v) => p * r / (n * v);

        /// <summary>Aylık/saatlik/(günlük) rate kurar.</summary>
        public static RateResult ComputeRate(RateInputs inputs, string convention = AverageValue, decimal? workingDaysPerMonth = null)
        {
            var n = inputs.LifeYears;
            var v = inputs.MonthsPerYear;
            if (n <= 0) throw new RateInputError("life must be greater than 0");
            if (!(1m <= v && v <= 12m)) throw new RateInputError("operating months per year must be between 1 and 12");
            var d = DepreciationPerMonth(inputs.Value, inputs.Residual, n, v);
            var i = InterestPerMonth(inputs.Value, inputs.Residual, n, v, inputs.Interest, convention);
            var r = RepairPerMonth(inputs.Value, inputs.Repair, n, v);
            var m = d + i + r;
            var h = inputs.HoursPerMonth;
            decimal? hourly = (h != null && h > 0) ? Money(m / h.Value) : (decimal?)null;
            var wd = workingDaysPerMonth;
            decimal? daily = (wd != null && wd > 0) ? Money(m / wd.Value) : (decimal?)null;
            return new RateResult { Depreciation = d, Interest = i, Repair = r, MonthlyRaw = m, Monthly = Money(m), Hourly = hourly, Daily = daily };
        }

        /// <summary>Loglanan saatlerin ücreti (operasyonel/bekleme/bozuk/işletme).</summary>
        public static Dictionary<string, decimal> MonthlyCharge(
            decimal hourlyRate, decimal operationalHours, decimal standbyHours = 0m, decimal breakdownHours = 0m,
            decimal? standbyFactor = null, decimal? breakdownFactor = null, decimal? operatingCostPerHour = null)
        {
            var operational = Money(operationalHours * hourlyRate);
            var standby = standbyFactor != null ? Money(standbyHours * hourlyRate * standbyFactor.Value) : 0m;
            var breakdown = breakdownFactor != null ? Money(breakdownHours * hourlyRate * breakdownFactor.Value) : 0m;
            var operating = operatingCostPerHour != null ? Money(operationalHours * operatingCostPerHour.Value) : 0m;
            return new Dictionary<string, decimal>
            {
                ["operational"] = operational,
                ["standby"] = standby,
                ["breakdown"] = breakdown,
                ["operating_cost"] = operating,
                ["total"] = operational + standby + breakdown + operating,
            };
        }
    }
}