using Sors.Apskaita5.Import;

namespace Sors.Apskaita5.Tests;

public class HostRoundingTests
{
    [Theory]
    [InlineData(2.675, 2, 2.68)]   // the double is 2.67499..., Framework's 15-digit decimal sees 267.5
    [InlineData(1.005, 2, 1.01)]
    [InlineData(0.005, 2, 0.01)]
    [InlineData(-0.005, 2, 0.0)]   // halves go towards +infinity, not away from zero
    [InlineData(-2.675, 2, -2.67)]
    [InlineData(-1.015, 2, -1.01)]
    [InlineData(123.45678, 4, 123.4568)]
    [InlineData(0.33333, 4, 0.3333)]
    [InlineData(1234.5, 0, 1235.0)]
    public void Matches_Apskaita5_CRound(double value, int decimals, double expected)
    {
        Assert.Equal(expected, HostRounding.CRound(value, decimals));
    }

    [Fact]
    public void Decimal_round_trip_keeps_15_significant_digits_like_net_framework()
    {
        Assert.Equal(29.0, HostRounding.FrameworkDecimalRoundTrip(0.29 * 100));
        Assert.Equal(267.5, HostRounding.FrameworkDecimalRoundTrip(2.675 * 100));
        Assert.Equal(-267.5, HostRounding.FrameworkDecimalRoundTrip(-2.675 * 100));
        Assert.Equal(0.0, HostRounding.FrameworkDecimalRoundTrip(0.0));
    }
}
