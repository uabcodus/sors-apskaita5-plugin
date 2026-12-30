using System.Collections.Generic;

namespace Sors.Apskaita5.Import
{
    /// <summary>An invoice read from the file, with everything found wrong with it so far.</summary>
    public sealed class ReadInvoice
    {
        internal ReadInvoice(InvoiceInfo.InvoiceInfo info, bool isComplete, List<string> errors)
        {
            Info = info;
            IsComplete = isComplete;
            Errors = errors;
        }

        public InvoiceInfo.InvoiceInfo Info { get; private set; }

        /// <summary>False when lines are missing from <see cref="Info"/> or its sums are known to be wrong.</summary>
        public bool IsComplete { get; private set; }

        /// <summary>Without the invoice's name. Any error stops the whole file.</summary>
        public List<string> Errors { get; private set; }
    }
}
