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

        public InvoiceImportException(IList<string> errors) : base(BuildMessage(errors))
        {
            Errors = new List<string>(errors);
        }

        public List<string> Errors { get; private set; }

        private static string BuildMessage(IList<string> errors)
        {
            var sb = new StringBuilder();
            sb.Append(Messages.F(Messages.ErrorsHeader, errors.Count));
            for (int i = 0; i < errors.Count && i < MaxListedErrors; i++)
            {
                sb.Append("\r\n- ").Append(errors[i]);
            }
            if (errors.Count > MaxListedErrors)
                sb.Append("\r\n").Append(Messages.F(Messages.MoreErrors, errors.Count - MaxListedErrors));
            return sb.ToString();
        }
    }
}
