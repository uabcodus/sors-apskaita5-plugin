using Sors.Apskaita5.Import;
using static Sors.Apskaita5.Tests.TestData;

namespace Sors.Apskaita5.Tests;

public class VatSchemaTests
{
    private static string SchemaOf(InvoiceDirection direction, ImportLookups lookups, string? vatclass = "PVM1", ImportOptions? options = null)
    {
        var doc = direction == InvoiceDirection.Sale ? Doc.Sale() : Doc.Purchase();
        doc.LineSet("vatclass", vatclass);
        return Load(Doc.File(doc), direction, options, lookups).Single().InvoiceItems.Single().VatDDeclarationSchemaID;
    }

    [Fact]
    public void A_tax_code_shared_by_purchase_and_sales_schemas_resolves_by_direction()
    {
        // ivesk.lt took the first schema with the tax code: the sales one, for purchases too.
        Assert.Equal("P-PVM1", SchemaOf(InvoiceDirection.Purchase, Lookups()));
        Assert.Equal("S-PVM1", SchemaOf(InvoiceDirection.Sale, Lookups()));
    }

    [Fact]
    public void Prefers_a_direction_specific_schema_over_an_all_purpose_one_and_a_matching_rate()
    {
        var lookups = Lookups();
        lookups.VatSchemas.Insert(0, new VatSchemaRecord { Id = 10, Name = "Bendra", TaxCode = "PVM1", ExternalCode = "A-PVM1", TradedType = SchemaTradedType.All, VatRate = 21 });
        lookups.VatSchemas.Insert(0, new VatSchemaRecord { Id = 11, Name = "Pirkimas 9", TaxCode = "PVM1", ExternalCode = "P9", TradedType = SchemaTradedType.Purchases, VatRate = 9 });
        lookups.VatSchemas.Insert(0, new VatSchemaRecord { Id = 12, Name = "Senas", TaxCode = "PVM1", ExternalCode = "OLD", TradedType = SchemaTradedType.Purchases, VatRate = 21, IsObsolete = true });

        Assert.Equal("P-PVM1", SchemaOf(InvoiceDirection.Purchase, lookups));
    }

    [Fact]
    public void Refuses_a_schema_whose_external_code_apskaita5_would_resolve_to_a_sales_schema()
    {
        var lookups = new ImportLookups();
        lookups.AddAccount(6000);
        lookups.VatSchemas.Add(new VatSchemaRecord { Id = 1, Name = "Debetinė sąskaita", TaxCode = "PVM1", ExternalCode = "PVM1", TradedType = SchemaTradedType.Sales, VatRate = 21 });
        lookups.VatSchemas.Add(new VatSchemaRecord { Id = 2, Name = "Pirkimas, PVM 21%", TaxCode = "PVM1", ExternalCode = "PVM1", TradedType = SchemaTradedType.Purchases, VatRate = 21 });

        var ex = ImportFails(Doc.File(Doc.Purchase()), InvoiceDirection.Purchase, lookups: lookups);

        Assert.Contains("PVM deklaravimo schema „Pirkimas, PVM 21%“ (mokesčio kodas „PVM1“) turi išorinį kodą „PVM1“, bet tą patį išorinį kodą turi ir ankstesnė schema „Debetinė sąskaita“, skirta pardavimams; Apskaita5 importuodama paimtų ją. Suteikite PVM schemoms unikalius išorinius kodus.", ex.Message);
    }

    [Fact]
    public void Falls_back_to_external_codes_in_databases_without_tax_codes()
    {
        var lookups = Lookups();
        lookups.VatSchemas.Add(new VatSchemaRecord { Id = 20, Name = "ES prekės", ExternalCode = "PVM16", TradedType = SchemaTradedType.Purchases });

        Assert.Equal("PVM16", SchemaOf(InvoiceDirection.Purchase, lookups, "pvm16"));
    }

    [Fact]
    public void An_unknown_tax_code_is_an_error_unless_the_company_does_not_use_schemas()
    {
        Assert.Contains("nerasta įsigijimams tinkanti PVM deklaravimo schema su mokesčio kodu „PVM99“.",
            ImportFails(Doc.File(Doc.Purchase().LineSet("vatclass", "PVM99")), InvoiceDirection.Purchase).Message);

        var options = Options(InvoiceDirection.Purchase);
        options.AllowNullVatSchema = true;
        Assert.Equal(string.Empty, SchemaOf(InvoiceDirection.Purchase, Lookups(), "PVM99", options));
    }

    [Fact]
    public void Lines_without_a_vatclass_use_the_dialog_default_schema()
    {
        var options = Options(InvoiceDirection.Purchase);
        options.DefaultVatSchema = PurchasePvm2;
        Assert.Equal("P-PVM2", SchemaOf(InvoiceDirection.Purchase, Lookups(), null, options));

        options.DefaultVatSchema = new VatSchemaRecord { Id = 30, Name = "Be kodo", TradedType = SchemaTradedType.Purchases };
        Assert.Contains("numatytoji PVM schema „Be kodo“ neturi išorinio kodo",
            ImportFails(Doc.File(Doc.Purchase().LineSet("vatclass", null)), InvoiceDirection.Purchase, options).Message);
    }
}
