# sors → Apskaita5 invoice file, version 1

This is the contract between the sors Apskaita5 exporter
(`apps/api/src/features/integrations/apskaita5/` in the sors repo) and this plugin.

The file is a superset of the XML that Apskaita5's bundled `ivesk.lt` adapter
reads (`Documentation/InvoiceAdapter.cs` in the Apskaita5 sources). The ivesk adapter
deserializes with `XmlSerializer`, which ignores unknown elements and attributes, so:

- a file sors writes still imports purchases through the stock ivesk adapter;
- everything added below is optional, and the plugin must read a file without it (files
  exported before this version, written for ivesk).

Encoding is UTF-8, CRLF line endings, amounts use `.` as the decimal separator, dates are
`yyyy-MM-dd`.

## Root

```xml
<documents format="sors" version="1">
```

- `format`, `version`: new. A missing `version` means a pre-plugin ivesk file and is read
  as version 1. The plugin refuses a file whose `version` is a major it does not know, and
  says that the plugin needs an update.

## `<document>`

Existing elements, in this order (unchanged):

`id`, `date`, `operationdate`, `duedate`, `paymentterm`, `docnum`, `ordernum`, `subtotal`,
`vat`, `total`, `currency`, `url`, `report2isaf`, `separatevat`,
`sellerid`, `sellercode`, `sellervat`, `sellername`, `selleraddress`, `sellerisperson`,
`sellercountry`, `selleriban`,
`buyerid`, `buyercode`, `buyervat`, `buyername`, `buyeraddress`, `buyerisperson`,
`buyercountry`

New elements, written after `buyercountry` and before the first `<line>`:

| Element        | Value                                                                                                                                                                                                                        |
| -------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `direction`    | `purchase` or `sale`, seen from the client company (the company the file is imported into). The plugin still checks it against the company code: a purchase needs `buyercode` = company code, a sale `sellercode` = company code. |
| `basecurrency` | The client's accounting currency (`EUR`). Written only together with `currencyrate`.                                                                                                                                         |
| `currencyrate` | Written only when `currency` differs from `basecurrency`: units of the document currency per 1 unit of the base currency (ECB style, `1 EUR = 1.0850 USD` → `1.0850`), up to 6 decimals.                                  |
| `buyeriban`    | The buyer's bank account, when known (sales).                                                                                                                                                                                |

The counterparty's code (`sellercode` of a purchase, `buyercode` of a sale) is left out when the
counterparty has none. The plugin then makes a stable code from `sellerid`/`buyerid`
(`SORS` + the id's first 16 letters and digits) and marks it as not real, so Apskaita5 reports
`ND` in i.SAF. A code is at most 20 characters. The ivesk adapter refuses a supplier without a
code, so files meant for it carry a made-up one.

`docnum` carries the number as printed (e.g. `ABC-000123`). For a sale the plugin splits it
into Apskaita5's serial and number itself.

Credit notes: Apskaita5 tells a credit note from an invoice by the sign of its sums, so a
credit note's `subtotal`, `vat`, `total` and every line's sums are negative.

When `separatevat` is `false` (the client is not a VAT payer), sums are gross and `vat` is 0
on the header and on every line.

## `<line>`

Existing elements, in this order (unchanged): `subtotal`, `vat`, `vatpercent`, `total`,
`code`, `name`, `vatclass`.

- `code`: an Apskaita5 service code, else a ledger account number. Purchases book to class
  1, 2 or 6 accounts, sales to class 5 accounts. The service's purchase or sales
  side is used according to `direction`.
- `name`: the line's printed description, left out when the line has none (a summary-mode
  read, a rolled-up line). The plugin then names the line after the service, else the dialog's
  "Eilutės turinys", else "Turinys". (The ivesk adapter ignores it and always takes the service
  name or "Eilutės turinys".)
- `vatclass`: the i.SAF tax code (`PVM1`…), matched to an Apskaita5 VAT declaration
  schema's tax code. Purchase and sales schemas may share a tax code: the plugin picks the
  one whose traded type fits the direction.

New elements, written after `vatclass`:

| Element     | Value                                                                                                                                                                                                         |
| ----------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `quantity`  | The printed quantity, always positive.                                                                                                                                                                        |
| `unitprice` | Price per unit, net when `separatevat` is `true` and gross otherwise, signed like `subtotal`, up to 4 decimals. Written only when `quantity × unitprice` rounded to 2 decimals equals `subtotal` exactly. |
| `unit`      | The printed measure unit (`vnt.`, `kg`, `val.`).                                                                                                                                                              |

Without `quantity` and `unitprice` (or when Apskaita5's own rounding cannot reproduce
`subtotal` from them), the plugin books the line as 1 unit at `subtotal`, like the ivesk
adapter does.

## Example

```xml
<?xml version="1.0" encoding="utf-8"?>
<documents format="sors" version="1">
 <document>
  <id>0b6c…</id>
  <date>2026-12-01</date>
  <docnum>SRS-00042</docnum>
  <subtotal>200.00</subtotal>
  <vat>42.00</vat>
  <total>242.00</total>
  <currency>EUR</currency>
  <report2isaf>true</report2isaf>
  <separatevat>true</separatevat>
  <sellercode>304000000</sellercode>
  <sellername>Client UAB</sellername>
  <sellerisperson>false</sellerisperson>
  <sellercountry>LT</sellercountry>
  <buyercode>123456789</buyercode>
  <buyervat>LT123456789</buyervat>
  <buyername>Buyer UAB</buyername>
  <buyerisperson>false</buyerisperson>
  <buyercountry>LT</buyercountry>
  <direction>sale</direction>
  <line>
   <subtotal>200.00</subtotal>
   <vat>42.00</vat>
   <vatpercent>21.00</vatpercent>
   <total>242.00</total>
   <code>5000</code>
   <name>Konsultacijos</name>
   <vatclass>PVM1</vatclass>
   <quantity>2</quantity>
   <unitprice>100.0000</unitprice>
   <unit>val.</unit>
  </line>
 </document>
</documents>
```
