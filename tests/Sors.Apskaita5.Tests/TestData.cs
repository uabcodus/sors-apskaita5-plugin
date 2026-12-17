using System.Text;
using Sors.Apskaita5.Import;

namespace Sors.Apskaita5.Tests;

internal static class TestData
{
    public const string Company = "304000000";
    public const string Partner = "123456789";

    public static readonly VatSchemaRecord SalesPvm1 = new()
    { Id = 1, Name = "Pardavimas, PVM 21%", TaxCode = "PVM1", ExternalCode = "S-PVM1", TradedType = SchemaTradedType.Sales, VatRate = 21 };
    public static readonly VatSchemaRecord PurchasePvm1 = new()
    { Id = 2, Name = "Pirkimas, PVM 21%", TaxCode = "PVM1", ExternalCode = "P-PVM1", TradedType = SchemaTradedType.Purchases, VatRate = 21 };
    public static readonly VatSchemaRecord PurchasePvm2 = new()
    { Id = 3, Name = "Pirkimas, PVM 9%", TaxCode = "PVM2", ExternalCode = "P-PVM2", TradedType = SchemaTradedType.Purchases, VatRate = 9 };
    public static readonly VatSchemaRecord NotVatObject = new()
    { Id = 4, Name = "Ne PVM objektas", TaxCode = "PVM100", ExternalCode = "PVM100", TradedType = SchemaTradedType.All };

    public static ImportLookups Lookups()
    {
        var lookups = new ImportLookups();
        foreach (long account in new long[] { 2440, 4492, 5000, 5001, 6000, 6110, 1200 }) lookups.AddAccount(account);
        lookups.VatSchemas.AddRange(new[] { SalesPvm1, PurchasePvm1, PurchasePvm2, NotVatObject });
        lookups.Services.Add(new ServiceRecord
        {
            Code = "KONS", NameShort = "Konsultacijos", NameInvoice = "Konsultavimo paslaugos", MeasureUnit = "val.",
            AccountSales = 5001, AccountVatSales = 4493, SchemaSales = SalesPvm1,
            AccountPurchase = 6110, AccountVatPurchase = 2441, SchemaPurchase = PurchasePvm1
        });
        lookups.Services.Add(new ServiceRecord { Code = "PARD", NameShort = "Tik pardavimas", AccountSales = 5000 });
        return lookups;
    }

    public static ImportOptions Options(InvoiceDirection direction) => new()
    {
        Direction = direction,
        CompanyCode = Company,
        InvoiceIdPrefix = direction == InvoiceDirection.Sale ? "sors" : "ivsk",
        DefaultAccount = 0,
        DefaultVatAccount = direction == InvoiceDirection.Sale ? 4492 : 2440,
        DefaultVatSchema = direction == InvoiceDirection.Sale ? SalesPvm1 : PurchasePvm1,
        DefaultContent = direction == InvoiceDirection.Sale ? "Išrašyta sąskaita faktūra" : "Gauta sąskaita faktūra",
        DefaultLineContent = string.Empty,
        DefaultMeasureUnit = "vnt."
    };

    public static List<InvoiceInfo.InvoiceInfo> Load(string xml, InvoiceDirection direction,
        ImportOptions? options = null, ImportLookups? lookups = null)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        return InvoiceImporter.Import(stream, options ?? Options(direction), lookups ?? Lookups());
    }

    public static InvoiceImportException ImportFails(string xml, InvoiceDirection direction,
        ImportOptions? options = null, ImportLookups? lookups = null)
        => Assert.Throws<InvoiceImportException>(() => Load(xml, direction, options, lookups));

    public static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
}

/// <summary>Builds one &lt;document&gt;; element order follows FORMAT.md.</summary>
internal sealed class Doc
{
    private readonly List<KeyValuePair<string, string>> _fields = new();
    private readonly List<List<KeyValuePair<string, string>>> _lines = new();

