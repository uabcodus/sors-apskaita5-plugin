# AGENTS.md

Invoice import plugin for the open-source Lithuanian accounting program Apskaita5. It reads the
XML that the sors SaaS exports (contract: `docs/FORMAT.md`) and adds two adapters to Apskaita5's
*Sąskaitų faktūrų importas* dialog, one per direction: purchases (system ID `ivsk`) and sales
(system ID `sors`). Both are named `sors.lt - gautų ir siunčiamų sąskaitų adapteris`, since the
dialog lists only the adapters of the direction its "Išrašytos Sąskaitos" box selects. README.md
explains the design.

## Status (2026-12-30)

- Code complete, tested on Windows with Apskaita5 (123 unit tests). Results, fixes and open points:
  `docs/WINDOWS-TEST-RESULTS.md`.
- Still to test: setup wizard pages, upgrade while Apskaita5 runs, printing, signed binaries.
- A client test package (0.9.0, unsigned, manual install: `A5Plugin.dll` +
  Lithuanian `DIEGIMAS.txt`) was handed out for a client test. It predates the VAT schema fixes.
- On GitHub: `uabcodus/sors-apskaita5-plugin`, public. **Never push without the user asking.**
- Releases: a `vX.Y.Z` tag publishes the setup and the DLL on the releases page, unsigned until
  signing is set up.
- Signing: no certificate yet. The user is applying for **Azure Trusted Signing**. The SignPath
  setup (`.github/workflows/release.yml`, `.signpath/`, `docs/SIGNING.md`) was written first and
  may be replaced by a Trusted Signing step once the Azure account exists. `build.ps1` already
  signs locally with `-TrustedSigningDlib/-TrustedSigningMetadata`. Unsigned builds are fine for testing.

## The sors side

The exporter lives in the sors monorepo (`apps/api/src/features/integrations/apskaita5/`). The
sales support and the new `docs/FORMAT.md` fields are on branch `feat/apskaita5-sales` (commits
`feat: export Apskaita5 sales through the sors plugin`, `docs(web): match the Apskaita5 guide to the
sors plugin`). That branch is on origin and **not deployed yet**, so production sors
only exports purchases (an older format the plugin also reads). A connection exports sales only
when its new setting `importAdapter` is `sors` (default `ivesk`). The user-facing guide is the sors
docs page `apps/web/content/docs/lt-LT/integrations/apskaita5.md`; keep its dialog names and error
texts in step with `src/Sors.Apskaita5.Core/Messages.cs`.

`docs/FORMAT.md` is a contract between both repos: change it only together with the sors exporter.

## Windows setup

- .NET SDK 11 (tests target `net11.0`; the plugin targets `net35` through the
  `Microsoft.NETFramework.ReferenceAssemblies` package, no .NET 3.5 SDK needed to build).
- Inno Setup 6 for the installer.
- `.\build.ps1 -Version 1.0.0` → tests, `artifacts\A5Plugin.dll`, `artifacts\sors-apskaita5-plugin-1.0.0.exe`.
  `-SkipInstaller` skips Inno Setup.
- Apskaita5 itself runs on .NET Framework 3.5 (enable it in Windows features if the installer asks).
- Manual install without the setup: copy `A5Plugin.dll` to `<Apskaita5 dir>\InvoiceAdapters\sors\`,
  restart Apskaita5. Apskaita5 loads every `InvoiceAdapters\<subfolder>\A5Plugin.dll`.
- Test with a test company, never real books.
- Test files: export from sors, or write them by hand from `docs/FORMAT.md` (`tests/Sors.Apskaita5.Tests/Fixtures/`
  has examples); the buyer code (purchases) or seller code (sales) must equal the test company's code.

## Apskaita5 sources

Not in this repo (only the compile-time reference DLLs in `lib/apskaita5/`, release 2021-03-23).
The user has the `Apskaita5-master` source archive (it was in `~/Downloads` on the Mac). Files that
matter when debugging host behaviour:

- `Source/Apskaita5/Apskaita5/Extensibility/IInvoiceAdapter.vb`, `InvoiceImportOptions.vb` - the plugin interface and dialog options
- `Source/Apskaita5/AccDataBindingsWinForms/Documents/InvoiceImportPluginManager.vb`, `F_ImportInvoices.vb` - loading, dialog, currency rates
- `Source/Apskaita5/Apskaita5/Documents/ImportInvoicesMadeCommand.vb` / `ImportInvoicesReceivedCommand.vb` - saving
- `Documents/InvoiceMade.vb`, `InvoiceMadeItem.vb`, `InvoiceReceived*.vb` - how `InvoiceInfo` fields are booked
- `Documentation/InvoiceAdapter.cs` - the bundled ivesk.lt adapter this plugin replaces

## Decisions worth knowing

- The purchase adapter keeps ivesk's system ID `ivsk`, so invoices imported earlier through ivesk
  are updated on re-import, not duplicated.
- One file holds both directions; each adapter skips the other direction's documents and fails
  clearly when the company code matches nothing.
- Invoice header sums are not validated: Apskaita5 recomputes them from the lines.
- VAT schema: matched by tax code + direction, then the service's or dialog's schema decides between
  several; still several → refused, never guessed. Apskaita5 resolves a line's schema by external code, first match, and its bundled schemas
  have empty external codes, so the plugin refuses empty and ambiguous external codes instead of
  booking a wrong schema. Users must give the schemas unique external codes.
- Lines: real quantity, unit price, unit and name when Apskaita5's 4-decimal rounding reproduces
  the sum, else 1 × subtotal. Rounding emulates Apskaita5's `CRound`.
- Sales numbers are split into serial (≤10 chars) + number; numbers must end in digits.
- Currency: Apskaita5 replaces the file's rate with the Bank of Lithuania rate during import.

## Known Apskaita5 bugs

Two or more invoices for the same *new* counterparty in one file create that person once per
invoice (the import commands never add to `newPersonCodes`). Since 1.1.0 the plugin creates such a
person itself, when the import starts (`CounterpartyCards`, called by `ImportRun`), and reports how
many, as the host's message cannot be changed.

When the first invoice is refused before any SQL ran, the SQLite rollback throws and the transaction
stays open: everything saved afterwards is lost on exit. `HostChecks` stops such invoices first,
`ImportRun` closes the transaction if one is left anyway.

The import dialog converts net, VAT and total to the base currency separately; `ImportRun` makes the
total match before the import command runs, or the journal entry may not balance.

## Conventions

Conventional Commits; end commit messages with the co-author line the session prescribes.
Keep comments sparse (host quirks and constraints only). Tests for every fix.
