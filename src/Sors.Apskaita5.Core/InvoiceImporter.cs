using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Sors.Apskaita5.Import.Mapping;
using Sors.Apskaita5.Import.Parsing;

namespace Sors.Apskaita5.Import
{
    /// <summary>Reads a sors/ivesk.lt file into Apskaita5 invoice DTOs for one direction.</summary>
    public static class InvoiceImporter
    {
        private enum DocumentKind
        {
            OtherCompany,
            Purchase,
            Sale
        }

        /// <param name="hostChecks">Adds what the host would refuse to the invoices' errors, so that one list holds
        /// everything to fix. It also gets the invoices that already have errors.</param>
        /// <exception cref="InvoiceImportException">The file is unreadable, has errors, or holds
        /// no invoice of the requested direction for the company.</exception>
        public static List<InvoiceInfo.InvoiceInfo> Import(Stream stream, ImportOptions options, ImportLookups lookups,
            Action<List<ReadInvoice>>? hostChecks = null)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            if (options == null) throw new ArgumentNullException("options");
            if (lookups == null) throw new ArgumentNullException("lookups");

            string company = NormalizeCode(options.CompanyCode);
            if (company.Length == 0) throw new InvoiceImportException(Messages.CompanyCodeMissing);

            RawFile file = SorsXmlReader.Read(stream);
            var read = new List<ReadInvoice>();
            var reports = new List<KeyValuePair<string, List<string>>>();
            var buyerCodes = new List<string>();
            var sellerCodes = new List<string>();
            var ids = new Dictionary<string, bool>();
            var numbers = new Dictionary<string, string>();
            var mapper = new DocumentMapper(options, lookups);
            DocumentKind wanted = options.Direction == InvoiceDirection.Sale ? DocumentKind.Sale : DocumentKind.Purchase;
            int matched = 0, otherDirection = 0;

            foreach (RawDocument document in file.Documents)
            {
                AddDistinct(buyerCodes, document.Str("buyercode"));
                AddDistinct(sellerCodes, document.Str("sellercode"));

                string? classifyError;
                DocumentKind kind = Classify(document, company, out classifyError);
                if (classifyError != null)
                {
                    reports.Add(new KeyValuePair<string, List<string>>(
                        Context(document, kind == DocumentKind.Sale ? InvoiceDirection.Sale : InvoiceDirection.Purchase),
                        new List<string> { classifyError }));
                    continue;
                }
                if (kind == DocumentKind.OtherCompany) continue;
                if (kind != wanted)
                {
                    otherDirection++;
                    continue;
                }
                matched++;

                var documentErrors = new List<string>();
                reports.Add(new KeyValuePair<string, List<string>>(Context(document, options.Direction), documentErrors));
                MappedDocument? mapped = mapper.Map(document, documentErrors);
                if (mapped != null)
                {
                    string idKey = mapped.Info.ID.ToUpperInvariant();
                    if (ids.ContainsKey(idKey))
                        documentErrors.Add(Messages.F(Messages.DuplicateId, document.Str("id")));
                    ids[idKey] = true;

                    if (mapped.NumberKey != null)
                    {
                        string? other;
                        if (numbers.TryGetValue(mapped.NumberKey, out other))
                            documentErrors.Add(Messages.F(Messages.DuplicateNumber, mapped.Info.Serial, mapped.Info.Number, other));
                        else
                            numbers[mapped.NumberKey] = document.Str("docnum");
                    }
                    read.Add(new ReadInvoice(mapped.Info, mapped.IsComplete, documentErrors));
                }
            }

            if (hostChecks != null && read.Count > 0) hostChecks(read);

            var errors = new List<string>();
            foreach (KeyValuePair<string, List<string>> report in reports)
            {
                foreach (string error in report.Value) errors.Add(report.Key + ": " + error + LineCount(error, mapper.SchemaErrors));
            }
            if (errors.Count > 0)
                throw new InvoiceImportException(errors, mapper.SchemaErrors.Count > 0 ? Messages.HintNoVatDeclarations : null);
            if (file.Documents.Count > 0 && matched == 0)
                throw new InvoiceImportException(NoMatchMessage(options, buyerCodes, sellerCodes, otherDirection));
            return read.ConvertAll(invoice => invoice.Info);
        }

