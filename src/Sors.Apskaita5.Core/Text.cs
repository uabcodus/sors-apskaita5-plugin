using System.Text;

namespace Sors.Apskaita5.Import
{
    internal static class Text
    {
        public static bool IsBlank(string? value)
        {
            return value == null || value.Trim().Length == 0;
        }

        public static string Clean(string? value)
        {
            return value == null ? string.Empty : value.Trim();
        }

        public static string Truncate(string value, int maxLength)
        {
            return value.Length <= maxLength ? value : value.Substring(0, maxLength).TrimEnd();
        }

        public static string Join(string separator, System.Collections.Generic.IList<string> values)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < values.Count; i++)
            {
                if (i > 0) sb.Append(separator);
                sb.Append(values[i]);
            }
            return sb.ToString();
        }

        public static bool EqualsIgnoreCase(string? a, string? b)
        {
            return string.Equals(Clean(a), Clean(b), System.StringComparison.OrdinalIgnoreCase);
        }
    }
}
