using System;
using System.Collections.Generic;
using System.IO;
using ApskaitaObjects.Documents;
using ApskaitaObjects.Extensibility;
using ApskaitaObjects.HelperLists;
using Sors.Apskaita5.Import;

namespace Sors.Apskaita5.Plugin
{
    /// <summary>
    /// Adapts Apskaita5's lookups to the host-independent importer. Apskaita5 instantiates
    /// every public non-abstract IInvoiceAdapter in InvoiceAdapters\&lt;folder&gt;\A5Plugin.dll.
    /// Serializable because the dialog's CSLA options object, which holds the adapter, is cloned.
    /// </summary>
    [Serializable]
    public abstract class SorsInvoiceAdapterBase : IInvoiceAdapter
    {
        internal abstract InvoiceDirection Direction { get; }

        public bool ForInvoicesMade
        {
            get { return Direction == InvoiceDirection.Sale; }
        }

        public abstract string IdPrefix { get; }

        /// <summary>The name in the dialog's adapter list.</summary>
        public override string ToString()
        {
            return Messages.AdapterName;
        }

        public string FileExtension
        {
            get { return "xml"; }
        }

        /// <summary>Lines without a name fall back to the dialog's invoice content, so no line default is required.</summary>
        public bool RequiresDefaultLineContent
        {
            get { return false; }
        }

        /// <summary>Every line carries a service or account code; the default account only covers lines without one.</summary>
        public bool RequiresDefaultAccount
        {
            get { return false; }
        }

        public List<InvoiceInfo.InvoiceInfo> LoadInvoices(Stream dataStream, string companyCode,
            string invoiceIdPrefix, long defaultAccount, long defaultVatAccount,
            VatDeclarationSchemaInfo defaultVatSchema, string defaultContent, string defaultLineContent,
            string defaultMeasureUnit, bool allowNullVatSchema, IList<AccountInfo> accountLookup,
            IList<VatDeclarationSchemaInfo> vatSchemaLookup, IList<ServiceInfo> serviceLookup)
        {
            if (dataStream == null) throw new ArgumentNullException("dataStream");
            if (accountLookup == null) throw new ArgumentNullException("accountLookup");
            if (vatSchemaLookup == null) throw new ArgumentNullException("vatSchemaLookup");
            if (serviceLookup == null) throw new ArgumentNullException("serviceLookup");

            ImportRun.RequireCleanSession();

            var lookups = new ImportLookups();
            var schemas = new Dictionary<int, VatSchemaRecord>();
            foreach (AccountInfo account in accountLookup)
            {
                if (account != null) lookups.AddAccount(account.ID);
            }
            foreach (VatDeclarationSchemaInfo schema in vatSchemaLookup)
            {
                VatSchemaRecord? record = ToRecord(schema, schemas);
                if (record != null) lookups.VatSchemas.Add(record);
            }
            foreach (ServiceInfo service in serviceLookup)
            {
                if (service == null || service.IsEmpty) continue;
                lookups.Services.Add(new ServiceRecord
                {
                    Code = service.Code ?? string.Empty,
                    NameShort = service.NameShort ?? string.Empty,
                    NameInvoice = service.NameInvoice ?? string.Empty,
                    MeasureUnit = service.MeasureUnit ?? string.Empty,
                    AccountSales = service.AccountSales,
                    AccountVatSales = service.AccountVatSales,
                    SchemaSales = ToRecord(service.DeclarationSchemaSales, schemas),
                    AccountPurchase = service.AccountPurchase,
                    AccountVatPurchase = service.AccountVatPurchase,
                    SchemaPurchase = ToRecord(service.DeclarationSchemaPurchase, schemas)
                });
            }

            var options = new ImportOptions
            {
                Direction = Direction,
                CompanyCode = companyCode ?? string.Empty,
                InvoiceIdPrefix = invoiceIdPrefix ?? string.Empty,
                DefaultAccount = defaultAccount,
                DefaultVatAccount = defaultVatAccount,
                DefaultVatSchema = ToRecord(defaultVatSchema, schemas),
                DefaultContent = defaultContent ?? string.Empty,
                DefaultLineContent = defaultLineContent ?? string.Empty,
                DefaultMeasureUnit = defaultMeasureUnit ?? string.Empty,
                AllowNullVatSchema = allowNullVatSchema
            };

            List<InvoiceInfo.InvoiceInfo> invoices = InvoiceImporter.Import(dataStream, options, lookups);
            // the import reads the cards straight from the database, so the cached list must too
            PersonInfoList.InvalidateCache();
            HostChecks.Run(invoices, Direction);
            CounterpartyCards.CreateShared(invoices, Direction);
            ImportRun.Follow(invoices, Direction);
            return invoices;
        }

        private static VatSchemaRecord? ToRecord(VatDeclarationSchemaInfo? schema, Dictionary<int, VatSchemaRecord> known)
        {
            if (schema == null || schema.IsEmpty) return null;
            VatSchemaRecord? existing;
            if (known.TryGetValue(schema.ID, out existing)) return existing;
            var record = new VatSchemaRecord
            {
                Id = schema.ID,
                Name = schema.Name ?? string.Empty,
                TaxCode = schema.TaxCode ?? string.Empty,
                ExternalCode = schema.ExternalCode ?? string.Empty,
                TradedType = schema.TradedType == TradedItemType.Sales ? SchemaTradedType.Sales
                    : schema.TradedType == TradedItemType.Purchases ? SchemaTradedType.Purchases
                    : SchemaTradedType.All,
                VatRate = schema.VatRate,
                VatIsVirtual = schema.VatIsVirtual,
                IsObsolete = schema.IsObsolete
            };
            known[schema.ID] = record;
            return record;
        }
    }

    /// <summary>Purchases (received invoices). Shares ivesk.lt's prefix so its earlier imports are updated, not duplicated.</summary>
    [Serializable]
    public sealed class SorsPurchaseInvoiceAdapter : SorsInvoiceAdapterBase
    {
        internal override InvoiceDirection Direction
        {
            get { return InvoiceDirection.Purchase; }
        }

        public override string IdPrefix
        {
            get { return "ivsk"; }
        }
    }

    /// <summary>Sales (issued invoices).</summary>
    [Serializable]
    public sealed class SorsSalesInvoiceAdapter : SorsInvoiceAdapterBase
    {
        internal override InvoiceDirection Direction
        {
            get { return InvoiceDirection.Sale; }
        }

        public override string IdPrefix
        {
            get { return "sors"; }
        }
    }
}
