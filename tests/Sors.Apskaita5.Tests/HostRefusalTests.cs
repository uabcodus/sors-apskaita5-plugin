using Sors.Apskaita5.Import;
using Sors.Apskaita5.Import.Mapping;
using static Sors.Apskaita5.Tests.TestData;

namespace Sors.Apskaita5.Tests;

// Invoices Apskaita5 refuses only while saving, where its SQLite rollback can leave the transaction
// open and lose everything entered afterwards, so the plugin has to stop them first
public class HostRefusalTests
{
    private static Doc Sale(params (string Net, string Vat, string Rate)[] lines)
    {
        var doc = Doc.Sale().Remove("subtotal").Remove("vat").Remove("total").ClearLines();
        foreach (var (net, vat, rate) in lines)
            doc.Line(("subtotal", net), ("vat", vat), ("vatpercent", rate), ("code", "5000"), ("vatclass", "PVM1"));
        return doc;
    }

    [Fact]
    public void An_invoice_whose_lines_cancel_out_is_refused()
    {
        var error = ImportFails(Doc.File(Sale(("100.00", "21.00", "21"), ("-100.00", "-21.00", "21"))), InvoiceDirection.Sale);

        Assert.Contains("Nr. SRS-00042", error.Message);
        Assert.Contains("suma be PVM lygi 0", Assert.Single(error.Errors));
    }

    [Fact]
    public void A_sum_that_cancels_out_only_nearly_is_kept()
    {
        var invoice = Load(Doc.File(Sale(("0.10", "0.02", "21"), ("0.20", "0.04", "21"), ("-0.29", "-0.06", "21"))), InvoiceDirection.Sale).Single();

        Assert.Equal(0.01, invoice.Sum, 6);
    }

    [Theory]
    [InlineData("-1.00", "0.21")]
    [InlineData("1.00", "-0.21")]
    public void Vat_against_the_sign_of_the_sum_is_refused(string net, string vat)
    {
        var error = ImportFails(Doc.File(Sale(("100.00", "21.00", "21"), (net, vat, "21"))), InvoiceDirection.Sale);

        Assert.Contains("2-a eilutė", Assert.Single(error.Errors));
        Assert.Contains("skirtingų ženklų", error.Message);
    }

    [Theory]
    [InlineData("0.02", true)]  // 0.02 / 4.2541 = 0.0047 EUR
    [InlineData("0.03", false)] // 0.0071 EUR
    [InlineData("-0.02", true)]
    public void A_foreign_currency_line_worth_nothing_in_euros_is_refused(string net, bool refused)
    {
        string file = Doc.File(Sale(("100.00", "21.00", "21"), (net, "0.00", "21"))
            .Set("currency", "PLN").Set("basecurrency", "EUR").Set("currencyrate", "4.2541"));

        if (refused)
        {
            var error = ImportFails(file, InvoiceDirection.Sale);
            Assert.Contains("2-a eilutė: eilutės suma " + net + " PLN eurais yra 0,00", Assert.Single(error.Errors));
        }
        else Assert.Equal(2, Load(file, InvoiceDirection.Sale).Single().InvoiceItems.Count);
    }

    [Fact]
    public void A_small_line_without_a_rate_in_the_file_is_left_to_apskaita5()
    {
        string file = Doc.File(Sale(("100.00", "21.00", "21"), ("0.02", "0.00", "21")).Set("currency", "PLN"));

        Assert.Equal(2, Load(file, InvoiceDirection.Sale).Single().InvoiceItems.Count);
    }

    // the dialog's own arithmetic: 9.22 net and 1.94 VAT are booked against 11.15, a cent too little
    [Theory]
    [InlineData("10.00", "2.10", 0.921659)]
    [InlineData("-10.00", "-2.10", 0.921659)]
    public void Base_currency_totals_equal_net_plus_vat_after_the_dialog_applied_the_rate(string net, string vat, double rate)
    {
        var invoices = Load(Doc.File(Sale((net, vat, "21")).Set("currency", "USD")), InvoiceDirection.Sale);
        var item = invoices.Single().InvoiceItems.Single();
        item.SumLTL = item.Sum * rate;
        item.SumVatLTL = item.SumVat * rate;
        item.SumTotalLTL = item.SumTotal * rate;
        double booked = Math.Round(HostRounding.CRound(item.SumLTL) + HostRounding.CRound(item.SumVatLTL), 2);
        Assert.NotEqual(booked, HostRounding.CRound(item.SumTotalLTL)); // the case is a real mismatch

        BaseCurrencyTotals.Reconcile(invoices);

        Assert.Equal(booked, item.SumTotalLTL);
        Assert.Equal(booked, invoices.Single().SumTotalLTL);
    }

    [Fact]
    public void A_line_the_banks_rate_makes_worthless_is_named()
    {
        var invoice = Load(Doc.File(Sale(("100.00", "21.00", "21"), ("0.01", "0.00", "21")).LineSet("name", "Apvalinimas")
            .Set("currency", "PLN")), InvoiceDirection.Sale).Single();
        foreach (var item in invoice.InvoiceItems) item.SumLTL = item.Sum * 0.235067;

        Assert.Equal("eilutės „Apvalinimas“ suma 0.01 PLN eurais yra 0,00 – Apskaita5 tokios eilutės neišsaugo.",
            Assert.Single(BaseCurrencyTotals.WorthlessLines(invoice)));
    }

    [Fact]
    public void Base_currency_invoices_keep_their_totals()
    {
        var invoices = Load(Doc.File(Doc.Sale()), InvoiceDirection.Sale);

        BaseCurrencyTotals.Reconcile(invoices);

        Assert.Equal(242.0, invoices.Single().InvoiceItems.Single().SumTotalLTL);
    }

    [Fact]
    public void A_mapped_invoice_is_named_as_in_the_file()
    {
        Assert.Equal("Sąskaita 2026-12-01 Nr. SRS-00042, Pirkėjas UAB (123456789)",
            InvoiceImporter.Context(Load(Doc.File(Doc.Sale()), InvoiceDirection.Sale).Single()));
        Assert.Equal("Sąskaita 2026-12-01 Nr. AB-123, Tiekėjas UAB (123456789)",
            InvoiceImporter.Context(Load(Doc.File(Doc.Purchase()), InvoiceDirection.Purchase).Single()));
    }
}
