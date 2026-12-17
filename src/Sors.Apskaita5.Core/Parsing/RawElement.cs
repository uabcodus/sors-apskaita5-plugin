using System;
using System.Collections.Generic;
using System.Globalization;

namespace Sors.Apskaita5.Import.Parsing
{
    /// <summary>
    /// The child elements of one &lt;document&gt; or &lt;line&gt;, keyed by local name (first
    /// occurrence wins), with typed readers that record a message instead of throwing.
    /// </summary>
    internal class RawElement
    {
        private readonly Dictionary<string, string> _values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public void Set(string name, string value)
        {
            if (!_values.ContainsKey(name)) _values[name] = value;
        }

        public bool Has(string name)
        {
            return _values.ContainsKey(name);
        }

        public string Str(string name)
        {
            string? value;
            return _values.TryGetValue(name, out value) ? value.Trim() : string.Empty;
        }

        public string? OptionalStr(string name)
        {
            string value = Str(name);
            return value.Length == 0 ? null : value;
        }

        public decimal? Decimal(string name, bool required, IList<string> errors)
        {
            string value = Str(name);
            if (value.Length == 0)
            {
                if (required) errors.Add(Messages.F(Messages.MissingElement, name));
                return null;
            }
            decimal result;
            if (!decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out result))
            {
                errors.Add(Messages.F(Messages.InvalidElement, name, value));
                return null;
            }
            return result;
        }

        /// <summary>A money amount: at most 2 decimals, as Apskaita5 stores sums.</summary>
        public decimal? Money(string name, bool required, IList<string> errors)
        {
            decimal? result = Decimal(name, required, errors);
            if (result.HasValue && decimal.Round(result.Value, 2) != result.Value)
            {
                errors.Add(Messages.F(Messages.TooManyDecimals, name, Str(name)));
                return null;
            }
            return result;
        }

        public DateTime? Date(string name, bool required, IList<string> errors)
        {
            string value = Str(name);
            if (value.Length == 0)
            {
                if (required) errors.Add(Messages.F(Messages.MissingElement, name));
                return null;
            }
            DateTime result;
            if (value.Length < 10 || !DateTime.TryParseExact(value.Substring(0, 10), "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out result))
            {
                errors.Add(Messages.F(Messages.InvalidElement, name, value));
                return null;
            }
            return result.Date;
        }

        public bool? Bool(string name, IList<string> errors)
        {
            string value = Str(name);
            if (value.Length == 0) return null;
            if (value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase)) return true;
            if (value == "0" || value.Equals("false", StringComparison.OrdinalIgnoreCase)) return false;
            errors.Add(Messages.F(Messages.InvalidElement, name, value));
            return null;
        }
    }

    internal sealed class RawDocument : RawElement
    {
        public RawDocument(int index)
        {
            Index = index;
            Lines = new List<RawElement>();
        }

        /// <summary>1-based position of the document in the file.</summary>
        public int Index { get; private set; }

        public List<RawElement> Lines { get; private set; }
    }

    internal sealed class RawFile
    {
        public RawFile()
        {
            Documents = new List<RawDocument>();
        }

        public int MajorVersion { get; set; } = 1;
        public List<RawDocument> Documents { get; private set; }
    }
}
