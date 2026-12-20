# Apskaita5 reference assemblies

Compile-time references only. The plugin project references them with `Private=false`, so
they are never copied next to `A5Plugin.dll`; at runtime the host's own copies in the
Apskaita5 install directory are used.

| File                  | Assembly version | SHA-256                                                            |
| --------------------- | ---------------- | ------------------------------------------------------------------ |
| `ApskaitaObjects.dll` | 1.0.0.0          | `c928b8e4122c2667c8104980e8a6479c75c6ccfa1ddaef7b4e4b3e352c2f21c3` |
| `InvoiceInfo.dll`     | 1.0.0.0          | `bc359da6e41e4dc76f5454b71cde797c8447af419e87ee8d374d0b905ca7a466` |
| `Csla.dll`            | 2.1.4.0          | `7cd3f98f9c939ece4e18ca0ef70e2f8fd3441bd8a3e5b4e8128e06e598ee1a30` |

Source: `Bin/Apskaita5_setup_full.exe` from the Apskaita5 repository
(<https://github.com/Apskaita5/Apskaita5>), release "Apskaita5 v. 2021-03-23"
(`Bin/LastUpdateA5.txt`: 2021-03-23), extracted with `innoextract` from `app/`.
`Apskaita5_setup.exe` and `Apskaita5Web.zip` of the same release ship byte-identical copies.

`Csla.dll` is the CSLA .NET 2.1.4 build Apskaita5 ships (byte-identical to the repository's
`Source/ExternalReferencedLibraries/Csla.dll`); `Person` and `PersonInfoList` derive from its
types, so creating a counterparty needs it at compile time. Unlike the two below it is
strong-named, so the plugin binds to exactly 2.1.4.0, the only version Apskaita5 has shipped.

`ApskaitaObjects.dll` and `InvoiceInfo.dll` are CLR 2.0 (`v2.0.50727`), **not strong-named**, and
`ApskaitaObjects.dll` is x86-only. Without a strong name the CLR binds the plugin's
reference by simple name and ignores the version, so the same `A5Plugin.dll` loads into any
Apskaita5 build whose `IInvoiceAdapter` signature and the members the plugin reads
(`AccountInfo.ID`, `ServiceInfo.*`, `VatDeclarationSchemaInfo.*`, the `InvoiceInfo` DTOs)
are unchanged. A host build that changes one of them fails at load time
(`TypeLoadException`/`MissingMethodException`), not silently.

## Licence

Apskaita5 is © Marius Dagys and contributors, licensed under the Microsoft Public License
(Ms-PL); see [`LICENSE-Ms-PL.md`](LICENSE-Ms-PL.md). These binaries are redistributed
unmodified in compiled form under that licence. `Csla.dll` is CSLA .NET © Marimer LLC
(Rockford Lhotka), redistributed unmodified as Apskaita5 itself redistributes it.
