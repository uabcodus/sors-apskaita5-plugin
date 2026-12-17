using Sors.Apskaita5.Import;
using static Sors.Apskaita5.Tests.TestData;

namespace Sors.Apskaita5.Tests;

public class SalesImportTests
{
    [Fact]
    public void Imports_the_format_md_example()
    {
        var invoice = Assert.Single(Load(Fixture("format-example.xml"), InvoiceDirection.Sale));

        Assert.Equal("sors0b6c…", invoice.ID);
        Assert.Equal("SRS-", invoice.Serial);
        Assert.Equal(42, invoice.Number);
        Assert.Equal(5, invoice.NumbersInInvoice);
        Assert.False(invoice.AddDateToNumberOptionWasUsed);
        Assert.Equal("SRS-00042", invoice.Serial + invoice.FullNumber);

        Assert.Equal("123456789", invoice.Payer.Code);
        Assert.True(invoice.Payer.IsClient);
        Assert.False(invoice.Payer.IsSupplier);
        Assert.Equal("Buyer UAB", invoice.Payer.Name);

        var line = Assert.Single(invoice.InvoiceItems);
        Assert.Equal(5000, line.AccountIncome);
        Assert.Equal(4492, line.AccountVat);
        Assert.Equal("Konsultacijos", line.NameInvoice);
        Assert.Equal("val.", line.MeasureUnit);
        Assert.Equal(2.0, line.Ammount);
        Assert.Equal(100.0, line.UnitValue);
        Assert.Equal(200.0, line.Sum);
        Assert.Equal(42.0, line.SumVat);
        Assert.Equal("S-PVM1", line.VatDDeclarationSchemaID);
    }

    [Fact]
    public void Maps_the_buyer_iban_on_sales()
    {
        Assert.Equal("LT601010012345678901", Load(Doc.File(Doc.Sale()), InvoiceDirection.Sale).Single().Payer.BankAccount);
    }

    [Fact]
    public void Unsplittable_numbers_are_reported()
    {
        var ex = ImportFails(Doc.File(Doc.Sale(docnum: "SĄSKAITA")), InvoiceDirection.Sale);

        Assert.Contains("Sąskaita 2026-12-01 Nr. SĄSKAITA, Pirkėjas UAB (123456789): numerio „SĄSKAITA“ nepavyksta išskaidyti į Apskaita5 seriją ir numerį: numeris turi baigtis skaitmenimis.", ex.Message);
    }

    [Fact]
    public void Two_sales_with_the_same_serial_and_number_are_reported()
    {
        var ex = ImportFails(Doc.File(Doc.Sale("s-1", "SRS-0042"), Doc.Sale("s-2", "SRS-42")), InvoiceDirection.Sale);

        Assert.Contains("serija „SRS-“ ir numeris 42 faile pasikartoja (taip pat sąskaitoje Nr. SRS-0042).", ex.Message);
    }

    [Fact]
    public void Buyers_without_a_code_get_a_local_code()
    {
        var doc = Doc.Sale().Remove("buyercode").Set("buyerisperson", "true").Set("buyerid", "b-77");

        var payer = Load(Doc.File(doc), InvoiceDirection.Sale).Single().Payer;

        Assert.Equal("SORSB77", payer.Code);
        Assert.True(payer.IsCodeLocal);
    }

    [Fact]
    public void Sales_without_a_vat_account_leave_it_to_apskaita5()
    {
        var options = Options(InvoiceDirection.Sale);
        options.DefaultVatAccount = 0; // the dialog allows this when the company has no VAT code

        Assert.Equal(0, Load(Doc.File(Doc.Sale()), InvoiceDirection.Sale, options).Single().InvoiceItems[0].AccountVat);
    }
}
