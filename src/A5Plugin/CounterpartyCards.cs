using System.Collections.Generic;
using ApskaitaObjects;
using ApskaitaObjects.General;
using ApskaitaObjects.HelperLists;
using InvoiceInfo;
using Sors.Apskaita5.Import;
using Sors.Apskaita5.Import.Mapping;

namespace Sors.Apskaita5.Plugin
{
    /// <summary>
    /// Makes the card of each new counterparty that several invoices in the file share, once, just
    /// before Apskaita5's import runs: the import finds a card by its code, but would otherwise create
    /// one card per invoice (see <see cref="SharedCounterparties"/>). The card is what the import itself
    /// would create (Person.NewPersonChild(ClientInfo)), built through the public API.
    /// </summary>
    internal static class CounterpartyCards
    {
        /// <summary>Adds what would stop a new counterparty's card to the errors of its first invoice.</summary>
        public static void Check(List<ReadInvoice> invoices, InvoiceDirection direction, PersonInfoList known)
        {
            List<InvoiceInfo.InvoiceInfo> infos = invoices.ConvertAll(invoice => invoice.Info);
            // the import lets a user without the right to create counterparties make the cards it creates itself
            bool mayCreate = Person.CanAddObject();

            foreach (ClientInfo info in SharedCounterparties.Select(infos, code => known.GetPersonInfo(code) != null, mayCreate ? 1 : 2))
            {
                string error;
                if (mayCreate)
                {
                    Person person = NewCard(info, direction);
                    if (person.IsValid) continue;
                    error = Messages.F(Messages.CounterpartyNotCreated, info.Name, info.Code, person.GetAllBrokenRules());
                }
                else
                {
                    error = Messages.F(Messages.CounterpartyNotAllowed, info.Name, info.Code);
                }
                invoices.Find(invoice => ReferenceEquals(invoice.Info.Payer, info))!.Errors.Add(error);
            }
        }

        /// <returns>How many cards were made.</returns>
        public static int CreateShared(List<InvoiceInfo.InvoiceInfo> invoices, InvoiceDirection direction)
        {
            PersonInfoList.InvalidateCache();
            PersonInfoList known = PersonInfoList.GetList();
            List<ClientInfo> shared = SharedCounterparties.Select(invoices, code => known.GetPersonInfo(code) != null);
            foreach (ClientInfo info in shared) NewCard(info, direction).Save();
            return shared.Count;
        }

        // mirrors Person.Create(ClientInfo) and the flags the import commands set before calling it;
        // NewPerson() already assigns the company's default buyer and supplier accounts
        private static Person NewCard(ClientInfo info, InvoiceDirection direction)
        {
            Person person = Person.NewPerson();
            person.Address = OrDefault(info.Address, "Nenurodytas");
            person.Code = info.Code ?? string.Empty;
            person.CodeIsNotReal = info.IsCodeLocal;
            person.CodeVAT = info.CodeVAT ?? string.Empty;
            person.ContactInfo = info.Contacts ?? string.Empty;
            person.CurrencyCode = OrDefault(info.CurrencyCode, Utilities.GetCurrentCompany().BaseCurrency);
            person.Email = info.Email ?? string.Empty;
            person.InternalCode = info.BreedCode ?? string.Empty;
            person.IsClient = direction == InvoiceDirection.Sale;
            person.IsSupplier = direction == InvoiceDirection.Purchase;
            person.IsWorker = false;
            person.IsNaturalPerson = info.IsNaturalPerson;
            person.LanguageCode = OrDefault(info.LanguageCode, "LT");
            person.Name = info.Name ?? string.Empty;
            person.StateCode = OrDefault(info.CountryCode, "LT");
            person.Bank = info.BankName ?? string.Empty;
            person.BankAccount = info.BankAccount ?? string.Empty;
            return person;
        }

        private static string OrDefault(string? value, string fallback)
        {
            return value == null || value.Trim().Length == 0 ? fallback : value;
        }
    }
}