    public static Doc Purchase(string id = "p-1", string docnum = "AB-123") => new Doc()
        .Set("id", id).Set("date", "2026-12-01").Set("docnum", docnum)
        .Set("subtotal", "100.00").Set("vat", "21.00").Set("total", "121.00").Set("currency", "EUR")
        .Set("report2isaf", "true").Set("separatevat", "true")
        .Set("sellerid", "seller-1").Set("sellercode", TestData.Partner).Set("sellervat", "LT123456789")
        .Set("sellername", "Tiekėjas UAB").Set("selleraddress", "Vilnius").Set("sellerisperson", "false")
        .Set("sellercountry", "LT").Set("selleriban", "LT121000011101001000")
        .Set("buyercode", TestData.Company).Set("buyername", "Klientas UAB").Set("buyerisperson", "false")
        .Set("buyercountry", "LT").Set("direction", "purchase")
        .Line(("subtotal", "100.00"), ("vat", "21.00"), ("vatpercent", "21.00"), ("total", "121.00"),
            ("code", "6000"), ("name", "Biuro prekės"), ("vatclass", "PVM1"));

    public static Doc Sale(string id = "s-1", string docnum = "SRS-00042") => new Doc()
        .Set("id", id).Set("date", "2026-12-01").Set("docnum", docnum)
        .Set("subtotal", "200.00").Set("vat", "42.00").Set("total", "242.00").Set("currency", "EUR")
        .Set("report2isaf", "true").Set("separatevat", "true")
        .Set("sellercode", TestData.Company).Set("sellername", "Klientas UAB").Set("sellerisperson", "false")
        .Set("sellercountry", "LT")
        .Set("buyerid", "buyer-1").Set("buyercode", TestData.Partner).Set("buyervat", "LT123456789")
        .Set("buyername", "Pirkėjas UAB").Set("buyeraddress", "Kaunas").Set("buyerisperson", "false")
        .Set("buyercountry", "LT").Set("direction", "sale").Set("buyeriban", "LT601010012345678901")
        .Line(("subtotal", "200.00"), ("vat", "42.00"), ("vatpercent", "21.00"), ("total", "242.00"),
            ("code", "5000"), ("name", "Konsultacijos"), ("vatclass", "PVM1"),
            ("quantity", "2"), ("unitprice", "100.0000"), ("unit", "val."));

    public Doc Set(string name, string value)
    {
        int index = _fields.FindIndex(f => f.Key == name);
        if (index >= 0) _fields[index] = new(name, value);
        else _fields.Add(new(name, value));
        return this;
    }

    public Doc Remove(string name)
    {
        _fields.RemoveAll(f => f.Key == name);
        return this;
    }

    public Doc ClearLines()
    {
        _lines.Clear();
        return this;
    }

    public Doc Line(params (string Name, string Value)[] values)
    {
        _lines.Add(values.Select(v => new KeyValuePair<string, string>(v.Name, v.Value)).ToList());
        return this;
    }

    /// <summary>Changes one element of the last line.</summary>
    public Doc LineSet(string name, string? value)
    {
        var line = _lines[^1];
        line.RemoveAll(f => f.Key == name);
        if (value != null) line.Add(new(name, value));
        return this;
    }

    public string ToXml()
    {
        var sb = new StringBuilder(" <document>\r\n");
        foreach (var f in _fields) sb.Append("  <").Append(f.Key).Append('>').Append(Escape(f.Value)).Append("</").Append(f.Key).Append(">\r\n");
        foreach (var line in _lines)
        {
            sb.Append("  <line>\r\n");
            foreach (var f in line) sb.Append("   <").Append(f.Key).Append('>').Append(Escape(f.Value)).Append("</").Append(f.Key).Append(">\r\n");
            sb.Append("  </line>\r\n");
        }
        return sb.Append(" </document>\r\n").ToString();
    }

    public static string File(params Doc[] docs) => FileWithRoot("<documents format=\"sors\" version=\"1\">", docs);

    public static string FileWithRoot(string root, params Doc[] docs)
        => "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n" + root + "\r\n" + string.Concat(docs.Select(d => d.ToXml())) + "</documents>";

    private static string Escape(string value) => System.Security.SecurityElement.Escape(value)!;
}
