using System;
using System.Collections.Generic;
using System.Globalization;
using InvoiceInfo;
using Sors.Apskaita5.Import.Parsing;

namespace Sors.Apskaita5.Import.Mapping
{
    internal sealed class LineMapper
    {
        /// <summary>sfg.Vnt (purchase lines) is CHAR(10), sfd.Vnt (sales lines) CHAR(50).</summary>
        private const int PurchaseUnitMaxLength = 10;
        private const int SaleUnitMaxLength = 50;
        private const int NameMaxLength = 255;
        /// <summary>Apskaita5's CorrectionField range: corrections are stored in cents, ±1000.</summary>
        private const int MaxCorrectionCents = 1000;

        private readonly ImportOptions _options;
        private readonly ImportLookups _lookups;
        private readonly VatSchemaResolver _schemas;

        /// <summary>
        /// Each VAT schema error so far with the number of lines it stopped. One schema setting can stop every
        /// line in the file, so only the first line reports it, or the rest would push other errors off the list.
        /// </summary>
        public Dictionary<string, int> SchemaErrors { get; private set; }

        public LineMapper(ImportOptions options, ImportLookups lookups)
        {
            _options = options;
            _lookups = lookups;
            _schemas = new VatSchemaResolver(lookups, options);
            SchemaErrors = new Dictionary<string, int>();
        }

        /// <summary>
        /// Returns null when the line <paramref name="failed"/> (its errors are added to
        /// <paramref name="errors"/>) or is an all-zero line, which Apskaita5 cannot store and
        /// which changes no sum.
        /// </summary>
        public InvoiceItemInfo? Map(RawElement line, bool separateVat, IList<string> errors, out bool failed)
        {
            int errorsBefore = errors.Count;
            bool schemaFailed = false;
            InvoiceItemInfo? item = Read(line, separateVat, errors, ref schemaFailed);
            failed = schemaFailed || errors.Count > errorsBefore;
            return failed ? null : item;
        }

        private InvoiceItemInfo? Read(RawElement line, bool separateVat, IList<string> errors, ref bool schemaFailed)
        {
            int errorsBefore = errors.Count;
            decimal? subtotalValue = line.Money("subtotal", true, errors);
            decimal vat = line.Money("vat", false, errors) ?? 0m;
            decimal? total = line.Money("total", false, errors);
            decimal vatPercent = line.Decimal("vatpercent", false, errors) ?? 0m;
            if (!subtotalValue.HasValue || errors.Count > errorsBefore) return null;
            decimal subtotal = subtotalValue.Value;

            if (total.HasValue && total.Value != subtotal + vat)
                errors.Add(Messages.F(Messages.LineTotalMismatch, Messages.Amount(total.Value),
                    Messages.Amount(subtotal), Messages.Amount(vat)));

            if (subtotal == 0m)
            {
                if (vat != 0m) errors.Add(Messages.F(Messages.LineZeroSumWithVat, Messages.Amount(vat)));
                return null;
            }

            double vatRate = VatRate(subtotal, vat, vatPercent, separateVat, errors);

            string code = line.Str("code");
            ServiceRecord? service = null;
            long account = 0;
            if (code.Length == 0)
            {
                if (_options.DefaultAccount > 0) account = _options.DefaultAccount;
                else errors.Add(Messages.LineCodeMissing);
            }
            else
            {
                service = _lookups.FindService(code);
                if (service != null)
                {
                    account = service.Account(_options.Direction);
                    if (account <= 0)
                        errors.Add(Messages.F(Messages.LineServiceNoAccount,
                            Text.IsBlank(service.NameShort) ? code : service.NameShort,
                            _options.Direction == InvoiceDirection.Sale ? Messages.WordSalesAccount : Messages.WordPurchaseAccount));
                }
                else if (!long.TryParse(code, NumberStyles.None, CultureInfo.InvariantCulture, out account)
                    || !_lookups.AccountExists(account))
                {
                    errors.Add(Messages.F(Messages.LineCodeUnknown, code));
                }
            }

            long vatAccount = service != null && service.VatAccount(_options.Direction) > 0
                ? service.VatAccount(_options.Direction)
                : Math.Max(_options.DefaultVatAccount, 0);

            string? schemaError;
            string? schemaCode = _schemas.Resolve(line.Str("vatclass"), service, vatRate, out schemaError);
            if (schemaError != null)
            {
                int lines;
                if (!SchemaErrors.TryGetValue(schemaError, out lines)) errors.Add(schemaError);
                SchemaErrors[schemaError] = lines + 1;
                schemaFailed = true;
            }

            if (schemaFailed || errors.Count > errorsBefore) return null;

            double amount = 1;
            double unitValue = (double)subtotal;
            ResolveQuantity(line, subtotal, ref amount, ref unitValue);

            var item = new InvoiceItemInfo
            {
                NameInvoice = Text.Truncate(FirstNonBlank(line.Str("name"), service?.NameInvoice,
                    _options.DefaultLineContent, _options.DefaultContent), NameMaxLength),
                MeasureUnit = Text.Truncate(FirstNonBlank(line.Str("unit"), service?.MeasureUnit,
                    _options.DefaultMeasureUnit, string.Empty),
                    _options.Direction == InvoiceDirection.Sale ? SaleUnitMaxLength : PurchaseUnitMaxLength),
                Ammount = amount,
                UnitValue = unitValue,
                Sum = (double)subtotal,
                SumVat = (double)vat,
                SumTotal = (double)(subtotal + vat),
                VatRate = vatRate,
                AccountIncome = account,
                AccountVat = vatAccount,
                VatDDeclarationSchemaID = schemaCode ?? string.Empty,
                ServiceCode = service == null ? string.Empty : service.Code.Trim()
            };
            return item;
        }

