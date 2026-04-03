using System.Text.RegularExpressions;

namespace PhoneParserWeb.Models
{
    public class PhoneParser
    {
        public static string Normalize(string input)
        {
            string digits = Regex.Replace(input, @"\D", "");

            if (digits.StartsWith("00962"))
                return digits;

            if (digits.StartsWith("962"))
                return "00" + digits;

            if (digits.StartsWith("0"))
                return "00962" + digits.Substring(1);

            if (digits.Length == 9)
                return "00962" + digits;

            return null;
        }
    }
}