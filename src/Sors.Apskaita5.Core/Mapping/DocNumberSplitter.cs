using System;
using System.Globalization;

namespace Sors.Apskaita5.Import.Mapping
{
    internal sealed class SplitNumber
    {
        public string Serial { get; set; } = string.Empty;
        public int Number { get; set; }
        public int NumbersInInvoice { get; set; }
        public bool AddDateToNumber { get; set; }

        /// <summary>The number part as Apskaita5 formats it (InvoiceMade.UpdateFullNumber).</summary>
        public string FullNumber(DateTime date)
        {
            string number = Number.ToString(CultureInfo.InvariantCulture);
            if (AddDateToNumber)
                return date.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "-" + number;
            return NumbersInInvoice < 1 ? number : number.PadLeft(NumbersInInvoice, '0');
        }

        public string DocNumber(DateTime date)
        {
            return Serial + FullNumber(date);
        }

        /// <summary>The key Apskaita5 checks for uniqueness (CheckIfInvoiceNumberUnique[WithDate]).</summary>
        public string UniquenessKey(DateTime date)
        {
            string key = Serial.ToUpperInvariant() + "|" + Number.ToString(CultureInfo.InvariantCulture);
            return AddDateToNumber ? key + "|" + date.ToString("yyyyMMdd", CultureInfo.InvariantCulture) : key + "|";
        }
    }

    /// <summary>
    /// Splits a printed sales invoice number into Apskaita5's serial and running number so
    /// that Apskaita5 rebuilds the same document number (serial + formatted number).
    /// Apskaita5 requires a non-empty serial of at most 10 characters (serijos.Serija and
    /// invoicesmade.InvoiceSerial are CHAR(10)), a positive Int32 number, and trims the serial.
    /// </summary>
    internal static class DocNumberSplitter
    {
        public const int MaxSerialLength = 10;

        /// <summary>Returns null and sets <paramref name="reason"/> when the number cannot be split.</summary>
        public static SplitNumber? Split(string docNumber, DateTime date, out string reason)
        {
            reason = string.Empty;
            string value = docNumber.Trim();

            int digitsStart = value.Length;
            while (digitsStart > 0 && IsDigit(value[digitsStart - 1])) digitsStart--;
            if (digitsStart == value.Length)
            {
                reason = Messages.SplitNoDigits;
                return null;
            }

            string prefix = value.Substring(0, digitsStart);
            string digits = value.Substring(digitsStart);

            SplitNumber? dated = TryDateForm(prefix, digits, date);
            if (dated != null) return dated;

            bool serialTooLong = false;
            for (int moved = 0; moved < digits.Length; moved++)
            {
                string serial = (prefix + digits.Substring(0, moved)).Trim();
                string rest = digits.Substring(moved);
                if (serial.Length == 0) continue;
                if (serial.Length > MaxSerialLength)
                {
                    serialTooLong = true;
                    break;
                }
                // Digits moved into the serial must leave a number without leading zeros,
                // otherwise two printed numbers could map to the same serial and number.
                if (moved > 0 && rest[0] == '0') continue;

                int number;
                if (!TryParsePositive(rest, out number)) continue;

                return new SplitNumber
                {
                    Serial = serial,
                    Number = number,
                    NumbersInInvoice = moved == 0 && rest[0] == '0' ? rest.Length : 0
                };
            }

            reason = serialTooLong ? Messages.SplitSerialTooLong : Messages.SplitNumberInvalid;
            return null;
        }

        private static SplitNumber? TryDateForm(string prefix, string digits, DateTime date)
        {
            string datePart = date.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "-";
            if (!prefix.EndsWith(datePart, StringComparison.Ordinal) || digits[0] == '0') return null;
            string serial = prefix.Substring(0, prefix.Length - datePart.Length);
            int number;
            if (serial.Trim().Length == 0 || serial != serial.Trim() || serial.Length > MaxSerialLength
                || !TryParsePositive(digits, out number))
                return null;
            return new SplitNumber { Serial = serial, Number = number, AddDateToNumber = true };
        }

        private static bool TryParsePositive(string digits, out int number)
        {
            number = 0;
            return digits.Length <= 10
                && int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out number)
                && number > 0;
        }

        private static bool IsDigit(char c)
        {
            return c >= '0' && c <= '9';
        }
    }
}
