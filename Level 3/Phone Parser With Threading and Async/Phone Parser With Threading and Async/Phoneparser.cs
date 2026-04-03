using System;
using System.Text.RegularExpressions;

namespace PhoneProcessor.Parsing
{
    /// <summary>
    /// Represents the outcome of parsing a single phone number.
    /// </summary>
    public class ParseResult
    {
        public string Original { get; init; } = "";
        public string Normalized { get; init; } = "";
        public bool IsValid { get; init; }
        public string ErrorReason { get; init; } = "";
    }

    /// <summary>
    /// Parses and normalises phone numbers into Jordan international format (00962XXXXXXXXX).
    ///
    /// Supported input formats:
    ///   07XXXXXXXX        – local mobile (10 digits starting with 07)
    ///   7XXXXXXXX         – local mobile without leading 0 (9 digits starting with 7)
    ///   962XXXXXXXXX      – international without 00 prefix
    ///   00962XXXXXXXXX    – already fully normalised
    ///   +962XXXXXXXXX     – international with + prefix
    ///
    /// Valid Jordanian mobile prefixes (after country code): 77, 78, 79
    /// Valid Jordanian landline prefixes               : 2x, 3x, 4x, 5x, 6x, 8x, 9x  (7 digits local)
    /// </summary>
    public static class PhoneParser
    {
        // Strips everything that is not a digit
        private static readonly Regex NonDigit = new(@"\D", RegexOptions.Compiled);

        // Jordan country-code digits (without leading zeros)
        private const string CountryCode = "962";

        /// <summary>
        /// Parses <paramref name="raw"/> and returns a <see cref="ParseResult"/>.
        /// This method is pure / stateless – safe to call from multiple threads simultaneously.
        /// </summary>
        public static ParseResult Parse(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return Fail(raw, "Empty or whitespace input");

            string trimmed = raw.Trim();

            // ── Step 1: normalise to digits only ─────────────────────────────
            // Handle leading '+' before stripping non-digits
            string digits = NonDigit.Replace(trimmed.TrimStart('+'), "");

            if (digits.Length == 0)
                return Fail(raw, "No digits found");

            // ── Step 2: strip country-code prefix variations ──────────────────
            string localPart = StripCountryCode(digits);

            if (localPart == null)
                return Fail(raw, $"Unrecognised country code (expected Jordan 962 or local format)");

            // ── Step 3: validate local part ───────────────────────────────────
            string? validationError = ValidateLocalPart(localPart);
            if (validationError != null)
                return Fail(raw, validationError);

            // ── Step 4: assemble normalised number ────────────────────────────
            string normalized = $"00{CountryCode}{localPart}";
            return new ParseResult
            {
                Original = raw,
                Normalized = normalized,
                IsValid = true
            };
        }

        // ─────────────────────────────────────────────────────────────────────
        // Private helpers
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Strips the Jordan country-code prefix from <paramref name="digits"/> and
        /// returns the local subscriber number, or <c>null</c> if the number belongs
        /// to a different country.
        /// </summary>
        private static string? StripCountryCode(string digits)
        {
            // Already fully normalised: 00962…
            if (digits.StartsWith("00962"))
                return digits.Substring(5);

            // International without leading zeros: 962…
            if (digits.StartsWith("962"))
                return digits.Substring(3);

            // Local 10-digit format: 07XXXXXXXX
            if (digits.StartsWith("0") && digits.Length == 10)
                return digits.Substring(1); // strip leading 0

            // Local 9-digit format: 7XXXXXXXX
            if (digits.StartsWith("7") && digits.Length == 9)
                return digits;

            // Other country codes – reject
            if (digits.StartsWith("00"))
                return null;

            // Ambiguous short number – try treating as local
            if (digits.Length is >= 7 and <= 9)
                return digits;

            return null;
        }

        /// <summary>
        /// Validates the local subscriber part (after stripping country code).
        /// Returns an error message, or <c>null</c> if the number is valid.
        /// </summary>
        private static string? ValidateLocalPart(string local)
        {
            if (local.Length == 0)
                return "Local part is empty after stripping country code";

            // Mobile numbers: must be exactly 9 digits starting with 7
            if (local.StartsWith("7"))
            {
                if (local.Length != 9)
                    return $"Mobile number must be 9 digits after country code, got {local.Length}";

                string prefix = local.Substring(0, 2);
                if (prefix != "77" && prefix != "78" && prefix != "79")
                    return $"Invalid Jordanian mobile prefix '{prefix}' (expected 77, 78, or 79)";

                return null; // valid mobile
            }

            // Landline numbers: 7 digits, first digit 2-9 (excluding 7 which is mobile)
            if (local.Length == 7)
            {
                if (!char.IsDigit(local[0]) || local[0] == '0' || local[0] == '1')
                    return $"Invalid landline area code digit '{local[0]}'";

                return null; // valid landline
            }

            return $"Unrecognised local number length {local.Length} (digits: {local})";
        }

        private static ParseResult Fail(string raw, string reason) =>
            new() { Original = raw, Normalized = "", IsValid = false, ErrorReason = reason };
    }
}