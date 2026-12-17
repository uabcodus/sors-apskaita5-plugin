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
        public MappedDocument(InvoiceInfo.InvoiceInfo info, string? numberKey)
        {
            Info = info;
            NumberKey = numberKey;
        }

        public InvoiceInfo.InvoiceInfo Info { get; private set; }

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

        public DocumentMapper(ImportOptions options, ImportLookups lookups)
        {
            _options = options;
            _lines = new LineMapper(options, lookups);
        }

        /// <summary>Returns null when the document has errors; they are added without context.</summary>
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
            decimal subtotal = 0m, vat = 0m;
            bool lineFailed = false;
            for (int i = 0; i < document.Lines.Count; i++)
            {
                var lineErrors = new List<string>();
                MappedLine? line = _lines.Map(document.Lines[i], separateVat, lineErrors);
                foreach (string error in lineErrors)
                    errors.Add(Messages.F(Messages.LineContext, i + 1, error));
                if (lineErrors.Count > 0) lineFailed = true;
                if (line == null) continue;
                items.Add(line.Item);
                subtotal += line.Subtotal;
                vat += line.Vat;
            }
            if (items.Count == 0 && errors.Count == errorsBefore) errors.Add(Messages.NoLines);

            if (!lineFailed) CheckHeader(document, subtotal, vat, errors);

            if (errors.Count > errorsBefore) return null;

            var info = new InvoiceInfo.InvoiceInfo
            {
                ID = fullId,
                Date = date!.Value,
                Content = _options.DefaultContent,
                LanguageCode = "LT",
                CurrencyCode = currency,
                CurrencyRate = rate,
                Payer = payer!,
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
            return new MappedDocument(info, split == null ? null : split.UniquenessKey(date.Value));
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

        private static void CheckHeader(RawDocument document, decimal subtotal, decimal vat, IList<string> errors)
        {
            var ignored = new List<string>();
            decimal? headerSubtotal = document.Money("subtotal", false, ignored);
            decimal? headerVat = document.Money("vat", false, ignored);
            decimal? headerTotal = document.Money("total", false, ignored);
            if (headerSubtotal.HasValue && headerSubtotal.Value != subtotal)
                errors.Add(Messages.F(Messages.HeaderMismatch, Messages.WordSubtotal, Messages.Amount(subtotal), Messages.Amount(headerSubtotal.Value)));
            if (headerVat.HasValue && headerVat.Value != vat)
                errors.Add(Messages.F(Messages.HeaderMismatch, Messages.WordVat, Messages.Amount(vat), Messages.Amount(headerVat.Value)));
            if (headerTotal.HasValue && headerSubtotal.HasValue && headerVat.HasValue
                && headerTotal.Value != headerSubtotal.Value + headerVat.Value)
                errors.Add(Messages.F(Messages.HeaderTotalMismatch, Messages.Amount(headerTotal.Value),
                    Messages.Amount(headerSubtotal.Value), Messages.Amount(headerVat.Value)));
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
