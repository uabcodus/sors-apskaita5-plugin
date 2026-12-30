using System;
using System.Collections.Generic;
using InvoiceInfo;

namespace Sors.Apskaita5.Import.Mapping
{
    /// <summary>
    /// Makes each line's base-currency total the sum of its rounded net and VAT. Apskaita5's import
    /// dialog multiplies net, VAT and total by the currency rate one by one and the import rounds each
    /// on its own, so the total is often a cent off (10.00 + 2.10 USD at 0.921659: 9.22 + 1.94 against 11.15); the journal entry then
    /// does not balance and Apskaita5 refuses the whole file.
    /// </summary>
    internal static class BaseCurrencyTotals
    {
        public static void Reconcile(IEnumerable<InvoiceInfo.InvoiceInfo> invoices)
        {
            if (invoices == null) throw new ArgumentNullException("invoices");
            foreach (InvoiceInfo.InvoiceInfo invoice in invoices)
            {
                foreach (InvoiceItemInfo item in invoice.InvoiceItems)
                {
                    item.SumTotalLTL = HostRounding.CRound(
                        HostRounding.CRound(item.SumLTL) + HostRounding.CRound(item.SumVatLTL));
                }
                invoice.CalculateSubtotalsLTL();
            }
        }

        /// <summary>An error for each line the rate the dialog has set makes worth 0.00.</summary>
        public static List<string> WorthlessLines(InvoiceInfo.InvoiceInfo invoice)
        {
            var errors = new List<string>();
            foreach (InvoiceItemInfo item in invoice.InvoiceItems)
            {
                if (HostRounding.CRound(item.SumLTL) == 0)
                    errors.Add(Messages.F(Messages.NamedLineWorthNothing, item.NameInvoice,
                        Messages.Amount((decimal)item.Sum), invoice.CurrencyCode));
            }
            return errors;
        }
    }
}
