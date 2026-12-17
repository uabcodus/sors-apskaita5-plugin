using Sors.Apskaita5.Import;
using static Sors.Apskaita5.Tests.TestData;

namespace Sors.Apskaita5.Tests;

public class FileLevelTests
{
    [Fact]
    public void A_mixed_file_gives_each_adapter_its_own_direction()
    {
        string xml = Doc.File(Doc.Purchase(), Doc.Sale(), Doc.Purchase("p-2", "AB-124"));

        Assert.Equal(new[] { "ivskp-1", "ivskp-2" }, Load(xml, InvoiceDirection.Purchase).Select(i => i.ID));
        Assert.Equal(new[] { "sorss-1" }, Load(xml, InvoiceDirection.Sale).Select(i => i.ID));
    }

    [Fact]
    public void Direction_is_inferred_from_the_codes_when_absent()
    {
        string xml = Doc.File(Doc.Purchase().Remove("direction"), Doc.Sale().Remove("direction"));

        Assert.Single(Load(xml, InvoiceDirection.Purchase));
        Assert.Single(Load(xml, InvoiceDirection.Sale));
    }

    [Fact]
    public void A_direction_that_contradicts_the_codes_is_an_error()
    {
        var ex = ImportFails(Doc.File(Doc.Purchase().Set("direction", "sale")), InvoiceDirection.Purchase);

        Assert.Contains("<direction> yra „sale“, bet įmonės kodas 304000000 sutampa su pirkėjo kodu.", ex.Message);
    }

    [Fact]
    public void A_file_for_another_company_names_the_codes_it_holds()
    {
        var options = Options(InvoiceDirection.Purchase);
        options.CompanyCode = "300000001";

        var ex = ImportFails(Doc.File(Doc.Purchase(), Doc.Sale()), InvoiceDirection.Purchase, options);

        Assert.Equal("Faile nėra gautų sąskaitų įmonei, kurios kodas 300000001: gautos sąskaitos pirkėjo kodas (buyercode) turi sutapti su įmonės kodu. Faile rasti pirkėjų kodai: 304000000, 123456789; pardavėjų kodai: 123456789, 304000000.",
            ex.Message);
    }

    [Fact]
    public void A_sales_only_file_points_the_purchase_import_at_the_sales_adapter()
    {
        var ex = ImportFails(Doc.File(Doc.Sale()), InvoiceDirection.Purchase);

        Assert.EndsWith("Faile yra išrašytų sąskaitų (1) – jas importuokite pažymėję „Išrašytos Sąskaitos“ ir pasirinkę adapterį „sors.lt - gautų ir siunčiamų sąskaitų adapteris“.", ex.Message);
    }

    [Fact]
    public void An_empty_file_returns_nothing_and_lets_apskaita5_say_so()
    {
        Assert.Empty(Load(Doc.File(), InvoiceDirection.Purchase));
    }

    [Theory]
    [InlineData("2")]
    [InlineData("2.0")]
    public void Refuses_an_unknown_major_version(string version)
    {
        var ex = ImportFails(Doc.FileWithRoot($"<documents format=\"sors\" version=\"{version}\">", Doc.Purchase()), InvoiceDirection.Purchase);

        Assert.Equal($"Failo formato versija {version} šio sors įskiepio nepalaikoma (palaikoma 1 versija). Atnaujinkite sors įskiepį Apskaita5 programai.", ex.Message);
    }

    [Fact]
    public void Accepts_a_minor_version_of_1()
    {
        Assert.Single(Load(Doc.FileWithRoot("<documents format=\"sors\" version=\"1.3\">", Doc.Purchase()), InvoiceDirection.Purchase));
    }

    [Fact]
    public void Rejects_files_that_are_not_invoice_xml()
    {
        Assert.StartsWith("Failas nėra tinkamas XML failas:", ImportFails("not xml", InvoiceDirection.Purchase).Message);
        Assert.Equal("Failas nėra sors (ivesk.lt) sąskaitų failas: pagrindinis elementas yra <invoices>, o turi būti <documents>.",
            ImportFails("<invoices/>", InvoiceDirection.Purchase).Message);
    }

