using System;
using System.Collections.Generic;
using System.Globalization;
using InvoiceInfo;
using Sors.Apskaita5.Import.IveskCompat;
using Sors.Apskaita5.Import.Parsing;

namespace Sors.Apskaita5.Import.Mapping
{
    internal sealed class MappedDocument
    {
        public MappedDocument(InvoiceInfo.InvoiceInfo info, bool isComplete, string? numberKey)
        {
            Info = info;
            IsComplete = isComplete;
            NumberKey = numberKey;
        }

        public InvoiceInfo.InvoiceInfo Info { get; private set; }

        /// <summary>See <see cref="ReadInvoice.IsComplete"/>.</summary>
        public bool IsComplete { get; private set; }

        /// <summary>Serial/number key Apskaita5 keeps unique (sales only).</summary>
        public string? NumberKey { get; private set; }
    }

    internal sealed class DocumentMapper
    {
        /// <summary>bz.Op_Dok (the document number) is CHAR(30); ExternalID CHAR(255).</summary>
        private const int DocNumberMaxLength = 30;
        private const int ExternalIdMaxLength = 255;
        private const string DefaultCurrency = "EUR";

        private readonly ImportOptions _options;
        private readonly LineMapper _lines;

        /// <summary>See <see cref="LineMapper.SchemaErrors"/>.</summary>
        public Dictionary<string, int> SchemaErrors
        {
            get { return _lines.SchemaErrors; }
        }

        public DocumentMapper(ImportOptions options, ImportLookups lookups)
        {
            _options = options;
            _lines = new LineMapper(options, lookups);
        }

        /// <summary>
        /// Adds the document's errors without context. Returns null when they leave no invoice to look for in
        /// Apskaita5; with other errors the invoice still comes back, without the lines that failed.
        /// </summary>
        public MappedDocument? Map(RawDocument document, IList<string> errors)
        {
            int errorsBefore = errors.Count;
            InvoiceDirection direction = _options.Direction;

            string id = document.Str("id");
            if (id.Length == 0) errors.Add(Messages.F(Messages.MissingElement, "id"));
            string fullId = Text.Clean(_options.InvoiceIdPrefix) + id;
            if (fullId.Length > ExternalIdMaxLength) errors.Add(Messages.F(Messages.IdTooLong, id));

            DateTime? date = document.Date("date", true, errors);
            DateTime? dueDate = document.Date("duedate", false, errors);
            bool separateVat = document.Bool("separatevat", errors) ?? true;
            bool reportToIsaf = document.Bool("report2isaf", errors) ?? true;

            string docNumber = document.Str("docnum");
            if (docNumber.Length == 0) errors.Add(Messages.F(Messages.MissingElement, "docnum"));
            else if (docNumber.Length > DocNumberMaxLength) errors.Add(Messages.F(Messages.NumberTooLong, docNumber));

            SplitNumber? split = null;
            if (direction == InvoiceDirection.Sale && date.HasValue && docNumber.Length > 0 && docNumber.Length <= DocNumberMaxLength)
            {
                string reason;
                split = DocNumberSplitter.Split(docNumber, date.Value, out reason);
                if (split == null) errors.Add(Messages.F(Messages.NumberNotSplittable, docNumber, reason));
            }

            string currency;
            double rate = CurrencyRate(document, errors, out currency);

            ClientInfo? payer = PartyMapper.Map(document, direction, currency, errors);

            var items = new List<InvoiceItemInfo>();
            bool linesFailed = false;
            for (int i = 0; i < document.Lines.Count; i++)
            {
                var lineErrors = new List<string>();
                bool lineFailed;
                InvoiceItemInfo? line = _lines.Map(document.Lines[i], separateVat, lineErrors, out lineFailed);
                linesFailed |= lineFailed;
                foreach (string error in lineErrors)
                    errors.Add(Messages.F(Messages.LineContext, i + 1, error));
                if (line == null) continue;
                // the bank's rate, which replaces the file's, is not known yet but hardly differs
                if (rate > 0 && rate != 1 && HostRounding.CRound(line.Sum * rate) == 0)
                {
                    errors.Add(Messages.F(Messages.LineContext, i + 1,
                        Messages.F(Messages.LineWorthNothing, Messages.Amount((decimal)line.Sum), currency)));
                    continue;
                }
                items.Add(line);
            }
            if (!linesFailed && errors.Count == errorsBefore)
            {
                if (items.Count == 0) errors.Add(Messages.NoLines);
                else if (NetTotal(items) == 0) errors.Add(Messages.ZeroTotal);
            }

            if (id.Length == 0 || fullId.Length > ExternalIdMaxLength || !date.HasValue || payer == null || !IsCurrencyCode(currency)
                || docNumber.Length == 0 || docNumber.Length > DocNumberMaxLength || (direction == InvoiceDirection.Sale && split == null))
                return null;

            var info = new InvoiceInfo.InvoiceInfo
            {
                ID = fullId,
                Date = date.Value,
                Content = _options.DefaultContent,
                LanguageCode = "LT",
                CurrencyCode = currency,
                CurrencyRate = rate,
                Payer = payer,
                CommentsInternal = InternalComments.Build(dueDate, document.OptionalStr("ordernum"),
                    reportToIsaf, separateVat, document.OptionalStr("url")),
                InvoiceItems = items
            };
            if (split != null)
            {
                info.Serial = split.Serial;
                info.Number = split.Number;
                info.NumbersInInvoice = split.NumbersInInvoice;
                info.AddDateToNumberOptionWasUsed = split.AddDateToNumber;
                info.FullNumber = split.FullNumber(date.Value);
            }
            else
            {
                info.FullNumber = docNumber;
            }

            SetBaseCurrencyValues(info, rate);
            info.CalculateSubtotals();
            return new MappedDocument(info, !linesFailed && errors.Count == errorsBefore, split == null ? null : split.UniquenessKey(date.Value));
        }

