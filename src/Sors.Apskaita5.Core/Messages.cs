using System.Globalization;

namespace Sors.Apskaita5.Import
{
    /// <summary>Every user-visible text the plugin can show, in one place.</summary>
    internal static class Messages
    {
        public const string ErrorsHeader = "Importuojamame faile rasta klaidų ({0}), todėl nė viena sąskaita neimportuota:";
        public const string MoreErrors = "… ir dar {0} klaidų.";

        /// <summary>Both adapters share the name: the dialog lists only the one for the chosen direction.</summary>
        public const string AdapterName = "sors.lt - gautų ir siunčiamų sąskaitų adapteris";

        public const string InvalidXml = "Failas nėra tinkamas XML failas: {0}";
        public const string WrongRoot = "Failas nėra sors (ivesk.lt) sąskaitų failas: pagrindinis elementas yra <{0}>, o turi būti <documents>.";
        public const string InvalidVersion = "Netinkama failo formato versija „{0}“.";
        public const string UnsupportedVersion = "Failo formato versija {0} šio sors įskiepio nepalaikoma (palaikoma 1 versija). Atnaujinkite sors įskiepį Apskaita5 programai.";
        public const string CompanyCodeMissing = "Apskaita5 įmonės duomenyse nenurodytas įmonės kodas.";

        public const string NoMatchPurchase = "Faile nėra gautų sąskaitų įmonei, kurios kodas {0}: gautos sąskaitos pirkėjo kodas (buyercode) turi sutapti su įmonės kodu. Faile rasti pirkėjų kodai: {1}; pardavėjų kodai: {2}.";
        public const string NoMatchSale = "Faile nėra išrašytų sąskaitų įmonei, kurios kodas {0}: išrašytos sąskaitos pardavėjo kodas (sellercode) turi sutapti su įmonės kodu. Faile rasti pirkėjų kodai: {1}; pardavėjų kodai: {2}.";
        public const string HintSalesInFile = " Faile yra išrašytų sąskaitų ({0}) – jas importuokite pažymėję „Išrašytos Sąskaitos“ ir pasirinkę adapterį „" + AdapterName + "“.";
        public const string HintPurchasesInFile = " Faile yra gautų sąskaitų ({0}) – jas importuokite nepažymėję „Išrašytos Sąskaitos“ ir pasirinkę adapterį „" + AdapterName + "“.";

        public const string DocumentContext = "Sąskaita {0} Nr. {1}, {2}";
        public const string DocumentContextByIndex = "{0}-as dokumentas faile";
        public const string LineContext = "{0}-a eilutė: {1}";

        public const string MissingElement = "nenurodyta privaloma reikšmė <{0}>.";
        public const string InvalidElement = "netinkama <{0}> reikšmė „{1}“.";
        public const string TooManyDecimals = "<{0}> reikšmė {1} turi daugiau nei 2 skaitmenis po kablelio.";
        public const string UnknownDirection = "nežinoma <direction> reikšmė „{0}“ (galima purchase arba sale).";
        public const string DirectionContradictsBuyer = "<direction> yra „sale“, bet įmonės kodas {0} sutampa su pirkėjo kodu.";
        public const string DirectionContradictsSeller = "<direction> yra „purchase“, bet įmonės kodas {0} sutampa su pardavėjo kodu.";
        public const string SellerIsBuyer = "pardavėjo ir pirkėjo kodai sutampa su įmonės kodu {0}, o <direction> nenurodyta.";

        public const string IdTooLong = "sąskaitos identifikatorius „{0}“ kartu su sistemos ID ilgesnis nei 255 simboliai.";
        public const string DuplicateId = "identifikatorius (id) „{0}“ faile pasikartoja, todėl Apskaita5 tą pačią sąskaitą importuotų du kartus.";
        public const string NumberTooLong = "sąskaitos numeris „{0}“ ilgesnis nei 30 simbolių (Apskaita5 dokumento numerio riba).";
        public const string NumberNotSplittable = "numerio „{0}“ nepavyksta išskaidyti į Apskaita5 seriją ir numerį: {1}";
        public const string SplitNoDigits = "numeris turi baigtis skaitmenimis.";
        public const string SplitSerialTooLong = "serija (dalis prieš galinius skaitmenis) ilgesnė nei 10 simbolių.";
        public const string SplitNumberInvalid = "galiniai skaitmenys turi sudaryti skaičių nuo 1 iki 2147483647.";
        public const string DuplicateNumber = "serija „{0}“ ir numeris {1} faile pasikartoja (taip pat sąskaitoje Nr. {2}).";
        public const string InvalidCurrency = "netinkamas valiutos kodas „{0}“.";
        public const string InvalidRate = "netinkamas valiutos kursas „{0}“ (turi būti teigiamas skaičius).";
        public const string NoLines = "sąskaitoje nėra nė vienos eilutės su nenuline suma.";

