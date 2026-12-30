# sors invoice import for Apskaita5

An invoice-import plugin for [Apskaita5](https://github.com/ApskaitaApp/Apskaita5), the open-source
Lithuanian accounting program. It reads the invoice XML that sors exports
([docs/FORMAT.md](docs/FORMAT.md)) and adds two adapters to Apskaita5's
*Sąskaitų faktūrų importas* dialog. Both are named `sors.lt - gautų ir siunčiamų sąskaitų adapteris`;
the dialog's "Išrašytos Sąskaitos" box decides which one it lists:

| "Išrašytos Sąskaitos" | System ID | Imports |
|---|---|---|
| off | `ivsk` | purchase invoices: `buyercode` = your company code |
| on | `sors` | sales invoices: `sellercode` = your company code |

Both read FORMAT.md version 1 and the older ivesk.lt files (no `version` attribute).
Documents of the other direction in the same file are skipped silently, so one export
holding purchases and sales is imported once per adapter.

## Relation to ivesk.lt

Apskaita5 ships an ivesk.lt plugin (`InvoiceAdapters\ivesk_lt\A5Plugin.dll`) for purchases.
This plugin is a rewrite of it that keeps ivesk.lt's system ID `ivsk` for purchases:
Apskaita5 finds an existing invoice by system ID + document `id`, so invoices imported
earlier through ivesk.lt are **updated, not duplicated**. It also fixes the ivesk.lt adapter's
problems:

- VAT of account-code lines went to the *default cost account* (it was passed where the
  VAT account belonged); it now goes to the dialog's VAT account or the service's VAT account.
- The VAT schema was the first one with the line's tax code, whatever its direction - often the
  sales schema on a purchase. Schemas are now picked by tax code and direction (purchases /
  sales / both), and the import stops when it is not clear which one to use.
- Line name, quantity, unit price and unit are used (ivesk.lt booked every line as 1 × subtotal);
  when Apskaita5's 4-decimal rounding of quantity and unit price cannot reproduce the line sum
  the line falls back to 1 × subtotal.
- All errors in a file are reported together with what Apskaita5 itself would refuse, each naming
  the invoice (date, number, counterparty); one bad invoice no longer hides the next.
- The file is checked against the company code, and an unknown major format version is refused.
- Sales are supported: the printed number is split into Apskaita5's serial and number.

## How the file maps to Apskaita5

- **System ID + `id`** → the invoice's external ID. Re-importing a file updates the invoices
  (Apskaita5 replaces all their lines). Avoid changing the system ID in the dialog.
- **Counterparty**: purchase → seller (marked supplier), sale → buyer (marked client); unknown
  codes become new persons, once per code (see the known issue below). A counterparty without a code gets a local code `SORS` + its sors id
  (max 20 characters) marked as not real, so i.SAF reports "ND".
- **Sales numbers**: `docnum` is split at its trailing digits: `SRS-00042` → serial `SRS-`,
  number 42, 5 digits; `SRS20261201-7` (Apskaita5's date numbering) → serial `SRS`, number 7,
  date option; pure digits keep the shortest serial without a leading zero in the number
  (`1023` → `10` + 23). Whitespace before the digits is dropped (`AB 12` is stored as `AB12`)
  because Apskaita5 trims the serial. The serial must be 1-10 characters and the number
  1-2147483647; anything else is reported. Apskaita5 checks serial+number uniqueness when it saves.
- **Lines**: `code` is an Apskaita5 service code (that service's accounts and schema for the
  direction) or a chart-of-accounts account; empty → the dialog's default account. Lines with
  zero subtotal are skipped (Apskaita5 cannot store them). A line's `total` must equal its
  `subtotal` + `vat`. The invoice-level `subtotal`/`vat`/`total` are not checked: Apskaita5
  recomputes the invoice sums from the lines. Negative lines (credit notes) keep a positive quantity and a negative price.
- **VAT schema**: `vatclass` is matched to the schema's tax code and direction. When several fit,
  active schemas with the line's rate come first; of those, the service's schema, then the dialog's
  "PVM Schema", is used if it is one of them. Otherwise the import takes the only one with an external
  code, preferring one made for the direction, and stops if more than one is left. Apskaita5 books the *first* schema with the chosen
  schema's external code, so that code must be filled in and unique, else the import stops and
  says so (Apskaita5's bundled schemas come with empty external codes). A line without
  `vatclass` uses the service's schema, else the dialog's default schema. A service's schema with
  another tax code never replaces the line's `vatclass`. When the company does
  not use VAT schemas, unresolved schemas are left empty.
- **Currency**: `currencyrate` (foreign units per 1 base unit, the ECB convention) is converted to
  Apskaita5's base units per 1 foreign unit (`round(1 / rate, 6)`). Apskaita5's dialog then
  replaces the rate with the Bank of Lithuania rate for the invoice date (no download, no import), so
  the file's rate only serves the checks made before that. Missing `currency` = base currency (EUR).
- **Internal comment**: due date, order number, "Neteikiama ISAF." and "PVM įtrauktas į bendrą
  sumą." notes like ivesk.lt; the file URL is dropped when it does not fit in 255 characters.

## Repository layout

```
src/Sors.Apskaita5.Core/   import logic: parsing, mapping, validation (no ApskaitaObjects dependency)
src/A5Plugin/              the two IInvoiceAdapter classes; compiles Core's sources into A5Plugin.dll (net35)
tests/Sors.Apskaita5.Tests xUnit tests (run on the current .NET against InvoiceInfo.dll)
lib/apskaita5/             reference assemblies from the Apskaita5 release (Ms-PL), see its README
installer/                 Inno Setup script
docs/FORMAT.md             the file-format contract
docs/WINDOWS-TEST-PLAN.md  manual acceptance test in Apskaita5
```

## Build and test

Requires the .NET SDK (8 or later; net35 reference assemblies come from NuGet).

macOS / Linux:

```sh
./build.sh            # tests + Release build → artifacts/A5Plugin.dll
./build.sh 1.0.1      # tests + Release build with version 1.0.1
dotnet test           # tests only
```

Windows (also needs [Inno Setup 6](https://jrsoftware.org/isinfo.php) for the installer):

```powershell
.\build.ps1 -Version 1.0.1          # tests, build, installer → artifacts\
.\build.ps1 -Version 1.0.1 -SkipInstaller
```

The version (`-Version` / `-p:Version=`) becomes the assembly, file and installer version.

## Releases and signing

To release, push a tag `vX.Y.Z` or create a release with such a new tag on GitHub. GitHub Actions
builds the setup and `A5Plugin.dll` and publishes both on the
[releases page](https://github.com/uabcodus/sors-apskaita5-plugin/releases).

Releases are unsigned for now, so Windows SmartScreen warns when the setup is started. The workflow
signs them through **SignPath Foundation** (free code signing for open-source projects) once that is
set up; see [docs/SIGNING.md](docs/SIGNING.md).

- `.github/workflows/ci.yml` - every push to `master` and pull request: tests, build and an unsigned
  installer as a workflow artifact.
- `.github/workflows/release.yml` - a `vX.Y.Z` tag builds the plugin and the installer and publishes
  them. The setup is attached twice: as `sors-apskaita5-plugin-X.Y.Z.exe` and as
  `sors-apskaita5-plugin-setup.exe`, so that
  `https://github.com/uabcodus/sors-apskaita5-plugin/releases/latest/download/sors-apskaita5-plugin-setup.exe`
  (and `.../latest/download/A5Plugin.dll`) always download the newest release. sors links to these
  two addresses; keep both file names. With SignPath set up, it has SignPath sign `A5Plugin.dll` (release-signing policy), builds
  the installer around the signed DLL and has that signed too. A manual run does the same with the
  test-signing policy and keeps the files as workflow artifacts only.
- `.signpath/artifact-configurations/` - the two SignPath artifact configurations (`plugin-dll`,
  `installer`) the workflow refers to, kept here for review; SignPath holds the live copies.

SignPath signs remotely, so the uninstaller that Inno Setup writes at install time stays unsigned
in CI builds (Windows shows "unknown publisher" only on the uninstall elevation prompt).

### Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by
[SignPath Foundation](https://signpath.org).

- Committers and reviewers: members of the [uabcodus](https://github.com/uabcodus) GitHub organisation
- Approvers: owners of the [uabcodus](https://github.com/uabcodus) GitHub organisation

Only binaries built by this repository's `release` workflow from a tagged commit are signed, and
every release signing request is approved manually in SignPath.

**Privacy:** this program will not transfer any information to other networked systems unless
specifically requested by the user or the person installing or operating it. It only reads the
invoice file the user picks in Apskaita5's import dialog.

### Signing locally with your own certificate

`build.ps1` can also sign with a certificate of your own (`signtool`, Windows SDK); without one
it builds unsigned and warns:

```powershell
$env:SIGN_PFX_PASSWORD = "..."; .\build.ps1 -Version 1.0.1 -CertificatePath C:\keys\sors.pfx
.\build.ps1 -Version 1.0.1 -CertificateThumbprint <sha1 of a cert in the store or on a token>
.\build.ps1 -Version 1.0.1 -TrustedSigningDlib <path>\Azure.CodeSigning.Dlib.dll -TrustedSigningMetadata metadata.json
.\build.ps1 -PluginDll signed\A5Plugin.dll   # package an already signed DLL, no test/build
```

`-TimestampUrl` overrides the timestamp server; `-SignToolPath` / `-IsccPath` override tool lookup.
Never commit a `.pfx` (`.gitignore` excludes them).

## Install and uninstall

Run `sors-apskaita5-plugin-<version>.exe` as administrator. It finds Apskaita5 through
Apskaita5's own uninstall entry (`Apskaita5MD_is1`, falling back to `C:\Program Files (x86)\Apskaita5`),
lets you change the folder, and installs `InvoiceAdapters\sors\A5Plugin.dll`. Restart Apskaita5
afterwards. Uninstall from *Programs and Features* ("sors sąskaitų importas Apskaita5 programai");
it removes only `InvoiceAdapters\sors`.

Manual install: copy `A5Plugin.dll` to `<Apskaita5>\InvoiceAdapters\sors\` (the folder name
must not be `ivesk_lt`, which the ivesk.lt plugin uses). If Windows marks the downloaded DLL as
blocked, unblock it in its file properties.

## Known Apskaita5 issue: duplicate counterparties

When one file holds two or more invoices for the **same new** counterparty code, Apskaita5's import
creates that person once per invoice (`ImportInvoicesReceivedCommand`/`ImportInvoicesMadeCommand`
check a `newPersonCodes` list that nothing ever adds to; the 2021-03-23 release and master alike).
All invoices link to the first copy; the extra copies are empty duplicates that block editing
(Apskaita5 reports the code is not unique) until deleted. Every adapter is affected, the bundled
ivesk.lt one included, since the bug is in the command that saves what an adapter reads.

Since 1.1.0 the plugin works around it: it creates each new counterparty that two or more invoices
share once, the way the import itself would (`CounterpartyCards`, choice of codes in
`SharedCounterparties`), so the import finds it by its code. A counterparty on a single invoice is
still created by Apskaita5, whose success message counts only those; the plugin reports its own in a
second message. Since 1.2.1 this happens when the import starts, so answering "Ne" to "Importuoti?"
leaves no counterparty behind (`ImportRun`).

Cleaning up an earlier import: delete the empty duplicates (the copy the invoices use refuses
deletion as "naudojamas apskaitoje"). The fix belongs in Apskaita5: add each new code to
`newPersonCodes` in both commands.

## Known Apskaita5 issue: work lost after a refused import

When Apskaita5 (SQLite companies) refuses the first invoice of a file before running any SQL, its
rollback fails and the transaction stays open: whatever is entered afterwards looks saved but is gone
when the program closes. Since 1.2.0 the plugin checks what Apskaita5 would refuse before anything is
written (`HostChecks`) and closes a transaction an import still leaves open (`ImportRun`). If an
import with an older version failed, restart Apskaita5 and check the entries made after it.

## Licence

MIT, see [LICENSE](LICENSE). Parts derived from the Apskaita5 ivesk.lt plugin are under the
Microsoft Public License; the reference assemblies in `lib/apskaita5` are Apskaita5's (Ms-PL).
