# Windows test results (2026-12-17)

Windows 11, installed Apskaita5 (2021-03-23), test companies only. Steps refer to
`WINDOWS-TEST-PLAN.md`. How each step was run:

- **App**: the installed, running Apskaita5.
- **Form**: Apskaita5's own `F_ImportInvoices` form and DLLs, opened by a small test host on a
  copy of the program folder (Apskaita5 is single-instance, so a second copy cannot be started).
- **Host**: Apskaita5's DLLs called without the form: plugin manager, import commands, SQLite.

| Step | How | Result |
| --- | --- | --- |
| Build, unit tests | - | OK, 89 tests (84 before the fixes). Installer script needed a fix, see below |
| 1 Install | Silent setup | OK: folder detected, files in place, ivesk_lt untouched. Wizard pages, wrong-folder warning and upgrade while running: **not tested** |
| 2 Adapters per direction | App, Form | OK. In the app ivesk.lt is **preselected**, the user has to pick the sors adapter. The sales list was checked in the form only |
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
| File from the sors exporter (`feat/apskaita5-sales`) | Host | OK: purchases, USD, receipt, sales, natural person, credit note |

## Fixed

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

## Open

- When several schemas fit and neither the service's nor the dialog's schema is one of them, the
  best match is still taken without a warning. Users should choose the normal sale or purchase
  schema in the dialog.
- sors exporter: a counterparty without a code is exported with a synthetic one (`K22J9DBR4P`).
  Apskaita5 stores it as real and i.SAF would report it as the registration number. With the code
  left out, the plugin creates a `SORS…` code marked as not real, reported as `ND`.
- sors guide (`apskaita5.md`): it says the bundled schemas share external code `PVM1` (they are
  empty) and that ivesk.lt matches by external code (it matches by tax code). The new message is
  missing from it.
- The 0.9.0 client test package predates these fixes.

## The bundled ivesk.lt adapter

Run on the same files for comparison: purchases only; books the first schema with the tax code,
even a sales one; puts VAT on the cost account when a default cost account is chosen; drops line
name, quantity and unit price; cannot save reverse-charge lines with a 21 % rate and zero VAT;
refuses suppliers without a code; reports only the first error.
