# Windows test results

## 2026-12-30: 1.2.1

Run the same way as 1.2.0 below, with all its cases repeated: OK, 4 more random runs included.

| What | How | Result |
| --- | --- | --- |
| Several PVM1 schemas, another tax code's schema in the dialog | Host | OK: refused, naming them; once for 70 invoices, with the file's other error next to it |
| External code on only one of them; second tax code in the file | Host | OK: each line books its own schema |
| Service with a schema for another tax code than the line's | Host | OK: refused |
| File errors together with a closed period, a used number, a credit note that became an invoice | Host, App | OK: one list |
| Two shared new suppliers and a single one: answer "Ne", then "Taip" | Host, App, also with "Naudoti atskirą procesą" on | OK: nothing left after "Ne"; Apskaita5 reports 1 new counterparty, the plugin 2 |

### Fixed

1. **VAT schema guessed.** When several schemas fitted and neither the service's nor the dialog's was
   one of them, the first in the list won: for a PVM1 sale "Debetinė sąskaita". Now refused.
2. **VAT schema of the service** booked without a word when the line's tax code had no usable schema,
   even if the service's was for another tax code. Now refused.
3. **Errors in two rounds**: Apskaita5's refusals showed only once the file had no errors. One list now.
4. **New counterparties missing from the count**, and left behind by a "Ne".

### Open

- An invoice without a usable ID, date, number, counterparty or currency is not looked up in
  Apskaita5, and a line worth 0.00 at the bank's rate is found only when the import starts if the
  file has no rate. Their other errors can still come in a second round.

## 2026-12-30: 1.1.0 and 1.2.0

Windows 11, Apskaita5 2021-03-23, copies of the installed program folder, test companies only.

- **App**: the running program from such a copy, its real import dialog, live currency rates.
- **Host**: Apskaita5's DLLs, going through the dialog's steps, with every stored line, sum, account,
  schema, partner and journal entry compared with the file.

| What | How | 1.1.0 | 1.2.0 |
| --- | --- | --- | --- |
| 59 invoices, 31 new suppliers | Host | OK: 31 cards (1.0.0: 59) | OK |
| 9 New counterparties, both directions, re-import, answer "no" | Host, App | OK | OK |
| 3, 4, 5, 7, 10, 11, 12.1, 12.2 | Host, part in App | OK | OK |
| 8 Foreign currency with VAT | Host, App | **Failed**, fix 2 | OK |
| 300 random invoices per run, with quantities, discounts, credit notes, 5 currencies | Host | **Failed**, fix 2 | OK, 16 runs |
| Refused import, then more work | Host, App | **Failed**, fix 1 | OK |
| The same with "Naudoti atskirą procesą gaunant duomenis" on | Host, App | **Failed** | OK |
| Closed year, used numbers, restricted users, incomplete cards | Host | **Unclear errors**, fix 3 | OK |
| 500 invoices, new / re-imported | Host | 1.5-2 s / 2.7-3.5 s | about 2 s / 4-5 s |

Not tested: the setup (unchanged since 1.0.0), printing, signed binaries, a MySQL or web server company.

### Fixed

1. **Work lost after a refused import.** When Apskaita5 refuses the first invoice before running any
   SQL, its SQLite rollback fails ("Index was out of range") and the transaction stays open. Later
   imports and entries report success but are gone when the program closes. 1.1.0 made this likelier,
   as counterparties are no longer created inside that transaction. The plugin now stops what
   Apskaita5 would refuse, and closes such a transaction if one is left anyway (`ImportRun`).
2. **Foreign currency invoices with VAT refused.** The dialog converts net, VAT and total separately, so
   they can differ by a cent (10.00 + 2.10 USD) and the journal entry does not balance. The plugin
   corrects the total just before the import (`BaseCurrencyTotals`).
3. **Errors only while saving**, one at a time, wrapped in SQL text, with the new cards already made:
   closed periods, a sales number already used, a credit note that became an invoice, a card without
   an account, lines cancelling out, a line worth 0.00 EUR, VAT against the sign of the sum, no right
   to create counterparties. All are now listed before anything is written (`HostChecks`). When the
   file has no rate, a line worth 0.00 at the bank's rate is reported when the import starts.