    [Fact]
    public void Collects_every_error_in_the_file_with_the_invoice_it_belongs_to()
    {
        string xml = Doc.File(
            Doc.Purchase("p-1", "AB-1").LineSet("code", "9999"),
            Doc.Purchase("p-2", "AB-2").Set("date", "2026-13-01"),
            Doc.Purchase("", "AB-3"),
            Doc.Purchase("p-4", "AB-4").LineSet("total", "120.00"),
            Doc.Purchase("p-5", "AB-5"));

        var ex = ImportFails(xml, InvoiceDirection.Purchase);

        Assert.Equal(new[]
        {
            "Sąskaita 2026-12-01 Nr. AB-1, Tiekėjas UAB (123456789): 1-a eilutė: kodas „9999“ nėra nei Apskaita5 paslaugos kodas, nei sąskaitų plano sąskaita.",
            "Sąskaita 2026-13-01 Nr. AB-2, Tiekėjas UAB (123456789): netinkama <date> reikšmė „2026-13-01“.",
            "Sąskaita 2026-12-01 Nr. AB-3, Tiekėjas UAB (123456789): nenurodyta privaloma reikšmė <id>.",
            "Sąskaita 2026-12-01 Nr. AB-4, Tiekėjas UAB (123456789): 1-a eilutė: suma su PVM 120.00 nelygi sumai be PVM 100.00 ir PVM 21.00 sumai.",
        }, ex.Errors);
        Assert.StartsWith("Importuojamame faile rasta klaidų (4), todėl nė viena sąskaita neimportuota:\r\n- Sąskaita 2026-12-01 Nr. AB-1", ex.Message);
    }

    [Fact]
    public void Header_totals_that_differ_from_the_lines_by_cents_do_not_block_the_import()
    {
        // sors writes the header from the printed totals and the lines from line sums; Apskaita5
        // recomputes the invoice sums from the lines, so the header is informational only.
        var doc = Doc.Purchase().Set("subtotal", "100.01").Set("vat", "20.99").Set("total", "121.01");

        var invoice = Load(Doc.File(doc), InvoiceDirection.Purchase).Single();

        Assert.Equal(100.0, invoice.Sum);
        Assert.Equal(21.0, invoice.SumVat);
        Assert.Equal(121.0, invoice.SumTotal);
    }

    [Fact]
    public void Lists_at_most_40_errors()
    {
        var docs = Enumerable.Range(1, 45).Select(i => Doc.Purchase("p-" + i, "AB-" + i).LineSet("code", "9999")).ToArray();

        var ex = ImportFails(Doc.File(docs), InvoiceDirection.Purchase);

        Assert.Equal(45, ex.Errors.Count);
        Assert.EndsWith("… ir dar 5 klaidų.", ex.Message);
    }

    [Fact]
    public void Repeated_ids_are_an_error()
    {
        var ex = ImportFails(Doc.File(Doc.Purchase("p-1", "AB-1"), Doc.Purchase("P-1", "AB-2")), InvoiceDirection.Purchase);

        Assert.Contains("identifikatorius (id) „P-1“ faile pasikartoja", ex.Message);
    }

    [Fact]
    public void Old_ivesk_files_still_import_as_purchases()
    {
        var invoices = Load(Fixture("ivesk-legacy.xml"), InvoiceDirection.Purchase);

        var invoice = Assert.Single(invoices); // the second document belongs to another company
        Assert.Equal("ivsk87412", invoice.ID);
        Assert.Equal("TLK 0045871", invoice.FullNumber);
        Assert.Equal("111222333", invoice.Payer.Code);
        Assert.Equal(new[] { 6110L, 6110L }, invoice.InvoiceItems.Select(i => i.AccountIncome));
        Assert.Equal(new[] { "P-PVM1", "" }, invoice.InvoiceItems.Select(i => i.VatDDeclarationSchemaID));
        Assert.Equal(new[] { "Gauta sąskaita faktūra", "Konsultavimo paslaugos" }, invoice.InvoiceItems.Select(i => i.NameInvoice));
        Assert.Equal(150.5, invoice.Sum);
        Assert.Equal(31.61, invoice.SumVat);
        Assert.Equal("Apmokėjimo terminas - 2025-03-28. Užsakymo Nr. PO-77. Sąskaitos failas internete: https://ivesk.lt/d/87412.", invoice.CommentsInternal);
    }

    [Fact]
    public void Ivesk_files_hold_no_sales()
    {
        var ex = ImportFails(Fixture("ivesk-legacy.xml"), InvoiceDirection.Sale);

        Assert.StartsWith("Faile nėra išrašytų sąskaitų įmonei, kurios kodas 304000000", ex.Message);
    }
}
