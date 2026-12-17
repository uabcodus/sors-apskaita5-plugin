using System;
using System.Globalization;

namespace Sors.Apskaita5.Import
{
    /// <summary>
    /// Reproduces Apskaita5's <c>AccCommon.CRound</c> bit for bit, so the plugin can predict
    /// what the host will book. CRound rounds halves towards +infinity (so -0.005 becomes 0.00,
    /// not -0.01) after passing the scaled value through .NET Framework's double-to-decimal
    /// conversion, which keeps only 15 significant digits (2.675 * 100 counts as 267.5).
    /// Modern .NET converts exactly, so that step is emulated rather than cast.
    /// </summary>
    internal static class HostRounding
    {
        private const int DecimalScaleMax = 28;
        private static readonly double[] Powers10 = BuildPowers();

        public static double CRound(double value)
        {
            return CRound(value, 2);
        }

        public static double CRound(double value, int decimals)
        {
            double power = Math.Pow(10, decimals);
            double scaled = value * power;
            long floor = (long)Math.Floor(scaled);
            if (floor + 0.5 > FrameworkDecimalRoundTrip(scaled))
                return floor / power;
            return (floor + 1) / power;
        }

        /// <summary>(double)(decimal)value as computed by .NET Framework's VarDecFromR8/VarR8FromDec.</summary>
        internal static double FrameworkDecimalRoundTrip(double value)
        {
            if (value == 0 || double.IsNaN(value) || double.IsInfinity(value)) return value;

            double dbl = Math.Abs(value);
            int exp = (int)((BitConverter.DoubleToInt64Bits(dbl) >> 52) & 0x7FF) - 1022;
            if (exp < -94) return 0;

            int power = 14 - ((exp * 19728) >> 16);
            if (power >= 0)
            {
                if (power > DecimalScaleMax) power = DecimalScaleMax;
                dbl *= Powers10[power];
            }
            else if (power != -1 || dbl >= 1E15)
            {
                dbl /= Powers10[-power];
            }
            else
            {
                power = 0;
            }

            if (dbl < 1E14 && power < DecimalScaleMax)
            {
                dbl *= 10;
                power++;
            }

            long mantissa = (long)dbl;
            double remainder = dbl - mantissa;
            if (remainder > 0.5 || (remainder == 0.5 && (mantissa & 1) != 0)) mantissa++;
            if (mantissa == 0) return 0;

            double result = power >= 0 ? mantissa / Powers10[power] : mantissa * Powers10[-power];
            return value < 0 ? -result : result;
        }

        private static double[] BuildPowers()
        {
            var result = new double[81];
            for (int i = 0; i < result.Length; i++)
                result[i] = double.Parse("1E" + i.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
            return result;
        }
    }
}
