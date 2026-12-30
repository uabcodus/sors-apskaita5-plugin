using System.Text;
using Sors.Apskaita5.Import;
using static Sors.Apskaita5.Tests.TestData;

namespace Sors.Apskaita5.Tests;

public class HostChecksInOneListTests
{
    private static List<InvoiceInfo.InvoiceInfo> Load(string xml, Action<List<ReadInvoice>> hostChecks, InvoiceDirection direction = InvoiceDirection.Purchase)
        => InvoiceImporter.Import(new MemoryStream(Encoding.UTF8.GetBytes(xml)), Options(direction), Lookups(), hostChecks);

    [Fact]
    public void Errors_of_the_file_and_of_the_host_come_in_one_list_in_file_order()
    {
        // Apskaita5's refusals used to appear only once the file itself had no errors left.
        string file = Doc.File(Doc.Purchase("p-1", "AB-1"), Doc.Purchase("p-2", "AB-2").LineSet("code", "9999"), Doc.Purchase("p-3", "AB-3"));

        var ex = Assert.Throws<InvoiceImportException>(() => Load(file, read =>
        {
            foreach (var invoice in read) invoice.Errors.Add("laikotarpis uždarytas " + invoice.Info.ID);
        }));

        Assert.Equal(4, ex.Errors.Count);
        Assert.Contains("Nr. AB-1", ex.Errors[0]);
        Assert.EndsWith("uždarytas ivskp-1", ex.Errors[0]);
        Assert.Contains("kodas „9999“", ex.Errors[1]);
        Assert.EndsWith("uždarytas ivskp-2", ex.Errors[2]);
        Assert.Contains("Nr. AB-2", ex.Errors[2]);
        Assert.EndsWith("uždarytas ivskp-3", ex.Errors[3]);
    }

    [Fact]
    public void The_host_gets_an_invoice_with_a_bad_line_marked_incomplete_and_without_that_line()
    {
        string file = Doc.File(Doc.Purchase("p-1", "AB-1"),
            Doc.Purchase("p-2", "AB-2").Line(("subtotal", "50.00"), ("vat", "10.50"), ("vatpercent", "21.00"), ("total", "60.50"), ("code", "9999"), ("name", "Bloga"), ("vatclass", "PVM1")),
            Doc.Purchase("p-3", "AB-3").LineSet("vatclass", "PVM99"), Doc.Purchase("p-4", "AB-4").LineSet("vatclass", "PVM99"));
        List<ReadInvoice>? seen = null;

        Assert.Throws<InvoiceImportException>(() => Load(file, read => seen = read));

        Assert.Equal(new[] { true, false, false, false }, seen!.Select(invoice => invoice.IsComplete));
        Assert.Equal(new[] { 1, 1, 0, 0 }, seen!.Select(invoice => invoice.Info.InvoiceItems.Count));
    }

    [Fact]
    public void An_invoice_without_a_usable_date_number_or_counterparty_is_not_looked_up()
    {
        string file = Doc.File(Doc.Sale("s-1", "SRS-1").Set("date", "2026-13-01"), Doc.Sale("s-2", "BE-NUMERIO"),
            Doc.Sale("s-3", "SRS-3").Set("buyername", ""), Doc.Sale("s-4", "SRS-4").Set("duedate", "rytoj"));
        List<ReadInvoice>? seen = null;

        var ex = Assert.Throws<InvoiceImportException>(() => Load(file, read => seen = read, InvoiceDirection.Sale));

        Assert.Equal("sorss-4", Assert.Single(seen!).Info.ID);
        Assert.Equal(4, ex.Errors.Count);
    }

    [Fact]
    public void A_duplicate_number_is_found_even_when_the_first_invoice_has_a_bad_line()
    {
        string file = Doc.File(Doc.Sale("s-1", "SRS-1").LineSet("code", "9999"), Doc.Sale("s-2", "SRS-1"));

        var ex = Assert.Throws<InvoiceImportException>(() => Load(file, _ => { }, InvoiceDirection.Sale));

        Assert.Contains(ex.Errors, error => error.Contains("faile pasikartoja"));
        Assert.Contains(ex.Errors, error => error.Contains("9999"));
    }

    [Fact]
    public void Nothing_is_refused_when_the_host_finds_nothing()
    {
        Assert.Equal(2, Load(Doc.File(Doc.Purchase("p-1", "AB-1"), Doc.Purchase("p-2", "AB-2")), read => Assert.All(read, invoice => Assert.True(invoice.IsComplete))).Count);
    }
}