### Open

- With "Naudoti atskirą procesą gaunant duomenis" on (off by default) the import runs on another
  thread, where the plugin cannot close a transaction left open. The checks stop every known cause.

## 2026-12-17: 1.0.0

Windows 11, installed Apskaita5 (2021-03-23), test companies only. Steps refer to
`WINDOWS-TEST-PLAN.md`. How each step was run:

- **App**: the installed, running Apskaita5.
- **Form**: Apskaita5's own `F_ImportInvoices` form and DLLs, opened by a small test host on a
  copy of the program folder (Apskaita5 is single-instance, so a second copy cannot be started).
- **Host**: Apskaita5's DLLs called without the form: plugin manager, import commands, SQLite.

| Step | How | Result |
| --- | --- | --- |
| Build, unit tests | - | OK, 89 tests (84 before the fixes). Installer script needed a fix, see below |
| 1 Install | Silent setup, wizard | OK: folder detected, files in place, ivesk_lt untouched. Disk search, with test builds: finds a copy 10 folders deep, not 11; a whole C: took 9 s. Wrong-folder warning and upgrade while running: **not tested** |
| 2 Adapters per direction | App, Form | OK. Apskaita5 loads the sors adapter before ivesk.lt, so it is preselected. An Apskaita5 that had already loaded ivesk.lt when the plugin was installed lists ivesk.lt first until it restarts. The sales list was checked in the form only |
| 3 Purchases | Form, Host | OK |
| 4 Sales | Form, Host | OK. Printing: **not tested** |
| 5 Re-import | Host | OK, updated in place |
| 6 Earlier ivesk.lt imports | Host | OK, updated, no duplicates |
| 7 Credit notes | Host | OK |
| 8 Foreign currency | Form, Host | OK. The downloaded rate replaces the file's. Cancel → "Nepavyko gauti reikalingų valiutų kursų: Object reference not set…", nothing saved. `XXX` → "Valiutos kodas XXX neegzistuoja" followed by a dump of the invoice XML, nothing saved |
| 9 New counterparties | Host | OK. The duplicate person bug is confirmed: the invoices reference the first row. Editing and deleting the duplicates: **not tested** |
| 10 Service and account codes | Host | OK |
| 11 VAT schemas | Host | **Failed, fixed**, see below |
| 12 Non-VAT payer | Host | OK |
| 13 Wrong file | Form, Host | OK |
| 14 Signature | - | **Not tested**, no certificate |
| 15 Uninstall | Silent | OK on the copy |
| File from the sors exporter (`feat/apskaita5-sales`) | Host | OK: purchases, USD, receipt, sales, natural person, credit note. A buyer without a code is stored as not real |

### Fixed

1. **Bundled VAT schemas were unusable.** `PVM_deklaravimo_schemos.xml` imports with tax codes but
   *empty* external codes, not with a shared `PVM1` as assumed earlier. Every line with a
   `vatclass` failed with "nerasta … schema". The message now names the schema that needs a
   unique external code.
2. **Wrong schema booked silently.** Several schemas share a tax code and direction: `PVM1` is both
   "Pardavimas, PVM 21%" and "Debetinė sąskaita". A normal sale was booked as a debit note, which
   leaves out FR0600 fields E11 and E29. The service's schema, then the dialog's default schema,
   now decides when its tax code, direction and rate match the line.
3. **Lines without `vatclass`** could be booked with another schema sharing the default schema's
   external code. The import now stops.
4. **Installer** did not compile with Inno Setup 6.7 (`MinVersion`), and its file name had four
   version parts instead of three.

### Open

- The 0.9.0 client test package predates these fixes.

### The bundled ivesk.lt adapter

Run on the same files for comparison: purchases only; books the first schema with the tax code,
even a sales one; puts VAT on the cost account when a default cost account is chosen; drops line
name, quantity and unit price; cannot save reverse-charge lines with a 21 % rate and zero VAT;
refuses suppliers without a code; reports only the first error.
