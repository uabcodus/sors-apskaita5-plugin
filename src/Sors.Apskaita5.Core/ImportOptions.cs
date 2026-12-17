namespace Sors.Apskaita5.Import
{
    public enum InvoiceDirection
    {
        Purchase,
        Sale
    }

    /// <summary>The dialog values Apskaita5 passes to <c>IInvoiceAdapter.LoadInvoices</c>.</summary>
    public sealed class ImportOptions
    {
        public InvoiceDirection Direction { get; set; }
        public string CompanyCode { get; set; } = string.Empty;
        public string InvoiceIdPrefix { get; set; } = string.Empty;
        public long DefaultAccount { get; set; }
        public long DefaultVatAccount { get; set; }
        public VatSchemaRecord? DefaultVatSchema { get; set; }
        public string DefaultContent { get; set; } = string.Empty;
        public string DefaultLineContent { get; set; } = string.Empty;
        public string DefaultMeasureUnit { get; set; } = string.Empty;
        public bool AllowNullVatSchema { get; set; }
    }
}