        public const string ZeroTotal = "sąskaitos suma be PVM lygi 0 (eilutės panaikina viena kitą) – Apskaita5 tokios sąskaitos neišsaugo.";

        public const string HostWouldRefuse = "Apskaita5 šios sąskaitos neišsaugotų: {0}";
        public const string HostWouldRefuseLine = "Apskaita5 eilutės „{0}“ neišsaugotų: {1}";
        public const string NumberAlreadyUsed = "numeriu {0} Apskaita5 programoje jau yra kita išrašyta sąskaita ({1}, {2}), o dviejų sąskaitų tuo pačiu numeriu ji neleidžia. Jei tai ta pati sąskaita, įvesta ranka ar importuota kitu būdu, prieš importuodami ištrinkite ją iš Apskaita5.";
        public const string InvoiceIsLocked = "ši sąskaita jau yra Apskaita5 programoje ir jos sumų keisti nebegalima: {0} Tokių sąskaitų iš naujo importuoti nereikia – eksportuokite failą be jų.";
        public const string CreditNoteBecameInvoice = "ši sąskaita Apskaita5 programoje jau yra kaip kreditinė, o dabar jos suma teigiama; importuodama Apskaita5 kreditinės sąskaitos į paprastą nepakeičia. Ištrinkite ją iš Apskaita5 ir importuokite iš naujo.";
        /// <summary>Some earlier operation, not this import, broke off; see ImportRun in the plugin.</summary>
        public const string TransactionLeftOpen = "Ankstesnė Apskaita5 operacija nutrūko ir paliko neužbaigtą įrašymą į duomenų bazę, todėl tai, ką įvedėte po jos, gali būti neišsaugota. Išjunkite ir vėl įjunkite Apskaita5, patikrinkite paskutinius savo įrašus ir tada importuokite.";

        public const string PartySupplier = "tiekėjo";
        public const string PartyBuyer = "pirkėjo";
        public const string PartyCodeMissing = "nenurodytas {0} kodas ir identifikatorius.";
        public const string PartyCodeTooLong = "{0} kodas „{1}“ ilgesnis nei 20 simbolių.";
        public const string PartyVatCodeTooLong = "{0} PVM kodas „{1}“ ilgesnis nei 20 simbolių.";
        public const string PartyNameMissing = "nenurodytas {0} pavadinimas.";
        public const string CounterpartyNotCreated = "Apskaita5 neleistų sukurti naujo kontrahento „{0}“ (kodas {1}): {2}";

        public const string CounterpartyNotAllowed = "faile yra kelios naujo kontrahento „{0}“ (kodas {1}) sąskaitos, o Jūsų Apskaita5 naudotojas neturi teisės kurti kontrahentų. Paprašykite šią teisę turinčio naudotojo sukurti kontrahento kortelę tokiu kodu arba importuoti failą.";

        /// <summary>Shown after the import, as Apskaita5's own message counts only the counterparties it created itself.</summary>
        public const string CounterpartiesCreated = "Prieš importą sors.lt įskiepis įtraukė naujų kontrahentų - {0} (tų, kurių faile yra kelios sąskaitos). Apskaita5 savo pranešime jų neskaičiuoja.";

