# Windows acceptance test

Manual test of the plugin inside Apskaita5 on Windows. Record the result (OK / fail + note) per step.
Use a **test company database**, never production books.

## 0. Setup

- Windows 10/11, Apskaita5 installed from the official release (2021-03-23 `Apskaita5_setup_full.exe`),
  a test company with: company code, VAT code, chart of accounts, VAT schemas in use
  (*Nustatymai → Bendrieji*), and the bundled VAT schemas (`PVM_deklaravimo_schemos.xml`).
- A second test company that is **not a VAT payer** (no VAT code), for step 10.
- Note the company code; make sors export files whose buyer (purchases) or seller (sales) code
  equals it. Keep each file used, with the result.
- Build on Windows: `.\build.ps1 -Version 1.0.0` → `artifacts\A5Plugin.dll` and
  `artifacts\sors-apskaita5-plugin-1.0.0.exe`. All tests pass.

## 1. Install

1. Run the setup. The folder page proposes the Apskaita5 folder (normally
   `C:\Program Files (x86)\Apskaita5`). Choose a folder without `Apskaita5.exe` → a warning asks
   for confirmation; go back to the right folder.
   When Apskaita5 is in neither its registered nor its default folder, a first page offers to
   search C: (10 folders deep, at most a minute); the result is proposed on the folder page, or
   the page says nothing was found.
2. After install `InvoiceAdapters\sors\A5Plugin.dll` exists (file version 1.0.0.0), next to the
   untouched `InvoiceAdapters\ivesk_lt\A5Plugin.dll`.
3. *Programs and Features* lists "sors sąskaitų importas Apskaita5 programai 1.0.0".
4. Upgrade (run a newer setup) while Apskaita5 is running: setup offers to close it, since it holds the loaded DLL.

## 2. Plugin visible per direction

1. Start Apskaita5, open *Importuoti sąskaitas faktūras*.
2. "Išrašytos Sąskaitos" **off**: adapter list holds `sors.lt - gautų ir siunčiamų sąskaitų adapteris` (plus the ivesk.lt
   adapter); selecting it sets the system ID to `ivsk`.
