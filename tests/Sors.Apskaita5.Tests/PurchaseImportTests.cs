using Sors.Apskaita5.Import;
using static Sors.Apskaita5.Tests.TestData;

namespace Sors.Apskaita5.Tests;

public class PurchaseImportTests
{
    [Fact]
    public void Maps_a_purchase_with_the_seller_as_supplier()
    {
        var invoice = Assert.Single(Load(Doc.File(Doc.Purchase()), InvoiceDirection.Purchase));

        Assert.Equal("ivskp-1", invoice.ID);
        Assert.Equal(new DateTime(2026, 12, 1), invoice.Date);
        Assert.Equal("AB-123", invoice.FullNumber);
        Assert.Equal("Gauta sąskaita faktūra", invoice.Content);
        Assert.Equal("EUR", invoice.CurrencyCode);
        Assert.Equal(1.0, invoice.CurrencyRate);
        Assert.Equal(100.0, invoice.Sum);
        Assert.Equal(21.0, invoice.SumVat);
        Assert.Equal(121.0, invoice.SumTotal);
        Assert.Equal(121.0, invoice.SumTotalLTL);

        Assert.Equal(Partner, invoice.Payer.Code);
        Assert.False(invoice.Payer.IsCodeLocal);
        Assert.True(invoice.Payer.IsSupplier);
        Assert.False(invoice.Payer.IsClient);
        Assert.Equal("Tiekėjas UAB", invoice.Payer.Name);
        Assert.Equal("LT123456789", invoice.Payer.CodeVAT);
        Assert.Equal("LT121000011101001000", invoice.Payer.BankAccount);
        Assert.Equal("LT", invoice.Payer.CountryCode);

        var line = Assert.Single(invoice.InvoiceItems);
        Assert.Equal(6000, line.AccountIncome);
        Assert.Equal("Biuro prekės", line.NameInvoice);
        Assert.Equal(1.0, line.Ammount);
        Assert.Equal(100.0, line.UnitValue);
        Assert.Equal(21.0, line.VatRate);
        Assert.Equal("P-PVM1", line.VatDDeclarationSchemaID);
        Assert.Equal(string.Empty, line.ServiceCode);
    }

    [Fact]
    public void Books_vat_of_account_lines_to_the_dialog_vat_account_not_the_cost_account()
    {
        // ivesk.lt passed defaultAccount where MapInvoiceItems expected defaultVatAccount.
        var options = Options(InvoiceDirection.Purchase);
        options.DefaultAccount = 6000;
        options.DefaultVatAccount = 2440;

        var line = Load(Doc.File(Doc.Purchase()), InvoiceDirection.Purchase, options).Single().InvoiceItems.Single();

        Assert.Equal(2440, line.AccountVat);
    }

    [Fact]
    public void Service_lines_use_the_service_purchase_side()
    {
        var doc = Doc.Purchase().ClearLines().Line(("subtotal", "100.00"), ("vat", "21.00"), ("vatpercent", "21"),
            ("total", "121.00"), ("code", "kons"));

        var line = Load(Doc.File(doc), InvoiceDirection.Purchase).Single().InvoiceItems.Single();

        Assert.Equal(6110, line.AccountIncome);
        Assert.Equal(2441, line.AccountVat);
        Assert.Equal("KONS", line.ServiceCode);
        Assert.Equal("Konsultavimo paslaugos", line.NameInvoice);
        Assert.Equal("val.", line.MeasureUnit);
        Assert.Equal(string.Empty, line.VatDDeclarationSchemaID); // the host then uses the service's schema
    }

    [Fact]
    public void A_service_without_a_purchase_account_is_an_error()
    {
        var doc = Doc.Purchase().LineSet("code", "PARD");

        var ex = ImportFails(Doc.File(doc), InvoiceDirection.Purchase);

        Assert.Contains("1-a eilutė: paslaugai „Tik pardavimas“ nenurodyta pirkimų (sąnaudų) sąskaita.", ex.Message);
    }

    [Fact]
    public void Lines_without_a_code_take_the_dialog_default_account()
    {
        var options = Options(InvoiceDirection.Purchase);
        options.DefaultAccount = 6000;
        var doc = Doc.Purchase().LineSet("code", null);

        Assert.Equal(6000, Load(Doc.File(doc), InvoiceDirection.Purchase, options).Single().InvoiceItems.Single().AccountIncome);
        Assert.Contains("nenurodytas paslaugos ar sąskaitos kodas", ImportFails(Doc.File(doc), InvoiceDirection.Purchase).Message);
    }

