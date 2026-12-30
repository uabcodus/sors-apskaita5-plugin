using Sors.Apskaita5.Import;
using Sors.Apskaita5.Import.Mapping;
using static Sors.Apskaita5.Tests.TestData;

namespace Sors.Apskaita5.Tests;

// Apskaita5's import creates a new counterparty once per invoice, not once per code: a sors file of
// 59 invoices from 31 suppliers it did not know left 59 cards (MB Arbolės, 2026-12-20)
public class SharedCounterpartiesTests
{
    private static List<InvoiceInfo.InvoiceInfo> Purchases(params (string Id, string Code)[] invoices) =>
        Load(Doc.File(invoices.Select(i => Doc.Purchase(i.Id, "AB-" + i.Id).Set("sellercode", i.Code)
            .Set("sellername", "Tiekėjas " + i.Code)).ToArray()), InvoiceDirection.Purchase);

    [Fact]
    public void A_new_supplier_on_several_invoices_gets_one_card_up_front()
    {
        var invoices = Purchases(("1", "300000011"), ("2", "300000011"), ("3", "300000011"));

        var cards = SharedCounterparties.Select(invoices, _ => false);

        Assert.Equal("300000011", Assert.Single(cards).Code);
        Assert.Equal("Tiekėjas 300000011", cards[0].Name);
    }

    [Fact]
    public void A_supplier_apskaita5_already_holds_is_left_to_its_lookup()
    {
        var invoices = Purchases(("1", "300000011"), ("2", "300000011"));

        Assert.Empty(SharedCounterparties.Select(invoices, code => code == "300000011"));
    }

    [Fact]
    public void A_new_supplier_on_one_invoice_is_left_to_the_import()
    {
        var invoices = Purchases(("1", "300000011"), ("2", "300000022"));

        Assert.Empty(SharedCounterparties.Select(invoices, _ => false));
    }

    [Fact]
    public void Codes_match_the_way_apskaita5_finds_a_card_trimmed_and_case_ignored()
    {
        var invoices = Purchases(("1", "SORSABC1"), ("2", "sorsabc1"));
        var asked = new List<string>();

        var cards = SharedCounterparties.Select(invoices, code => { asked.Add(code); return false; });

        Assert.Equal("SORSABC1", Assert.Single(cards).Code);
        Assert.Equal(new[] { "SORSABC1" }, asked);
    }

    [Fact]
    public void Several_shared_suppliers_come_once_each_in_file_order()
    {
        var invoices = Purchases(("1", "300000022"), ("2", "300000011"), ("3", "300000022"),
            ("4", "300000033"), ("5", "300000011"));

        var cards = SharedCounterparties.Select(invoices, _ => false);

        Assert.Equal(new[] { "300000022", "300000011" }, cards.Select(c => c.Code));
        Assert.Equal(new[] { "300000022", "300000011", "300000033" }, SharedCounterparties.Select(invoices, _ => false, 1).Select(c => c.Code));
    }

    [Fact]
    public void A_buyer_shared_by_several_sales_gets_one_card()
    {
        var invoices = Load(Doc.File(Doc.Sale("s-1", "SRS-1"), Doc.Sale("s-2", "SRS-2")), InvoiceDirection.Sale);

        Assert.Equal(Partner, Assert.Single(SharedCounterparties.Select(invoices, _ => false)).Code);
    }
}
