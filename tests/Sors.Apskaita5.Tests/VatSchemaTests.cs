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

    private const string NonVatPayerHint = "Jei įmonė nėra PVM mokėtoja ir PVM deklaracijų neteikia, Apskaita5 įmonės duomenyse (meniu „Duomenys“, punktas „Įmonės duomenys“) nuimkite žymę „Naudoti PVM deklaracijas“ – tada PVM schemų nereikia.";

    [Fact]
    public void A_line_without_a_schema_ends_the_error_list_with_the_non_vat_payer_hint()
    {
        // A non-VAT payer that left "Naudoti PVM deklaracijas" ticked got one schema error per line
        // (44 in one file) and no word that the company needs no schemas at all.
        var options = Options(InvoiceDirection.Purchase);
        options.DefaultVatSchema = new VatSchemaRecord { Id = 30, Name = "Ne PVM objektas", TaxCode = "PVM100", TradedType = SchemaTradedType.All };
        var file = Doc.File(Doc.Purchase().LineSet("vatclass", null), Doc.Purchase("p-2", "AB-124").LineSet("vatclass", "PVM100"));

        string message = ImportFails(file, InvoiceDirection.Purchase, options).Message;

        Assert.EndsWith("\r\n\r\n" + NonVatPayerHint, message);
        Assert.Single(message.Split(new[] { NonVatPayerHint }, StringSplitOptions.None).Skip(1));
    }

    [Fact]
    public void Errors_unrelated_to_vat_schemas_carry_no_vat_hint()
    {
        string message = ImportFails(Doc.File(Doc.Purchase().LineSet("code", "9999")), InvoiceDirection.Purchase).Message;

        Assert.Contains("kodas „9999“ nėra nei Apskaita5 paslaugos kodas", message);
        Assert.DoesNotContain(NonVatPayerHint, message);
    }

    /// <summary>The PVM1 schemas of Apskaita5's PVM_deklaravimo_schemos.xml, in the host's list order (by name).</summary>
    private static ImportLookups BundledPvm1(Func<int, string> externalCode)
    {
        var lookups = new ImportLookups();
        lookups.AddAccount(6000);
        lookups.AddAccount(5000);
        void Add(int id, string name, SchemaTradedType type) => lookups.VatSchemas.Add(new VatSchemaRecord
        { Id = id, Name = name, TaxCode = "PVM1", ExternalCode = externalCode(id), TradedType = type, VatRate = 21 });
        Add(101, "Debetinė sąskaita", SchemaTradedType.Sales);
        Add(102, "EKA PVM sąskaita faktūra, PVM 21%", SchemaTradedType.All);
        Add(103, "Kreditinė sąskaita", SchemaTradedType.Purchases);
        Add(104, "Pardavimas (EKA), PVM 21%", SchemaTradedType.Purchases);
        Add(105, "Pardavimas, PVM 21%", SchemaTradedType.Sales);
        Add(106, "Pirkimas, PVM 21%", SchemaTradedType.Purchases);
        return lookups;
    }

    private static ImportOptions WithDefault(InvoiceDirection direction, ImportLookups lookups, int schemaId)
    {
        var options = Options(direction);
        options.DefaultVatSchema = lookups.VatSchemas.Single(s => s.Id == schemaId);
        return options;
    }

    [Theory]
    [InlineData(InvoiceDirection.Purchase, 106)]
    [InlineData(InvoiceDirection.Sale, 105)]
    public void The_dialog_schema_decides_between_schemas_with_the_same_tax_code_and_direction(InvoiceDirection direction, int schemaId)
    {
        var lookups = BundledPvm1(id => "X" + id);

        Assert.Equal("X" + schemaId, SchemaOf(direction, lookups, "PVM1", WithDefault(direction, lookups, schemaId)));
    }

    [Fact]
    public void The_service_schema_decides_before_the_dialog_schema()
    {
        var lookups = BundledPvm1(id => "X" + id);
        lookups.Services.Add(new ServiceRecord { Code = "HOST", NameShort = "Hostingas", AccountPurchase = 6000, SchemaPurchase = lookups.VatSchemas.Single(s => s.Id == 104) });
        var doc = Doc.Purchase().LineSet("code", "HOST");

        Assert.Equal("X104", Load(Doc.File(doc), InvoiceDirection.Purchase, WithDefault(InvoiceDirection.Purchase, lookups, 106), lookups)
            .Single().InvoiceItems.Single().VatDDeclarationSchemaID);
    }

    [Fact]
    public void Refuses_to_guess_between_schemas_the_user_did_not_choose_from()
    {
        // The debit note schema used to win here, being first in the list.
        var lookups = BundledPvm1(id => "X" + id);
        var options = Options(InvoiceDirection.Sale);
        options.DefaultVatSchema = null;

        Assert.Contains("1-a eilutė: mokesčio kodą „PVM1“ turi kelios pardavimams tinkančios PVM deklaravimo schemos: „Debetinė sąskaita“, „Pardavimas, PVM 21%“, todėl neaišku, kurią taikyti. Pasirinkite ją importo lango lauke „PVM Schema“",
            ImportFails(Doc.File(Doc.Sale()), InvoiceDirection.Sale, options, lookups).Message);

        options.AllowNullVatSchema = true;
        Assert.Equal(string.Empty, SchemaOf(InvoiceDirection.Sale, lookups, "PVM1", options));
    }

    [Theory]
    [InlineData(InvoiceDirection.Purchase, 106)]
    [InlineData(InvoiceDirection.Sale, 105)]
    public void An_external_code_on_only_one_of_the_schemas_settles_which_to_use(InvoiceDirection direction, int schemaId)
    {
        var lookups = BundledPvm1(id => id == schemaId ? "IMPORT" : "");
        var options = Options(direction);
        options.DefaultVatSchema = null;

        Assert.Equal("IMPORT", SchemaOf(direction, lookups, "PVM1", options));
    }

    [Fact]
    public void Obsolete_other_rate_and_all_purpose_schemas_do_not_make_the_choice_unclear()
    {
        var lookups = Lookups();
        lookups.VatSchemas.Insert(0, new VatSchemaRecord { Id = 10, Name = "Bendra", TaxCode = "PVM1", ExternalCode = "A-PVM1", TradedType = SchemaTradedType.All, VatRate = 21 });
        lookups.VatSchemas.Insert(0, new VatSchemaRecord { Id = 11, Name = "Pirkimas 9", TaxCode = "PVM1", ExternalCode = "P9", TradedType = SchemaTradedType.Purchases, VatRate = 9 });
        lookups.VatSchemas.Insert(0, new VatSchemaRecord { Id = 12, Name = "Senas", TaxCode = "PVM1", ExternalCode = "OLD", TradedType = SchemaTradedType.Purchases, VatRate = 21, IsObsolete = true });
        lookups.VatSchemas.Insert(0, new VatSchemaRecord { Id = 13, Name = "Virtuali", TaxCode = "PVM1", ExternalCode = "VIRT", TradedType = SchemaTradedType.Purchases, VatRate = 21, VatIsVirtual = true });
        var options = Options(InvoiceDirection.Purchase);
        options.DefaultVatSchema = null;

        Assert.Equal("P-PVM1", SchemaOf(InvoiceDirection.Purchase, lookups, "PVM1", options));
    }

    [Fact]
    public void A_schema_of_another_rate_does_not_stand_in_for_one_without_an_external_code()
    {
        var lookups = Lookups();
        lookups.VatSchemas.Add(new VatSchemaRecord { Id = 40, Name = "Pirkimas 5", TaxCode = "PVM77", ExternalCode = "P5", TradedType = SchemaTradedType.Purchases, VatRate = 5 });
        lookups.VatSchemas.Add(new VatSchemaRecord { Id = 41, Name = "Pirkimas 21", TaxCode = "PVM77", TradedType = SchemaTradedType.Purchases, VatRate = 21 });

        Assert.Contains("schema „Pirkimas 21“ (mokesčio kodas „PVM77“) neturi išorinio kodo",
            ImportFails(Doc.File(Doc.Purchase().LineSet("vatclass", "PVM77")), InvoiceDirection.Purchase, lookups: lookups).Message);
    }

    [Fact]
    public void The_dialog_schema_decides_even_when_no_schema_has_the_lines_rate()
    {
        var lookups = Lookups();
        lookups.VatSchemas.Add(new VatSchemaRecord { Id = 40, Name = "Pirkimas 5", TaxCode = "PVM77", ExternalCode = "P5", TradedType = SchemaTradedType.Purchases, VatRate = 5 });
        lookups.VatSchemas.Add(new VatSchemaRecord { Id = 41, Name = "Pirkimas 9", TaxCode = "PVM77", ExternalCode = "P9", TradedType = SchemaTradedType.Purchases, VatRate = 9 });

        Assert.Contains("„Pirkimas 5“, „Pirkimas 9“, todėl neaišku",
            ImportFails(Doc.File(Doc.Purchase().LineSet("vatclass", "PVM77")), InvoiceDirection.Purchase, lookups: lookups).Message);
        Assert.Equal("P9", SchemaOf(InvoiceDirection.Purchase, lookups, "PVM77", WithDefault(InvoiceDirection.Purchase, lookups, 41)));
    }

    [Fact]
    public void A_service_schema_with_another_tax_code_is_not_booked_for_a_line_whose_code_has_no_schema()
    {
        var lookups = Lookups();
        var doc = Doc.File(Doc.Purchase().LineSet("code", "KONS").LineSet("vatclass", "PVM99"));
        Assert.Contains("nerasta įsigijimams tinkanti PVM deklaravimo schema su mokesčio kodu „PVM99“.",
            ImportFails(doc, InvoiceDirection.Purchase, lookups: lookups).Message);

        lookups.Services.Insert(0, new ServiceRecord
        {
            Code = "SENA", NameShort = "Sena", AccountPurchase = 6110,
            SchemaPurchase = new VatSchemaRecord { Id = 50, Name = "Be mokesčio kodo", TradedType = SchemaTradedType.Purchases, VatRate = 21 }
        });
        Assert.Equal(string.Empty, Load(Doc.File(Doc.Purchase().LineSet("code", "SENA").LineSet("vatclass", "PVM99")), InvoiceDirection.Purchase, lookups: lookups)
            .Single().InvoiceItems.Single().VatDDeclarationSchemaID);
    }

    [Fact]
    public void One_schema_setting_that_stops_every_line_is_listed_once_so_other_errors_stay_visible()
    {
        var docs = Enumerable.Range(1, 60).Select(i => Doc.Purchase("p-" + i, "AB-" + i).LineSet("vatclass", "PVM99")).ToList();
        docs.Add(Doc.Purchase("p-61", "AB-61").LineSet("code", "9999"));

        var ex = ImportFails(Doc.File(docs.ToArray()), InvoiceDirection.Purchase);

        Assert.Equal(2, ex.Errors.Count);
        Assert.EndsWith("Nr. AB-1, Tiekėjas UAB (" + Partner + "): 1-a eilutė: nerasta įsigijimams tinkanti PVM deklaravimo schema su mokesčio kodu „PVM99“. Tokių eilučių faile: 60.", ex.Errors[0]);
        Assert.Contains("Nr. AB-61", ex.Errors[1]);
    }

    [Fact]
    public void Refuses_a_schema_that_shares_its_external_code_with_an_earlier_one_of_the_same_direction()
    {
        var lookups = BundledPvm1(_ => "PVM1");
        var options = WithDefault(InvoiceDirection.Sale, lookups, 105);

        Assert.Contains("schema „Pardavimas, PVM 21%“ (mokesčio kodas „PVM1“) turi išorinį kodą „PVM1“, bet tą patį išorinį kodą turi ir ankstesnė schema „Debetinė sąskaita“",
            ImportFails(Doc.File(Doc.Sale()), InvoiceDirection.Sale, options, lookups).Message);
        Assert.Contains("numatytosios PVM schemos „Pardavimas, PVM 21%“ išorinį kodą „PVM1“ turi ir ankstesnė schema „Debetinė sąskaita“",
            ImportFails(Doc.File(Doc.Sale().LineSet("vatclass", null)), InvoiceDirection.Sale, options, lookups).Message);
    }

    [Fact]
    public void Names_the_schema_that_only_lacks_an_external_code()
    {
        // Apskaita5 imports its bundled schema list with tax codes but empty external codes.
        var lookups = BundledPvm1(_ => "");

        var options = WithDefault(InvoiceDirection.Purchase, lookups, 106);

        Assert.Contains("schema „Pirkimas, PVM 21%“ (mokesčio kodas „PVM1“) neturi išorinio kodo",
            ImportFails(Doc.File(Doc.Purchase()), InvoiceDirection.Purchase, options, lookups).Message);

        lookups.VatSchemas.Single(s => s.Id == 103).ExternalCode = "KREDIT";
        Assert.Contains("schema „Pirkimas, PVM 21%“ (mokesčio kodas „PVM1“) neturi išorinio kodo",
            ImportFails(Doc.File(Doc.Purchase()), InvoiceDirection.Purchase, options, lookups).Message);
    }
}
