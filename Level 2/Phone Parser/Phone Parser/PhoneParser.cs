using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace PhoneParser
{
    public class PhoneParser
    {
        public static string Normalize(string input)
        {
            // Remove everything except digits
            string digits = Regex.Replace(input, @"\D", "");

            // Handle different cases
            if (digits.StartsWith("00962"))
                return digits;

            if (digits.StartsWith("962"))
                return "00" + digits;

            if (digits.StartsWith("0"))
                return "00962" + digits.Substring(1);

            if (digits.Length == 9)
                return "00962" + digits;

            return null; // invalid
        }

        public static List<string> ParseFile(string path)
        {
            var lines = System.IO.File.ReadAllLines(path);
            var result = new HashSet<string>();

            foreach (var line in lines)
            {
                var normalized = Normalize(line);

                if (!string.IsNullOrEmpty(normalized))
                {
                    result.Add(normalized);
                }
            }

            return new List<string>(result);
        }
    }
}