3. "Išrašytos Sąskaitos" **on**: the adapter of the same name is listed; system ID becomes `sors`.
4. File dialog filters `.xml`. No error on opening the dialog (a `TypeLoadException` /
   `MissingMethodException` here means the host's ApskaitaObjects differs from the reference build).

## 3. Purchase import

File: 3 purchases from 2 suppliers, account-code lines and service-code lines, two VAT rates, one
line with `name`/`quantity`/`unitprice`/`unit`.

1. Import with default account empty, VAT account set, default schema set. Preview lists 3 invoices
   with correct suppliers, dates, numbers, sums.
2. Save. Open each invoice (*Gautos sąskaitos*): number = `docnum`, content = dialog default,
   lines named, quantity/unit price as in the file (or 1 × subtotal where not reproducible),
   cost accounts as in `code`, VAT on the **VAT account** (not the cost account), internal
   comment holds due date / order number, journal entry balances.
3. The ledger account of a service line is the service's purchase account; its VAT account is
   the service's purchase VAT account when set.

## 4. Sales import

File: 3 sales, numbers `SRS-00042`, `SRS-00043`, `2026/0007`, one buyer who is a natural person.

1. Tick "Išrašytos Sąskaitos", choose the sors.lt adapter, import, save.
2. *Išrašytos sąskaitos*: serial `SRS-` number 42 printed as `SRS-00042` (and the other two
   equally); printing the invoice shows the same number as the sors PDF.
3. Buyer persons created with "Klientas" ticked; the natural person is marked as such.
4. A sales file with number `INVOICE-2026-0001` → error naming the invoice and
   "serija ... ilgesnė nei 10 simbolių", nothing saved.
5. A sales file whose number already exists in Apskaita5 under another system ID → Apskaita5's own
   uniqueness error at save (note its text).

## 5. Re-import updates

1. Change a line amount and the content of one invoice in sors, export again, import with the same
   system ID.
2. The invoice is updated in place (same journal entry, new lines), no second invoice appears.
3. Changing the system ID in the dialog → invoices are created again (expected; document only).

## 6. Earlier ivesk.lt imports

1. In a copy of a company that imported purchases through ivesk.lt (system ID `ivsk`), import a
   sors export of the same documents (same `id`) with the sors.lt purchase adapter.
2. The existing invoices are updated, not duplicated; their VAT now sits on the VAT account and
   the purchase VAT schema (ivesk.lt's misbookings are corrected by the update).
3. Import an old ivesk.lt file (no `version`) with the sors.lt purchase adapter → imports as before.

## 7. Credit note

1. Sales credit note (negative sums, number `SRSK-0001`) and a purchase credit note.
2. Saved with negative amounts, positive quantities; VAT declaration and journal entry reversed;
   rounding of halves matches (e.g. `-0.005` → `0.00` cents correction, not an error).

## 8. Foreign currency

1. Purchase in USD with `currencyrate` 1.085000 dated a working day.
2. Preview: Apskaita5 downloads the Bank of Lithuania rate and **replaces** the file's rate; record
   both and the EUR sums. Base-currency amounts = original × downloaded rate.
3. Cancel the rate download → Apskaita5 reports "Nepavyko gauti reikalingų valiutų kursų"
   (record behaviour; nothing is saved).
4. A file with an unknown currency code (e.g. `XXX`) → record what the download does with rate 0
   (expected: save refuses the invoice because the rate is mandatory).

## 9. New counterparties, incl. duplicate person case

1. Purchases from a supplier code not in Apskaita5 → the person is created with "Tiekėjas" ticked,
   name, VAT code, address, IBAN, country.
2. A purchase without `sellercode` → person with code `SORS…`, marked "kodas nėra tikras".
3. **Duplicate person (Apskaita5 bug, worked around since 1.1.0):** one file with **two** sales for
   the **same new** buyer code (also: two buyers sharing the fixed B2C code sors uses), and one with
   two purchases for the same new supplier code. After saving, open *Asmenys* and search the code:
   expect **1** row, ticked "Pirkėjas" (sales) or "Tiekėjas" (purchases), with the same name, VAT
   code, address, IBAN, country, currency and default accounts as a person Apskaita5 creates for a
   single-invoice counterparty; both invoices reference it, and editing it saves. After Apskaita5's
   success message a second one gives the number of counterparties the plugin made.
4. The same file, answering **no** to "Importuoti?": no counterparty and no invoice was saved.
   Importing again: 1 row.
5. A shared code that fails Apskaita5's person rules (e.g. a 21-character code edited into the
   file): the dialog shows "Apskaita5 neleistų sukurti naujo kontrahento …" and nothing is imported.

## 10. Lines by service code vs account code

1. A line whose `code` is a service code → service invoice name/unit used when the line has none,
   service accounts used, service schema when `vatclass` is empty.
2. A line whose `code` is an account (e.g. `6000`) → that account, dialog VAT account.
3. A line with an unknown code → error naming the invoice, line number and code; nothing saved.
4. A line without `code` and no default account → error; with a default account → booked there.

## 11. VAT schema selection

1. Purchase line `vatclass` `PVM1` → booked with the **purchase** schema for PVM1 (not the sales
   schema). Same file as sale → the sales schema.
2. With the bundled schema list (external codes are empty) the import stops with "… neturi
   išorinio kodo … Įrašykite šiai schemai unikalų išorinį kodą". Give the schemas unique external
   codes, choose "Pardavimas, PVM 21%" / "Pirkimas, PVM 21%" in the dialog and import again →
   those schemas, not the debit or credit note ones. Choose "Ne PVM objektas" instead → "… turi kelios
   … tinkančios PVM deklaravimo schemos …", listed once with the number of lines. Leave an external
   code only on the right PVM1 schema → imports with it, whatever the dialog's schema.
3. Line without `vatclass` and no service → dialog default schema.
4. Company that does not use VAT schemas → import succeeds with empty schemas.
5. Reverse-charge purchase from an EU supplier (vat 0, vatpercent 21) → booked at 0 % (record the
   schema; if the schema's tax code has a virtual pair, Apskaita5 adds reverse-charge VAT itself).

## 12. Non-VAT-payer company

1. In the non-VAT company, import a purchase file with `separatevat` false and lines vat 0 → gross
   sums, rate 0, internal comment "PVM įtrauktas į bendrą sumą.".
2. Import a sale with the VAT account left empty in the dialog → saved without VAT.
3. Tick "Naudoti PVM deklaracijas" in the non-VAT company's data, leave the schemas without
   external codes and import a purchase file → the error list ends with "Jei įmonė nėra PVM
   mokėtoja … nuimkite žymę „Naudoti PVM deklaracijas“", shown once. Untick it → the same file
   imports without schemas.

## 13. Wrong-company file

1. Import a purchase file made for another company → one message: "Faile nėra gautų sąskaitų
   įmonei, kurios kodas …", listing the buyer and seller codes found. Nothing saved.
2. A sales-only file through the sors.lt purchase adapter → same message plus the hint to tick
   "Išrašytos Sąskaitos".
3. A file with several errors → one dialog listing every error, each with date, number, counterparty.
   Include a sale with an unknown line code whose number is already used in Apskaita5 → both listed.
4. A file with `version="2"` → "Failo formato versija 2 … nepalaikoma".

5. Invoices Apskaita5 would refuse: dated in a closed year, a sales number already used by a manually
   entered invoice, lines cancelling out → listed with date, number and counterparty before
   "Importuoti?"; no invoice and no counterparty is saved.
6. A PLN invoice of a known supplier, no `currencyrate`, with a 0.01 line → after "Taip" the error
   names the line worth 0,00 EUR. Import a good file next, close Apskaita5, open it again: the second
   file's invoices must be there. Repeat with "Naudoti atskirą procesą gaunant duomenis" ticked.

## 14. Signed binary (only when built with a certificate)

1. `signtool verify /pa /v artifacts\A5Plugin.dll` and the setup: valid, timestamped.
2. File properties → *Digital Signatures* shows the publisher on the DLL, setup and
   `InvoiceAdapters\sors\unins000.exe`.
3. Running the downloaded setup: SmartScreen shows the publisher instead of "Unknown publisher".

## 15. Uninstall

1. Uninstall from *Programs and Features* → `InvoiceAdapters\sors` removed entirely,
   `InvoiceAdapters\ivesk_lt` and the rest of Apskaita5 untouched.
2. Apskaita5 starts; the import dialog no longer lists the sors adapters; imported invoices remain.