        private static double VatRate(decimal subtotal, decimal vat, decimal vatPercent, bool separateVat, IList<string> errors)
        {
            if (!separateVat)
            {
                if (vat != 0m) errors.Add(Messages.F(Messages.LineVatNotSeparate, Messages.Amount(vat)));
                return 0;
            }
            if (vatPercent < 0m)
            {
                errors.Add(Messages.F(Messages.LineNegativeRate, Messages.Amount(vatPercent)));
                return 0;
            }

            double sum = HostRounding.CRound((double)subtotal);
            double rate = HostRounding.CRound((double)vatPercent);
            // A zero VAT amount at a positive rate (reverse charge, VAT-exempt lines written with
            // the nominal rate) would become a VAT correction Apskaita5 rejects; book it at 0 %
            // unless the rate times the sum itself rounds to zero.
            if (vat == 0m && rate > 0 && HostRounding.CRound(sum * rate / 100) != 0) rate = 0;

            if (rate == 0)
            {
                if (vat != 0m) errors.Add(Messages.F(Messages.LineVatWithZeroRate, Messages.Amount(vat)));
                return 0;
            }

            // Apskaita5 flips the VAT of a negative line to negative and books no VAT entry for a negative one
            if (vat != 0m && Math.Sign(vat) != Math.Sign(subtotal))
            {
                errors.Add(Messages.F(Messages.LineVatSign, Messages.Amount(vat), Messages.Amount(subtotal)));
                return rate;
            }

            double expected = HostRounding.CRound(sum * rate / 100);
            double correction = Math.Floor(HostRounding.CRound((double)vat - expected) * 100);
            if (correction < -MaxCorrectionCents || correction > MaxCorrectionCents)
                errors.Add(Messages.F(Messages.LineVatOutOfRange, Messages.Amount(vat), Messages.Amount(vatPercent),
                    Messages.Amount(subtotal), expected.ToString("0.00", CultureInfo.InvariantCulture)));
            return rate;
        }

        /// <summary>
        /// Uses the printed quantity and unit price only if Apskaita5, after rounding both to 4
        /// decimals and the product with its own CRound, books exactly the file's subtotal.
        /// </summary>
        private static void ResolveQuantity(RawElement line, decimal subtotal, ref double amount, ref double unitValue)
        {
            var ignored = new List<string>();
            decimal? quantity = line.Decimal("quantity", false, ignored);
            decimal? unitPrice = line.Decimal("unitprice", false, ignored);
            if (!quantity.HasValue || !unitPrice.HasValue || quantity.Value == 0m || unitPrice.Value == 0m) return;

            double hostAmount = HostRounding.CRound((double)Math.Abs(quantity.Value), 4);
            double hostUnit = HostRounding.CRound((double)(Math.Abs(unitPrice.Value) * Math.Sign(subtotal)), 4);
            if (hostAmount <= 0 || hostUnit == 0) return;
            if (HostRounding.CRound(hostUnit * hostAmount) != HostRounding.CRound((double)subtotal)) return;

            amount = hostAmount;
            unitValue = hostUnit;
        }

        private static string FirstNonBlank(string? a, string? b, string? c, string? d)
        {
            if (!Text.IsBlank(a)) return a!.Trim();
            if (!Text.IsBlank(b)) return b!.Trim();
            if (!Text.IsBlank(c)) return c!.Trim();
            return Text.Clean(d);
        }
    }
}
