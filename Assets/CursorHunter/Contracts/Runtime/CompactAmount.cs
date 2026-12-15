using System;
using System.Globalization;

namespace CursorHunter.Contracts
{
    /// <summary>Display only. Keep the original signed 64-bit amount for comparisons and saves.</summary>
    public static class CompactAmount
    {
        private static readonly string[] Units = { "", "k", "M", "B", "T", "Qa", "Qi" };

        public static string Format(long amount)
        {
            if (amount > -1000 && amount < 1000) return amount.ToString(CultureInfo.InvariantCulture);
            decimal value = amount;
            int i = 0;
            while (Math.Abs(value) >= 1000m && i < Units.Length - 1) { value /= 1000m; i++; }
            value = Math.Round(value, 2, MidpointRounding.AwayFromZero);
            if (Math.Abs(value) >= 1000m && i < Units.Length - 1) { value /= 1000m; i++; }
            return value.ToString("0.##", CultureInfo.InvariantCulture) + Units[i];
        }

        public static string Price(long cost, long balance)
        {
            string shortPrice = Format(cost);
            if (balance < cost && shortPrice == Format(balance))
                return cost.ToString("N0", CultureInfo.InvariantCulture);
            return shortPrice;
        }
    }
}
