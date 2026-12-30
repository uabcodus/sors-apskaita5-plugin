using System;
using System.Collections.Generic;
using ApskaitaObjects;
using ApskaitaObjects.ActiveReports;
using ApskaitaObjects.Documents;
using ApskaitaObjects.HelperLists;
using Csla.Validation;
using Sors.Apskaita5.Import;
using Sors.Apskaita5.Import.Mapping;

namespace Sors.Apskaita5.Plugin
{
    /// <summary>
    /// Finds what Apskaita5 would refuse while saving, before anything is written. Its own error comes
    /// one invoice at a time, wrapped in SQL text, and after the plugin has made counterparty cards.
    /// </summary>
    internal static class HostChecks
    {
        /// <summary>The value ImportInvoices*Command passes; any that differs from InvoiceInfo.SystemGuid.</summary>
        private const string SystemGuid = "654321";

        public static void Run(List<InvoiceInfo.InvoiceInfo> invoices, InvoiceDirection direction)
        {
            var errors = new List<string>();
            var host = new HostLists();
            Dictionary<string, InvoiceInfoItem> usedNumbers = direction == InvoiceDirection.Sale
                ? UsedNumbers(invoices) : new Dictionary<string, InvoiceInfoItem>();

            foreach (InvoiceInfo.InvoiceInfo invoice in invoices)
            {
                // the rate is optional in the file and the dialog sets the bank's only later
                if (invoice.CurrencyRate == 0) invoice.CurrencyRate = 1;
                foreach (string error in direction == InvoiceDirection.Sale
                    ? CheckSale(invoice, host, usedNumbers) : CheckPurchase(invoice, host))
                {
                    errors.Add(InvoiceImporter.Context(invoice) + ": " + error);
                }
            }
            if (errors.Count > 0) throw new InvoiceImportException(errors);
        }

        /// <summary>Repeats the checks a currency rate can change, once the dialog has set the bank's rates.</summary>
        public static void RunWithRates(List<InvoiceInfo.InvoiceInfo> invoices, InvoiceDirection direction)
        {
            List<InvoiceInfo.InvoiceInfo> foreign = invoices.FindAll(invoice => invoice.CurrencyRate != 1);
            if (foreign.Count == 0) return;

            var errors = new List<string>();
            var host = new HostLists();
            foreach (InvoiceInfo.InvoiceInfo invoice in foreign)
            {
                List<string> found = BaseCurrencyTotals.WorthlessLines(invoice);
                if (found.Count == 0)
                {
                    if (direction == InvoiceDirection.Sale) DraftSale(found, invoice, host);
                    else DraftPurchase(found, invoice, host);
                }
                foreach (string error in found) errors.Add(InvoiceImporter.Context(invoice) + ": " + error);
            }
            if (errors.Count > 0) throw new InvoiceImportException(errors);
        }

        private static List<string> CheckPurchase(InvoiceInfo.InvoiceInfo invoice, HostLists host)
        {
            var errors = new List<string>();
            int id = CommandDocumentIdByExternalId.CanExecuteCommand()
                ? CommandDocumentIdByExternalId.TheCommand<InvoiceReceived>(invoice.ID) : 0;
            if (id > 0)
            {
                InvoiceReceived existing = InvoiceReceived.GetInvoiceReceived(id);
                if (!CanReplace(errors, invoice, existing.Type, existing.ChronologyValidator)) return errors;
            }
            DraftPurchase(errors, invoice, host);
            return errors;
        }

        private static void DraftPurchase(List<string> errors, InvoiceInfo.InvoiceInfo invoice, HostLists host)
        {
            InvoiceInfo.ClientInfo? newParty = null;
            InvoiceReceived draft = InvoiceReceived.NewInvoiceReceived(invoice, SystemGuid, false,
                host.Persons, host.Accounts, host.Schemas, host.Services, ref newParty);
            AddBroken(errors, draft.BrokenRulesCollection, null, newParty != null, "Supplier", "AccountSupplier");
            foreach (InvoiceReceivedItem item in draft.InvoiceItems) AddBroken(errors, item.BrokenRulesCollection, item.NameInvoice, false);
        }

        private static List<string> CheckSale(InvoiceInfo.InvoiceInfo invoice, HostLists host,
            Dictionary<string, InvoiceInfoItem> usedNumbers)
        {
            var errors = new List<string>();
            int id = CommandDocumentIdByExternalId.CanExecuteCommand()
                ? CommandDocumentIdByExternalId.TheCommand<InvoiceMade>(invoice.ID) : 0;

            InvoiceInfoItem? other;
            if (usedNumbers.TryGetValue(NumberKey(invoice.Serial + invoice.FullNumber, invoice.Date), out other)
                && other.ID != id && IsOtherWithNumber(InvoiceMade.GetInvoiceMade(other.ID), invoice))
            {
                errors.Add(Messages.F(Messages.NumberAlreadyUsed, invoice.Serial + invoice.FullNumber,
                    other.Date.ToString("yyyy-MM-dd"), other.PersonName));
            }
            if (id > 0)
            {
                InvoiceMade existing = InvoiceMade.GetInvoiceMade(id);
                if (!CanReplace(errors, invoice, existing.Type, existing.ChronologyValidator)) return errors;
            }
            DraftSale(errors, invoice, host);
            return errors;
        }

