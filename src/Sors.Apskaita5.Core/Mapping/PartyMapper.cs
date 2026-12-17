using System.Collections.Generic;
using System.Text;
using InvoiceInfo;
using Sors.Apskaita5.Import.Parsing;

namespace Sors.Apskaita5.Import.Mapping
{
    /// <summary>Maps the counterparty: the seller of a purchase, the buyer of a sale.</summary>
    internal static class PartyMapper
    {
        /// <summary>asmenys.Kodas, SP_kodas are CHAR(20); Pavad CHAR(100); Adresas CHAR(255); B_Sask CHAR(50).</summary>
        private const int CodeMaxLength = 20;
        private const int NameMaxLength = 100;
        private const int AddressMaxLength = 255;
        private const int BankAccountMaxLength = 50;
        internal const string LocalCodePrefix = "SORS";

        public static string Prefix(InvoiceDirection direction)
        {
            return direction == InvoiceDirection.Sale ? "buyer" : "seller";
        }

        public static ClientInfo? Map(RawDocument document, InvoiceDirection direction, string currency, IList<string> errors)
        {
            string prefix = Prefix(direction);
            string role = direction == InvoiceDirection.Sale ? Messages.PartyBuyer : Messages.PartySupplier;
            int errorsBefore = errors.Count;

            string code = document.Str(prefix + "code");
            bool codeIsLocal = false;
            if (code.Length == 0)
            {
                code = LocalCode(document.Str(prefix + "id"));
                codeIsLocal = true;
                if (code.Length == 0) errors.Add(Messages.F(Messages.PartyCodeMissing, role));
            }
            else if (code.Length > CodeMaxLength)
            {
                errors.Add(Messages.F(Messages.PartyCodeTooLong, Capitalize(role), code));
            }

            string name = document.Str(prefix + "name");
            if (name.Length == 0) errors.Add(Messages.F(Messages.PartyNameMissing, role));

            string vatCode = document.Str(prefix + "vat");
            if (vatCode.Length > CodeMaxLength)
                errors.Add(Messages.F(Messages.PartyVatCodeTooLong, Capitalize(role), vatCode));

            bool? isPerson = document.Bool(prefix + "isperson", errors);
            if (errors.Count > errorsBefore) return null;

            string bankAccount = document.Str(prefix + "iban");
            string country = document.Str(prefix + "country").ToUpperInvariant();

            return new ClientInfo
            {
                Code = code,
                IsCodeLocal = codeIsLocal,
                Name = Text.Truncate(name, NameMaxLength),
                Address = Text.Truncate(document.Str(prefix + "address"), AddressMaxLength),
                CodeVAT = vatCode,
                IsNaturalPerson = isPerson ?? false,
                IsClient = direction == InvoiceDirection.Sale,
                IsSupplier = direction == InvoiceDirection.Purchase,
                BankAccount = bankAccount.Length <= BankAccountMaxLength ? bankAccount : string.Empty,
                CountryCode = country.Length == 2 ? country : string.Empty,
                CurrencyCode = currency,
                LanguageCode = "LT"
            };
        }

        /// <summary>
        /// A stable code for a counterparty without a registration code (typically a natural
        /// person), built from the exporter's counterparty id. Marked IsCodeLocal, which
        /// Apskaita5 stores as "code is not real" and reports as ND in i.SAF.
        /// </summary>
        internal static string LocalCode(string id)
        {
            var sb = new StringBuilder(LocalCodePrefix);
            foreach (char c in id.ToUpperInvariant())
            {
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')) sb.Append(c);
                if (sb.Length == CodeMaxLength) break;
            }
            return sb.Length == LocalCodePrefix.Length ? string.Empty : sb.ToString();
        }

        private static string Capitalize(string value)
        {
            return value.Length == 0 ? value : char.ToUpperInvariant(value[0]) + value.Substring(1);
        }
    }
}