        public const string LineTotalMismatch = "suma su PVM {0} nelygi sumai be PVM {1} ir PVM {2} sumai.";
        public const string LineZeroSumWithVat = "suma be PVM lygi 0, o PVM suma {0}.";
        public const string LineCodeMissing = "nenurodytas paslaugos ar sąskaitos kodas (code), o numatytoji sąskaita importo lange nepasirinkta.";
        public const string LineCodeUnknown = "kodas „{0}“ nėra nei Apskaita5 paslaugos kodas, nei sąskaitų plano sąskaita.";
        public const string LineServiceNoAccount = "paslaugai „{0}“ nenurodyta {1} sąskaita.";
        public const string WordPurchaseAccount = "pirkimų (sąnaudų)";
        public const string WordSalesAccount = "pardavimų (pajamų)";
        public const string LineNegativeRate = "neigiamas PVM tarifas {0}.";
        public const string LineVatNotSeparate = "nurodyta PVM suma {0}, nors <separatevat> yra false (sumos su PVM).";
        public const string LineVatWithZeroRate = "PVM suma {0}, bet PVM tarifas 0 %.";
        public const string LineWorthNothing = "eilutės suma {0} {1} eurais yra 0,00 – Apskaita5 tokios eilutės neišsaugo.";
        /// <summary>The same found when the import starts, with the bank's rate, where only the line's name is at hand.</summary>
        public const string NamedLineWorthNothing = "eilutės „{0}“ suma {1} {2} eurais yra 0,00 – Apskaita5 tokios eilutės neišsaugo.";
        public const string LineVatSign = "PVM suma {0} ir suma be PVM {1} yra skirtingų ženklų – Apskaita5 tokios eilutės teisingai neįtrauktų.";
        public const string LineVatOutOfRange = "PVM suma {0} skiriasi nuo {1} % nuo {2} ({3}) daugiau nei 10,00 – Apskaita5 tokios eilutės neišsaugos.";
        public const string SchemaNotFound = "nerasta {1} tinkanti PVM deklaravimo schema su mokesčio kodu „{0}“.";
        public const string SchemaAmbiguous = "mokesčio kodą „{0}“ turi kelios {1} tinkančios PVM deklaravimo schemos: {2}, todėl neaišku, kurią taikyti. Pasirinkite ją importo lango lauke „PVM Schema“ arba pasirūpinkite, kad išorinį kodą (schemos lango laukas „Kodas“) iš jų turėtų tik viena.";
        /// <summary>Follows a schema error that more than one line has.</summary>
        public const string SchemaErrorLines = " Tokių eilučių faile: {0}.";
        public const string SchemaNoExternalCode = "PVM deklaravimo schema „{0}“ (mokesčio kodas „{1}“) neturi išorinio kodo, todėl Apskaita5 negali jos priskirti importuojamai eilutei. Įrašykite šiai schemai unikalų išorinį kodą (schemos lango laukas „Kodas“).";
        public const string SchemaHostPicksOther = "PVM deklaravimo schema „{0}“ (mokesčio kodas „{1}“) turi išorinį kodą „{2}“, bet tą patį išorinį kodą turi ir ankstesnė schema „{3}“, skirta {4}; Apskaita5 importuodama paimtų ją. Suteikite PVM schemoms unikalius išorinius kodus.";
        public const string SchemaDefaultMissing = "PVM klasifikatorius (vatclass) nenurodytas, o numatytoji PVM schema nepasirinkta.";
        public const string SchemaDefaultNoExternalCode = "PVM klasifikatorius (vatclass) nenurodytas, o numatytoji PVM schema „{0}“ neturi išorinio kodo, todėl jos negalima priskirti importuojamai eilutei.";
        public const string SchemaDefaultHostPicksOther = "PVM klasifikatorius (vatclass) nenurodytas, o numatytosios PVM schemos „{0}“ išorinį kodą „{1}“ turi ir ankstesnė schema „{2}“, skirta {3}; Apskaita5 importuodama paimtų ją. Suteikite PVM schemoms unikalius išorinius kodus.";
        /// <summary>Follows the error list when a line found no VAT schema: a company that files no VAT return needs none.</summary>
        public const string HintNoVatDeclarations = "Jei įmonė nėra PVM mokėtoja ir PVM deklaracijų neteikia, Apskaita5 įmonės duomenyse (meniu „Duomenys“, punktas „Įmonės duomenys“) nuimkite žymę „Naudoti PVM deklaracijas“ – tada PVM schemų nereikia.";
        public const string WordForPurchases = "įsigijimams";
        public const string WordForSales = "pardavimams";

        public static string F(string format, params object[] args)
        {
            return string.Format(CultureInfo.InvariantCulture, format, args);
        }

        public static string ForDirection(InvoiceDirection direction)
        {
            return direction == InvoiceDirection.Sale ? WordForSales : WordForPurchases;
        }

        public static string ForTradedType(SchemaTradedType type)
        {
            switch (type)
            {
                case SchemaTradedType.Sales: return WordForSales;
                case SchemaTradedType.Purchases: return WordForPurchases;
                default: return WordForPurchases + " ir " + WordForSales;
            }
        }

        public static string Amount(decimal value)
        {
            return value.ToString("0.00##", CultureInfo.InvariantCulture);
        }
    }
}