        private static void DraftSale(List<string> errors, InvoiceInfo.InvoiceInfo invoice, HostLists host)
        {
            InvoiceInfo.ClientInfo? newParty = null;
            InvoiceMade draft = InvoiceMade.NewInvoiceMade(invoice, SystemGuid, false,
                host.Persons, host.Accounts, host.Schemas, host.Services, ref newParty);
            AddBroken(errors, draft.BrokenRulesCollection, null, newParty != null, "Payer", "AccountPayer");
            foreach (InvoiceMadeItem item in draft.InvoiceItems) AddBroken(errors, item.BrokenRulesCollection, item.NameInvoice, false);
        }

        private static bool CanReplace(List<string> errors, InvoiceInfo.InvoiceInfo invoice, InvoiceType existingType,
            IChronologicValidator existingLimits)
        {
            if (!existingLimits.FinancialDataCanChange)
                errors.Add(Messages.F(Messages.InvoiceIsLocked, existingLimits.FinancialDataCanChangeExplanation.Trim()));
            else if (invoice.Sum > 0 && existingType == InvoiceType.Credit)
                errors.Add(Messages.CreditNoteBecameInvoice);
            else
                return true;
            return false;
        }

        /// <param name="partyIsNew">The import assigns a new counterparty's card only while saving.</param>
        private static void AddBroken(List<string> errors, BrokenRulesCollection rules, string? line, bool partyIsNew,
            params string[] partyProperties)
        {
            foreach (BrokenRule rule in rules)
            {
                if (rule.Severity != RuleSeverity.Error) continue;
                if (partyIsNew && Array.IndexOf(partyProperties, rule.Property) >= 0) continue;
                errors.Add(line == null ? Messages.F(Messages.HostWouldRefuse, rule.Description)
                    : Messages.F(Messages.HostWouldRefuseLine, line, rule.Description));
            }
        }

        /// <summary>Numbers of the sales invoices Apskaita5 holds for the years in the file.</summary>
        private static Dictionary<string, InvoiceInfoItem> UsedNumbers(List<InvoiceInfo.InvoiceInfo> invoices)
        {
            var used = new Dictionary<string, InvoiceInfoItem>();
            if (invoices.Count == 0 || !InvoiceInfoItemList.CanGetObjectInvoiceMade()) return used;

            int firstYear = int.MaxValue, lastYear = int.MinValue;
            foreach (InvoiceInfo.InvoiceInfo invoice in invoices)
            {
                firstYear = Math.Min(firstYear, invoice.Date.Year);
                lastYear = Math.Max(lastYear, invoice.Date.Year);
            }
            foreach (InvoiceInfoItem item in InvoiceInfoItemList.GetList(new[] { InvoiceInfoType.InvoiceMade },
                new DateTime(firstYear, 1, 1), new DateTime(lastYear, 12, 31), PersonInfo.Empty()))
            {
                string key = NumberKey(item.Number, item.Date);
                if (key.Length > 0) used[key] = item;
            }
            return used;
        }

        private static string NumberKey(string number, DateTime date)
        {
            string reason;
            SplitNumber? split = DocNumberSplitter.Split(number ?? string.Empty, date, out reason);
            return split == null ? string.Empty : split.UniquenessKey(date);
        }

        /// <summary>
        /// The printed number alone does not tell where Apskaita5 ends the serial, and without the right to
        /// look documents up by external ID the invoice itself is a candidate too.
        /// </summary>
        private static bool IsOtherWithNumber(InvoiceMade existing, InvoiceInfo.InvoiceInfo invoice)
        {
            return !string.Equals(existing.ExternalID.Trim(), invoice.ID.Trim(), StringComparison.OrdinalIgnoreCase)
                && existing.Number == invoice.Number
                && existing.AddDateToNumberOptionWasUsed == invoice.AddDateToNumberOptionWasUsed
                && string.Equals(existing.Serial.Trim(), invoice.Serial.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private sealed class HostLists
        {
            public readonly PersonInfoList Persons = PersonInfoList.GetList();
            public readonly AccountInfoList Accounts = AccountInfoList.GetList();
            public readonly VatDeclarationSchemaInfoList Schemas = VatDeclarationSchemaInfoList.GetList();
            public readonly ServiceInfoList Services = ServiceInfoList.GetList();
        }
    }
}
