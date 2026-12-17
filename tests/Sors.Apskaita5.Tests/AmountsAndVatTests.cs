using Sors.Apskaita5.Import;
using static Sors.Apskaita5.Tests.TestData;

namespace Sors.Apskaita5.Tests;

public class AmountsAndVatTests
{
    private static InvoiceInfo.InvoiceItemInfo SaleLine(string subtotal, string vat, string? quantity, string? unitprice, string vatpercent = "21")
    {
        decimal total = decimal.Parse(subtotal, System.Globalization.CultureInfo.InvariantCulture) + decimal.Parse(vat, System.Globalization.CultureInfo.InvariantCulture);
        string totalText = total.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        var doc = Doc.Sale().Set("subtotal", subtotal).Set("vat", vat).Set("total", totalText).ClearLines()
            .Line(("subtotal", subtotal), ("vat", vat), ("vatpercent", vatpercent), ("total", totalText), ("code", "5000"), ("vatclass", "PVM1"));
        if (quantity != null) doc.LineSet("quantity", quantity);
        if (unitprice != null) doc.LineSet("unitprice", unitprice);
        return Load(Doc.File(doc), InvoiceDirection.Sale).Single().InvoiceItems.Single();
    }

    [Theory]
    [InlineData("1234.56", "259.26", "1.23456", "1000.0000")] // Apskaita5 keeps 4 decimals: 1.2346 × 1000 = 1234.60
    [InlineData("-0.02", "0.00", "3", "-0.0050")]              // CRound(-0.015) = -0.01, not -0.02
    [InlineData("10.00", "2.10", null, "5.0000")]
    [InlineData("10.00", "2.10", "2", null)]
    [InlineData("10.00", "2.10", "3", "3.3333")]                // 9.9999 → 10.00 would round right,
    public void Falls_back_to_one_unit_at_subtotal_unless_apskaita5_reproduces_the_sum(string subtotal, string vat, string? quantity, string? unitprice)
    {
        var line = SaleLine(subtotal, vat, quantity, unitprice);

        double sum = double.Parse(subtotal, System.Globalization.CultureInfo.InvariantCulture);
        if (quantity == "3" && unitprice == "3.3333")
        {
            Assert.Equal(3.0, line.Ammount);        // ...so the printed quantity is kept
            Assert.Equal(3.3333, line.UnitValue);
        }
        else
        {
            Assert.Equal(1.0, line.Ammount);
            Assert.Equal(sum, line.UnitValue);
        }
        Assert.Equal(sum, line.Sum);
    }

    [Fact]
    public void Keeps_quantities_apskaita5_can_reproduce_including_its_rounding_of_halves()
    {
        var line = SaleLine("2.68", "0.56", "5", "0.5350"); // 2.675 rounds up in Apskaita5 too

        Assert.Equal(5.0, line.Ammount);
        Assert.Equal(0.535, line.UnitValue);
    }

    [Fact]
    public void Quantities_with_more_precision_than_apskaita5_fall_back_when_the_sum_moves()
    {
        var line = SaleLine("477.62", "100.30", "477.62", "1.0000");
        Assert.Equal(477.62, line.Ammount);

        line = SaleLine("10.00", "2.10", "0.333333", "30.0000"); // 0.3333 × 30 = 9.999 → 10.00
        Assert.Equal(0.3333, line.Ammount);

        line = SaleLine("33.33", "7.00", "0.33333", "100.0000"); // 0.3333 × 100 = 33.33 → kept
        Assert.Equal(0.3333, line.Ammount);
    }

    [Fact]
    public void Credit_notes_keep_negative_sums_with_a_positive_quantity()
    {
        var doc = Doc.Sale("s-k1", "SRSK-0007").Set("subtotal", "-200.00").Set("vat", "-42.00").Set("total", "-242.00")
            .LineSet("subtotal", "-200.00").LineSet("vat", "-42.00").LineSet("total", "-242.00").LineSet("unitprice", "-100.0000");

        var invoice = Load(Doc.File(doc), InvoiceDirection.Sale).Single();

        var line = invoice.InvoiceItems.Single();
        Assert.Equal(2.0, line.Ammount);
        Assert.Equal(-100.0, line.UnitValue);
        Assert.Equal(-200.0, line.Sum);
        Assert.Equal(-42.0, line.SumVat);
        Assert.Equal(-242.0, invoice.SumTotal);
        Assert.Equal("SRSK-", invoice.Serial);
        Assert.Equal(7, invoice.Number);
    }

