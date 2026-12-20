using System;
using System.Collections.Generic;
using System.Text;

namespace Sors.Apskaita5.Import
{
    /// <summary>All problems found in one file. Apskaita5 shows <see cref="Exception.Message"/> as is.</summary>
    public sealed class InvoiceImportException : Exception
    {
        internal const int MaxListedErrors = 40;

        public InvoiceImportException(string message) : base(message)
        {
            Errors = new List<string> { message };
        }

        public InvoiceImportException(IList<string> errors) : this(errors, null)
        {
        }

        /// <param name="hint">Shown once after the list, for a fix that settles a whole kind of error.</param>
        public InvoiceImportException(IList<string> errors, string? hint) : base(BuildMessage(errors, hint))
        {
            Errors = new List<string>(errors);
        }

        public List<string> Errors { get; private set; }

        private static string BuildMessage(IList<string> errors, string? hint)
        {
            var sb = new StringBuilder();
            sb.Append(Messages.F(Messages.ErrorsHeader, errors.Count));
            for (int i = 0; i < errors.Count && i < MaxListedErrors; i++)
            {
                sb.Append("\r\n- ").Append(errors[i]);
            }
            if (errors.Count > MaxListedErrors)
                sb.Append("\r\n").Append(Messages.F(Messages.MoreErrors, errors.Count - MaxListedErrors));
            if (hint != null) sb.Append("\r\n\r\n").Append(hint);
            return sb.ToString();
        }
    }
}
