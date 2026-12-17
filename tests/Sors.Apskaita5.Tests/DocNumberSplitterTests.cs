using Sors.Apskaita5.Import.Mapping;

namespace Sors.Apskaita5.Tests;

public class DocNumberSplitterTests
{
    private static readonly DateTime Date = new(2026, 12, 1);

    [Theory]
    [InlineData("SRS-00042", "SRS-", 42, 5, false)]
    [InlineData("SRS-42", "SRS-", 42, 0, false)]
    [InlineData("ABC123", "ABC", 123, 0, false)]
    [InlineData("2026/0001", "2026/", 1, 4, false)]
    [InlineData("123", "1", 23, 0, false)]          // pure digits: shortest serial leaving no leading zero
    [InlineData("1023", "10", 23, 0, false)]
    [InlineData("000123", "000", 123, 0, false)]
    [InlineData("SRS20261201-7", "SRS", 7, 0, true)] // Apskaita5's own date numbering
    public void Splits_so_that_Apskaita5_rebuilds_the_printed_number(string docnum, string serial, int number, int padding, bool withDate)
    {
        var split = DocNumberSplitter.Split(docnum, Date, out string reason);

        Assert.NotNull(split);
        Assert.Equal(string.Empty, reason);
        Assert.Equal(serial, split!.Serial);
        Assert.Equal(number, split.Number);
        Assert.Equal(padding, split.NumbersInInvoice);
        Assert.Equal(withDate, split.AddDateToNumber);
        Assert.Equal(docnum, split.DocNumber(Date));
        Assert.InRange(split.Serial.Length, 1, 10);
        Assert.True(split.Number > 0);
    }

    [Fact]
    public void Moves_leading_digits_into_the_serial_when_the_number_overflows_int32()
    {
        var split = DocNumberSplitter.Split("A-12345678901", Date, out _);

        Assert.Equal("A-12", split!.Serial);
        Assert.Equal(345678901, split.Number);
        Assert.Equal("A-12345678901", split.DocNumber(Date));
    }

    [Fact]
    public void Drops_whitespace_between_serial_and_number_because_apskaita5_trims_the_serial()
    {
        var split = DocNumberSplitter.Split("TLK 0045871", Date, out _);

        Assert.Equal("TLK", split!.Serial);
        Assert.Equal(45871, split.Number);
        Assert.Equal("TLK0045871", split.DocNumber(Date));
    }

    [Theory]
    [InlineData("ABC", "numeris turi baigtis skaitmenimis.")]
    [InlineData("12-A", "numeris turi baigtis skaitmenimis.")]
    [InlineData("INVOICE-2026-0001", "serija (dalis prieš galinius skaitmenis) ilgesnė nei 10 simbolių.")]
    [InlineData("SRS-0000", "galiniai skaitmenys turi sudaryti skaičių nuo 1 iki 2147483647.")]
    [InlineData("100", "galiniai skaitmenys turi sudaryti skaičių nuo 1 iki 2147483647.")]
    public void Refuses_numbers_it_cannot_split(string docnum, string expectedReason)
    {
        var split = DocNumberSplitter.Split(docnum, Date, out string reason);

        Assert.Null(split);
        Assert.Equal(expectedReason, reason);
    }

    [Fact]
    public void Different_pure_digit_numbers_never_share_a_serial_and_number()
    {
        var keys = new HashSet<string>();
        for (int i = 1; i <= 3000; i++)
        {
            foreach (string docnum in new[] { i.ToString(), "0" + i, "00" + i })
            {
                var split = DocNumberSplitter.Split(docnum, Date, out _);
                if (split == null) continue;
                Assert.Equal(docnum, split.DocNumber(Date));
                Assert.True(keys.Add(split.UniquenessKey(Date)), docnum);
            }
        }
    }
}
