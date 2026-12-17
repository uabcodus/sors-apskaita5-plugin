// Derived from MapInternalComments in the ivesk.lt adapter that ships with Apskaita5
// (Documentation/InvoiceAdapter.cs, (c) Marius Dagys). This file is licensed under the
// Microsoft Public License (Ms-PL), see lib/apskaita5/LICENSE-Ms-PL.md.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace Sors.Apskaita5.Import.IveskCompat
{
    internal static class InternalComments
    {
        /// <summary>invoicesmade/invoicesreceived.CommentsInternal is CHAR(255).</summary>
        public const int MaxLength = 255;

        public static string Build(DateTime? dueDate, string? orderNumber, bool reportToIsaf,
            bool separateVat, string? url)
        {
            var parts = new List<string>();
            if (dueDate.HasValue)
                parts.Add("Apmokėjimo terminas - " + dueDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".");
            if (!Text.IsBlank(orderNumber))
                parts.Add("Užsakymo Nr. " + orderNumber!.Trim() + ".");
            if (!reportToIsaf)
                parts.Add("Neteikiama ISAF.");
            if (!separateVat)
                parts.Add("PVM įtrauktas į bendrą sumą.");

            string withoutUrl = Text.Join(" ", parts);
            if (Text.IsBlank(url)) return Text.Truncate(withoutUrl, MaxLength);

            parts.Add("Sąskaitos failas internete: " + url!.Trim() + ".");
            string withUrl = Text.Join(" ", parts);
            // A long (e.g. signed) URL would not fit the column; drop it rather than the facts.
            return withUrl.Length <= MaxLength ? withUrl : Text.Truncate(withoutUrl, MaxLength);
        }
    }
}