    [Fact]
    public void Unknown_account_codes_are_errors()
    {
        var ex = ImportFails(Doc.File(Doc.Purchase().LineSet("code", "6999")), InvoiceDirection.Purchase);

        Assert.Contains("kodas „6999“ nėra nei Apskaita5 paslaugos kodas, nei sąskaitų plano sąskaita.", ex.Message);
    }

    [Fact]
    public void Long_units_are_cut_to_the_purchase_column_width()
    {
        var doc = Doc.Purchase().LineSet("unit", "kilogramai ir daugiau");

        Assert.Equal("kilogramai", Load(Doc.File(doc), InvoiceDirection.Purchase).Single().InvoiceItems.Single().MeasureUnit);
    }

    [Fact]
    public void Line_names_fall_back_to_the_default_line_content_then_the_invoice_content()
    {
        var doc = Doc.Purchase().LineSet("name", null);
        var options = Options(InvoiceDirection.Purchase);

        Assert.Equal("Gauta sąskaita faktūra", Load(Doc.File(doc), InvoiceDirection.Purchase, options).Single().InvoiceItems[0].NameInvoice);
        options.DefaultLineContent = "Prekės";
        Assert.Equal("Prekės", Load(Doc.File(doc), InvoiceDirection.Purchase, options).Single().InvoiceItems[0].NameInvoice);
    }

    [Fact]
    public void Internal_comments_keep_the_ivesk_notes_and_drop_a_url_that_does_not_fit()
    {
        var doc = Doc.Purchase().Set("duedate", "2026-12-15").Set("ordernum", "PO-1").Set("report2isaf", "false")
            .Set("url", "https://sors.lt/f/1");
        Assert.Equal("Apmokėjimo terminas - 2026-12-15. Užsakymo Nr. PO-1. Neteikiama ISAF. Sąskaitos failas internete: https://sors.lt/f/1.",
            Load(Doc.File(doc), InvoiceDirection.Purchase).Single().CommentsInternal);

        doc.Set("url", "https://sors.lt/f/1?sig=" + new string('x', 300));
        Assert.Equal("Apmokėjimo terminas - 2026-12-15. Užsakymo Nr. PO-1. Neteikiama ISAF.",
            Load(Doc.File(doc), InvoiceDirection.Purchase).Single().CommentsInternal);
    }

    [Fact]
    public void Non_vat_payer_files_book_gross_sums_at_zero_rate()
    {
        var doc = Doc.Purchase().Set("separatevat", "false").Set("subtotal", "121.00").Set("vat", "0").Set("total", "121.00")
            .ClearLines().Line(("subtotal", "121.00"), ("vat", "0.00"), ("vatpercent", "21.00"), ("total", "121.00"),
                ("code", "6000"), ("vatclass", "PVM100"));

        var invoice = Load(Doc.File(doc), InvoiceDirection.Purchase).Single();

        var line = invoice.InvoiceItems.Single();
        Assert.Equal(0.0, line.VatRate);
        Assert.Equal(0.0, line.SumVat);
        Assert.Equal(121.0, line.Sum);
        Assert.Equal("PVM100", line.VatDDeclarationSchemaID);
        Assert.Contains("PVM įtrauktas į bendrą sumą.", invoice.CommentsInternal);
    }

    [Fact]
    public void Zero_lines_are_skipped_because_apskaita5_cannot_store_them()
    {
        var doc = Doc.Purchase().Line(("subtotal", "0.00"), ("vat", "0.00"), ("vatpercent", "21"), ("total", "0.00"), ("code", "6000"));

        Assert.Single(Load(Doc.File(doc), InvoiceDirection.Purchase).Single().InvoiceItems);
    }

    [Fact]
    public void A_missing_supplier_code_gets_a_stable_local_code_from_the_supplier_id()
    {
        var doc = Doc.Purchase().Remove("sellercode").Set("sellerisperson", "true").Set("sellerid", "0b6c4f1e-77aa-4d1b-9c55-123456789abc");

        var payer = Load(Doc.File(doc), InvoiceDirection.Purchase).Single().Payer;

        Assert.Equal("SORS0B6C4F1E77AA4D1B", payer.Code);
        Assert.True(payer.IsCodeLocal);
        Assert.True(payer.IsNaturalPerson);
    }
}