        private static double NetTotal(List<InvoiceItemInfo> items)
        {
            double total = 0;
            foreach (InvoiceItemInfo item in items) total = HostRounding.CRound(total + item.Sum);
            return total;
        }

        /// <summary>
        /// Apskaita5's rate is base-currency units per 1 unit of the invoice currency
        /// (base sum = sum × rate, 6 decimals); the file's rate is the ECB-style inverse.
        /// 0 means unknown. The stock import dialog overwrites the rate either way.
        /// </summary>
        private static double CurrencyRate(RawDocument document, IList<string> errors, out string currency)
        {
            string baseCurrency = document.Str("basecurrency").ToUpperInvariant();
            if (baseCurrency.Length == 0) baseCurrency = DefaultCurrency;
            currency = document.Str("currency").ToUpperInvariant();
            if (currency.Length == 0) currency = baseCurrency;
            if (!IsCurrencyCode(currency))
            {
                errors.Add(Messages.F(Messages.InvalidCurrency, currency));
                return 0;
            }
            if (currency == baseCurrency) return 1;

            string rawRate = document.Str("currencyrate");
            if (rawRate.Length == 0) return 0;
            decimal? fileRate = document.Decimal("currencyrate", false, errors);
            if (!fileRate.HasValue) return 0;
            if (fileRate.Value <= 0m)
            {
                errors.Add(Messages.F(Messages.InvalidRate, rawRate));
                return 0;
            }
            return (double)Math.Round(1m / fileRate.Value, 6, MidpointRounding.AwayFromZero);
        }

        private static bool IsCurrencyCode(string value)
        {
            if (value.Length != 3) return false;
            foreach (char c in value)
            {
                if (c < 'A' || c > 'Z') return false;
            }
            return true;
        }

        /// <summary>Fills the base-currency fields the way F_ImportInvoices would, for hosts that do not.</summary>
        private static void SetBaseCurrencyValues(InvoiceInfo.InvoiceInfo info, double rate)
        {
            if (rate <= 0) return;
            foreach (InvoiceItemInfo item in info.InvoiceItems)
            {
                item.SumLTL = rate == 1 ? item.Sum : HostRounding.CRound(item.Sum * rate);
                item.SumVatLTL = rate == 1 ? item.SumVat : HostRounding.CRound(item.SumVat * rate);
                item.SumTotalLTL = rate == 1 ? item.SumTotal : HostRounding.CRound(item.SumLTL + item.SumVatLTL);
                item.UnitValueLTL = rate == 1 ? item.UnitValue : HostRounding.CRound(item.UnitValue * rate, 4);
            }
            info.CalculateSubtotalsLTL();
        }
    }
}