    [Fact]
    public void Credit_note_with_a_negative_quantity_is_normalised()
    {
        var doc = Doc.Purchase().Set("subtotal", "-50.00").Set("vat", "-10.50").Set("total", "-60.50")
            .LineSet("subtotal", "-50.00").LineSet("vat", "-10.50").LineSet("total", "-60.50")
            .LineSet("quantity", "-5").LineSet("unitprice", "10");

        var line = Load(Doc.File(doc), InvoiceDirection.Purchase).Single().InvoiceItems.Single();

        Assert.Equal(5.0, line.Ammount);
        Assert.Equal(-10.0, line.UnitValue);
    }

    [Fact]
    public void Foreign_currency_converts_the_ecb_rate_to_apskaita5_semantics()
    {
        var doc = Doc.Purchase().Set("currency", "USD").Set("basecurrency", "EUR").Set("currencyrate", "1.085000");

        var invoice = Load(Doc.File(doc), InvoiceDirection.Purchase).Single();

        Assert.Equal("USD", invoice.CurrencyCode);
        Assert.Equal("USD", invoice.Payer.CurrencyCode);
        Assert.Equal(0.921659, invoice.CurrencyRate); // EUR per 1 USD
        var line = invoice.InvoiceItems.Single();
        Assert.Equal(92.17, line.SumLTL);
        Assert.Equal(19.35, line.SumVatLTL);
        Assert.Equal(111.52, invoice.SumTotalLTL);
    }

    [Fact]
    public void Foreign_currency_without_a_rate_leaves_it_to_apskaita5()
    {
        var invoice = Load(Doc.File(Doc.Purchase().Set("currency", "usd")), InvoiceDirection.Purchase).Single();

        Assert.Equal("USD", invoice.CurrencyCode);
        Assert.Equal(0.0, invoice.CurrencyRate);
        Assert.Equal(0.0, invoice.SumLTL);
    }

    [Fact]
    public void A_missing_currency_is_the_base_currency()
    {
        var invoice = Load(Doc.File(Doc.Purchase().Remove("currency")), InvoiceDirection.Purchase).Single();

        Assert.Equal("EUR", invoice.CurrencyCode);
        Assert.Equal(1.0, invoice.CurrencyRate);
    }

    [Theory]
    [InlineData("0", "netinkamas valiutos kursas „0“ (turi būti teigiamas skaičius).")]
    [InlineData("abc", "netinkama <currencyrate> reikšmė „abc“.")]
    public void Bad_rates_are_errors(string rate, string message)
    {
        var doc = Doc.Purchase().Set("currency", "USD").Set("basecurrency", "EUR").Set("currencyrate", rate);

        Assert.Contains(message, ImportFails(Doc.File(doc), InvoiceDirection.Purchase).Message);
    }

    [Fact]
    public void Vat_far_from_the_rate_is_refused_like_apskaita5_would()
    {
        var doc = Doc.Purchase().Set("vat", "10.00").Set("total", "110.00").LineSet("vat", "10.00").LineSet("total", "110.00");

        Assert.Contains("1-a eilutė: PVM suma 10.00 skiriasi nuo 21.00 % nuo 100.00 (21.00) daugiau nei 10,00",
            ImportFails(Doc.File(doc), InvoiceDirection.Purchase).Message);
    }

    [Fact]
    public void Vat_at_a_zero_rate_is_refused()
    {
        var doc = Doc.Purchase().LineSet("vatpercent", "0");

        Assert.Contains("PVM suma 21.00, bet PVM tarifas 0 %.", ImportFails(Doc.File(doc), InvoiceDirection.Purchase).Message);
    }

    [Fact]
    public void Zero_vat_at_a_positive_rate_is_booked_at_zero_percent()
    {
        var doc = Doc.Purchase().Set("vat", "0.00").Set("total", "100.00").LineSet("vat", "0.00").LineSet("total", "100.00");

        Assert.Equal(0.0, Load(Doc.File(doc), InvoiceDirection.Purchase).Single().InvoiceItems[0].VatRate);
    }

    [Fact]
    public void Inconsistent_line_totals_and_extra_decimals_are_errors()
    {
        var doc = Doc.Purchase().LineSet("total", "120.00");
        Assert.Contains("1-a eilutė: suma su PVM 120.00 nelygi sumai be PVM 100.00 ir PVM 21.00 sumai.",
            ImportFails(Doc.File(doc), InvoiceDirection.Purchase).Message);

        doc = Doc.Purchase().LineSet("subtotal", "100.001");
        Assert.Contains("<subtotal> reikšmė 100.001 turi daugiau nei 2 skaitmenis po kablelio.",
            ImportFails(Doc.File(doc), InvoiceDirection.Purchase).Message);
    }
}
