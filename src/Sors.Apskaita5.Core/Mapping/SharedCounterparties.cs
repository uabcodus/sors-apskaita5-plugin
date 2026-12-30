using System;
using System.Collections.Generic;
using InvoiceInfo;

namespace Sors.Apskaita5.Import.Mapping
{
    /// <summary>
    /// The counterparties Apskaita5's import would create more than once. Its import commands
    /// (ImportInvoicesReceivedCommand and ImportInvoicesMadeCommand, in the 2021-03-23 release and on
    /// master alike) keep a list of the codes already queued for creation but never add to it, so every
    /// invoice of a counterparty Apskaita5 does not know yet creates its own card under the same code:
    /// a file with eleven invoices of one new supplier leaves eleven cards. A code Apskaita5 already
    /// holds is found (trimmed, case ignored), so only a new code on two or more invoices needs its card
    /// made before the import runs.
    /// </summary>
    internal static class SharedCounterparties
    {
        /// <param name="isKnown">Whether Apskaita5 already holds a counterparty under the code.</param>
        /// <param name="minInvoices">1 selects every new counterparty.</param>
        /// <returns>The first invoice's counterparty for each such code, in file order.</returns>
        public static List<ClientInfo> Select(IEnumerable<InvoiceInfo.InvoiceInfo> invoices, Func<string, bool> isKnown, int minInvoices = 2)
        {
            if (invoices == null) throw new ArgumentNullException("invoices");
            if (isKnown == null) throw new ArgumentNullException("isKnown");

            var firstByCode = new Dictionary<string, ClientInfo>(StringComparer.OrdinalIgnoreCase);
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var order = new List<string>();

            foreach (InvoiceInfo.InvoiceInfo invoice in invoices)
            {
                ClientInfo? payer = invoice == null ? null : invoice.Payer;
                string code = payer == null || payer.Code == null ? string.Empty : payer.Code.Trim();
                if (code.Length == 0) continue;

                int count;
                counts.TryGetValue(code, out count);
                counts[code] = count + 1;

                if (count == 0)
                {
                    firstByCode[code] = payer!;
                    order.Add(code);
                }
            }

            var shared = new List<ClientInfo>();
            foreach (string code in order)
            {
                if (counts[code] >= minInvoices && !isKnown(code)) shared.Add(firstByCode[code]);
            }
            return shared;
        }
    }
}