        /// <summary>How many lines a schema error stopped, which only the first of them reports.</summary>
        private static string LineCount(string error, Dictionary<string, int> schemaErrors)
        {
            foreach (KeyValuePair<string, int> schemaError in schemaErrors)
            {
                if (schemaError.Value > 1 && error.EndsWith(schemaError.Key, StringComparison.Ordinal))
                    return Messages.F(Messages.SchemaErrorLines, schemaError.Value);
            }
            return string.Empty;
        }

        private static DocumentKind Classify(RawDocument document, string company, out string? error)
        {
            error = null;
            bool companyBuys = NormalizeCode(document.Str("buyercode")) == company;
            bool companySells = NormalizeCode(document.Str("sellercode")) == company;
            if (!companyBuys && !companySells) return DocumentKind.OtherCompany;

            string direction = document.Str("direction").ToLowerInvariant();
            DocumentKind? declared = null;
            if (direction == "purchase") declared = DocumentKind.Purchase;
            else if (direction == "sale") declared = DocumentKind.Sale;
            else if (direction.Length > 0)
            {
                error = Messages.F(Messages.UnknownDirection, document.Str("direction"));
                return companySells ? DocumentKind.Sale : DocumentKind.Purchase;
            }

            if (companyBuys && companySells)
            {
                if (declared.HasValue) return declared.Value;
                error = Messages.F(Messages.SellerIsBuyer, company);
                return DocumentKind.Purchase;
            }
            if (companyBuys)
            {
                if (declared == DocumentKind.Sale) error = Messages.F(Messages.DirectionContradictsBuyer, company);
                return DocumentKind.Purchase;
            }
            if (declared == DocumentKind.Purchase) error = Messages.F(Messages.DirectionContradictsSeller, company);
            return DocumentKind.Sale;
        }

        internal static string NormalizeCode(string? code)
        {
            if (code == null) return string.Empty;
            var chars = new List<char>();
            foreach (char c in code)
            {
                if (!char.IsWhiteSpace(c)) chars.Add(char.ToUpperInvariant(c));
            }
            return new string(chars.ToArray());
        }

        private static string Context(RawDocument document, InvoiceDirection direction)
        {
            string date = document.Str("date");
            string number = document.Str("docnum");
            if (date.Length == 0 && number.Length == 0)
                return Messages.F(Messages.DocumentContextByIndex, document.Index);
            string prefix = PartyMapper.Prefix(direction);
            string name = document.Str(prefix + "name");
            string code = document.Str(prefix + "code");
            string party = code.Length > 0 ? name + " (" + code + ")" : name;
            return Messages.F(Messages.DocumentContext, date.Length > 0 ? date : "?", number.Length > 0 ? number : "?", party.Trim());
        }

        /// <summary>Names a mapped invoice the way errors about the file do.</summary>
        internal static string Context(InvoiceInfo.InvoiceInfo invoice)
        {
            return Messages.F(Messages.DocumentContext, invoice.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                invoice.Serial + invoice.FullNumber, invoice.Payer.Name + " (" + invoice.Payer.Code + ")");
        }

        private static string NoMatchMessage(ImportOptions options, List<string> buyers, List<string> sellers, int otherDirection)
        {
            string none = "–";
            string message = Messages.F(options.Direction == InvoiceDirection.Sale ? Messages.NoMatchSale : Messages.NoMatchPurchase,
                options.CompanyCode.Trim(), buyers.Count == 0 ? none : Text.Join(", ", buyers),
                sellers.Count == 0 ? none : Text.Join(", ", sellers));
            if (otherDirection > 0)
                message += Messages.F(options.Direction == InvoiceDirection.Sale ? Messages.HintPurchasesInFile : Messages.HintSalesInFile, otherDirection);
            return message;
        }

        private static void AddDistinct(List<string> list, string value)
        {
            const int maxListed = 10;
            if (value.Length == 0 || list.Count > maxListed || list.Contains(value)) return;
            list.Add(list.Count == maxListed ? "…" : value);
        }
    }
}
