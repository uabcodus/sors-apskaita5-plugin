using System.Collections.Generic;

namespace Sors.Apskaita5.Import
{
    /// <summary>Mirrors Apskaita5's <c>Documents.TradedItemType</c>.</summary>
    public enum SchemaTradedType
    {
        Purchases,
        Sales,
        All
    }

    public sealed class VatSchemaRecord
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string TaxCode { get; set; } = string.Empty;
        public string ExternalCode { get; set; } = string.Empty;
        public SchemaTradedType TradedType { get; set; } = SchemaTradedType.All;
        public double VatRate { get; set; }
        public bool VatIsVirtual { get; set; }
        public bool IsObsolete { get; set; }

        public bool Fits(InvoiceDirection direction)
        {
            return TradedType == SchemaTradedType.All
                || (direction == InvoiceDirection.Purchase && TradedType == SchemaTradedType.Purchases)
                || (direction == InvoiceDirection.Sale && TradedType == SchemaTradedType.Sales);
        }

        public override string ToString()
        {
            return Name;
        }
    }

    public sealed class ServiceRecord
    {
        public string Code { get; set; } = string.Empty;
        public string NameShort { get; set; } = string.Empty;
        public string NameInvoice { get; set; } = string.Empty;
        public string MeasureUnit { get; set; } = string.Empty;
        public long AccountSales { get; set; }
        public long AccountVatSales { get; set; }
        public VatSchemaRecord? SchemaSales { get; set; }
        public long AccountPurchase { get; set; }
        public long AccountVatPurchase { get; set; }
        public VatSchemaRecord? SchemaPurchase { get; set; }

        public long Account(InvoiceDirection direction)
        {
            return direction == InvoiceDirection.Sale ? AccountSales : AccountPurchase;
        }

        public long VatAccount(InvoiceDirection direction)
        {
            return direction == InvoiceDirection.Sale ? AccountVatSales : AccountVatPurchase;
        }

        public VatSchemaRecord? Schema(InvoiceDirection direction)
        {
            return direction == InvoiceDirection.Sale ? SchemaSales : SchemaPurchase;
        }
    }

    /// <summary>The host's account, service and VAT schema lists, in the host's list order.</summary>
    public sealed class ImportLookups
    {
        private readonly Dictionary<long, bool> _accounts = new Dictionary<long, bool>();

        public ImportLookups()
        {
            Services = new List<ServiceRecord>();
            VatSchemas = new List<VatSchemaRecord>();
        }

        public List<ServiceRecord> Services { get; private set; }
        public List<VatSchemaRecord> VatSchemas { get; private set; }

        public void AddAccount(long account)
        {
            _accounts[account] = true;
        }

        public bool AccountExists(long account)
        {
            return _accounts.ContainsKey(account);
        }

        /// <summary>The host matches line service codes trimmed and case-insensitively, first match wins.</summary>
        public ServiceRecord? FindService(string code)
        {
            if (Text.IsBlank(code)) return null;
            foreach (var service in Services)
            {
                if (Text.EqualsIgnoreCase(service.Code, code)) return service;
            }
            return null;
        }

        /// <summary>
        /// The schema Apskaita5 will actually book for an external code: the host's
        /// <c>VatDeclarationSchemaInfoList.GetItem</c> takes the first schema whose trimmed
        /// external code equals it (case-sensitive).
        /// </summary>
        public VatSchemaRecord? HostSchemaForExternalCode(string externalCode)
        {
            if (Text.IsBlank(externalCode)) return null;
            foreach (var schema in VatSchemas)
            {
                if (Text.Clean(schema.ExternalCode) == externalCode.Trim()) return schema;
            }
            return null;
        }
    }
}
